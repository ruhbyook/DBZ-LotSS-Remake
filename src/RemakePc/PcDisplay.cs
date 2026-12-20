using System.Numerics;
using Raylib_cs;

namespace DbzLotss.RemakePc;

internal static class PcDisplay
{
    internal static bool Fullscreen => Raylib.IsWindowState(ConfigFlags.BorderlessWindowMode);
    internal static bool? LauncherChoice { get; set; }
    private static string Preference => Path.Combine(Path.GetDirectoryName(PcPlayerSaveStore.DefaultDirectory)!, "fullscreen.txt");

    internal static bool Read(string? path = null)
    {
        try
        {
            using var file = File.OpenRead(path ?? Preference);
            return file.Length == 1 && file.ReadByte() == '1';
        }
        catch (Exception ex) when (PcPlayerSaveStore.Recoverable(ex)) { return false; }
    }

    internal static void Remember(bool fullscreen, string? path = null)
    {
        try
        {
            path ??= Preference;
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(path, fullscreen ? "1" : "0");
        }
        catch (Exception ex) when (PcPlayerSaveStore.Recoverable(ex))
        {
            // A read-only profile should still allow toggling for this session.
        }
    }

    internal static void ApplyAtStartup()
    {
        bool saved = Read();
        bool requested = LauncherChoice ?? saved;
        if (Fullscreen != requested) Raylib.ToggleBorderlessWindowed();
        if (Fullscreen != saved) Remember(Fullscreen);
    }

    internal static bool HandleShortcut()
    {
        if (!Raylib.IsWindowFocused()) return false;
        if (!Raylib.IsKeyPressed(KeyboardKey.F11) &&
            !(Raylib.IsKeyPressed(KeyboardKey.Enter) &&
              (Raylib.IsKeyDown(KeyboardKey.LeftAlt) || Raylib.IsKeyDown(KeyboardKey.RightAlt)))) return false;
        Raylib.ToggleBorderlessWindowed();
        Remember(Fullscreen);
        return true;
    }

    // The desktop camera stays at 1280x800 for menus. In fullscreen its margins
    // are available to the game too, including on narrow or portrait displays.
    internal static Rectangle Picture(int rows, bool fullscreen, Vector2 origin, float zoom)
    {
        if (!fullscreen)
        {
            float scale = Math.Min(1248f / 256, 672f / rows);
            return new(640 - 128 * scale, 100, 256 * scale, rows * scale);
        }
        float width = 1280 * zoom + 2 * origin.X;
        float height = 800 * zoom + 2 * origin.Y;
        float fit = Math.Min(width / 256, height / rows);
        float w = MathF.Round(256 * fit), h = MathF.Round(rows * fit);
        return new((MathF.Round((width - w) / 2) - origin.X) / zoom,
            (MathF.Round((height - h) / 2) - origin.Y) / zoom, w / zoom, h / zoom);
    }

    internal static Vector2 SlotTile(Rectangle picture, Vector2 mouse) =>
        new((mouse.X - picture.X) * 256 / picture.Width / 8,
            ((mouse.Y - picture.Y) * 239 / picture.Height + 1) / 8);

    internal static void Verify(string output, Action<bool,string> check)
    {
        string path = Path.Combine(output, "fullscreen.txt");
        check(!Read(path), "First launch must be windowed.");
        Remember(true, path);
        check(Read(path), "Fullscreen setting did not persist.");
        Remember(false, path);
        check(!Read(path), "Windowed setting did not persist.");
        var normal = Picture(224, false, Vector2.Zero, 1);
        check(normal.X == 256 && normal.Y == 100 && normal.Width == 768 && normal.Height == 672,
            "Windowed frame changed.");
        foreach (var (width, height) in new[] { (960,600), (1366,768), (1920,1080), (3440,1440), (3840,2160), (1024,768), (900,1440) })
        foreach (int rows in new[] { 224, 239, 240 })
        {
            float zoom = Math.Min(width / 1280f, height / 800f);
            var origin = new Vector2((width - 1280 * zoom) / 2, (height - 800 * zoom) / 2);
            var rect = Picture(rows, true, origin, zoom);
            float x = origin.X + rect.X * zoom, y = origin.Y + rect.Y * zoom;
            float w = rect.Width * zoom, h = rect.Height * zoom;
            check(x >= -.01f && y >= -.01f && x+w <= width+.01f && y+h <= height+.01f &&
                Math.Abs(2*x+w-width) < 1.01f && Math.Abs(2*y+h-height) < 1.01f &&
                (Math.Abs(w-width) < .01f || Math.Abs(h-height) < .01f) && Math.Abs(w - h*256/rows) < .6f,
                $"Fullscreen cropped or distorted at {width}x{height}, {rows} rows.");
            if (rows != 239) continue;
            foreach (bool full in new[] { false, true })
            {
                var slots = Picture(239, full, origin, zoom);
                var tile = SlotTile(slots, new(slots.X + slots.Width/2, slots.Y + slots.Height*219/239));
                check(Math.Abs(tile.X-16) < .01f && Math.Abs(tile.Y-27.5f) < .01f,
                    "Save menu click missed its confirmation.");
            }
        }
    }
}
