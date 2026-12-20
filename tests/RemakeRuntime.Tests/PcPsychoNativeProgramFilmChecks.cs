using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeRuntime.Tests;

public static class PcPsychoNativeProgramFilmChecks
{
    private sealed record Cue(int Frame, int Command);
    private sealed record Site(int Slot, int Command, int Address, int Root, int? Branch, int? Operand);

    public static object Run(string modulePath, string actualPacket, string sourceProof, string freshReport)
    {
        if (File.Exists(freshReport))
            throw new IOException("Preserve earlier native-film witness reports.");
        var checks = 0;
        var stage = "inputs";
        var profileIndex = -1;
        var frameIndex = -1;
        byte[]? differingPixels = null;
        string? pixelDiagnostic = null;
        var receipts = new List<object>();
        void Check(bool condition, string message)
        {
            if (!condition)
                throw new InvalidDataException(message);
            checks++;
        }
        static string Sha(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
        static string FileSha(string path) => Sha(File.ReadAllBytes(path));
        object Report(bool passed, string? failure) => new
        {
            Passed = passed,
            Scope = "NativeSelectedPsychoMissAndVisualHitFilms",
            Checks = checks,
            Stage = stage,
            ProfileIndex = profileIndex,
            FrameIndex = frameIndex,
            Failure = failure,
            PixelDiagnostic = pixelDiagnostic,
            ModulePath = Path.GetFullPath(modulePath),
            ModuleSha256 = FileSha(modulePath),
            NativeContextSha256 = FileSha(actualPacket),
            SourceProofSha256 = FileSha(sourceProof),
            MissingResources = System.Text.RegularExpressions.Regex.Matches(failure ?? "", "Missing native graphics resource ([0-9A-F]{6})")
                .Select(match => Convert.ToInt32(match.Groups[1].Value, 16)).Distinct().Order().ToArray(),
            Cases = receipts,
            NativePrecontactInitializerUsed = true,
            SourceRamOrVideoSeedUsed = false,
            OriginalGameDependencyUsed = false,
            OriginalCpuExecuted = false,
            NativeLibraryCalls = 0,
            AudioDeviceOpened = false,
            PlayerFilesTouched = false,
            RuntimeCampaignOwnerConnected = false
        };
        void Write(object report)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(freshReport))!);
            File.WriteAllBytes(freshReport, JsonSerializer.SerializeToUtf8Bytes(report, new JsonSerializerOptions { WriteIndented = true }));
        }

        try
        {
            var packetBytes = File.ReadAllBytes(actualPacket);
            var sourceBytes = File.ReadAllBytes(sourceProof);
            Check(Sha(packetBytes) == "38E26599B3746DF61637E5BD92CD97E36D1DE678D2FB661AD447446C85303D7D", "Actual Psycho context changed.");
            Check(Sha(sourceBytes) == "7A08A14E1EB47630DD18A0DDDD4D79D8A7C7AC8CA77DBC97F8B4F5E2056A07AC", "Independent Psycho source proof changed.");
            var packet = JsonSerializer.Deserialize<JsonElement>(packetBytes);
            var source = JsonSerializer.Deserialize<JsonElement>(sourceBytes);
            Check(source.GetProperty("Passed").GetBoolean() && !source.GetProperty("OriginalCpuExecuted").GetBoolean() &&
                source.GetProperty("NativeContextSha256").GetString() == Sha(packetBytes), "Source proof does not bind the actual contact.");
            foreach (var (path, hash) in new[] { ("NativeCheckpoint", "NativeCheckpointSha256"), ("AfterCheckpoint", "AfterCheckpointSha256") })
                Check(FileSha(packet.GetProperty(path).GetString()!) == packet.GetProperty(hash).GetString(), "Actual contact checkpoint changed.");
            var context = packet.GetProperty("NormalizedContext");
            var moduleBytes = File.ReadAllBytes(modulePath);
            var assets = JsonSerializer.Deserialize<PcNativeBattleGraphicsAssets>(moduleBytes)
                ?? throw new InvalidDataException("Missing native graphics assets.");
            Check(assets.Programs.SourceSha256 == "F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C",
                "Converted graphics provenance differs.");
            var module = PcNativeBattleGraphics.Load(moduleBytes);
            var cases = source.GetProperty("Cases").EnumerateArray().ToArray();
            Check(cases.Length == 2 && cases.Count(row => row.GetProperty("ActualObservedProfile").GetBoolean()) == 1,
                "Expected the actual miss and one declared visual hit projection.");

            for (profileIndex = 0; profileIndex < cases.Length; profileIndex++)
            {
                var row = cases[profileIndex];
                Check(row.GetProperty("Actor").GetInt32() == 56 && row.GetProperty("Target").GetInt32() == 59 &&
                    row.GetProperty("Action").GetInt32() == 49 && row.GetProperty("Rank").GetInt32() == 2,
                    "Expected the retained ordinary Psycho profiles.");
                var hashes = row.GetProperty("FrameHashes").EnumerateArray().Select(value => value.GetString()!).ToArray();
                Check(hashes.Length == row.GetProperty("Frames").GetInt32() && hashes.Length == (profileIndex == 0 ? 354 : 389),
                    "Source film duration differs.");
                stage = "native typed initialization";
                var input = Input(context, row);
                var initialized = EffectOrdinarySkillInitializer.Initialize(module.Data, input);
                Check(initialized.Memory.ReadByte(0x1429) == 0 && initialized.Memory.ReadByte(0x1469) == 0 &&
                    initialized.Memory.ReadByte(0xB6) == 2 && initialized.Memory.ReadByte(0xB7) == 0x50,
                    "Native initializer must start the ordinary zero-fade phase2 entry.");
                var currentFrame = 0;
                var sounds = new List<Cue>();
                var callbacks = new EffectActorPresentationServices(module.Data,
                    _ => throw new InvalidDataException("Psycho film unexpectedly requested text."),
                    request => sounds.Add(new(currentFrame, request.Sound)),
                    _ => throw new InvalidDataException("Psycho film unexpectedly staged Copy."),
                    _ => throw new InvalidDataException("Psycho film unexpectedly refreshed a portrait."));
                var player = module.CreatePlayer(new EffectActorAnimationSeed(initialized.Memory.Bytes.Span), initialized.Video, callbacks);
                player.ApplyWrites(initialized.PpuWrites);
                var sourceSites = row.GetProperty("SourceCommandSites").EnumerateArray().ToArray();
                var drawings = row.GetProperty("DrawComponents");
                var observedHashes = new List<string>();

                for (frameIndex = 0; frameIndex < hashes.Length; frameIndex++)
                {
                    currentFrame = frameIndex;
                    stage = "source entry clocks";
                    Check(player.Memory.ReadWord(0x4F) == drawings[frameIndex].GetProperty("SourceClock4F").GetInt32() &&
                        player.Memory.ReadWord(0x51) == drawings[frameIndex].GetProperty("SourceClock51").GetInt32(),
                        "Native drawing clocks differ from the independent source.");
                    stage = "native draw/camera/actor frame";
                    var frame = player.Advance();
                    Check(frame.Index == frameIndex && frame.Pixels is not null, "Native frame index or raster is missing.");
                    var actualHash = Sha(frame.Pixels!);
                    if (actualHash != hashes[frameIndex])
                    {
                        differingPixels = frame.Pixels;
                        throw new InvalidDataException($"Native Psycho raster differs at profile{profileIndex}/frame{frameIndex}. Expected {hashes[frameIndex]}, actual {actualHash}.");
                    }
                    checks++;
                    observedHashes.Add(actualHash);
                    var actualSites = new[] { frame.Player, frame.Enemy }.SelectMany((update, index) =>
                        update.Script.Effect?.Trace.Select(trace => new Site(index == 0 ? 0x1400 : 0x1440,
                            trace.CommandId, trace.AbsoluteCommandCursor, trace.StreamBaseOffset, trace.BranchIndex, trace.SelectedOperand))
                        ?? Enumerable.Empty<Site>()).ToArray();
                    var expectedSites = sourceSites.Where(site => site.GetProperty("Frame").GetInt32() == frameIndex)
                        .Select(site => new Site(site.GetProperty("Slot").GetInt32(), site.GetProperty("Command").GetInt32(),
                            site.GetProperty("AbsoluteCommandCursor").GetInt32(), site.GetProperty("StreamBaseOffset").GetInt32(),
                            NullableInt(site, "BranchIndex"), NullableInt(site, "SelectedOperand"))).ToArray();
                    Check(actualSites.SequenceEqual(expectedSites), "Native main-program trace differs from source.");
                    Check(frame.Completed == (frameIndex == hashes.Length - 1), "Native finite completion differs from source.");
                }
                var expectedSounds = row.GetProperty("Sounds").EnumerateArray().Select(sound =>
                    new Cue(sound.GetProperty("Frame").GetInt32(), sound.GetProperty("Command").GetInt32())).ToArray();
                Check(sounds.SequenceEqual(expectedSounds), "Native sound command clock differs from source.");
                Check(player.Completed && player.FrameIndex == hashes.Length, "Native player did not reach the natural source boundary.");
                var finalDrawingClock = drawings[hashes.Length - 1].GetProperty("SourceClock51").GetInt32();
                Check(player.Memory.ReadWord(0x51) == ((finalDrawingClock & 0xFFF9) | 2), "Native completion must reset51 before palette and omit the final clock increment.");
                receipts.Add(new
                {
                    ActualObservedProfile = row.GetProperty("ActualObservedProfile").GetBoolean(),
                    VisualOutcomeProjection = !row.GetProperty("ActualObservedProfile").GetBoolean(),
                    Hits = row.GetProperty("RawHits").GetInt32(), Rank = row.GetProperty("Rank").GetInt32(),
                    SourceFrames = hashes.Length, StrictNativeSourceFrames = observedHashes.Count,
                    FrameHashes = observedHashes, Sounds = sounds, SourceCommandSitesMatched = true,
                    FinalClock4F = player.Memory.ReadWord(0x4F), FinalClock51 = player.Memory.ReadWord(0x51)
                });
            }
            stage = "complete";
            var report = Report(true, null);
            Write(report);
            return report;
        }
        catch (Exception exception)
        {
            if (differingPixels is not null)
            {
                pixelDiagnostic = Path.GetFullPath(freshReport) + $".profile{profileIndex}-frame{frameIndex}.rgba";
                Directory.CreateDirectory(Path.GetDirectoryName(pixelDiagnostic)!);
                File.WriteAllBytes(pixelDiagnostic, differingPixels);
            }
            Write(Report(false, exception.ToString()));
            throw new InvalidDataException($"Native Psycho film failed at profile{profileIndex}/frame{frameIndex} during {stage}. See {freshReport}.", exception);
        }
    }

    private static int? NullableInt(JsonElement row, string name)
        => row.GetProperty(name).ValueKind == JsonValueKind.Null ? null : row.GetProperty(name).GetInt32();

    private static EffectOrdinarySkillInput Input(JsonElement context, JsonElement row)
    {
        int Value(string name) => context.GetProperty(name).GetInt32();
        EffectSelectedSkillRecord Record(JsonElement entry, bool enemy)
        {
            var index = entry.GetProperty("Index").GetInt32();
            var formation = enemy ? entry.GetProperty("Formation").GetInt32() : index;
            var snapshot = entry.GetProperty("Record").Deserialize<BattleRecordSnapshot>()
                ?? throw new InvalidDataException("Missing immutable pre-contact record.");
            return new(index, formation, snapshot);
        }
        var result = new EffectSelectedSkillResult(new BattleResultState(row.GetProperty("RawHits").GetInt32(),
                row.GetProperty("Rank").GetInt32(), row.GetProperty("RawDamage").GetInt32()),
            checked((byte)row.GetProperty("Modifier").GetInt32()), checked((byte)Value("Latch")),
            checked((byte)Value("Staged")), checked((byte)Value("SourceFlow14C7")), checked((byte)Value("SourceRepeatCount")));
        var environment = new EffectOrdinarySkillEnvironment(checked((byte)Value("Map")), checked((byte)Value("Flags")),
            checked((byte)Value("Encounter")), Value("BackgroundIndex"), checked((byte)Value("Terrain")),
            context.GetProperty("Air").GetBoolean(), checked((ushort)row.GetProperty("SourceClock4F").GetInt32()),
            checked((ushort)row.GetProperty("SourceClock51").GetInt32()), context.GetProperty("SourcePreviousKaioken").GetBoolean());
        return new(context.GetProperty("Party").EnumerateArray().Select(entry => Record(entry, false)),
            context.GetProperty("Enemies").EnumerateArray().Select(entry => Record(entry, true)),
            Value("SelectedPlayerIndex"), Value("SelectedEnemyIndex"), true, 49, 0x50, result, environment);
    }
}
