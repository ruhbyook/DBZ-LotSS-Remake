using Raylib_cs;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    private bool UpdateContentModule()
    {
        if (!session.ContentModuleActive) return false;
        debt = Math.Min(debt + Math.Min(Raylib.GetFrameTime(), .1), .15);
        for (var tick = 0; debt >= 1.0 / 60 && tick < 9; tick++)
        { debt -= 1.0 / 60; session.TickContentModule(); }
        if (!session.ContentModuleActive) return true;
        if (Key(KeyboardKey.Left)) session.SelectModuleAction(-1);
        if (Key(KeyboardKey.Right)) session.SelectModuleAction(1);
        if (Key(KeyboardKey.H) || Key(KeyboardKey.Enter)) session.ConfirmContentModule();
        if (Key(KeyboardKey.G)) session.RetreatContentModule();
        return true;
    }
}
