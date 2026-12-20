using System.Drawing;
using System.Text.Json;
using System.Windows.Forms;

namespace DbzLotss.RemakePc;

/// <summary>
/// The Studio window, column and panel sizes, map zoom and last page of each
/// project, kept between sessions. Sizes are in 96-DPI pixels so they follow a
/// display scale change; the window position is in screen pixels.
/// </summary>
internal sealed class PcStudioLayout
{
    public int[]? Window { get; set; }
    public bool Maximized { get; set; }
    public bool ProjectsHidden { get; set; }
    public int? ProjectWidth { get; set; }
    public int? InspectorWidth { get; set; }
    public int? EventHeight { get; set; }
    public bool StepsHidden { get; set; }
    public int? MapZoom { get; set; }
    public Dictionary<string, string[]> Pages { get; set; } = new(StringComparer.OrdinalIgnoreCase);

#if LOTSS_CHECKS
    // Checks never read or change the player's own layout.
    internal static string? File { get; set; }
#else
    internal static string? File { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DBZ-LotSS-Remake", "studio-layout.json");
#endif
    private static PcStudioLayout? current;
    private static string? loadedFrom;

    /// <summary>The layout shared by every Studio page in this session.
    /// Without a file each caller gets its own default layout.</summary>
    internal static PcStudioLayout Current
    {
        get
        {
            if (File == null) return new();
            if (current != null && loadedFrom == File) return current;
            loadedFrom = File;
            current = null;
            try
            {
                if (System.IO.File.Exists(File))
                    current = JsonSerializer.Deserialize<PcStudioLayout>(System.IO.File.ReadAllText(File));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or NotSupportedException) { }
            current ??= new();
            current.Pages = new(current.Pages ?? [], StringComparer.OrdinalIgnoreCase);
            return current;
        }
    }

    internal void Save()
    {
        if (File == null) return;
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(File)!);
            var temp = File + ".tmp";
            System.IO.File.WriteAllText(temp, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
            System.IO.File.Move(temp, File, overwrite: true);
        }
        // Losing a window size is not worth an error when Studio closes.
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    internal static int Logical(int pixels) => (int)MathF.Round(pixels / StudioUi.Factor);

    /// <summary>A saved 96-DPI size kept within its range, or the default.</summary>
    internal static int Clamp(int? saved, int fallback, int min, int max) => saved is { } value ? Math.Clamp(value, min, max) : fallback;

    /// <summary>The saved window bounds, if enough of the window would be on a screen to grab.</summary>
    internal Rectangle? WindowBounds(Size minimum)
    {
        if (Window is not [var x, var y, var width, var height]) return null;
        var bounds = new Rectangle(x, y, Math.Max(width, minimum.Width), Math.Max(height, minimum.Height));
        var title = new Rectangle(bounds.X + 40, bounds.Y, Math.Max(1, bounds.Width - 80), 30);
        return Screen.AllScreens.Any(s => s.WorkingArea.IntersectsWith(title) &&
            Rectangle.Intersect(s.WorkingArea, title).Width >= 120) ? bounds : null;
    }
}
