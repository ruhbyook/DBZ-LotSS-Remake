using System.Security.Cryptography;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    internal static object VerifyOriginalBattleControls(PcContent content, string checkpoint, string outputDirectory)
    {
        if (Directory.Exists(outputDirectory)) throw new IOException("Choose fresh original battle controls evidence.");
        Directory.CreateDirectory(outputDirectory);
        var checks = 0;
        var pictures = 0;
        var futures = 0;
        void Check(bool condition, string reason)
        { checks++; if (!condition) throw new InvalidDataException(reason); }
        using var host = new PcGameHost(content, string.Empty);
        host.title = false;
        host.session = PcSession.LoadSave(content, File.ReadAllText(checkpoint));
        var game = host.session;
        Check(game.State.Phase == PcPhase.Battle && game.State.Battle is { } battle &&
            battle.EventCursor == battle.Events.Count && !game.InKingKaiTraining && !game.InGravityTraining && !game.InPiccoloTraining,
            "The supplied real retained checkpoint has ordinary public battle planning control.");
        string Gameplay(PcSession value)
        {
            var state = System.Text.Json.Nodes.JsonNode.Parse(value.Save())!.AsObject();
            // The source menu now owns cursor/confirm sounds. Those playback
            // requests may change while gameplay/resources remain identical.
            state.Remove("NativeEffectAudioHistory");
            return state.ToJsonString();
        }
        var before = game.Save();
        var beforeGameplay = Gameplay(game);
        host.ResetOrders();
        var expectedOrders = new List<PcOrder>();
        void Input(OriginalBattleInput input)
        {
            if(input.Confirm&&host.originalBattleMode is PcBattleUiMode.Cards or PcBattleUiMode.Skills)
            {
                var card=game.IsChargingSpiritBomb(host.activePlayer)?-1:host.selectedCard;
                var choices=game.ManualSkills(host.activePlayer,card);
                if(choices.Count!=0&&(host.originalBattleMode==PcBattleUiMode.Skills||choices.Count==1))
                {
                    var skill=choices[host.originalBattleMode==PcBattleUiMode.Skills?host.originalBattleCursor:0];
                    var targets=game.BattleOrderTargets(host.activePlayer,card,skill);
                    if(targets.Count==1&&targets[0]==PcSession.AllBattleTargets)
                    {
                        expectedOrders.RemoveAll(order=>order.Player==host.activePlayer);
                        expectedOrders.Add(new(host.activePlayer,card,skill,PcSession.AllBattleTargets));
                    }
                }
            }
            Check(host.UpdateOriginalBattlePlanning(input),"The original battle menu owns its normal input handler.");
        }
        void Picture(string name)
        {
            var saved = game.Save();
            var frame = PcBattleUiRenderer.Render(game, host.OriginalBattleSelection());
            File.WriteAllBytes(Path.Combine(outputDirectory, name + ".rgba"), frame);
            Check(saved == game.Save(), "Original UI drawing preserves domain/resources/random state.");
            var copy = PcSession.Restore(content, saved);
            Check(copy.Save() == saved && PcBattleUiRenderer.Render(copy, host.OriginalBattleSelection()).AsSpan().SequenceEqual(frame),
                "The current real save has the same canonical battle UI picture.");
            pictures++; futures++;
        }
        Picture("commands");
        Input(new(Confirm: true));
        Check(host.originalBattleMode == PcBattleUiMode.Attack, "The original Atk row opens Pick/Auto.");
        Picture("attack");
        Input(new(Confirm: true));
        Check(host.originalBattleMode == PcBattleUiMode.Fighters, "Pick opens the actual current fighter roster.");
        Picture("fighters");
        Check(Gameplay(game) == beforeGameplay, "Opening command/fighter menus spends no resources or RNG.");
        var startingRound = game.State.Battle!.Round;
        for (var step = 0; step < 64 && game.State.Phase == PcPhase.Battle &&
             game.State.Battle.Round == startingRound && game.State.Battle.EventCursor == game.State.Battle.Events.Count; step++)
        {
            switch (host.originalBattleMode)
            {
                case PcBattleUiMode.Fighters:
                    Input(new(Confirm: true));
                    break;
                case PcBattleUiMode.Cards:
                    Picture("card-" + expectedOrders.Count);
                    Input(new(Confirm: true));
                    break;
                case PcBattleUiMode.Skills:
                    Picture("skills-" + expectedOrders.Count);
                    Input(new(Confirm: true));
                    break;
                case PcBattleUiMode.AllTargets:
                case PcBattleUiMode.Targets:
                    Picture("target-" + expectedOrders.Count);
                    var order = new PcOrder(host.activePlayer,
                        PcSession.IsSpiritContinuation(host.selectedSkill) ? -1 : host.selectedCard,
                        host.selectedSkill, host.selectedTarget);
                    Check(game.AvailableSkills(order.Player, order.Card).Contains(order.Skill) &&
                        game.BattleOrderTargets(order.Player, order.Card, order.Skill).Contains(order.Target),
                        "The original chooser submits a public legal current card/action/target.");
                    expectedOrders.RemoveAll(previous => previous.Player == order.Player);
                    expectedOrders.Add(order);
                    Input(new(Confirm: true));
                    break;
                default:
                    throw new InvalidDataException("The retained manual selection unexpectedly left its source menu route.");
            }
        }
        Check(expectedOrders.Count > 0 && (game.State.Battle!.Round != startingRound ||
            game.State.Battle.EventCursor < game.State.Battle.Events.Count || game.State.Phase != PcPhase.Battle),
            "The original menu naturally commits one full public chosen round.");
        var direct = PcSession.Restore(content, before);
        direct.CommitRound(expectedOrders);
        Check(Gameplay(direct) == Gameplay(game), "Menu submission is exactly the existing CommitRound result, including all RNG/Ki/HP/cards/followups.");
        var after = game.Save();
        Check(PcSession.Restore(content, after).Save() == after, "The resolved original-menu round retains its canonical save.");
        futures++;
        if (game.State.Battle!.EventCursor < game.State.Battle.Events.Count)
        {
            game.BeginBattlePresentation();
            Picture("round-start");
            var active = game.Save();
            var copy = PcSession.Restore(content, active);
            game.TickBattlePresentation(); copy.TickBattlePresentation();
            Check(game.Save() == copy.Save(), "The actual selected round retains the exact next saved presentation tick.");
            futures++;
        }
        Check(!host.opened && !host.soundDevice && !host.soundLoaded,
            "The source-styled control proof opens no game window or audio device.");
        File.WriteAllText(Path.Combine(outputDirectory, "before.pcsave.json"), before);
        File.WriteAllText(Path.Combine(outputDirectory, "after.pcsave.json"), after);
        var skillMenus = VerifyManualSkillMenus(content, outputDirectory);
        var buttonActions = VerifyOriginalButtonActions(content, checkpoint, outputDirectory);
        return new { Passed = true, SkillMenus = skillMenus, ButtonActions = buttonActions, Checks = checks, Pictures = pictures, ExactSavedFutures = futures,
            ActualPublicOrders = expectedOrders.Count, PublicRounds = 1, SameCommitRound = true,
            NativeCheckpointSha256 = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(checkpoint))),
            ExistingFixtureAssistanceRetained = game.State.TestAssisted, NewStatsOrRngEdits = 0,
            NoGameWindow = true, NoAudioDevice = true, NoPlayerFilesChanged = true };
    }
}
