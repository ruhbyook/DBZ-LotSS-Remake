using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeRuntime.Tests;

public static class PcNativeKaiokenEntryChecks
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
        if (Directory.Exists(destination)) throw new IOException("Use a fresh Kaio-ken proof directory.");
        Directory.CreateDirectory(destination);
        var checks = 0;
        var futures = 0;
        var pictures = 0;
        var cases = new List<object>();
        var initialClips = content.Data.BattleArtwork!.Skills!.Clips.Length;
        var initialImages = content.Data.Images.Count;
        var activeUpkeepRequestsObserved = 0;
        void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidDataException(message);
            checks++;
        }
        Check(content.NativeBattleGraphics is not null && parent.NativeBattleGraphics is null,
            "Use the integrated module and its module-absent gameplay control.");

        PcSession Fixture(PcContent data, int physicalSlot)
        {
            var game = PcSession.New(data, skipOpening: true);
            game.State.TestAssisted = true;
            var goku = PcFighter.Create(data.Data, 57, 0, 20);
            game.State.Party = physicalSlot == 0 ? [goku] : [PcFighter.Create(data.Data, 9, 1, 20), goku];
            goku.Hp = 12345;
            goku.MaxHp = 60000;
            goku.Ki = goku.MaxKi = 200;
            goku.Bp = 40;
            game.State.Hand[0] = new(8, 8, 5);
            game.BeginBattle(18);
            var enemy = game.State.Battle!.Enemies[0];
            enemy.Hp = enemy.MaxHp = 60000;
            enemy.Bp = 40;
            enemy.Ki = 0;
            enemy.Style = 0;
            enemy.Attack = 1;
            enemy.Defense = 8;
            enemy.Status = 255;
            return game;
        }
        void Tick(PcSession owner)
        {
            if (owner.NativeSelectionGate is { Kind: EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation })
                owner.ConfirmNativeSelection();
            owner.TickBattleClock();
            owner.TickMotionAudioRelease();
            owner.TickBattlePresentation();
        }

        foreach (var slot in new[] { 0, 1 })
        {
            var game = Fixture(content, slot);
            var control = Fixture(parent, slot);
            Check(Domain(game) == Domain(control) && game.AvailableSkills(slot, 0).Contains(6) &&
                game.BattleOrderTargets(slot, 0, 6).Contains(0), "The declared existing trained-Goku fixture accepts the real public boost.");
            var before = game.Save();
            var orders = new[] { new PcOrder(slot, 0, 6, 0) };
            game.CommitRound(orders);
            control.CommitRound(orders);
            var restoredRound = PcSession.Restore(content, before);
            restoredRound.CommitRound(orders);
            Check(Domain(game) == Domain(control) && restoredRound.Save() == game.Save() &&
                game.State.Ticks == control.State.Ticks && game.FrameCounter == control.FrameCounter,
                "The actual whole round applies boost, damage, Ki, progress and RNG exactly once.");
            futures++;
            var battle = game.State.Battle!;
            var index = battle.Events.FindIndex(value => value.Action == 51 &&
                value.Kind == PcBattleEventKind.PowerBoost && !value.EnemyActor && value.Actor == slot);
            Check(index == 0 && battle.Events[index].Target == slot &&
                battle.NativeSkills?.GetValueOrDefault(index) is { Header.Kaioken: not null },
                "The first matching self-targeted boost retains its actual opposing display slot independently.");
            var request = battle.NativeSkills![index];
            var activation = request.Header!.Kaioken!;
            var pre = request.Party.Single(row => row.Index == slot).Record;
            var completion = battle.NativeActionCompletions!.Values.Single(value =>
                value.FirstEvent <= index && value.LastEvent >= index);
            var after = completion.Party.Single(row => row.Index == slot).Record;
            Check(request.Player == slot && request.Enemy == 0 && request.Action == 51 && request.Effect == 0x52 &&
                pre.CardId == 57 && pre.BaseBattlePower == 40 && pre.CurrentHp == 12345 && pre.CurrentKi == 200 &&
                activation.ActivatedActor.CardId == 58 && activation.ActivatedActor.BaseBattlePower > 40 &&
                activation.ActivatedActor.CurrentHp == pre.CurrentHp && activation.ActivatedActor.CurrentKi == pre.CurrentKi &&
                !activation.ActiveBefore && after.CardId == 58 && after.BaseBattlePower == activation.ActivatedActor.BaseBattlePower &&
                after.CurrentKi == pre.CurrentKi - game.Data.Actions.Single(value => value.Id == 51).KiCost,
                "Both real snapshots and the immediate actual postaction row retain their distinct source phases.");
            var mechanics = Domain(game);
            File.WriteAllText(Path.Combine(destination, $"slot-{slot}-pending.pcsave.json"), game.Save());
            var seenImmediate = false;
            var seenCaption = false;
            var steps = 0;
            while (battle.EventCursor <= completion.LastEvent)
            {
                game.BeginBattlePresentation();
                while (battle.Presentation is { } presentation)
                {
                    Check(++steps <= 20000, "The focused actual activation action has a finite tested continuation.");
                    if (presentation.NativeHeader is { } header && presentation.Event == index)
                        Check(header.Current.Memory[0xAB] != 4,
                            "Effect52 never persists in the ordinary action-name timer wait phase.");
                    if (presentation.Event == index && presentation.NativeHeader is null && !seenImmediate)
                    {
                        var entry = presentation.NativeGraphics!.Entry.Memory;
                        var active = 0x1400;
                        Check(entry[0xB7] == 0x52 && entry[0xB0] == 0x10 && entry[0xB6] == 3 &&
                            entry[0x1429] == 0 && entry[0x1469] == 0 && entry[0x1427] == 2 && entry[0x1467] == 2 &&
                            entry[0x726] == 255 && entry[0x727] == 255 && entry[active + 1] == 57 &&
                            (entry[active + 7] | entry[active + 8] << 8 | entry[active + 9] << 16) == activation.ActivatedActor.BaseBattlePower &&
                            (presentation.SkillClip is not null || presentation.NativeSkill is not null),
                            "The public effect uses the real immediate zero-fade entry and observed BP without ordinary tier5 setup.");
                        seenImmediate = true;
                    }
                    var sample = presentation.NativeHeader is { Steps: < 4 } ||
                        presentation.NativeHeader is null && (presentation.Frame is 0 or 16 || presentation.Frame == presentation.Frames - 1);
                    if (sample)
                    {
                        var save = game.Save();
                        var pixels = PcBattleRenderer.Render(game, includeTerrain: true);
                        var caption = game.NativeBattleCaption();
                        seenCaption |= caption is not null && Enumerable.Range(0, caption.Length / 4).Any(pixel => caption[pixel * 4 + 3] != 0);
                        Check(game.Save() == save, "Arena, factor caption and native shadow rendering are read-only.");
                        var copy = PcSession.Restore(content, save);
                        Check(copy.Save() == save && PcBattleRenderer.Render(copy, includeTerrain: true).AsSpan().SequenceEqual(pixels),
                            "Selected prefix and initialized effect saves restore canonically.");
                        var other = PcSession.Restore(content, save);
                        Tick(copy);
                        Tick(other);
                        Check(copy.Save() == other.Save(), "The actual saved source entry has an exact one-tick future.");
                        futures++;
                        pictures++;
                    }
                    Tick(game);
                    Check(Domain(game) == mechanics, "Graphics, captions and source ticks do not apply gameplay boost/upkeep again.");
                }
            }
            var resident = battle.NativeGraphicsResidency;
            Check(seenImmediate && seenCaption && resident is not null && battle.NativeGraphicsResidencyUnavailable is null &&
                resident.Memory[0xC36] == 0x80 && resident.Memory[0x1EE] == 0x80 &&
                resident.Memory[0x1401] == 58 && resident.Memory[0xB01 + slot * 32] == 58,
                "Natural completion retains the source activated identity, active/previous flags and actual copyback row.");
            var retired = game.Save();
            Check(PcSession.Restore(content, retired).Save() == retired, "The naturally retired action remains canonical.");
            File.WriteAllText(Path.Combine(destination, $"slot-{slot}-natural-exit.pcsave.json"), retired);
            // Finish the mechanical control boundary without claiming that a
            // sleeping opponent's separate StatusSkipped event owns graphics.
            while (battle.EventCursor < battle.Events.Count) game.AdvanceEvent();
            while (control.State.Battle!.EventCursor < control.State.Battle.Events.Count) control.AdvanceEvent();
            // Identity58 slot6 is the source Spirit Bomb selector53.
            // The next legal retained-active action exercises physical upkeep.
            game.State.Hand[0] = new(8,8,1);
            control.State.Hand[0] = new(8,8,1);
            game.State.Battle.Enemies[0].Status = 255;
            control.State.Battle.Enemies[0].Status = 255;
            control.State.Ticks = game.State.Ticks;
            control.State.FrameCounterOffset = game.State.FrameCounterOffset;
            Check(game.State.Party[slot].Id == 58 &&
                game.Data.Actor(58).Skills.All(value => value.Selector != 51) &&
                game.AvailableSkills(slot, 0).Contains(0) && game.BattleOrderTargets(slot, 0, 0).Contains(0),
                "Transformed Goku has a legal physical upkeep order and has no repeat-activation selector.");
            var upkeepBefore = game.Save();
            var kiBeforeUpkeep = game.State.Party[slot].Ki;
            var upkeepOrders = new[] { new PcOrder(slot, 0, 0, 0) };
            game.CommitRound(upkeepOrders);
            control.CommitRound(upkeepOrders);
            var upkeepCopy = PcSession.Restore(content, upkeepBefore);
            upkeepCopy.CommitRound(upkeepOrders);
            Check(Domain(game) == Domain(control) && upkeepCopy.Save() == game.Save(),
                "The next legal active physical round preserves whole gameplay and its saved future.");
            futures++;
            var upkeepRequests = game.State.Battle!.NativeSkills?.Values
                .Where(value => !value.EnemyAttacks && value.Player == slot && value.Action == 0).ToArray() ?? [];
            Check(upkeepRequests.Length > 0 && upkeepRequests.Any(value => value.Header is not null) &&
                upkeepRequests.All(value => value.Header?.Kaioken is null) &&
                game.State.Party[slot].Id == 58 && game.State.Party[slot].Kaioken is { Active: true } &&
                game.State.Party[slot].Ki < kiBeforeUpkeep,
                "The real physical action retains native snapshots and consumes upkeep without a fictitious second boost.");
            activeUpkeepRequestsObserved += upkeepRequests.Length;
            Check(PcSession.Restore(content, game.Save()).Save() == game.Save(),
                "Every retained-active physical request restores canonically.");
            cases.Add(new { PlayerIndex = slot, OpposingIndex = request.Enemy, EventTarget = battle.Events[index].Target,
                PreIdentity = pre.CardId, ActivatedIdentity = activation.ActivatedActor.CardId,
                activation.Factor, activation.BasePower, ObservedBoostedPower = activation.ActivatedActor.BaseBattlePower,
                ImmediateEntry = seenImmediate, FactorCaption = seenCaption, PostActionKi = after.CurrentKi,
                NaturalGraphicsExit = true, Steps = steps });
        }
        Check(content.Data.BattleArtwork!.Skills!.Clips.Length == initialClips &&
            content.Data.Images.Count == initialImages,"The native entry uses existing assets without adding images or clips.");
        return new
        {
            Passed = true, Checks = checks, SavedFutures = futures, PublicPictures = pictures, Cases = cases,
            PublicRounds = 4, ActiveUpkeepRequestsObserved = activeUpkeepRequestsObserved,
            NewClips = content.Data.BattleArtwork!.Skills!.Clips.Length-initialClips,
            NewImages = content.Data.Images.Count-initialImages, GameplayOrRandomRecalculatedByGraphics = false,
            Assistance = new { EarnedCampaign = false, ExistingKaiokenMechanicsFixture = true,
                Goku = new { Id = 57, Level = 20, Hp = 12345, MaxHp = 60000, Ki = 200, Bp = 40 },
                Enemy = new { Encounter = 18, Id = 6, Hp = 60000, Bp = 40, Ki = 0, Status = 255 },
                Card = new { Attack = 8, Defense = 8, Style = 5 },
                SecondCaseAddsOriginalGohanBeforeGoku = true, NewRngOrPositionEdits = false,
                GraphicsScopeEndsAtFirstActualActivationActionBoundary = true,
                FollowingPhysicalRoundReusesExistingCardAndSleepPreparation = true,
                RepeatedActivationWhileIdentity58Claimed = false,
                SkippedControlClocksExplicitlySynchronized = true }
        };
    }
}
