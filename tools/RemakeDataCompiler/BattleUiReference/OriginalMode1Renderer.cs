// SPDX-License-Identifier: GPL-3.0-only
// Mode-1 depths/priorities from the same pinned bsnes compatibility PPU as OriginalMode0Renderer.
namespace DbzLotss.RemakeGame;

/// <summary>Untimed Mode-1 BG1/BG2/BG3/OBJ composition with background mosaic; no color math or windows.</summary>
public static class OriginalMode1Renderer
{
    public static byte[] Render(OriginalVideoMemory video, IReadOnlyList<OriginalMode0Layer> backgrounds,
        byte enabledLayers = 23, byte objectSelection = 0, bool bg3Priority = true, bool opaqueBackdrop = true, byte mosaic = 0)
        => OriginalTiledBackgroundRenderer.Render(video, backgrounds, enabledLayers, objectSelection, opaqueBackdrop, true, bg3Priority, mosaic);
}
