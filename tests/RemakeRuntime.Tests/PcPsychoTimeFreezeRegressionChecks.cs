using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

internal static class PcPsychoTimeFreezeRegressionChecks
{
    internal static object Run(string currentPath, string parentPath, string fixturePath, string audioPath)
    {
        var checks = 0;
        var futures = 0;
        var pictures = 0;
        var pcmChecks = 0;
        void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidDataException(message);
        }
        static string FileHash(string path)
        {
            using var stream = File.OpenRead(path);
            return Convert.ToHexString(SHA256.HashData(stream));
        }
        static string Domain(PcSession game)
        {
            var value = JsonNode.Parse(game.Save())!.AsObject();
            value.Remove("Content");
            return value.ToJsonString();
        }
        Check(FileHash(parentPath) == "05F04DEA9750EF2A93B354A2CE5FFC1F9F794DC6460B545E34BC58A555DA800A" &&
            FileHash(fixturePath) == "83D90FDB3B7A8C717C4AB1A2126545DC598F1789CF00F4B6830BAB2E4C95086F",
            "Exact unused Psycho parent and retained public Guldo66 fixture.");
        using var content = new PcContent(currentPath);
        using var parent = new PcContent(parentPath);
        using var packetDocument = JsonDocument.Parse(File.ReadAllBytes(fixturePath));
        var packet = packetDocument.RootElement;
        var beforePath = packet.GetProperty("NativeCheckpoint").GetString()!;
        var afterPath = packet.GetProperty("AfterCheckpoint").GetString()!;
        Check(FileHash(beforePath) == packet.GetProperty("NativeCheckpointSha256").GetString() &&
            FileHash(afterPath) == packet.GetProperty("AfterCheckpointSha256").GetString(), "Retained before/after Time Freeze snapshots.");
        var before = File.ReadAllText(beforePath);
        var game = PcSession.Restore(content, before);
        var control = PcSession.Restore(parent, before);
        var bank = content.Data.BattleArtwork!.Skills!;
        var oldBank = parent.Data.BattleArtwork!.Skills!;
        Check(bank.Tracks.Where(track => track.Scene == 21 && track.Action == 34)
            .SequenceEqual(oldBank.Tracks.Where(track => track.Scene == 21 && track.Action == 34)),
            "Psycho adds no changed Time Freeze selector.");
        var audio = new PcAudioBank(audioPath);
        PcTimeFreezeAudio.ValidateBank(content.Data, audio);
        PcTimeFreezeAudio.ValidateBank(parent.Data, audio);
        void Step(Action<PcSession> input)
        {
            var saved = game.Save();
            var copy = PcSession.Restore(content, saved);
            Check(copy.Save() == saved, "Canonical Time Freeze predecessor under the new archive.");
            input(game);
            input(copy);
            input(control);
            Check(game.Save() == copy.Save() && PcSession.Restore(content, game.Save()).Save() == game.Save() &&
                Domain(game) == Domain(control), "New and parent content preserve the complete public saved future.");
            futures++;
        }
        PcOrder[] orders = [new(0, 0, 0, 1)];
        Step(owner => owner.CommitRound(orders));
        var historical = PcSession.Restore(parent, File.ReadAllText(afterPath));
        var historicalEvent = packet.GetProperty("ActualEventIndex").GetInt32();
        Check(historicalEvent == 0 && historical.State.Battle!.SkillVisuals is null &&
            game.State.Battle!.SkillVisuals![historicalEvent] is
            { Scene: 21, Action: 34, Result: 1, Context: 0, Flags: 1, Air: false, PlayerIdentity: 66, EnemyIdentity: 37 },
            "The old exporter predates exactly this qualified Time Freeze display owner.");
        var historicalDomain = JsonNode.Parse(Domain(game))!.AsObject();
        var historicalBattle = historicalDomain["Battle"]!.AsObject();
        var historicalVisuals = historicalBattle["SkillVisuals"]!.AsObject();
        historicalVisuals.Remove(historicalEvent.ToString());
        if (historicalVisuals.Count == 0) historicalBattle.Remove("SkillVisuals");
        Check(historicalDomain.ToJsonString() == Domain(historical),
            "After removing only the later-added34 owner, the entire historical gameplay result remains exact.");
        var battle = game.State.Battle!;
        var eventIndex = packet.GetProperty("ActualEventIndex").GetInt32();
        Check(eventIndex == 0 && battle.Events[eventIndex] is
            { EnemyActor: true, Actor: 1, Target: 0, Action: 34, Kind: PcBattleEventKind.TimeFreeze },
            "The retained fixture is the original Guldo37 to Gohan66 contact.");
        Step(owner => owner.BeginBattlePresentation());
        var movie = battle.Presentation!;
        Check(movie is { SkillClip: 5459, Frames: 173, PlayerIdentity: 66, EnemyIdentity: 37 } &&
            movie.PalettePhase is null && movie.EffectPalettePhase is null,
            "Time Freeze keeps its prior fixed-palette ABI and173-frame clip.");
        var initial4F = game.State.Ticks;
        var initial51 = game.FrameCounter;
        var clockForks = 0;
        var cue = PcBattleAudioPlayback.Key(bank.Clips[5459].Motion);
        Check(cue == PcBattleAudioPlayback.Key(oldBank.Clips[5459].Motion), "The existing finite audio clock remains exact.");
        var samples = new HashSet<int> { 0, 8, 9, 109, 113, 172 };
        for (var frame = 0; frame < 173; frame++)
        {
            Check(PcBattleRenderer.Render(game).AsSpan().SequenceEqual(PcBattleRenderer.Render(control)),
                "Unchanged Time Freeze picture under the new Scene21 dispatch.");
            pictures++;
            if (samples.Contains(frame))
            {
                var saved = game.Save();
                var restored = PcSession.Restore(content, saved);
                var mixer = new PcAudioMixer(audio) { Volume = 1 };
                var playback = new PcBattleAudioPlayback(audio, mixer);
                playback.Synchronize(restored);
                playback.Synchronize(restored);
                var start = frame * PcAudioBank.SampleRate / 60;
                var block = new short[128];
                Check(playback.ActiveCue == cue && mixer.EffectVoices == 1 && mixer.EffectPosition(cue) == start,
                    "Old active save seeks one unchanged Time Freeze voice.");
                mixer.Mix(block);
                Check(block.AsSpan().SequenceEqual(audio.Clip(cue).Samples.AsSpan(start * 2, block.Length)),
                    "Time Freeze restored PCM remains byte-exact.");
                pcmChecks++;
                if (frame == 172)
                {
                    var scheduled = PcSession.Restore(content, saved);
                    var prior51 = scheduled.FrameCounter;
                    var prior4F = scheduled.State.Ticks;
                    scheduled.TickBattleClock();
                    Check(scheduled.FrameCounter == (((prior51 & 0xFFF9) | 2) + 1) &&
                        scheduled.State.Ticks == prior4F + 1 &&
                        scheduled.State.Battle!.Presentation!.CompletionClockResetApplied,
                        "Time Freeze applies ordinary CA7D before the last host clock increment.");
                    var once = scheduled.FrameCounter;
                    scheduled.TickBattlePresentation();
                    Check(scheduled.FrameCounter == once && PcSession.Restore(content, scheduled.Save()).Save() == scheduled.Save(),
                        "Time Freeze final picture preserves the already-applied source reset.");
                    clockForks++;
                }
                Step(owner => owner.TickBattlePresentation());
            }
            else
            {
                game.TickBattlePresentation();
                control.TickBattlePresentation();
            }
        }
        Check(!game.BattlePresentationActive && game.State.MotionAudioRelease is null && Domain(game) == Domain(control) &&
            game.State.Ticks == initial4F && game.FrameCounter == ((initial51 & 0xFFF9) | 2),
            "Both archives use source CA7D after picture-only completion without adding elapsed ticks.");
        var drain = 0;
        while (battle.EventCursor < battle.Events.Count)
        {
            Check(++drain < 16, "Finite old event continuation.");
            Step(owner => owner.AdvanceEvent());
        }
        Check(battle.Hud is null && battle.SkillVisuals!.ContainsKey(eventIndex), "The consumed Time Freeze owner remains valid after HUD retirement.");
        Step(owner => owner.TickBattleClock());
        Check(FileHash(beforePath) == packet.GetProperty("NativeCheckpointSha256").GetString() &&
            FileHash(afterPath) == packet.GetProperty("AfterCheckpointSha256").GetString(), "Retained fixture files remain immutable.");
        return new
        {
            Passed = true, Checks = checks, SavedFutures = futures, ParentComparedFrames = pictures,
            PcmSeekComparisons = pcmChecks, PublicTimeFreezeCases = 1, NativeClip = 5459,
            HostClockResetForks = clockForks, HeadlessClockReset = true,
            HistoricalOwnerOnlyNormalization = "Battle.SkillVisuals.0 (Scene21/action34)",
            NewContentSha256 = FileHash(currentPath), ParentContentSha256 = FileHash(parentPath),
            SourceCatalogueRenderedAgain = false, ActualPlayerFilesTouched = false,
            OriginalCpuExecuted = false, GameWindowOpened = false, AudioDeviceOpened = false
        };
    }
}
