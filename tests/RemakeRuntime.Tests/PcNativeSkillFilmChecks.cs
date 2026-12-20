using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeRuntime.Tests;

public static class PcNativeSkillFilmChecks
{
    public static object Run(string modulePath, string inputsManifest, string freshReport)
    {
        if (File.Exists(freshReport))
            throw new IOException("Preserve earlier native skill film reports.");
        var checks = 0;
        var stage = "inputs";
        var name = "";
        var index = -1;
        byte[]? differentPixels = null;
        string? diagnostic = null;
        var results = new List<object>();
        static string Sha(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
        void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidDataException(message);
            checks++;
        }
        object Report(bool passed, string? failure) => new
        {
            Passed = passed, Checks = checks, Case = name, Frame = index, Stage = stage, Failure = failure,
            ModuleSha256 = Sha(File.ReadAllBytes(modulePath)), InputsSha256 = Sha(File.ReadAllBytes(inputsManifest)),
            MissingResources = System.Text.RegularExpressions.Regex.Matches(failure ?? "", "Missing native graphics resource ([0-9A-F]{6})")
                .Select(match => Convert.ToInt32(match.Groups[1].Value, 16)).Distinct().Order().ToArray(),
            PixelDiagnostic = diagnostic, Cases = results,
            NativeInitializerUsed = true, SourceRamOrVideoSeedUsed = false, SourceMovieRerun = false,
            OriginalGameDependencyUsed = false, OriginalCpuExecuted = false, NativeLibraryCalls = 0,
            PlayerFilesTouched = false, RuntimeCampaignOwnerConnected = false
        };
        void Write(object report)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(freshReport))!);
            File.WriteAllBytes(freshReport, JsonSerializer.SerializeToUtf8Bytes(report, new JsonSerializerOptions { WriteIndented = true }));
        }

        try
        {
            var module = PcNativeBattleGraphics.Load(File.ReadAllBytes(modulePath));
            var cases = PcNativeSkillFilmSources.Open(inputsManifest);
            foreach (var source in cases)
            {
                name = source.Name;
                index = -1;
                stage = "native typed initialization";
                var initial = EffectOrdinarySkillInitializer.Initialize(module.Data, source.Input);
                var currentFrame = 0;
                var sounds = new List<NativeSkillSound>();
                var callbacks = new EffectActorPresentationServices(module.Data,
                    _ => throw new InvalidDataException("Unexpected text in this retained ordinary film."),
                    request => sounds.Add(new(currentFrame, request.Sound)),
                    _ => throw new InvalidDataException("Unexpected Copy in this retained ordinary film."),
                    _ => throw new InvalidDataException("Unexpected portrait refresh in this retained ordinary film."));
                var player = module.CreatePlayer(new EffectActorAnimationSeed(initial.Memory.Bytes.Span), initial.Video, callbacks);
                player.ApplyWrites(initial.PpuWrites);
                var observed = new List<string>();
                for (index = 0; index < source.FrameHashes.Length; index++)
                {
                    currentFrame = index;
                    stage = "native frame";
                    // Both pinned independent recipes begin with zero4F/51.
                    // This is a source visual projection, not a captured clock.
                    Check(player.Memory.ReadWord(0x4F) == (index & 65535) && player.Memory.ReadWord(0x51) == (index & 65535),
                        "Native frame clocks differ from the literal-zero source recipe.");
                    var frame = player.Advance();
                    Check(frame.Index == index && frame.Pixels is not null, "Native frame index/raster differs.");
                    var hash = Sha(frame.Pixels!);
                    if (hash != source.FrameHashes[index])
                    {
                        differentPixels = frame.Pixels;
                        throw new InvalidDataException($"Native raster differs at {name}/{index}. Expected {source.FrameHashes[index]}, actual {hash}.");
                    }
                    checks++;
                    observed.Add(hash);
                    if (source.Sites is not null)
                    {
                        var actualSites = new[] { frame.Player, frame.Enemy }.SelectMany((update, slot) => update.Script.Effect?.Trace
                            .Select(trace => new NativeSkillSite(slot == 0 ? 0x1400 : 0x1440, trace.CommandId,
                                trace.AbsoluteCommandCursor, trace.StreamBaseOffset, trace.BranchIndex, trace.SelectedOperand))
                            ?? Enumerable.Empty<NativeSkillSite>()).ToArray();
                        Check(actualSites.SequenceEqual(source.Sites.GetValueOrDefault(index) ?? []), "Native command trace differs.");
                    }
                    Check(frame.Completed == (index == source.FrameHashes.Length - 1), "Native finite completion differs.");
                }
                Check(sounds.SequenceEqual(source.Sounds), "Native sound clock differs from the retained source.");
                Check(player.Completed && player.Memory.ReadWord(0x51) == (((source.FrameHashes.Length - 1) & 0xFFF9) | 2),
                    "Native completion clock reset differs.");
                results.Add(new
                {
                    source.Name, source.Protocol, source.ContextSha256, source.ProofSha256, source.SourceCase,
                    source.ActualObservedProfile, Frames = source.FrameHashes.Length, StrictNativeSourceFrames = observed.Count,
                    FrameHashes = observed, Sounds = sounds, SourceCommandTraceAvailable = source.Sites is not null,
                    SourceClockOrigin = "RetainedIndependentRecipeLiteralZero", SourceHeaderTicksAdded = 0,
                    Actor = source.Input.EnemyAttacks ? source.Input.Enemies.Single(row => row.Index == source.Input.SelectedEnemyIndex).Snapshot.CardId
                        : source.Input.Party.Single(row => row.Index == source.Input.SelectedPlayerIndex).Snapshot.CardId,
                    source.Input.Action, source.Input.Environment.Map, source.Input.Environment.Flags
                });
            }
            stage = "complete";
            var report = Report(true, null);
            Write(report);
            return report;
        }
        catch (Exception exception)
        {
            if (differentPixels is not null)
            {
                diagnostic = Path.GetFullPath(freshReport) + $".frame{index}.rgba";
                Directory.CreateDirectory(Path.GetDirectoryName(diagnostic)!);
                File.WriteAllBytes(diagnostic, differentPixels);
            }
            Write(Report(false, exception.ToString()));
            throw new InvalidDataException($"Native retained skill film failed at {name}/{index} during {stage}. See {freshReport}.", exception);
        }
    }
}
