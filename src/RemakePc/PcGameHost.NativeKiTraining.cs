using Raylib_cs;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    private void UpdateNativeKiExercise()
    {
        var a = Held(KeyboardKey.H) || Held(KeyboardKey.Enter);
        var b = Held(KeyboardKey.G);
        var x = Held(KeyboardKey.Y);
        var y = Held(KeyboardKey.T);
        kiPendingA |= Key(KeyboardKey.H) || Key(KeyboardKey.Enter);
        kiPendingB |= Key(KeyboardKey.G);
        kiPendingX |= Key(KeyboardKey.Y);
        kiPendingY |= Key(KeyboardKey.T);
        debt = Math.Min(debt + Math.Min(Raylib.GetFrameTime(), .1) *
            (Raylib.IsKeyDown(KeyboardKey.Tab) ? tabSpeed : 1), .15);
        for (var index = 0; debt >= 1.0 / 60 && index < 9 && session.NativeKiTrainingActive; index++)
        {
            debt -= 1.0 / 60;
            SynchronizeBattleAudio();
            session.TickNativeKiTraining(a || kiPendingA, b || kiPendingB, x || kiPendingX, y || kiPendingY);
            kiPendingA = kiPendingB = kiPendingX = kiPendingY = false;
        }
        notice = "H/G or Y/T. Esc pauses. F5 saves.";
    }

    private void DrawNativeKiExercise() => DrawGameScreen(session.RenderKiScreen());
}
