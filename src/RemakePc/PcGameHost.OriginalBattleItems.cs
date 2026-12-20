using DbzLotss.RemakeRuntime;
using Raylib_cs;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    private PcBattleItemMenuController? originalBattleItems;

    private bool UpdateOriginalBattleItems(OriginalBattleInput? injected = null)
    {
        bool Pressed(KeyboardKey key) => injected is not { } value ? Key(key) : key switch
        {
            KeyboardKey.Up or KeyboardKey.W => value.Direction < 0,
            KeyboardKey.Left or KeyboardKey.A => value.Horizontal < 0,
            KeyboardKey.Down or KeyboardKey.S => value.Direction > 0,
            KeyboardKey.Right or KeyboardKey.D => value.Horizontal > 0,
            KeyboardKey.H => value.Confirm,
            KeyboardKey.G => value.Cancel,
            KeyboardKey.I => value.Items,
            _ => false
        };
        if(originalBattleItems is not{Active:true})return false;
        var input=new PcFieldMenuInput(
            Up:Pressed(KeyboardKey.Up)||Pressed(KeyboardKey.W),Down:Pressed(KeyboardKey.Down)||Pressed(KeyboardKey.S),
            Left:Pressed(KeyboardKey.Left)||Pressed(KeyboardKey.A),Right:Pressed(KeyboardKey.Right)||Pressed(KeyboardKey.D),
            Confirm:Pressed(KeyboardKey.H),Cancel:Pressed(KeyboardKey.G)||Pressed(KeyboardKey.I));
        originalBattleItems.Update(input);
        if(session.BattleRecoveryActive)
        {originalBattleOwner=session.State.Battle;originalBattleRound=session.State.Battle!.Round;}
        if(input.Up||input.Down||input.Left||input.Right)AudioBattleMenu(1);
        if(input.Confirm||input.Cancel)AudioBattleMenu(2);
        if(originalBattleItems.OrdersInvalidated){orders.Clear();raditzSpReservations.Clear();}
        if(!originalBattleItems.Active)
        {
            originalBattleItems=null;battleItemsOpen=false;
            SelectBattleMode(PcBattleUiMode.Commands);
        }
        return true;
    }

    private byte[] ComposeOriginalBattleItems(byte[] frame) => originalBattleItems is{Active:true} menu
        ?PcFieldMenuRenderer.ComposeBattleItems(session,frame,menu.View):frame;
}
