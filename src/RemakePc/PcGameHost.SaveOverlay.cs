using System.Numerics;
using DbzLotss.RemakeRuntime;
using Raylib_cs;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    private Texture2D saveFeedbackTexture;
    private bool saveFeedbackTextureReady;

    private byte[]? SaveFeedbackOverlayPixels(DateTime? now = null)
    {
        if (title || (now ?? DateTime.UtcNow) >= saveConfirmationUntil) return null;
        return PcFieldMenuRenderer.ComposeSaveConfirmation(session, new byte[256 * 239 * 4]);
    }

    // Called after training, card utilities, dialogue and the pause panel.
    // This transparent layer never enters retained transition pictures/saves.
    private void DrawSaveFeedbackOverlay()
    {
        var pixels = SaveFeedbackOverlayPixels();
        if (pixels is null) return;
        if (!saveFeedbackTextureReady)
        {
            saveFeedbackTexture = Texture(pixels, 256, 239);
            saveFeedbackTextureReady = true;
        }
        else Upload(saveFeedbackTexture, pixels);
        Raylib.DrawTexturePro(saveFeedbackTexture, new(0, 0, 256, 239),
            GamePicture(239),
            Vector2.Zero, 0, Color.White);
    }
}
