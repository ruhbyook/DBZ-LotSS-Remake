using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeRuntime.Tests;

public static class PcNativeSuperSaiyanResidencyChecks
{
    private const string FixtureSha = "DBDF7428D4591278A98573534D2D07034BF0C007C7E7D480146686798B401CAE";
    private static string Sha(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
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

    public static object Run(PcContent content, PcContent parent, string retainedPlanningSave, string destination)
    {
        if (Directory.Exists(destination)) throw new IOException("Use a fresh transformation proof directory.");
        var checks = 0;
        var futures = 0;
        var pictures = 0;
        var heldTicks = 0;
        var confirmations = new List<int>();
        var ticks = 0;
        void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidDataException(message);
            checks++;
        }
        var bytes = File.ReadAllBytes(retainedPlanningSave);
        Check(Sha(bytes) == FixtureSha, "Use the retained actual-KO final-Goku planning boundary unchanged.");
        Check(content.NativeBattleGraphics is not null && parent.NativeBattleGraphics is null,
            "Compare the integrated source owner with a module-absent control.");
        Directory.CreateDirectory(destination);
        var game = PcSession.Restore(content, Encoding.UTF8.GetString(bytes));
        var control = PcSession.Restore(parent, Encoding.UTF8.GetString(bytes));
        Check(game.State.TestAssisted && game.State.Map == 24 && game.State.Battle is { Encounter: 86 } &&
            game.State.Battle.EventCursor == game.State.Battle.Events.Count &&
            game.State.Story?.FinalFrieza is { Transformed: false, KnockoutMask: 1 } &&
            game.State.Party[0] is { Id: 57, Level: 47, Hp: 745, Ki: 44 } &&
            game.State.Party[1] is { Id: 66, Hp: 0 } && game.TextSpeed == 2 && Domain(game) == Domain(control),
            "The source-qualified retained fixture supplies the real pending KO and original Goku identity.");
        var originalCard = game.State.Hand[0];
        // This is the existing FinalGokuTiming component's declared card setup.
        // HP, mask, identity, BP, private RNG and position remain untouched.
        game.State.Hand[0] = new(8, 8, 5);
        control.State.Hand[0] = new(8, 8, 5);
        var order = new PcOrder(0, 0, 0, 0);
        Check(game.AvailableSkills(0, 0).Contains(0) && game.BattleOrderTargets(0, 0, 0).Contains(0) &&
            control.AvailableSkills(0, 0).Contains(0) && control.BattleOrderTargets(0, 0, 0).Contains(0),
            "Goku's replacing physical order is legal in both sessions.");
        var before = game.Save();
        game.CommitRound([order]);
        control.CommitRound([order]);
        var replay = PcSession.Restore(content, before);
        replay.CommitRound([order]);
        Check(replay.Save() == game.Save() && Domain(game) == Domain(control) &&
            game.State.Ticks == control.State.Ticks && game.FrameCounter == control.FrameCounter,
            "The complete real round preserves all gameplay, resources, clocks and RNG against the control.");
        futures++;
        var battle = game.State.Battle!;
        var index = battle.Events.FindIndex(value => value.Kind == PcBattleEventKind.SuperSaiyan);
        Check(index == 0 && battle.NativeSkills?.GetValueOrDefault(index) is { Header.SuperSaiyan: true } &&
            game.State.Story!.FinalFrieza!.Transformed && game.State.Party[0].Id == 59,
            "The selected turn captures the actual pretransform request and grants the existing stat callback once.");
        var request = battle.NativeSkills![index];
        var completion = battle.NativeActionCompletions!.Values.Single(value =>
            value.FirstEvent <= index && value.LastEvent >= index);
        var after = completion.Party.Single(row => row.Index == 0).Record;
        var row = content.Data.Curves.Single(value => value.Id == 0).Levels.Single(value =>
            value.Level == content.Data.Combat.LevelCaps[0] + 1);
        Check(request.Party[0].Record is { CardId: 57, CurrentHp: 745, CurrentKi: 44 } &&
            request.Header!.Party![0].Record.CardId == 57 && request.Header.KnockoutMask == 1 &&
            request.Header.AttackSeed == request.Result.AttackSeed && request.Header.DefenseSeed == request.Result.DefenseSeed &&
            request.CaptionSpeed == 2 && after.CardId == 59 && after.Level == row.Level &&
            after.CurrentHp == row.Hp && after.MaxHp == row.Hp && after.CurrentKi == row.Ki &&
            after.MaxKi == row.Ki && after.BaseBattlePower == row.Bp &&
            game.State.Party[0].Experience == 170000 && game.State.Party[0].Ki == row.Ki &&
            game.State.Story.FinalFrieza.KnockoutMask == 0,
            "Preheader records and the immediate postreturn journal retain actual identities, absolute stats and no skill Ki debit.");
        File.WriteAllText(Path.Combine(destination, "pending.pcsave.json"), game.Save());

        void Tick(PcSession owner)
        {
            owner.TickBattleClock();
            owner.TickMotionAudioRelease();
            owner.TickBattlePresentation();
        }
        void Saved(string label, bool future)
        {
            var saved = game.Save();
            var pixels = PcBattleRenderer.Render(game, includeTerrain: true);
            Check(game.Save() == saved, "Public transformation rendering leaves gameplay and owned private state unchanged.");
            var copy = PcSession.Restore(content, saved);
            Check(copy.Save() == saved && PcBattleRenderer.Render(copy, includeTerrain: true).AsSpan().SequenceEqual(pixels),
                "The real transformation/header/private-shadow save restores canonically.");
            pictures++;
            File.WriteAllText(Path.Combine(destination, label + ".pcsave.json"), saved);
            if (!future) return;
            var other = PcSession.Restore(content, saved);
            Tick(copy);
            Tick(other);
            Check(copy.Save() == other.Save(), "A restored source graphics tick has an identical owned future.");
            futures++;
        }
        game.BeginBattlePresentation();
        Check(battle.Presentation is { NativeHeader: { } } &&
            battle.Presentation.NativeHeader.Current.Memory[0x1D0] == 2 &&
            battle.Presentation.NativeHeader.Current.Memory[0x14D2] == 1,
            "The actual header owns configured TextSpeed2 and the pending source death bit.");
        while (battle.Presentation?.NativeHeader is { } header)
        {
            Check(++ticks < 10000, "The source transform header has a finite tested continuation.");
            if (header.Steps < 4) Saved("header-" + header.Steps, true);
            Tick(game);
        }
        Check(battle.Presentation is { SuperSaiyanTrack: not null, NativeGraphics.Interactive: not null },
            "The existing static movie and real private effect68 execution share the initialized entry.");
        var track = game.ActiveSuperSaiyan!;
        var retainedDomain = Domain(game);
        Saved("effect-start", true);
        while (battle.Presentation is { } presentation)
        {
            Check(++ticks < 10000, "The observed transformation inputs complete within the focused test budget.");
            Check(Domain(game) == retainedDomain, "Graphics and confirmations preserve the already-resolved mechanics.");
            if (game.SuperSaiyanNeedsConfirmation)
            {
                var gate = track.Gates[presentation.ConfirmedGates];
                Saved("gate-" + presentation.ConfirmedGates + "-waiting", true);
                var frame = presentation.Frame;
                for (var wait = 0; wait < 3; wait++) Tick(game);
                Check(presentation.Frame == frame && game.SuperSaiyanNeedsConfirmation,
                    "The static picture waits for real input while private source graphics retain their owned ticks.");
                heldTicks += 3;
                var observed = presentation.NativeGraphics!.Interactive!.Confirmations.Length;
                game.ConfirmSuperSaiyanCaption();
                var live = presentation.NativeGraphics!.Interactive!;
                Check(live.Confirmations.Length == observed + 1 && live.Confirmations[^1].VisualId == gate.Message &&
                    live.Confirmations[^1].Confirm == 0x80,
                    "Each real public confirmation journals its exact source message and input byte.");
                confirmations.Add(gate.Message);
                Saved("gate-" + (presentation.ConfirmedGates - 1) + "-confirmed", true);
            }
            if (presentation.Frame == presentation.Frames / 2) Saved("effect-middle", true);
            if (presentation.Frame == presentation.Frames - 1) Saved("effect-final", true);
            Tick(game);
        }
        Check(confirmations.SequenceEqual(track.Gates.Select(value => value.Message)) &&
            battle.EventCursor == index + 1 && battle.NativeGraphicsResidency is { } resident &&
            battle.NativeGraphicsResidencyUnavailable is null &&
            resident.Memory[0xB01] == 59 && resident.Memory[0x153B] == 0 &&
            resident.Memory[0xB6] == 5 && Domain(game) == retainedDomain,
            "Natural completion consumes the actual confirmation sequence and commits the source68 graphics-only return.");
        File.WriteAllText(Path.Combine(destination, "natural-exit.pcsave.json"), game.Save());
        Check(PcSession.Restore(content, game.Save()).Save() == game.Save(), "The naturally committed resident state is canonical.");
        while (battle.EventCursor < battle.Events.Count)
        {
            game.BeginBattlePresentation();
            while (battle.Presentation is not null)
            {
                Check(++ticks < 20000, "The remaining real round can return to planning.");
                if (game.NativeSelectionGate is { Kind: DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Page or
                    DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Confirmation }) game.ConfirmNativeSelection();
                Tick(game);
            }
        }
        while (control.State.Battle!.EventCursor < control.State.Battle.Events.Count) control.AdvanceEvent();
        Check(Domain(game) == Domain(control) && game.State.Phase == PcPhase.Battle,
            "The transformed round returns to planning with the same whole gameplay state.");
        var next = (from player in game.PlanningPlayers
                    from card in Enumerable.Range(0, game.State.Hand.Count)
                    where game.AvailableSkills(player, card).Contains(0)
                    from target in game.BattleOrderTargets(player, card, 0)
                    select new PcOrder(player, card, 0, target)).FirstOrDefault();
        Check(next is not null && control.AvailableSkills(next.Player, next.Card).Contains(next.Skill) &&
            control.BattleOrderTargets(next.Player, next.Card, next.Skill).Contains(next.Target),
            "The existing ready party retains an identical next legal order.");
        control.State.Ticks = game.State.Ticks;
        control.State.FrameCounterOffset = game.State.FrameCounterOffset;
        var nextBefore = game.Save();
        game.CommitRound([next!]);
        control.CommitRound([next!]);
        var restoredNext = PcSession.Restore(content, nextBefore);
        restoredNext.CommitRound([next!]);
        Check(restoredNext.Save() == game.Save() && Domain(game) == Domain(control) &&
            !game.State.Battle!.Events.Any(value => value.Kind == PcBattleEventKind.SuperSaiyan),
            "The next legal round keeps mechanics/RNG identical and never repeats the consumed transformation.");
        futures++;
        Check(Sha(File.ReadAllBytes(retainedPlanningSave)) == FixtureSha, "The retained pretransform save remains unchanged.");
        return new
        {
            Passed = true, Checks = checks, SavedFutures = futures, PublicPictures = pictures,
            HeldTicks = heldTicks, ActualConfirmationMessages = confirmations, TextSpeed = 2,
            PreIdentity = 57, PostIdentity = 59, ActualPostActionHp = after.CurrentHp,
            ActualPostActionKi = after.CurrentKi, ActualPostActionBp = after.BaseBattlePower,
            NativeContextSha256 = FixtureSha, PublicRounds = 2,
            Assistance = new { InheritedAssistedFinalBattle = true, EarnedCampaign = false,
                ActualRetainedGohanKo = true, SuppliedMask = false, AdditionalHpOrRosterEdits = false,
                AdditionalRngOrPositionEdits = false, ExistingTimingCardPreparation = new { Index = 0,
                    Before = originalCard, After = new { Attack = 8, Defense = 8, Style = 5 } }, ClockOnlySkippedControlSynchronization = true }
        };
    }
}
