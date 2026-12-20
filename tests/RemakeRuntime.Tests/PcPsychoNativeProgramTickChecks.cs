using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeRuntime.Tests;

// Offline oracle fixture. The native driver receives only serialized graphics
// programs/resources and a private visual seed. No original game is referenced.
public static class PcPsychoNativeProgramTickChecks
{
    private sealed record CommandSite(int Slot, int Command, int AbsoluteCommandCursor, int StreamBaseOffset);

    public static object Run(string modulePath, string actualPacket, string sourceProof,
        string frameZeroSeed, string freshReport)
    {
        if (File.Exists(freshReport))
            throw new IOException("Preserve earlier native program witness reports.");
        var checks = 0;
        var stage = "inputs";
        PcNativeBattleGraphicsAssets? moduleAssets = null;
        void Check(bool condition, string message)
        {
            if (!condition)
                throw new InvalidDataException(message);
            checks++;
        }
        static string Sha(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
        static JsonElement Open(byte[] bytes) => JsonSerializer.Deserialize<JsonElement>(bytes);
        static byte[] Binary(JsonElement row, string name) => Convert.FromBase64String(row.GetProperty(name).GetString()!);
        object Receipt(bool passed, string? failure) => new
        {
            Passed = passed,
            Scope = "OneActualPsychoActorUpdate",
            Checks = checks,
            Stage = stage,
            Failure = failure,
            ModulePath = Path.GetFullPath(modulePath),
            ModuleSha256 = Sha(File.ReadAllBytes(modulePath)),
            ResourceCount = moduleAssets?.Resources.Length,
            KnownGlobalProgramBoundaryCount = moduleAssets?.Programs.Boundaries.Length,
            NativeContextSha256 = Sha(File.ReadAllBytes(actualPacket)),
            SourceProofSha256 = Sha(File.ReadAllBytes(sourceProof)),
            VisualSeedSha256 = Sha(File.ReadAllBytes(frameZeroSeed)),
            MissingResources = System.Text.RegularExpressions.Regex.Matches(failure ?? "", "Missing native graphics resource ([0-9A-F]{6})")
                .Select(match => Convert.ToInt32(match.Groups[1].Value, 16)).Distinct().Order().ToArray(),
            OriginalCpuExecuted = false,
            NativeLibraryCalls = 0,
            OriginalGameDependencyUsed = false,
            PlayerFilesTouched = false,
            WholeMovieQualificationClaimed = false
        };
        void Write(object receipt)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(freshReport))!);
            File.WriteAllBytes(freshReport, JsonSerializer.SerializeToUtf8Bytes(receipt, new JsonSerializerOptions { WriteIndented = true }));
        }

        try
        {
            var packetBytes = File.ReadAllBytes(actualPacket);
            var sourceBytes = File.ReadAllBytes(sourceProof);
            var initial = File.ReadAllBytes(frameZeroSeed);
            Check(Sha(packetBytes) == "38E26599B3746DF61637E5BD92CD97E36D1DE678D2FB661AD447446C85303D7D", "Actual Psycho packet changed.");
            Check(Sha(sourceBytes) == "7A08A14E1EB47630DD18A0DDDD4D79D8A7C7AC8CA77DBC97F8B4F5E2056A07AC", "Independent Psycho source proof changed.");
            Check(Sha(initial) == "CFEE88BAB7F276F5C959DD6C72327798ED078240934E7F952959299F0A64FBAD", "Retained first-draw visual seed changed.");
            var packet = Open(packetBytes);
            var source = Open(sourceBytes);
            Check(source.GetProperty("Passed").GetBoolean() && !source.GetProperty("OriginalCpuExecuted").GetBoolean() &&
                source.GetProperty("NativeContextSha256").GetString() == Sha(packetBytes), "Source proof does not bind the actual packet.");
            foreach (var (pathName, hashName) in new[]
            {
                ("NativeCheckpoint", "NativeCheckpointSha256"),
                ("AfterCheckpoint", "AfterCheckpointSha256")
            })
                Check(Sha(File.ReadAllBytes(packet.GetProperty(pathName).GetString()!)) == packet.GetProperty(hashName).GetString(),
                    "The retained public contact checkpoint changed.");

            var actual = source.GetProperty("Cases").EnumerateArray().Single(row =>
                row.GetProperty("ActualObservedProfile").GetBoolean());
            Check(actual.GetProperty("Actor").GetInt32() == 56 && actual.GetProperty("Target").GetInt32() == 59 &&
                actual.GetProperty("Action").GetInt32() == 49 && actual.GetProperty("RawHits").GetInt32() == 0 &&
                actual.GetProperty("Rank").GetInt32() == 2 && actual.GetProperty("Modifier").GetInt32() == 1,
                "Expected the actual pre-status miss profile.");
            var drawings = actual.GetProperty("DrawComponents");
            var frame0 = drawings[0];
            var frame1 = drawings[1];
            Check(initial.AsSpan(0x1420, 32).SequenceEqual(Binary(frame0, "PlayerState")) &&
                initial.AsSpan(0x1460, 32).SequenceEqual(Binary(frame0, "EnemyState")) &&
                initial.AsSpan(0x200, 512).SequenceEqual(Binary(frame0, "PaletteRam")), "Seed differs from independent first-draw fields.");

            var moduleBytes = File.ReadAllBytes(modulePath);
            moduleAssets = JsonSerializer.Deserialize<PcNativeBattleGraphicsAssets>(moduleBytes)
                ?? throw new InvalidDataException("Missing native graphics module.");
            Check(moduleAssets.Programs.SourceSha256 == "F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C",
                "Native programs have different offline provenance.");
            var module = PcNativeBattleGraphics.Load(moduleBytes);
            var restoredModule = PcNativeBattleGraphics.Load(JsonSerializer.SerializeToUtf8Bytes(moduleAssets));
            var expectedSites = actual.GetProperty("SourceCommandSites").EnumerateArray()
                .Where(row => row.GetProperty("Frame").GetInt32() == 0)
                .Select(row => new CommandSite(row.GetProperty("Slot").GetInt32(), row.GetProperty("Command").GetInt32(),
                    row.GetProperty("AbsoluteCommandCursor").GetInt32(), row.GetProperty("StreamBaseOffset").GetInt32())).ToArray();

            byte[] Execute(PcNativeBattleGraphics nativeModule)
            {
                var callbacks = new UnusedServices();
                var animation = nativeModule.CreateAnimation(new EffectActorAnimationSeed(initial), callbacks);
                var memory = animation.Memory;
                EffectVmCameraMotion.ExecuteTick(new EffectVmControlState(memory));
                stage = "left actor";
                var left = animation.ExecuteActorUpdate(0x1400);
                stage = "right actor and shared tail";
                var right = animation.ExecuteActorUpdate(0x1440);
                var updates = new[] { left, right };
                var sites = updates.SelectMany((update, index) => update.Script.Effect!.Trace.Select(row =>
                    new CommandSite(index == 0 ? 0x1400 : 0x1440, row.CommandId, row.AbsoluteCommandCursor, row.StreamBaseOffset))).ToArray();
                Check(sites.SequenceEqual(expectedSites), "Serialized native main-program trace differs from actual source frame0.");
                Check(updates.All(update => !update.Script.Disabled && update.Script.MainActionInstructions == 0 &&
                    update.Script.AuxiliaryActionInstructions == 0), "Actual first-tick actor mini-program activity differs.");
                Check(callbacks.Sounds.Count == 0 && !actual.GetProperty("Sounds").EnumerateArray().Any(row => row.GetProperty("Frame").GetInt32() == 0),
                    "Actual first actor tick has no source sound request.");
                stage = "source next-draw fields";
                Check(memory.Bytes.Span.Slice(0x1420, 32).SequenceEqual(Binary(frame1, "PlayerState")) &&
                    memory.Bytes.Span.Slice(0x1460, 32).SequenceEqual(Binary(frame1, "EnemyState")),
                    "Native actor state differs from the next source drawing boundary.");
                Check(memory.Bytes.Span.Slice(0x33, 4).SequenceEqual(Binary(frame1, "Camera")) &&
                    memory.Bytes.Span.Slice(0x17D7, 16).SequenceEqual(Binary(frame1, "Scroll")), "Native camera/scroll state differs.");
                Check(memory.Bytes.Span.Slice(0x200, 512).SequenceEqual(Binary(frame1, "PaletteRam")), "Native shared-tail palette state differs.");
                Check(memory.ReadByte(0xB0) == frame1.GetProperty("ActiveLayers").GetInt32(), "Native active layers differ.");
                Check((memory.ReadByte(0xB8) & 0xC0) != 0xC0, "Actual first tick has not completed both actors.");
                // The driver owns actor execution. The outer frame owner alone
                // advances these two clocks after the nonterminal update.
                memory.WriteWord(0x4F, memory.ReadWord(0x4F) + 1);
                memory.WriteWord(0x51, memory.ReadWord(0x51) + 1);
                Check(memory.ReadWord(0x4F) == frame1.GetProperty("SourceClock4F").GetInt32() &&
                    memory.ReadWord(0x51) == frame1.GetProperty("SourceClock51").GetInt32(), "Native frame clocks differ from source frame1.");
                return memory.Bytes.ToArray();
            }

            var first = Execute(module);
            var replay = Execute(restoredModule);
            Check(first.AsSpan().SequenceEqual(replay), "Restoring serialized programs and the immutable visual seed changes the tick.");
            Check(Sha(initial) == "CFEE88BAB7F276F5C959DD6C72327798ED078240934E7F952959299F0A64FBAD", "Driver mutated its caller's seed.");
            stage = "complete";
            var receipt = Receipt(true, null);
            Write(receipt);
            return receipt;
        }
        catch (Exception exception)
        {
            Write(Receipt(false, exception.ToString()));
            throw new InvalidDataException($"Native Psycho program witness failed during {stage}. See {freshReport}.", exception);
        }
    }

    private sealed class UnusedServices : IEffectActorAnimationCallbacks
    {
        public List<int> Sounds { get; } = [];
        public void DispatchSound(EffectVmMemory memory, int sound) => Sounds.Add(sound);
        public void RefreshPortrait(EffectVmMemory memory, int side, int identity) => throw new NotSupportedException("Unexpected first-tick portrait callback.");
        public void StartMessage(EffectVmMemory memory, int message, Action<byte, byte> multiplicationWrite) => throw new NotSupportedException("Unexpected first-tick message callback.");
        public void StartVisualScript(EffectVmMemory memory, int visual) => throw new NotSupportedException("Unexpected first-tick visual-script callback.");
        public void StageCopy(EffectVmMemory memory) => throw new NotSupportedException("Unexpected first-tick Copy callback.");
    }
}
