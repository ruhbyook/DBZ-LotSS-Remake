using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Raylib_cs;

namespace DbzLotss.RemakeDesktop;

// Keep layout/input in logical coordinates, but rasterize UI glyphs at output size.
// The game textures retain their own point filtering and never pass through a
// second, enlarged 1280x800 image of the interface.
internal sealed class DesktopUiRenderer : IDisposable
{
    private readonly Dictionary<int, Font> fonts = new();
    private readonly string? fontPath;
    private float pixelScale;
    internal float Scale { get; private set; } = 1;
    internal Vector2 Origin { get; private set; }
    internal int CachedFonts => fonts.Count;

    internal DesktopUiRenderer()
    {
        var directory = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
        foreach (var name in new[] { "segoeui.ttf", "arial.ttf" })
        {
            var path = Path.Combine(directory, name);
            if (File.Exists(path)) { fontPath = path; break; }
        }
    }

    internal void Begin(int width, int height, float pixelRatio = 1)
    {
        Scale = Math.Min(Math.Max(1, width) / 1280f, Math.Max(1, height) / 800f);
        Origin = new((width - 1280 * Scale) / 2, (height - 800 * Scale) / 2);
        var next = Scale * pixelRatio;
        if (pixelScale != next) { ClearFonts(); pixelScale = next; }
        Raylib.BeginMode2D(new Camera2D { Offset = Origin, Zoom = Scale });
    }

    internal void End() => Raylib.EndMode2D();
    internal Vector2 ToLogical(Vector2 point) => (point - Origin) / Scale;
    internal Rectangle ToScreen(Rectangle rect) => new(Origin.X + rect.X * Scale,
        Origin.Y + rect.Y * Scale, rect.Width * Scale, rect.Height * Scale);

    internal void BeginScissor(Rectangle rect)
    {
        var screen = ToScreen(rect);
        var x = (int)MathF.Floor(screen.X); var y = (int)MathF.Floor(screen.Y);
        Raylib.BeginScissorMode(x, y, (int)MathF.Ceiling(screen.X + screen.Width) - x,
            (int)MathF.Ceiling(screen.Y + screen.Height) - y);
    }

    internal Font FontFor(int size)
    {
        var pixels = Math.Max(1, (int)MathF.Round(size * pixelScale));
        if (fontPath is null) return Raylib.GetFontDefault();
        if (!fonts.TryGetValue(pixels, out var font))
        {
            font = Raylib.LoadFontEx(fontPath, pixels, null, 0);
            Raylib.SetTextureFilter(font.Texture, TextureFilter.Point);
            fonts.Add(pixels, font);
        }
        return font;
    }

    internal void Text(string text, float x, float y, int size, Color color, float width)
    {
        if (string.IsNullOrEmpty(text)) return;
        var font = FontFor(size);
        var drawSize = fontPath is null ? size : font.BaseSize / pixelScale;
        if (Raylib.MeasureTextEx(font, text, drawSize, 0).X > width)
        {
            while (text.Length > 1 && Raylib.MeasureTextEx(font, text + "...", drawSize, 0).X > width) text = text[..^1];
            text += "...";
        }
        // Align glyphs to physical pixels, including fractional window scales.
        var ratio = pixelScale / Scale;
        var position = new Vector2(
            (MathF.Round((Origin.X + x * Scale) * ratio) / ratio - Origin.X) / Scale,
            (MathF.Round((Origin.Y + y * Scale) * ratio) / ratio - Origin.Y) / Scale);
        Raylib.DrawTextEx(font, text, position, drawSize, 0, color);
    }

    private void ClearFonts()
    {
        foreach (var font in fonts.Values) Raylib.UnloadFont(font);
        fonts.Clear();
    }
    public void Dispose() => ClearFonts();
}
