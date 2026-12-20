using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeRuntime.Tests;

public static class PcNativeGroupedSkillFilmChecks
{
    private const string PacketSha = "264AE537AF43A7ED5C5BFEB314E1142CB465363CBB3DBB17CDD2EA678F213DDA";
    private const string ActualSha = "1FDDEEA09578038A1DD49644E11A3DF8E3A0471144BD7B50687842AE0C8BEB00";
    private const string BasisSha = "2514B2D7F5B6AC3933A054E282E22BC912AEC00224D9CE3241F5C0432292AEF8";
    private static string Sha(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));

    public static object Run(string modulePath, string nativePacket, string sourceProof, string freshReport)
    {
        if (File.Exists(freshReport)) throw new IOException("Preserve previous grouped native reports.");
        var checks = 0;
        var caseIndex = -1;
        var frameIndex = -1;
        var stage = "inputs";
        var moduleBytes = File.ReadAllBytes(modulePath);
        var packetBytes = File.ReadAllBytes(nativePacket);
        var proofBytes = File.ReadAllBytes(sourceProof);
        var proofSha = Sha(proofBytes);
        var rows = new List<object>();
        string? diagnostic = null;
        byte[]? differentPixels = null;
        void Check(bool condition, string reason)
        {
            if (!condition) throw new InvalidDataException(reason);
            checks++;
        }
        object Report(bool passed, string? error) => new
        {
            Passed = passed, Checks = checks, Case = caseIndex, Frame = frameIndex, Stage = stage, Failure = error,
            ModuleSha256 = Sha(moduleBytes), NativeContextSha256 = Sha(packetBytes), SourceProofSha256 = proofSha,
            Cases = rows, PixelDiagnostic = diagnostic,
            MissingResources = System.Text.RegularExpressions.Regex.Matches(error ?? "", "Missing native graphics resource ([0-9A-F]{6})")
                .Select(match => match.Groups[1].Value).Distinct().ToArray(),
            NativeGroupedInitializerUsed = true, SourceRamOrVideoSeedUsed = false,
            OriginalMovieRerun = false, OriginalCpuExecuted = false, OriginalGameDependencyUsed = false,
            NativeLibraryCalls = 0, RuntimeCampaignOwnerConnectedByThisCheck = false
        };
        void Write(object result)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(freshReport))!);
            File.WriteAllBytes(freshReport, JsonSerializer.SerializeToUtf8Bytes(result,
                new JsonSerializerOptions { WriteIndented = true }));
        }
        try
        {
            Check(Sha(packetBytes) == PacketSha && proofSha is ActualSha or BasisSha,
                "Use the retained actual grouped packet and independently qualified source proof.");
            using var packetDocument = JsonDocument.Parse(packetBytes);
            using var proofDocument = JsonDocument.Parse(proofBytes);
            var packet = packetDocument.RootElement;
            var proof = proofDocument.RootElement;
            Check(proof.GetProperty("Passed").GetBoolean() && !proof.GetProperty("OriginalCpuExecuted").GetBoolean() &&
                proof.GetProperty("NativeLibraryCalls").GetInt32() == 0 &&
                proof.GetProperty("NativeContextSha256").GetString() == PacketSha,
                "The retained source proof binds the immutable actual packet.");
            Check(Sha(File.ReadAllBytes(packet.GetProperty("NativeCheckpoint").GetString()!)) ==
                packet.GetProperty("NativeCheckpointSha256").GetString(), "Retain the actual native predecessor.");
            var sourceCases = proof.GetProperty("Cases");
            Check(sourceCases.GetArrayLength() == (proofSha == ActualSha ? 2 : 18) &&
                proof.GetProperty("DeterministicRepeats").GetInt32() == sourceCases.GetArrayLength(),
                "The independent first/rest actual or projected outcome basis is complete.");
            var module = PcNativeBattleGraphics.Load(moduleBytes);
            for (caseIndex = 0; caseIndex < sourceCases.GetArrayLength(); caseIndex++)
            {
                frameIndex = -1;
                stage = "typed grouped initialization";
                var row = sourceCases[caseIndex];
                var context = row.GetProperty("NormalizedContext");
                int Number(string name) => context.GetProperty(name).GetInt32();
                EffectSelectedSkillRecord Record(JsonElement record, bool enemy)
                    => new(record.GetProperty("Index").GetInt32(), enemy ? record.GetProperty("Formation").GetInt32() : -1,
                        record.GetProperty("Record").Deserialize<BattleRecordSnapshot>()!);
                var result = new EffectSelectedSkillResult(new BattleResultState(row.GetProperty("Hits").GetInt32(),
                    row.GetProperty("Rank").GetInt32(), row.GetProperty("RawDamage").GetInt32()),
                    checked((byte)row.GetProperty("Modifier").GetInt32()), checked((byte)Number("Latch")),
                    checked((byte)Number("Staged")), checked((byte)Number("SourceFlow14C7")),
                    checked((byte)Number("SourceRepeatCount")));
                var environment = new EffectOrdinarySkillEnvironment(checked((byte)Number("Map")),
                    checked((byte)Number("Flags")), checked((byte)Number("Encounter")), Number("BackgroundIndex"),
                    checked((byte)Number("Terrain")), context.GetProperty("Air").GetBoolean(),
                    checked((ushort)Number("SourceClock4F")), checked((ushort)Number("SourceClock51")),
                    context.GetProperty("SourcePreviousKaioken").GetBoolean());
                var input = new EffectOrdinarySkillInput(
                    context.GetProperty("Party").EnumerateArray().Select(record => Record(record, false)),
                    context.GetProperty("Enemies").EnumerateArray().Select(record => Record(record, true)),
                    Number("SelectedPlayerIndex"), Number("SelectedEnemyIndex"), context.GetProperty("EnemyCast").GetBoolean(),
                    28, 0x3B, result, environment);
                Check(row.GetProperty("OriginalImmediateResultMatchesNativeTrace").GetBoolean() &&
                    row.GetProperty("OriginalImmediateCalculationCount").GetInt32() == 1,
                    "The original calculation was verified before any declared visual-result projection.");
                var initial = EffectOrdinarySkillInitializer.InitializeGrouped(module.Data, input);
                Check(initial.Memory.ReadByte(0xB6) == (input.EnemyAttacks ? 4 : 3) &&
                    initial.Memory.ReadByte(0xB0) == 0x10 && initial.Memory.ReadWord(0x726) == 65535 &&
                    initial.Memory.ReadByte(0x1429) == 0 && initial.Memory.ReadByte(0x1469) == 0 &&
                    initial.Memory.ReadByte(0x14CC) == result.Result.HitCount &&
                    initial.Memory.ReadByte(0x14CD) == result.Result.Rank &&
                    initial.Memory.ReadWord(0x14CF) == (result.Result.Damage24 & 65535) &&
                    initial.Memory.ReadByte(0x14D1) == result.Result.DamageHigh,
                    "The source group entry retains its result and bypasses the ordinary header/tier5 path.");
                var sounds = new List<NativeSkillSound>();
                var callbacks = new EffectActorPresentationServices(module.Data,
                    _ => throw new InvalidDataException("The retained raw28 basis requested unexpected text."),
                    sound => sounds.Add(new(frameIndex, sound.Sound)));
                var player = module.CreatePlayer(new EffectActorAnimationSeed(initial.Memory.Bytes.Span), initial.Video, callbacks);
                player.ApplyWrites(initial.PpuWrites);
                var hashes = row.GetProperty("FrameHashes").EnumerateArray().Select(hash => hash.GetString()!).ToArray();
                Check(hashes.Length == row.GetProperty("Frames").GetInt32(), "Source grouped frame count differs.");
                var observed = new List<string>();
                stage = "native grouped frames";
                for (frameIndex = 0; frameIndex < hashes.Length; frameIndex++)
                {
                    Check(player.Memory.ReadWord(0x4F) == ((environment.Clock4F + frameIndex) & 65535) &&
                        player.Memory.ReadWord(0x51) == ((environment.Clock51 + frameIndex) & 65535),
                        "Grouped native clocks differ before drawing.");
                    var frame = player.Advance();
                    Check(frame.Index == frameIndex && frame.Pixels is not null,
                        "Grouped native frame index or pixels are absent.");
                    var hash = Sha(frame.Pixels!);
                    if (hash != hashes[frameIndex])
                    {
                        differentPixels = frame.Pixels;
                        throw new InvalidDataException($"Grouped raster differs at case{caseIndex}/frame{frameIndex}. Expected{hashes[frameIndex]}, actual{hash}.");
                    }
                    checks++;
                    observed.Add(hash);
                    Check(frame.Completed == (frameIndex == hashes.Length - 1), "Grouped finite completion differs.");
                }
                var expectedSounds = row.GetProperty("Sounds").EnumerateArray().Select(sound =>
                    new NativeSkillSound(sound.GetProperty("Frame").GetInt32(), sound.GetProperty("Command").GetInt32())).ToArray();
                Check(sounds.SequenceEqual(expectedSounds), "Grouped sound commands or their picture clocks differ.");
                var finalClock = unchecked((ushort)(environment.Clock51 + hashes.Length - 1));
                Check(player.Completed && player.Memory.ReadWord(0x51) == ((finalClock & 0xFFF9) | 2),
                    "Grouped native completion reset differs.");
                rows.Add(new
                {
                    SourceCase = caseIndex, GroupOrdinal = Number("GroupOrdinal"), GroupCount = Number("GroupCount"),
                    input.Action, Hits = result.Result.HitCount, RawRank = result.Result.Rank, result.Modifier,
                    environment.Clock4F, environment.Clock51, Frames = hashes.Length,
                    StrictNativeSourceFrames = observed.Count, FrameHashes = observed, Sounds = sounds,
                    VisualResultProjection = proofSha == BasisSha && row.GetProperty("ScopeVisualResultOnly").GetBoolean()
                });
            }
            stage = "complete";
            Check(Sha(File.ReadAllBytes(nativePacket)) == PacketSha && Sha(File.ReadAllBytes(sourceProof)) == proofSha,
                "Source inputs remain immutable.");
            var report = Report(true, null);
            Write(report);
            return report;
        }
        catch (Exception error)
        {
            if (differentPixels is not null)
            {
                diagnostic = Path.GetFullPath(freshReport) + $".case{caseIndex}.frame{frameIndex}.rgba";
                Directory.CreateDirectory(Path.GetDirectoryName(diagnostic)!);
                File.WriteAllBytes(diagnostic, differentPixels);
            }
            Write(Report(false, error.ToString()));
            throw new InvalidDataException($"Grouped native film failed at case{caseIndex}/frame{frameIndex}. See{freshReport}.", error);
        }
    }
}
