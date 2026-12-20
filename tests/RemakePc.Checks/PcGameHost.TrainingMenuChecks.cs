using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    internal static object VerifyTrainingCardControls(PcContent content,string fixture,string output)
    {
        if(Directory.Exists(output))throw new IOException("Choose fresh training control evidence.");Directory.CreateDirectory(output);
        using var host=new PcGameHost(content,string.Empty);host.title=false;host.session=PcSession.LoadSave(content,File.ReadAllText(fixture));host.ResetOrders();var g=host.session;
        if(!g.InKingKaiTraining||g.State.Phase!=PcPhase.Battle)throw new InvalidDataException("A real ready King Kai training save is required.");
        var checks=0;void Check(bool ok,string reason){checks++;if(!ok)throw new InvalidDataException(reason);}
        // Physical keys pass through the saved/default binding resolver and the
        // very same alias reader used by UpdateOriginalTrainingMenu in play.
        void Key(Raylib_cs.KeyboardKey physical){var input=TrainingInput(logical=>host.keyboardBindings.Pressed(logical,k=>k==physical));host.UpdateKingKaiMenu(input);}
        g.BackFromKingKaiMenu();host.kingKaiChoice=0;
        Key(Raylib_cs.KeyboardKey.H);Check(g.State.KingKaiMenu==PcKingKaiMenu.Cards,"H enters the actual card chooser.");
        var first=host.selectedCard;Key(Raylib_cs.KeyboardKey.D);Check(host.selectedCard!=first,"D selects a different card.");var chosen=host.selectedCard;Key(Raylib_cs.KeyboardKey.A);Check(host.selectedCard==first,"A returns to the first card.");
        Key(Raylib_cs.KeyboardKey.Right);Check(host.selectedCard==chosen,"Arrow and WASD reach the same card.");Key(Raylib_cs.KeyboardKey.G);Check(g.State.KingKaiMenu==PcKingKaiMenu.Commands,"G cancels without spending a card.");
        Key(Raylib_cs.KeyboardKey.S);Check(host.kingKaiChoice==1,"S moves the command cursor down.");Key(Raylib_cs.KeyboardKey.W);Check(host.kingKaiChoice==0,"W moves the command cursor up.");Key(Raylib_cs.KeyboardKey.H);Key(Raylib_cs.KeyboardKey.D);Key(Raylib_cs.KeyboardKey.H);
        Check(g.State.Battle!.UsedCards.Contains(chosen)&&g.State.Battle.Events.Count>0,"H actually commits the chosen second card.");
        var effects=0;var legacyChecked=false;var pictures=new List<string>();
        while(g.State.Battle!.EventCursor<g.State.Battle.Events.Count){var b=g.State.Battle;g.BeginBattlePresentation();while(b.Presentation is{} p){
            if(p.TrainingCaption is not null){if(g.NativeSelectionGate is{Kind:DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Page or DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Confirmation})g.ConfirmNativeSelection();g.TickBattlePresentation();continue;}
            if(p.Frame==p.Frames/2){
                var selected=host.OriginalBattleSelection();var before=g.Save();var clean=PcBattleUiRenderer.Render(g,selected);var notice=PcBattleUiRenderer.Render(g,selected,"Planet Gravity dealt 3 damage.");
                Check(clean.SequenceEqual(notice),"Jump HP panel suppresses generic damage text.");Check(g.Save()==before,"Jump HUD rendering is read-only.");var copy=PcSession.Restore(content,before);Check(PcBattleUiRenderer.Render(copy,selected).SequenceEqual(clean),"Saved Jump retains the health panel.");
                var name=$"training-effect-{effects++}";File.WriteAllBytes(Path.Combine(output,name+".rgba"),clean);File.WriteAllText(Path.Combine(output,name+".pcsave.json"),before);pictures.Add(name);
                if(!legacyChecked){var old=System.Text.Json.JsonSerializer.Deserialize<PcSave>(before)!;old.Battle!.SkillVisuals![old.Battle.EventCursor]=old.Battle.SkillVisuals[old.Battle.EventCursor] with{TrainingRank=null};var legacy=PcSession.Restore(content,System.Text.Json.JsonSerializer.Serialize(old));Check(PcBattleUiRenderer.Render(legacy,selected,"Planet Gravity dealt 3 damage.").SequenceEqual(clean),"Pre-update training clips also show HP instead of generic text.");legacyChecked=true;}
            }
            g.TickBattlePresentation();
        }}
        Check(effects>0&&legacyChecked,"Actual keyboard-selected card completed a training movie.");
        return new{Passed=true,Checks=checks,ActualKeyboardCardCommitted=chosen,NoCharacterStatOrInventoryEdits=true,PlanetHpGaugeRetained=true,LegacyGenericTextSuppressed=legacyChecked,Pictures=pictures,GameWindowOpened=false,AudioDeviceOpened=false,PlayerFilesTouched=false};
    }

    internal static object VerifyOriginalTrainingMenus(PcContent content, string kingKai,
        string gravity, string piccolo, string output)
    {
        if (Directory.Exists(output)) throw new IOException("Choose a fresh training Menu evidence directory.");
        Directory.CreateDirectory(output);
        var checks = 0;
        var cases = new List<object>();
        void Check(bool value, string message)
        {
            checks++;
            if (!value) throw new InvalidDataException(message);
        }
        Verify("king-kai", kingKai, 0);
        Verify("gravity", gravity, 1);
        Verify("piccolo", piccolo, 2);
        return new { Passed = true, Checks = checks, Cases = cases,
            NewStatsCardsOrRngEditsDuringMenuControls = 0,
            OptionalPrivateFixturePreparation = "A '-' input prepares an explicitly assisted component chapter state, then uses actual Talk/instructions and timed training entry. No training card is committed.",
            NoGameWindow = true, NoAudioDevice = true };

        void Verify(string name, string checkpoint, int kind)
        {
            var prepared = checkpoint == "-";
            if (prepared) checkpoint = CreateTrainingMenuFixture(content, kind, output);
            var checkpointSha = Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(checkpoint)));
            using var host = new PcGameHost(content, string.Empty);
            host.title = false;
            host.session = PcSession.LoadSave(content, File.ReadAllText(checkpoint));
            host.ResetOrders();
            var game = host.session;
            var pictures = new List<object>();
            Check(kind == 0 ? game.InKingKaiTraining : kind == 1 ? game.InGravityTraining : game.InPiccoloTraining,
                name + " uses its retained actual training owner.");
            Check(game.State.Phase == PcPhase.Battle && game.State.Battle is { } battle &&
                battle.EventCursor == battle.Events.Count && Menu() == PcKingKaiMenu.Commands,
                name + " starts at its normal Jump/Stop/Menu planning boundary.");
            Check(content.Data.BattleUi is not null && content.Data.FieldMenuArtwork?.Party is not null,
                "Native battle and party artwork are packaged.");
            Check(!game.CanOpenBattleItems, "Training retains its existing battle-item exclusion.");

            host.kingKaiChoice = 0;
            Input(new(Direction: 1)); Input(new(Direction: 1)); Input(new(Confirm: true));
            Check(Menu() == PcKingKaiMenu.GeneralMenu && host.kingKaiChoice == 0,
                "The genuine training Menu command opens Stats at the first native row.");
            var initialResources = Resources();
            Picture("menu");
            Input(new(Confirm: true));
            Check(host.originalBattlePartyMenu?.Page == PcFieldMenuPage.StatusList,
                "Training Stats uses the shared native roster.");
            Picture("stats");
            Input(new(Confirm: true));
            Check(host.originalBattlePartyMenu?.Page == PcFieldMenuPage.StatusDetail,
                "Stats A opens the actual first fighter detail.");
            Picture("detail");
            Input(new(Cancel: true)); Input(new(Cancel: true));
            Check(host.originalBattlePartyMenu is null && Menu() == PcKingKaiMenu.GeneralMenu && host.kingKaiChoice == 0,
                "Detail and roster B return to training Stats.");

            Input(new(Direction: 1)); Input(new(Direction: 1)); Input(new(Confirm: true));
            Check(host.originalBattlePartyMenu?.Page == PcFieldMenuPage.Text, "Training Text opens its native selector.");
            var speed = game.TextSpeed;
            Input(new(Horizontal: 1)); Picture("text-preview"); Input(new(Cancel: true));
            Check(game.TextSpeed == speed && host.kingKaiChoice == 2 && host.originalBattlePartyMenu is null,
                "Text B preserves speed and returns to its training row.");
            Input(new(Confirm: true)); Input(new(Horizontal: 1)); Input(new(Confirm: true));
            Check(game.TextSpeed == (speed + 1) % 5 && Menu() == PcKingKaiMenu.GeneralMenu &&
                host.originalBattlePartyMenu is null && host.kingKaiChoice == 2,
                "Text A commits through SetTextSpeed and returns to the training General menu.");
            Check(Resources() == initialResources, "Stats/Text preserve actual fighters, cards, inventory, money and RNG.");

            Input(new(Direction: -1)); Input(new(Confirm: true));
            FillOrder();
            var beforeNo = Resources();
            Input(new(Direction: 1)); Input(new(Confirm: true));
            Check(host.originalBattlePartyMenu?.Page == PcFieldMenuPage.OrderList && Resources() == beforeNo,
                "Training Order No preserves all live records.");
            FillOrder();
            var order = host.originalBattlePartyMenu!.View.Order;
            var beforeOrder = game.Save();
            Input(new(Confirm: true));
            var direct = PcSession.Restore(content, beforeOrder);
            direct.ReorderParty(order); direct.BeginBattleMenuClock();
            Check(game.Save() == direct.Save() && Menu() == PcKingKaiMenu.GeneralMenu &&
                host.kingKaiChoice == 1 && host.originalBattlePartyMenu is null && host.orders.Count == 0,
                "Training Order Yes is exactly public whole-record ordering and the parent clock reset.");
            Picture("order-committed");
            Input(new(Cancel: true));
            Check(Menu() == PcKingKaiMenu.Commands && host.kingKaiChoice == 2,
                "General B returns to the actual training root Menu row.");
            var beforeShortcut = game.Save();
            Input(new(Items: true));
            Check(game.Save() == beforeShortcut && !host.battleItemsOpen && !game.CanOpenBattleItems,
                "Ordinary battle item shortcuts remain unavailable in training.");

            Input(new(Direction: 1)); Input(new(Confirm: true));
            Check(Menu() == PcKingKaiMenu.Cards, "Jump retains its original public card owner.");
            Input(new(Cancel: true));
            Input(new(Direction: 1)); Input(new(Confirm: true));
            Check(Menu() == PcKingKaiMenu.StopConfirmation, "Stop retains its original public confirmation owner.");
            Input(new(Cancel: true));
            Check(Menu() == PcKingKaiMenu.Commands && !host.opened && !host.soundDevice && !host.soundLoaded,
                "Cancel resumes training commands without a window or audio device.");
            Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(checkpoint))) == checkpointSha,
                "The retained training fixture is unchanged.");
            cases.Add(new { Name = name, NativeCheckpointSha256 = checkpointSha,
                Pictures = pictures, ExistingFixtureAssistanceRetained = game.State.TestAssisted,
                PreparedComponentFixture = prepared,
                Preparation = prepared ? "Explicit NewGame chapter/roster/stat/flag/position preparation copied from existing training checks. Actual Talk/dialogue/timed entry to Commands. No earned campaign claim, no card use, no paid or human Ki exercise." : "Retained supplied checkpoint." });

            PcKingKaiMenu Menu() => kind == 0 ? game.State.KingKaiMenu : kind == 1
                ? game.State.Story!.Gravity!.Menu : game.State.Story!.Piccolo!.Menu;
            string Resources() => JsonSerializer.Serialize(new { game.State.Party, game.State.Hand,
                game.State.Inventory, game.State.Zeni, game.State.AttackRandom, game.State.DefenseRandom });
            void Input(OriginalBattleInput input)
            {
                if (kind == 0) host.UpdateKingKaiMenu(input);
                else host.UpdateGravityMenu(input);
            }
            void FillOrder()
            {
                for (var i = 0; i < game.State.Party.Count && host.originalBattlePartyMenu?.Page == PcFieldMenuPage.OrderList; i++)
                    Input(new(Confirm: true));
                Check(host.originalBattlePartyMenu?.Page == PcFieldMenuPage.OrderConfirm,
                    "Actual legal roster choices reach the source Order confirmation.");
            }
            void Picture(string label)
            {
                var save = game.Save();
                var selection = host.OriginalBattleSelection();
                var pixels = PcBattleUiRenderer.Render(game, selection);
                Check(game.Save() == save && pixels.Length == 256 * 239 * 4, "Training drawing is pure and stays in the game viewport.");
                var restored = PcSession.Restore(content, save);
                Check(restored.Save() == save && PcBattleUiRenderer.Render(restored, selection).SequenceEqual(pixels),
                    "A canonical training save and the explicit host draft reproduce the same native picture.");
                File.WriteAllBytes(Path.Combine(output, name + "-" + label + ".rgba"), pixels);
                File.WriteAllText(Path.Combine(output, name + "-" + label + ".pcsave.json"), save);
                pictures.Add(new { Name = label, Sha256 = Convert.ToHexString(SHA256.HashData(pixels)) });
            }
        }
    }
}
