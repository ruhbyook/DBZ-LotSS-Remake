using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

// The launcher owns the clean archive until a single destination claims it.
// Only the game applies a mod, after the player has selected one.
internal sealed class PcLauncherStartup(string path) : IDisposable
{
    private Task<PcContent>? pending;
    internal volatile PcContentStage Stage;
    internal void Start() => pending ??= Task.Run(() => Program.LoadGameContent(path, value => Stage = value));
    internal Task<PcContent>? Take()
    {
        var task = pending;
        pending = null;
        return task;
    }
    public void Dispose()
    {
        if (Take() is {} unused) PcStudioLoading.Release(unused);
    }
}

internal static class PcWindowIcon
{
    // Windows keeps these handles for the lifetime of the window.
    internal static readonly Icon? App = Icon.ExtractAssociatedIcon(Application.ExecutablePath);

    [DllImport("user32.dll", EntryPoint = "SendMessageW")]
    private static extern nint SendMessage(nint window, uint message, nint size, nint icon);

    internal static void Apply(nint window)
    {
        if (App == null) return;
        const uint WM_SETICON = 0x80;
        SendMessage(window, WM_SETICON, 0, App.Handle);
        SendMessage(window, WM_SETICON, 1, App.Handle);
    }
}
