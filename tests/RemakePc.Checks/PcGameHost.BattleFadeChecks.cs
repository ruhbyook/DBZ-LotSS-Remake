using System.Security.Cryptography;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    internal static object VerifyBattleBoundary(PcContent content, string completedVictory, string output)
    {
        if (Directory.Exists(output)) throw new IOException("Choose fresh battle boundary evidence.");
        Directory.CreateDirectory(output);
        var checks = 0;
        var cases = new List<object>();
        void Check(bool value, string reason)
        {
            checks++;
            if (!value) throw new InvalidDataException(reason);
        }
        using (var host = new PcGameHost(content, string.Empty))
        {
            host.title = false;
            host.session = PcSession.New(content, skipOpening: true);
            host.RememberBattleBoundaryPicture(PcFieldRenderer.Render(host.session, 256, 239));
            var originalMusic = PcAudioCues.ForSession(host.session);
            var before = host.CaptureBattleBoundaryContext();
            host.session.BeginBattle(0);
            host.ObserveBattleBoundary(before);
            Check(host.BattleBoundaryActive && host.battleBoundaryPicture!.Entering,
                "An actual ordinary public encounter starts its source field-to-planning transition.");
            Check(before.MusicCue == originalMusic && host.BattleBoundaryMusicCue == originalMusic,
                "Field music remains selected while the outgoing field picture fades.");
            var draft = host.battleBoundaryPicture;
            host.battleBoundaryPicture = new(draft!.Picture, true, null);
            Check(host.BattleBoundaryMusicCue is null && PcAudioCues.ForSession(host.session) is not null,
                "A genuinely silent outgoing cue stays silent without falling through to destination music.");
            host.battleBoundaryPicture = draft;
            var committed = host.session.Save();
            host.ResetOrders();
            Check(!host.BattleBoundaryActive && host.session.Save() == committed,
                "The actual Load/New UI reset cancels an active transient picture without changing its committed save.");
            host.battleBoundaryPicture = draft;
            Finish(host, "entry");
            Check(host.session.State.Phase == PcPhase.Battle && host.session.State.Battle!.Events.Count == 0,
                "The committed encounter remains at ordinary planning.");
        }
        using (var host = new PcGameHost(content, string.Empty))
        {
            host.title = false;
            host.session = PcSession.LoadSave(content, File.ReadAllText(completedVictory));
            var game = host.session;
            Check(game.State.Phase == PcPhase.Victory && game.State.Story is null && game.State.Dialogue is null &&
                game.State.Battle is { } battle && battle.EventCursor == battle.Events.Count,
                "Use an existing ordinary actual resolved victory with all movies consumed.");
            host.RememberBattleBoundaryPicture(PcBattleUiRenderer.Render(game, host.OriginalBattleSelection()));
            var originalMusic = PcAudioCues.ForSession(game);
            var before = host.CaptureBattleBoundaryContext();
            game.CompleteVictory();
            host.ResetOrders();
            host.ObserveBattleBoundary(before);
            Check(host.BattleBoundaryActive && !host.battleBoundaryPicture!.Entering,
                "The genuine CompleteVictory return starts battle-to-field fade.");
            Check(before.MusicCue == originalMusic && host.BattleBoundaryMusicCue == originalMusic,
                "Victory music remains selected while the outgoing result picture fades.");
            Finish(host, "return");
            Check(game.State.Phase == PcPhase.Field && game.State.Battle is null,
                "The ordinary completed public field return remains committed.");

            // The visual draft is intentionally absent from the save format.
            var restored = PcSession.Restore(content, game.Save());
            host.session = restored;
            host.ResetOrders();
            Check(!host.BattleBoundaryActive, "Load/New reset clears any transient boundary picture.");
        }
        return new { Passed = true, Checks = checks, Cases = cases,
            ExistingVictoryFixtureAssistanceRetained = true, NewStatsCardsOrRngEdits = 0,
            TransientFadeSaved = false, GameplayPhaseDelayed = false,
            NoGameWindow = true, NoAudioDevice = true };

        void Finish(PcGameHost host, string name)
        {
            var state = Domain(host.session);
            var ticks = 0;
            var incoming = false;
            while (host.BattleBoundaryActive)
            {
                var transition = host.battleBoundaryPicture!;
                Check(host.BattleBoundaryMusicCue == (transition.Incoming
                    ? PcAudioCues.ForSession(host.session) : transition.OutgoingMusic),
                    "The music source changes at the same outgoing/incoming picture boundary.");
                var pixels = transition.Fade.Render(transition.Picture);
                var save = host.session.Save();
                Check(PcSession.Restore(content, save).Save() == save,
                    "A save during the visual fade restores its already committed canonical destination.");
                if (ticks is 0 or 8 or 16 || transition.Incoming && !incoming)
                    File.WriteAllBytes(Path.Combine(output, name + "-" + ticks + ".rgba239"), pixels);
                incoming |= transition.Incoming;
                host.TickBattleBoundaryFrame();
                Check(Domain(host.session) == state,
                    "Transition ticks preserve all gameplay resources, outcomes, positions and RNG.");
                Check(++ticks < 256, "The source-timed boundary exits naturally.");
            }
            Check(host.BattleBoundaryMusicCue == PcAudioCues.ForSession(host.session),
                "Normal destination music selection resumes after the fade owner releases.");
            Check(ticks == 49, "The host preserves33outgoing ticks and releases after16incoming ticks atbrightness15.");
            Check(incoming && !host.opened && !host.soundDevice && !host.soundLoaded,
                "Both source fade stages complete without a native window or audio device.");
            cases.Add(new { Name = name, Ticks = ticks,
                CommittedSaveSha256 = Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(host.session.Save()))) });
        }
        static string Domain(PcSession game)
        {
            var node = JsonNode.Parse(game.Save())!.AsObject();
            foreach (var key in new[] { "Ticks", "FrameCounterOffset", "MotionAudioRelease",
                "NativeFiniteAudioReleases", "NativeEffectAudioHistory" }) node.Remove(key);
            if (node["ChaseField"] is JsonObject chase) chase.Remove("Counter");
            return node.ToJsonString();
        }
    }
}
