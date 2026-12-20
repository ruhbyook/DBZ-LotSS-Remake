using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    internal static object VerifyBattleAudioTiming(PcContent content, string audioPath, string output)
    {
        if (Directory.Exists(output)) throw new IOException("Choose fresh battle sound evidence.");
        Directory.CreateDirectory(output);
        var checks = 0;
        void Check(bool value, string why)
        { checks++; if (!value) throw new InvalidDataException(why); }
        var game = PcSession.New(content, skipOpening: true);
        game.State.TestAssisted = true;
        game.BeginBattle(0);
        var ordinaryBefore = game.Save();
        foreach (var enemy in game.State.Battle!.Enemies) enemy.Hp = 1;
        foreach (var player in game.State.Party) player.Bp = 100000;
        var orders = game.PlanningPlayers.SelectMany(player =>
            Enumerable.Range(0, game.State.Hand.Count)
                .Where(card => game.AvailableSkills(player, card).Contains(0))
                .SelectMany(card => game.BattleOrderTargets(player, card, 0)
                    .Select(target => new PcOrder(player, card, 0, target)))).Take(1).ToArray();
        Check(orders.Length == 1, "The generated fixture has a legal physical order.");
        var before = game.Save();
        game.CommitRound(orders);
        Check(game.State.Phase == PcPhase.Victory && game.State.Battle.EventCursor < game.State.Battle.Events.Count,
            "A real public round resolves victory with attacks still awaiting presentation.");
        Check(PcAudioCues.ForSession(game) == "music-2-01", "The encounter score continues through pending victory attacks.");
        var resolved = game.Save();
        File.WriteAllText(Path.Combine(output, "before.pcsave.json"), before);
        File.WriteAllText(Path.Combine(output, "resolved.pcsave.json"), resolved);
        var ordinary = PcSession.Restore(content, ordinaryBefore);
        ordinary.CommitRound(orders);
        Check(ordinary.State.Phase == PcPhase.Battle, "The ordinary public round retains a living opponent.");
        var bank = LoadAudioBank(content, audioPath, deferSamples: true);
        var rows = new List<object>();
        string? expectedSave = null;
        string? expectedSchedule = null;
        var totalPictures = 0;
        var firstAudioFrames = 0;
        foreach (var scenario in new[] { (Name: "victory", Save: resolved, Music: "music-2-02"),
                     (Name: "ordinary", Save: ordinary.Save(), Music: "music-2-01") })
        {
            expectedSave = null;
            expectedSchedule = null;
            foreach (var batch in new[] { 1, 5, 8 })
            {
                using var host = new PcGameHost(content, string.Empty);
                host.title = false;
                host.session = PcSession.Restore(content, scenario.Save);
                host.sound = new(bank);
                host.battleSound = new(bank, host.sound);
                var timeline = new List<object>();
                var mixerTimes = new List<double>();
                var ticks = 0;
                var mixedFrames = 0L;
                while (host.session.State.Battle!.EventCursor < host.session.State.Battle.Events.Count)
                {
                    for (var step = 0; step < batch && host.session.State.Battle.EventCursor < host.session.State.Battle.Events.Count; step++)
                    {
                        var live = host.session;
                        if (!live.BattlePresentationActive) live.BeginBattlePresentation();
                        if (live.NativeSelectionGate is { Kind: EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation }) live.ConfirmNativeSelection();
                        if (live.SuperSaiyanNeedsConfirmation) live.ConfirmSuperSaiyanCaption();
                        Check(PcAudioCues.ForSession(live) == "music-2-01", "Battle music lasts through every real pending presentation.");
                        var earlierHistory = live.State.NativeEffectAudioHistory;
                        var firstStart = host.sound.NativeEffectPosition is null && earlierHistory is { }
                            ? (long?)PcNativeEffectAudioPlan.SampleAt(earlierHistory.Frame) : null;
                        host.TickBattlePresentationFromInput();
                        if (firstStart is { } at)
                        {
                            Check(host.sound.NativeEffectPosition == at,
                                "Newly begun source sounds retain their first PCM frame before the game clock advances.");
                            firstAudioFrames++;
                        }
                        if (live.State.NativeEffectAudioHistory is { } started &&
                            !ReferenceEquals(earlierHistory, started))
                        {
                            Check(host.sound.NativeEffectPosition == PcNativeEffectAudioPlan.SampleAt(started.Frame),
                                "A sound created inside a picture tick materializes before its first audio frame can age.");
                            firstAudioFrames++;
                        }
                        ticks++;
                        Check(ticks < 5000, "The isolated public battle ends naturally.");
                        var history = live.State.NativeEffectAudioHistory;
                        timeline.Add(new { Tick = ticks, Frame = history?.Frame,
                            Runs = history?.Runs.Select(run => new { run.StartFrame, run.MovieFrames, run.Cues }).ToArray() });
                    }
                    // Consume the same wall-time audio interval for every batch.
                    host.sound.EffectSpeed = batch;
                    var targetFrames = (long)ticks * PcAudioBank.SampleRate / (60 * batch);
                    var outputFrames = checked((int)(targetFrames - mixedFrames));
                    var samples = new short[outputFrames * 2];
                    var timer = Stopwatch.StartNew();
                    host.sound.SetMusic(PcAudioCues.ForSession(host.session));
                    host.battleSound.Synchronize(host.session);
                    host.sound.Mix(samples);
                    timer.Stop();
                    mixerTimes.Add(timer.Elapsed.TotalMilliseconds);
                    mixedFrames = targetFrames;
                }
                Check(PcAudioCues.ForSession(host.session) == scenario.Music, "The final event releases the score to the actual battle outcome.");
                var final = host.session.Save();
                var restored = PcSession.Restore(content, final);
                Check(restored.Save() == final, "The completed actual battle has a canonical save.");
                var schedule = JsonSerializer.Serialize(timeline);
                if (expectedSave is null) { expectedSave = final; expectedSchedule = schedule; }
                else
                {
                    Check(final == expectedSave, "One, five and eight ticks per render keep identical gameplay futures.");
                    Check(schedule == expectedSchedule, "TAB batches retain each source sound's separate game-frame timestamp.");
                }
                var frame = PcBattleUiRenderer.Render(host.session, new(PcBattleUiMode.Playback, 0, 0, 0, 0, 0, []));
                File.WriteAllBytes(Path.Combine(output, $"{scenario.Name}-{batch}.rgba"), frame);
                File.WriteAllText(Path.Combine(output, $"{scenario.Name}-{batch}.pcsave.json"), final);
                totalPictures++;
                rows.Add(new { Scenario = scenario.Name, Batch = batch, Ticks = ticks, MixedFrames = mixedFrames,
                    ScheduleSha256 = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(schedule))),
                    MixMillisecondsMedian = mixerTimes.Order().ElementAt(mixerTimes.Count / 2), MixMillisecondsMaximum = mixerTimes.Max() });
            }
        }
        // A source-shaped sound-only fixture covers the first component
        // sample independently of which cues the natural physical round chose.
        using (var firstSound = new PcGameHost(content, string.Empty))
        {
            firstSound.session = PcSession.Restore(content, resolved);
            firstSound.session.BeginBattlePresentation();
            var command = content.Data.NativeEffectAudio!.Commands.First(command =>
                command.Parts.Length > 0 && command.Parts.All(part => part.LoopStart is null));
            firstSound.session.State.NativeEffectAudioHistory = new()
            {
                Runs = [new(0, 1, [new(0, command.Command)], [command], true)]
            };
            firstSound.sound = new(bank);
            firstSound.battleSound = new(bank, firstSound.sound);
            firstSound.TickBattlePresentationFromInput();
            Check(firstSound.sound.NativeEffectPosition == 0,
                "A newly begun component retains PCM sample zero while its first picture tick advances.");
            Check(firstSound.session.State.NativeEffectAudioHistory?.Frame == 1,
                "The same first picture advances the saved component clock exactly once.");
            firstAudioFrames++;
            var history = firstSound.session.State.NativeEffectAudioHistory!;
            firstSound.TickBattlePresentationFromInput();
            var secondFrame = history.Frame;
            history.Runs.Add(new(secondFrame, 1, [new(0, command.Command)], [command], true));
            for (var tick = 0; tick < 3; tick++) firstSound.TickBattlePresentationFromInput();
            Check(secondFrame == 2 && history.Runs[1].StartFrame == 2 && history.Frame == 5,
                "Two component requests retain their two-frame spacing inside a five-tick render batch.");
        }
        return new { Passed = true, Checks = checks, Cases = rows, Pictures = totalPictures,
            FirstFrameAudioStarts = firstAudioFrames, ComponentStartUsesAudioOnlyFixture = true,
            ActualPublicRounds = 2, FixtureEnemyHp = 1, FixturePartyBp = 100000, TestAssisted = true,
            NoGameWindow = true, NoAudioDevice = true, PlayerFilesChanged = false,
            PhysicalSoundAcceptance = false, CampaignComplete = false };
    }
}
