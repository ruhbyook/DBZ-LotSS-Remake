using System.Drawing;
using System.Windows.Forms;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed partial class PcLauncher : Form
{
    private readonly Panel home = new(), picker = new();
    private readonly ListBox mods = StudioUi.Choices();
    private readonly Button campaign, browse, studio, play, back;
    private readonly string directory;
    private readonly Label hint = StudioUi.Note("");
    internal string[] Arguments { get; private set; } = [];

    private readonly CheckBox fullscreen = new();
    internal bool StartFullscreen => fullscreen.Checked;

    internal PcLauncher(string directory, bool startFullscreen = false)
    {
        this.directory = directory;
        Icon = PcWindowIcon.App;
        Text = "DBZ LotSS Remake";
        StartPosition = FormStartPosition.CenterScreen;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        AutoScaleMode = AutoScaleMode.None;
        ClientSize = new(528, 482);
        Font = StudioUi.Body;
        BackColor = StudioUi.Ink;
        ForeColor = StudioUi.TextColor;
        home.Dock = picker.Dock = DockStyle.Fill;
        picker.Visible = false;
        var display = new Panel { Dock = DockStyle.Bottom, Height = 36 };
        fullscreen.Text = "Start game in fullscreen";
        fullscreen.Checked = startFullscreen;
        fullscreen.Bounds = new(22, 0, 232, 24);
        var shortcut = StudioUi.Note("F11 or Alt+Enter in game");
        shortcut.AutoSize = false;
        shortcut.TextAlign = ContentAlignment.MiddleRight;
        shortcut.Bounds = new(260, 0, 246, 24);
        display.Controls.AddRange([fullscreen, shortcut]);
        Controls.AddRange([home, picker, display, new Landscape { Dock = DockStyle.Top, Height = 158 }]);

        campaign = new Choice("Play Campaign", "Start or continue the original story without mods.", "\uE768", 0xFFC453);
        browse = new Choice("Play a Mod", "Choose an installed mod. Each has its own saves.", "\uE81E", 0x61D6FA);
        studio = new Choice("Open Studio", "Create, edit or install mods.", "\uE70F", 0xB7A1FF);
        campaign.Click += (_, _) => Choose("--no-mods");
        browse.Click += (_, _) => ShowMods();
        studio.Click += (_, _) => Choose("--studio");
        int y = 16;
        foreach (var button in new[] { campaign, browse, studio })
        {
            button.Bounds = new(20, y, 488, 78);
            home.Controls.Add(button);
            y += 88;
        }

        var heading = StudioUi.Heading("Choose a mod");
        heading.Dock = DockStyle.None;
        heading.BackColor = BackColor;
        heading.Padding = Padding.Empty;
        heading.Bounds = new(20, 6, 480, 34);
        mods.Dock = DockStyle.None;
        mods.Bounds = new(20, 44, 488, 144);
        mods.ItemHeight = StudioUi.S(48);
        mods.AccessibleName = "Installed mods";
        mods.DrawItem += DrawMod;
        mods.MouseDoubleClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Left && mods.IndexFromPoint(e.Location) >= 0) StartMod();
        };
        hint.AutoSize = false;
        hint.AutoEllipsis = true;
        hint.Bounds = new(20, 194, 488, 26);
        back = StudioUi.Tool("Back", ShowHome);
        play = StudioUi.Tool("Play Mod", StartMod, StudioUi.Blue);
        foreach (var button in new[] { back, play }) button.AutoSize = false;
        back.Bounds = new(20, 228, 98, 40);
        play.Bounds = new(354, 228, 154, 40);
        mods.SelectedIndexChanged += (_, _) => DescribeSelection();
        picker.Controls.AddRange([heading, mods, hint, back, play]);
        // Same scale as Studio, so the shared fonts match the layout.
        StudioUi.Fit(this);
        Shown += (_, _) => campaign.Focus();
    }

    private void Choose(params string[] args)
    {
        Arguments = args;
        DialogResult = DialogResult.OK;
    }

    private void ShowMods()
    {
        mods.Items.Clear();
        string? preferred = null;
        bool incomplete = false;
        try
        {
            foreach (var entry in PcModLibrary.Installed(directory))
            {
                if (PcModFiles.ValidId(entry.Id) && !string.IsNullOrWhiteSpace(entry.Name))
                    mods.Items.Add(entry);
                else incomplete = true;
            }
            preferred = Path.GetFileName(PcModFiles.Select(directory));
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            incomplete = true;
        }

        bool any = mods.Items.Count > 0;
        if (any)
        {
            var selected = mods.Items.Cast<PcModLibrary.Entry>().FirstOrDefault(m =>
                string.Equals(m.Folder, preferred, StringComparison.OrdinalIgnoreCase));
            mods.SelectedItem = selected ?? mods.Items[0];
        }
        hint.Text = incomplete ? "Some mod settings could not be read. Check the files in Studio."
            : any ? "This choice only applies to this session." : "No mods installed. Choose Install ZIP in Studio to add one.";
        if (any) DescribeSelection();
        else play.Text = "Open Studio";
        home.Visible = false;
        picker.Visible = true;
        AcceptButton = play;
        if (any) mods.Focus(); else play.Focus();
    }

    private void ShowHome()
    {
        AcceptButton = null;
        picker.Visible = false;
        home.Visible = true;
        browse.Focus();
    }

    private void DescribeSelection()
    {
        if (mods.SelectedItem is not PcModLibrary.Entry entry) return;
        bool guide = entry.Id is PcStudioTutorial.Id or PcWorkshop.Id;
        play.Text = guide ? "Open Tutorial" : "Play Mod";
        hint.Text = entry.Id == PcWorkshop.Id ? "Create a robot rival, animate its debut and fight it on the island."
            : guide ? "Build Island Rescue in Studio. Make a route, fight and one-time bounty."
            : entry.Description?.ReplaceLineEndings(" ") ?? "This choice only applies to this session.";
    }

    private void StartMod()
    {
        if (mods.SelectedItem is PcModLibrary.Entry entry) Choose(entry.Id is PcStudioTutorial.Id or PcWorkshop.Id ? "--studio" : "--mod", entry.Folder);
        else if (mods.Items.Count == 0) Choose("--studio");
    }

    private void DrawMod(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= mods.Items.Count) return;
        var entry = (PcModLibrary.Entry)mods.Items[e.Index];
        bool selected = (e.State & DrawItemState.Selected) != 0;
        using var fill = new SolidBrush(selected ? StudioUi.Blue : StudioUi.Panel);
        e.Graphics.FillRectangle(fill, e.Bounds);
        var r = Rectangle.Inflate(e.Bounds, -StudioUi.S(12), -StudioUi.S(3));
        r.Height /= 2;
        const TextFormatFlags flags = TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine |
            TextFormatFlags.EndEllipsis | TextFormatFlags.VerticalCenter;
        TextRenderer.DrawText(e.Graphics, entry.Name, StudioUi.Strong, r, Color.White, flags);
        r.Offset(0, r.Height);
        string subtitle = entry.Id switch
        {
            PcStudioTutorial.Id => "Learn to make a mod in Studio",
            PcWorkshop.Id => "Advanced   /   Fighters, sprites, attacks and cutscenes",
            "android-saga" => "Continue after Namek or start a new game",
            _ => entry.Credits is { Length: > 0 } credits ? credits : entry.Folder
        };
        TextRenderer.DrawText(e.Graphics, subtitle, StudioUi.Small, r, selected ? Color.White : StudioUi.Muted, flags);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys key)
    {
        if (key == Keys.Escape)
        {
            if (picker.Visible) ShowHome(); else DialogResult = DialogResult.Cancel;
            return true;
        }
        if (home.Visible && key is Keys.Up or Keys.Down)
        {
            SelectNextControl(ActiveControl, key == Keys.Down, true, true, true);
            return true;
        }
        return base.ProcessCmdKey(ref msg, key);
    }

    private sealed class Choice : Button
    {
        private readonly string description, glyph;
        private readonly Color accent;
        private bool hover;

        internal Choice(string title, string description, string glyph, int rgb)
        {
            Text = AccessibleName = title;
            AccessibleDescription = this.description = description;
            this.glyph = glyph;
            accent = Color.FromArgb(255, Color.FromArgb(rgb));
            Cursor = Cursors.Hand;
            FlatStyle = FlatStyle.Flat;
            DoubleBuffered = true;
            MouseEnter += (_, _) => { hover = true; Invalidate(); };
            MouseLeave += (_, _) => { hover = false; Invalidate(); };
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            float s = Width / 488f;
            bool hot = hover || Focused;
            g.Clear(hot ? StudioUi.Surface : StudioUi.Panel);
            using var border = new Pen(hot ? accent : StudioUi.Edge, Math.Max(1, s));
            g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
            using var brush = new SolidBrush(accent);
            g.FillRectangle(brush, 0, 0, 4 * s, Height);
            using var title = new Font("Segoe UI", 19 * s, FontStyle.Bold, GraphicsUnit.Pixel);
            using var body = new Font("Segoe UI", 13 * s, GraphicsUnit.Pixel);
            using var icon = new Font("Segoe MDL2 Assets", 23 * s, GraphicsUnit.Pixel);
            using var arrow = new Font("Segoe MDL2 Assets", 14 * s, GraphicsUnit.Pixel);
            void Label(string value, Font font, Color ink, int x, int y, int w, int h, bool center = false)
            {
                var bounds = Rectangle.Round(new RectangleF(x*s, y*s, w*s, h*s));
                TextRenderer.DrawText(g, value, font, bounds, ink, TextFormatFlags.VerticalCenter |
                    TextFormatFlags.SingleLine | TextFormatFlags.NoPadding | (center ? TextFormatFlags.HorizontalCenter : 0));
            }
            Label(glyph, icon, accent, 10, 0, 52, 78, true);
            Label(Text, title, Color.White, 68, 12, 370, 28);
            Label(description, body, hot ? StudioUi.TextColor : StudioUi.Muted, 68, 40, 390, 23);
            Label("\uE76C", arrow, hot ? accent : StudioUi.Muted, 442, 0, 36, 78, true);
        }
    }

    // A small generated pixel landscape keeps launcher startup independent of the game pack.
    internal sealed class Landscape : Control
    {
        private readonly Bitmap sky = Sunset();

        private readonly bool studio;
        internal Landscape(bool studio = false) { this.studio = studio; DoubleBuffered = true; ResizeRedraw = true; }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            StudioUi.Pixels(g);
            float scale = studio ? Height / 158f : Width / 528f;
            int width = studio ? (int)(528 * scale) : Width;
            if (studio) g.Clear(sky.GetPixel(0, 0));
            g.DrawImage(sky, new Rectangle(Width - width, 0, width, Height));
            using var title = new Font("Segoe UI", 40 * scale, FontStyle.Bold | FontStyle.Italic, GraphicsUnit.Pixel);
            using var subtitle = new Font("Segoe UI", 16 * scale, FontStyle.Bold, GraphicsUnit.Pixel);
            using var small = new Font("Segoe UI", 11 * scale, FontStyle.Bold, GraphicsUnit.Pixel);
            void Line(string text, Font font, int y, Color color)
            {
                var point = new Point((int)(26 * scale), (int)(y * scale));
                const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.SingleLine;
                TextRenderer.DrawText(g, text, font, point + new Size(1, 2), StudioUi.Ink, flags);
                TextRenderer.DrawText(g, text, font, point, color, flags);
            }
            Line(studio ? "D B Z    /    P C   R E M A K E" : "P C   R E M A K E", small, 28, Color.FromArgb(153, 219, 255));
            Line(studio ? "LotSS Studio" : "DBZ LotSS", title, 39, Color.FromArgb(255, 202, 65));
            Line(studio ? "Campaign and mod editor" : "Legend of the Super Saiyan", subtitle, 95, Color.White);
        }

        private static Bitmap Sunset()
        {
            var image = new Bitmap(264, 79);
            var rng = new Random(41);
            Color Rgb(int rgb) => Color.FromArgb(255, Color.FromArgb(rgb));
            Color Mix(Color a, Color b, double f)
            {
                f = Math.Clamp(f, 0, 1);
                return Color.FromArgb((int)(a.R+(b.R-a.R)*f), (int)(a.G+(b.G-a.G)*f), (int)(a.B+(b.B-a.B)*f));
            }
            for (int x = 0; x < image.Width; x++)
            {
                int far = (int)(48 + 4*Math.Sin(x*.18) + 6*Math.Cos(x*.045) + rng.Next(2));
                int ridge = (int)(54 + 5*Math.Sin(x*.13) + 7*Math.Cos(x*.06) + rng.Next(2));
                int shore = (int)(74 + 6*Math.Sin(x*.086) - Math.Max(0, x-229)*.8 + rng.Next(3));
                for (int y = 0; y < image.Height; y++)
                {
                    var color = y < 25 ? Mix(Rgb(0x182862), Rgb(0x8650A7), y / 25d)
                        : Mix(Rgb(0x8650A7), Rgb(0xFF8658), (y-25)/22d);
                    int d = (x-204)*(x-204) + (y-36)*(y-36);
                    if (d < 2000) color = Mix(color, Rgb(0xFF9748), (2000-d)/2400d);
                    if (d < 360) color = Mix(Rgb(0xFFF9C2), Rgb(0xFFAA42), (y-17)/35d);
                    if (y is 34 or 36 or 41 && Math.Abs(x-200) < 33) color = Rgb(0xFF9363);
                    if (y > far) color = Rgb(0x924073);
                    if (y > ridge) color = Rgb(0x412C67);
                    if (y > 58)
                    {
                        color = Mix(Rgb(0xB84978), Rgb(0x352A66), (y-58)/16d);
                        if ((y & 1) == 1 && Math.Abs(x-204) < (76-y) * .74 + rng.Next(4)) color = Rgb(0xFFAD5F);
                    }
                    if (y > shore) color = Rgb(0x131936);
                    if (y < 24 && rng.Next(140) == 0) color = Rgb(0xF9D7E8);
                    image.SetPixel(x, y, Mix(Rgb(0x111932), color, x/160d * .3 + (x-98)/80d));
                }
            }
            return image;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) sky.Dispose();
            base.Dispose(disposing);
        }
    }
}
