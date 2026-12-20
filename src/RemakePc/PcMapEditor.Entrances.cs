using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed partial class PcMapEditor
{
    // Field markers sit above terrain and behind scenery, NPCs and project events.
    // The game renders terrain from camera Y + 1 and sprites from camera Y.
    private void DrawEntrances(PcMap map, byte[] pixels, int left, int top, int width, int height)
    {
        var data = content.CampaignData.FieldMarkers;
        if (data == null) return;
        var markers = tunnels.Markers("Campaign " + map.Id);
        if (markers.Length == 0) return;
        var atlas = content.Image(map.Atlas);
        for (int i = markers.Length - 1; i >= 0; i--)
        {
            var marker = markers[i];
            var art = data.Images[marker.Image];
            var image = art.Image;
            int x = marker.X - image.OriginX, y = marker.Y - image.OriginY + 1;
            // Clip the actual sprite, including partial tiles at the edge of a scrolled view.
            for (int wy = Math.Max(y, top); wy < Math.Min(y + image.Height, top + height); wy++)
            for (int wx = Math.Max(x, left); wx < Math.Min(x + image.Width, left + width); wx++)
            {
                int source = (wy - y) * image.Width + wx - x;
                if (art.Pixels[4 * source + 3] == 0) continue;
                int tile = map.Tiles[wy / 8 * (map.Width / 8) + wx / 8];
                int bg = (tile / (atlas.Width / 8) * 8 + wy % 8) * atlas.Width + tile % (atlas.Width / 8) * 8 + wx % 8;
                if ((image.Priority?[source] ?? 9) <= (atlas.Priority?[bg] ?? 0)) continue;
                art.Pixels.AsSpan(source * 4, 4).CopyTo(pixels.AsSpan(((wy - top) * width + wx - left) * 4, 4));
            }
        }
    }
}
