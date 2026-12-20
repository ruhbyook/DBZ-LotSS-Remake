using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeRuntime.Tests;

public static class PcNativePowerRestoredChecks
{
    private static string Domain(PcSession game)
    {
        var state = JsonNode.Parse(game.Save())!.AsObject();
        foreach (var field in new[] { "Content", "Ticks", "FrameCounterOffset", "MotionAudioRelease",
            "NativeFiniteAudioReleases", "NativeEffectAudioHistory" }) state.Remove(field);
        if (state["Battle"] is JsonObject battle)
            foreach (var field in new[] { "NativeSkills", "NativeActionCompletions", "Presentation",
                "NativeGraphicsResidency", "NativeGraphicsResidencyUnavailable", "EventCursor", "Hud" }) battle.Remove(field);
        return state.ToJsonString();
    }

    public static object Run(PcContent content, PcContent parent, string destination)
    {
        if (Directory.Exists(destination)) throw new IOException("Use a fresh exhaustion proof directory.");
        Directory.CreateDirectory(destination);
        var checks = 0;
        var futures = 0;
        var pictures = 0;
        var originalImages = content.Data.Images.Count;
        var originalClips = content.Data.BattleArtwork!.Skills!.Clips.Length;
        void Check(bool value, string message)
        {
            if (!value) throw new InvalidDataException(message);
            checks++;
        }
        PcSession Fixture(PcContent data)
        {
            var game = PcSession.New(data, skipOpening: true);
            game.State.TestAssisted = true;
            var actor = PcFighter.Create(data.Data, 57, 0, 20);
            game.State.Party = [actor];
            actor.Hp = 12345;
            actor.MaxHp = 60000;
            actor.Ki = 20;
            actor.MaxKi = 200;
            actor.Bp = 40;
            game.State.Hand[0] = new(8, 8, 5);
            game.BeginBattle(18);
            var enemy = game.State.Battle!.Enemies[0];
            enemy.Hp = enemy.MaxHp = 60000;
            enemy.Bp = 40;
            enemy.Ki = 0;
            enemy.Style = 0;
            enemy.Attack = 1;
            enemy.Defense = 8;
            // Retain the normal awake opponent. Its real physical action
            // supplies the intervening resident exit before round2 upkeep.
            return game;
        }
        void Tick(PcSession game)
        {
            if (game.NativeSelectionGate is { Kind: EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation })
                game.ConfirmNativeSelection();
            game.TickBattlePresentation();
        }
        var game = Fixture(content);
        var control = Fixture(parent);
        Check(content.NativeBattleGraphics is not null && parent.NativeBattleGraphics is null,
            "Use the native module and module-absent gameplay control.");
        var before = game.Save();
        File.WriteAllText(Path.Combine(destination, "before.pcsave.json"), before);
        var orders = new[] { new PcOrder(0, 0, 6, 0) };
        game.CommitRound(orders);
        control.CommitRound(orders);
        Check(Domain(game) == Domain(control), "The first actual activation round keeps all gameplay and RNG unchanged.");
        var replay = PcSession.Restore(content, before);
        replay.CommitRound(orders);
        Check(replay.Save() == game.Save(), "The real round has an exact saved future.");
        futures++;
        var battle = game.State.Battle!;
        Check(game.State.Party[0] is { Id: 58, Ki: 10, Kaioken.Active: true } &&
            battle.Events.Any(value => !value.EnemyActor && value.Kind == PcBattleEventKind.PowerBoost) &&
            battle.Events.All(value => value.Kind != PcBattleEventKind.PowerRestored),
            "The first real activation pays10Ki and leaves actual active Goku ready for the next upkeep turn.");
        File.WriteAllText(Path.Combine(destination, "activation-pending.pcsave.json"), game.Save());
        var firstDomain = Domain(game);
        var firstSteps = 0;
        while (battle.EventCursor < battle.Events.Count)
        {
            game.BeginBattlePresentation();
            while (battle.Presentation is not null)
            {
                Check(++firstSteps < 30000, "The real activation and awake-opponent round completes naturally.");
                Tick(game);
                Check(Domain(game) == firstDomain, "The first presentation round does not repeat gameplay.");
            }
        }
        Check(battle.NativeGraphicsResidency is not null && battle.NativeGraphicsResidencyUnavailable is null,
            "The actual awake opponent's action preserves the owned resident chain into the upkeep round.");
        while (control.State.Battle!.EventCursor < control.State.Battle.Events.Count) control.AdvanceEvent();
        // Match the control's skipped presentation clocks explicitly. Private
        // mechanics RNG, party rows and the actual activated flags stay held.
        control.State.Ticks = game.State.Ticks;
        control.State.FrameCounterOffset = game.State.FrameCounterOffset;
        game.State.Hand[0] = new(8, 8, 1);
        control.State.Hand[0] = new(8, 8, 1);
        Check(game.AvailableSkills(0, 0).Contains(0) && game.BattleOrderTargets(0, 0, 0).Contains(0),
            "The next actual active physical order is legal at the remaining10Ki.");
        var upkeepBefore = game.Save();
        File.WriteAllText(Path.Combine(destination, "upkeep-before.pcsave.json"), upkeepBefore);
        var upkeepOrders = new[] { new PcOrder(0, 0, 0, 0) };
        game.CommitRound(upkeepOrders);
        control.CommitRound(upkeepOrders);
        var upkeepReplay = PcSession.Restore(content, upkeepBefore);
        upkeepReplay.CommitRound(upkeepOrders);
        Check(Domain(game) == Domain(control) && upkeepReplay.Save() == game.Save(),
            "The second legal physical turn performs actual exhaustion once with an exact saved future.");
        futures++;
        battle = game.State.Battle!;
        var completion = battle.NativeActionCompletions!.Values.Single(value => value.PowerRestored is not null);
        var restored = completion.PowerRestored!;
        Check(restored.PreviousActive && restored.Before.CardId == 58 && restored.After.CardId == 57 &&
            restored.After.CurrentKi == 0 && restored.After.BaseBattlePower == 40 &&
            game.State.Party[0] is { Id: 57, Ki: 0, Bp: 40, Kaioken: null },
            "The existing upkeep owner emits the observed downshift before actual action copyback.");
        var pending = game.Save();
        Check(PcSession.Restore(content, pending).Save() == pending,
            "Pending exhaustion metadata has the normal canonical save contract.");
        File.WriteAllText(Path.Combine(destination, "pending.pcsave.json"), pending);
        var invalid = JsonNode.Parse(pending)!;
        invalid["Battle"]!["NativeActionCompletions"]![completion.LastEvent.ToString()]!["PowerRestored"]!["PreviousActive"] = false;
        var rejected = false;
        try { _ = PcSession.Restore(content, invalid.ToJsonString()); }
        catch (InvalidDataException) { rejected = true; }
        Check(rejected, "An invented restoration without observed previous-active upkeep is refused.");
        var domain = Domain(game);
        var worldTicks = game.State.Ticks;
        var steps = 0;
        PcBattleGraphicsResidency? noticeEntry = null;
        var noticeFrames = 0;
        while (battle.EventCursor <= restored.Event)
        {
            game.BeginBattlePresentation();
            while (battle.Presentation is { } presentation)
            {
                Check(++steps < 30000, "The focused public exhaustion prefix has a finite natural completion.");
                if (presentation.Event == restored.Event)
                {
                    noticeEntry ??= battle.NativeGraphicsResidency;
                    noticeFrames = presentation.Frames;
                    Check(presentation.NativeHeader is null && presentation.NativeSkill is null &&
                        presentation.NativeGraphics is null, "The existing restoration notice keeps its presentation owner.");
                    if (presentation.Frame == 0)
                    {
                        while (control.State.Battle!.EventCursor < restored.Event) control.AdvanceEvent();
                        control.BeginBattlePresentation();
                        var baseline = control.State.Battle.Presentation!;
                        Check(presentation.Frames == baseline.Frames && presentation.SkillClip == baseline.SkillClip &&
                            presentation.MotionClip == baseline.MotionClip && presentation.PoseTimeline == baseline.PoseTimeline &&
                            PcBattleRenderer.Render(game, includeTerrain: true).AsSpan().SequenceEqual(PcBattleRenderer.Render(control, includeTerrain: true)),
                            "The notice keeps the existing picture, clip/audio selection and frame duration.");
                    }
                    if (presentation.Frame == 0 || presentation.Frame == presentation.Frames / 2 ||
                        presentation.Frame == presentation.Frames - 1)
                    {
                        var save = game.Save();
                        var pixels = PcBattleRenderer.Render(game, includeTerrain: true);
                        Check(game.Save() == save, "Rendering the notice leaves mechanics, clocks and audio history untouched.");
                        var copy = PcSession.Restore(content, save);
                        Check(copy.Save() == save && PcBattleRenderer.Render(copy, includeTerrain: true).AsSpan().SequenceEqual(pixels),
                            "The pending graphics downshift restores at the actual static notice frame.");
                        var second = PcSession.Restore(content, save);
                        Tick(copy);
                        Tick(second);
                        Check(copy.Save() == second.Save(), "The saved notice has an exact natural one-tick future.");
                        futures++;
                        pictures++;
                    }
                }
                Tick(game);
                Check(Domain(game) == domain, "Graphics does not repeat boost, upkeep, damage, progress or RNG.");
            }
        }
        var exit = battle.NativeGraphicsResidency;
        Check(noticeEntry is not null && exit is not null && battle.NativeGraphicsResidencyUnavailable is null,
            "The naturally completed notice retains the real preceding native graphics residency.");
        Check(exit!.Memory[0xC36] == 0 && exit.Memory[0x1EE] == 0 && exit.Memory[0xC37] == 0 &&
            exit.Memory[0x1401] == 57 && exit.Memory[0xB01] == 57 &&
            exit.Memory[0x1405] == 0 && exit.Memory[0x1406] == 0 &&
            (exit.Memory[0x1407] | exit.Memory[0x1408] << 8 | exit.Memory[0x1409] << 16) == 40,
            "Source downshift flags and actual restored identity/Ki/base power survive into the following entry.");
        Check(exit.Vram.AsSpan().SequenceEqual(noticeEntry!.Vram) && exit.Cgram.AsSpan().SequenceEqual(noticeEntry.Cgram) &&
            exit.Oam.AsSpan().SequenceEqual(noticeEntry.Oam), "Downshift preserves actual resident artwork without a new graphics film.");
        var retired = game.Save();
        Check(PcSession.Restore(content, retired).Save() == retired, "The natural downshift exit restores canonically.");
        Check(game.State.Ticks == worldTicks && content.Data.Images.Count == originalImages &&
            content.Data.BattleArtwork!.Skills!.Clips.Length == originalClips,
            "The graphics-only continuation adds no elapsed ticks, images or clips.");
        File.WriteAllText(Path.Combine(destination, "natural-exit.pcsave.json"), retired);
        return new { Passed = true, Checks = checks, SavedFutures = futures, PublicPictures = pictures,
            PublicRounds = 2, FirstRoundPresentationSteps = firstSteps, RestoredEvent = restored.Event, NoticeFrames = noticeFrames,
            GraphicsOnlyDownshift = true,
            NewClips = content.Data.BattleArtwork!.Skills!.Clips.Length - originalClips,
            NewImages = content.Data.Images.Count - originalImages,
            Assistance = new { ExistingKaiokenFixture = true, EarnedCampaign = false,
                DeclaredInitialKi = 20, MaxKi = 200, AwakeOpponent = true,
                NoRngOrIdentityOrActiveFlagEdits = true, SkippedControlClocksExplicitlySynchronized = true,
                SecondRoundReusesExistingPhysicalCardPreparation = true,
                NativeScopeEndsAtRestoredActionBeforeRemainingSecondRoundEvents = true } };
    }
}
