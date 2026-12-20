using DbzLotss.RemakeRuntime;
using Raylib_cs;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    // The three training controllers retain their own Jump/Stop/card commands.
    // Their source General menu shares the ordinary Stats/Order/Text child.
    private static OriginalBattleInput TrainingInput(Func<KeyboardKey,bool> pressed) => new(
        Direction:pressed(KeyboardKey.Down)||pressed(KeyboardKey.S)?1:pressed(KeyboardKey.Up)||pressed(KeyboardKey.W)?-1:0,
        Horizontal:pressed(KeyboardKey.Right)||pressed(KeyboardKey.D)?1:pressed(KeyboardKey.Left)||pressed(KeyboardKey.A)?-1:0,
        Confirm:pressed(KeyboardKey.H)||pressed(KeyboardKey.Enter),Cancel:pressed(KeyboardKey.G));

    private bool UpdateOriginalTrainingMenu(OriginalBattleInput? injected = null)
    {
        if (session.Data.BattleUi is null || session.Data.FieldMenuArtwork?.Party is null)
            return false;
        var state = session.State;
        var kingKai = session.InKingKaiTraining;
        var piccolo = session.InPiccoloTraining;
        if (!kingKai && !piccolo && !session.InGravityTraining) return false;
        var menu = kingKai ? state.KingKaiMenu : piccolo
            ? state.Story!.Piccolo!.Menu : state.Story!.Gravity!.Menu;

        var input = injected ?? TrainingInput(Key);
        bool Pressed(KeyboardKey key) => key switch
        {
            KeyboardKey.Down => input.Direction > 0,
            KeyboardKey.Up => input.Direction < 0,
            KeyboardKey.Right => input.Horizontal > 0,
            KeyboardKey.Left => input.Horizontal < 0,
            KeyboardKey.H or KeyboardKey.Enter => input.Confirm,
            KeyboardKey.G => input.Cancel,
            _ => false
        };
        var direction = Pressed(KeyboardKey.Down) || Pressed(KeyboardKey.Right) ? 1 :
            Pressed(KeyboardKey.Up) || Pressed(KeyboardKey.Left) ? -1 : 0;
        var accept = Pressed(KeyboardKey.H) || Pressed(KeyboardKey.Enter);
        var cancel = Pressed(KeyboardKey.G);

        void Command(int value)
        {
            if (kingKai) session.ChooseKingKaiCommand(value);
            else if (piccolo) session.ChoosePiccoloTrainingCommand(value);
            else session.ChooseGravityCommand(value);
        }
        void Back()
        {
            if (kingKai) session.BackFromKingKaiMenu();
            else if (piccolo) session.BackFromPiccoloTrainingMenu();
            else session.BackFromGravityMenu();
        }
        void Stop(bool value)
        {
            if (kingKai) session.ConfirmKingKaiStop(value);
            else if (piccolo) session.ConfirmPiccoloTrainingStop(value);
            else session.ConfirmGravityStop(value);
        }

        switch (menu)
        {
            case PcKingKaiMenu.Commands:
                kingKaiChoice = (kingKaiChoice + direction + 3) % 3;
                if (!accept) break;
                var choice = kingKaiChoice;
                Command(choice);
                if(choice==1)trainingStopChoice=0;
                selectedCard = Enumerable.Range(0, 5).FirstOrDefault(i => !state.Battle!.UsedCards.Contains(i));
                if (choice == 2)
                {
                    kingKaiChoice = 0;
                    originalBattlePartyMenu = null;
                    session.BeginBattleMenuClock();
                }
                break;
            case PcKingKaiMenu.Cards:
                if (cancel) { Back(); break; }
                var cards = Enumerable.Range(0, 5).Where(i => !state.Battle!.UsedCards.Contains(i)).ToArray();
                if (!cards.Contains(selectedCard)) selectedCard = cards[0];
                if (Pressed(KeyboardKey.Left) || Pressed(KeyboardKey.Right))
                    selectedCard = cards[(Array.IndexOf(cards, selectedCard) +
                        (Pressed(KeyboardKey.Left) ? cards.Length - 1 : 1)) % cards.Length];
                if (!accept) break;
                if (kingKai) session.CommitKingKaiCard(selectedCard);
                else if (piccolo) session.CommitPiccoloTrainingCard(selectedCard);
                else session.CommitGravityCard(selectedCard);
                break;
            case PcKingKaiMenu.StopConfirmation:
                if (Pressed(KeyboardKey.Up) || Pressed(KeyboardKey.Down) ||
                    injected is null && (Key(KeyboardKey.W) || Key(KeyboardKey.S))) trainingStopChoice ^= 1;
                if (cancel) Stop(false);
                else if (accept) Stop(trainingStopChoice==0);
                break;
            case PcKingKaiMenu.GeneralMenu:
                if (UpdateOriginalBattlePartyMenu(injected)) break;
                kingKaiChoice = (kingKaiChoice + direction + 3) % 3;
                if (cancel)
                {
                    Back();
                    kingKaiChoice = 2;
                }
                else if (accept)
                {
                    originalBattleCursor = kingKaiChoice;
                    OpenOriginalBattlePartyMenu();
                }
                break;
        }
        return true;
    }
}
