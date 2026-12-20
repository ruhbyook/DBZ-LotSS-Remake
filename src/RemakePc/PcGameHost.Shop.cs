using DbzLotss.RemakeRuntime;
using Raylib_cs;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    private void UpdateShop()
    {
        var input = new PcFieldMenuInput(
            Up: Key(KeyboardKey.Up) || Key(KeyboardKey.W), Down: Key(KeyboardKey.Down) || Key(KeyboardKey.S),
            Left: Key(KeyboardKey.Left) || Key(KeyboardKey.A), Right: Key(KeyboardKey.Right) || Key(KeyboardKey.D),
            Confirm: Key(KeyboardKey.H) || Key(KeyboardKey.Enter), Cancel: Key(KeyboardKey.G) || Key(KeyboardKey.I));
        UpdateShop(input);
    }
    private void UpdateShop(PcFieldMenuInput input)
    {
        if (input.Cancel) session.CancelShop();
        else if (input.Confirm) session.ConfirmShop();
        else if (input.Left || input.Right || input.Up || input.Down)
            session.MoveShopCursor(input.Left ? -1 : input.Right ? 1 : 0, input.Up ? -1 : input.Down ? 1 : 0);
        else return;
        notice = "";
        AudioMenuOpen();
    }
}
