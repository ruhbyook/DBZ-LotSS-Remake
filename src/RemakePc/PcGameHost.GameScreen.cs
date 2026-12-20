using System.Numerics;
using Raylib_cs;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    private Rectangle GamePicture(int rows) => PcDisplay.Picture(rows, PcDisplay.Fullscreen, ui.Origin, ui.Scale);

    private void DrawGameScreen(byte[] pixels)
    {
        const int width = 256;
        var height = pixels.Length / (width * 4);
        if (height < 1 || pixels.Length != width * height * 4)
            throw new InvalidDataException("Invalid game screen dimensions.");
        if (!title && slots is null) RememberBattleBoundaryPicture(pixels);
        // Transient save feedback is drawn last, after every opaque overlay.
        if (field.Height != height)
        {
            Raylib.UnloadTexture(field);
            field = Texture(new byte[width * height * 4], width, height);
        }
        Upload(field, pixels);
        var destination = GamePicture(height);
        Raylib.DrawTexturePro(field, new Rectangle(0, 0, width, height), destination,
            Vector2.Zero, 0, Color.White);
    }
}
