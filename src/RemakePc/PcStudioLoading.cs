using System.Diagnostics;
using System.Drawing;
using System.Threading.Tasks;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed class PcStudioLoading : Form
{
    private static readonly string[] Labels =
        ["Opening game data", "Reading campaign", "Loading artwork", "Checking game data", "Preparing workspace"];
    private readonly Bitmap island = StudioIsland.Paint();
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private volatile int stage;
    private readonly Font logo, subtitle, label;

    private PcStudioLoading()
    {
        Icon = PcWindowIcon.App;
        Text = "Opening LotSS Studio";
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        AutoScaleMode = AutoScaleMode.None;
        BackColor = StudioUi.Ink;
        DoubleBuffered = true;
        ClientSize = new Size(LogicalToDeviceUnits(640), LogicalToDeviceUnits(348));
        logo = new Font("Segoe UI Black", LogicalToDeviceUnits(82), FontStyle.Italic, GraphicsUnit.Pixel);
        subtitle = new Font("Segoe UI", LogicalToDeviceUnits(21), FontStyle.Bold, GraphicsUnit.Pixel);
        label = new Font("Segoe UI", LogicalToDeviceUnits(15), FontStyle.Regular, GraphicsUnit.Pixel);
    }

    private static Task<PcContent> Read(string path, Action<PcContentStage> report) =>
        Task.Run(() => Program.LoadGameContent(path, report));

    internal static bool Open(string path, PcContent? current = null, bool playing = false, string? initial = null, PcLauncherStartup? startup = null)
    {
        // F4 can borrow the base game, but an active mod needs a clean content pack.
        bool borrow = current != null && current.Mod == null;
        Task<PcContent>? loading = null;
        PcModStudio? editor = null;
        try
        {
            using (var splash = new PcStudioLoading())
            using (var frames = new Timer { Interval = 30 })
            {
                Exception? error = null;
                void Finish()
                {
                    frames.Stop();
                    try
                    {
                        var game = loading!.GetAwaiter().GetResult();
                        splash.stage = Labels.Length - 1;
                        splash.Refresh();
                        editor = new PcModStudio(game, playing, standalone:current == null, initial:initial ?? current?.Mod?.Id);
                        if (initial == null && current?.Mod == null) editor.PrepareStart();
                    }
                    catch (Exception ex) { error = ex; }
                    splash.DialogResult = DialogResult.OK;
                }
                splash.Shown += (_, _) =>
                {
                    splash.Refresh();
                    loading = borrow ? Task.FromResult(current!) : startup?.Take() ?? Read(path, value => splash.stage = (int)value);
                    if (loading.IsCompleted) Finish();
                    else frames.Start();
                };
                frames.Tick += (_, _) =>
                {
                    if (loading!.IsCompleted) Finish();
                    else
                    {
                        if (startup != null && (int)startup.Stage > splash.stage) splash.stage = (int)startup.Stage;
                        splash.Invalidate();
                    }
                };
                if (splash.ShowDialog() != DialogResult.OK) return false;
                if (error != null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error).Throw();
            }
            if (editor == null) return false;
            if (current == null) Application.Run(editor);
            else editor.ShowDialog();
            return editor.Restart;
        }
        finally
        {
            editor?.Dispose();
            if (!borrow && loading != null) Release(loading);
        }
    }

    // Alt+F4 may close the splash while the worker still owns the archive.
    internal static void Release(Task<PcContent> loading)
    {
        if (loading.IsCompletedSuccessfully) loading.Result.Dispose();
        else _ = loading.ContinueWith(t =>
        {
            if (t.IsCompletedSuccessfully) t.Result.Dispose();
            else _ = t.Exception;
        }, TaskContinuationOptions.ExecuteSynchronously);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        StudioUi.Pixels(g);
        int U(int n) => LogicalToDeviceUnits(n);
        int step = stage;
        int tick = (int)(clock.ElapsedMilliseconds / 60);
        g.DrawImage(island, new Rectangle(0, 0, ClientSize.Width, U(280)));
        void Star(int x, int y, int r)
        {
            g.FillRectangle(Brushes.LemonChiffon, U(x-r), U(y), U(2*r+2), U(2));
            g.FillRectangle(Brushes.LemonChiffon, U(x), U(y-r), U(2), U(2*r+2));
        }
        Star(318, 44, tick%18 < 5 ? 4 : 2);
        Star(475, 62, (tick+6)%18 < 5 ? 4 : 2);
        Star(556, 28, (tick+12)%18 < 5 ? 4 : 2);
        const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
        void Title(int x, int y, Color color) =>
            TextRenderer.DrawText(g, "LotSS", logo, new Point(U(x), U(y)), color, flags);
        Title(34, 79, StudioUi.Ink);
        Title(32, 75, Color.FromArgb(230, 91, 40));
        Title(32, 72, StudioUi.Gold);
        TextRenderer.DrawText(g, "S  T  U  D  I  O", subtitle, new Point(U(42), U(174)), Color.White, flags);
        TextRenderer.DrawText(g, Labels[step], label, new Point(U(32), U(280)), Color.White, flags);
        TextRenderer.DrawText(g, $"{step+1}  /  {Labels.Length}", label, new Rectangle(U(480), U(280), U(128), U(26)),
            StudioUi.Gold, flags | TextFormatFlags.Right);
        int width = ClientSize.Width - U(64);
        int fill = width * (step+1) / Labels.Length;
        using var track = new SolidBrush(Color.FromArgb(44, 58, 80));
        using var gold = new SolidBrush(StudioUi.Gold);
        g.FillRectangle(track, U(32), U(315), width, U(6));
        g.FillRectangle(gold, U(32), U(315), fill, U(6));
        int glint = (int)(clock.ElapsedMilliseconds % 950 * fill / 950);
        g.FillRectangle(Brushes.LemonChiffon, U(32)+glint, U(315), Math.Min(U(18), fill-glint), U(6));
    }

    internal static PcContent Verify(string path, string output, Action<bool,string> require)
    {
        using var splash = new PcStudioLoading();
        var stages = new List<PcContentStage>();
        var content = Read(path, stages.Add).GetAwaiter().GetResult();
        require(stages.SequenceEqual(Enum.GetValues<PcContentStage>()), "Unexpected Studio startup order.");
        using var frame = new Bitmap(splash.Width, splash.Height);
        for (int i = 0; i < Labels.Length; i++)
        {
            splash.stage = i;
            splash.DrawToBitmap(frame, splash.ClientRectangle);
            if (i == (int)PcContentStage.Artwork) frame.Save(Path.Combine(output, "studio-loading.png"));
            int y = splash.LogicalToDeviceUnits(317);
            int margin = splash.LogicalToDeviceUnits(32);
            int end = margin + (frame.Width - 2*margin) * (i+1) / Labels.Length;
            require(frame.GetPixel(end-1,y).R > 200 && frame.GetPixel(end,y).R < 100, "Incorrect loading bar width.");
        }
        require(frame.GetPixel(frame.Width/2, frame.Height/2).ToArgb() != StudioUi.Ink.ToArgb(), "Missing Studio artwork.");
        return content;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            island.Dispose();
            logo.Dispose();
            subtitle.Dispose();
            label.Dispose();
        }
        base.Dispose(disposing);
    }
}
