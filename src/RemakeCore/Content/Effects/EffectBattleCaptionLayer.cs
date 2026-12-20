namespace DbzLotss.RemakeCore.Content.Effects;

// The selected battle caption rectangle at35CE, shared with the existing
// SuperSaiyan caption owner. The desktop composites it in its HUD panel.
public sealed class EffectBattleCaptionLayer
{
    public const int Width = 144;
    public const int Height = 48;
    private readonly byte[] font;
    private readonly byte[] palette = new byte[64];

    public EffectBattleCaptionLayer(IEffectGraphicsData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        var length = data.ReadWord(0x088000);
        if (length != 0x1800) throw new InvalidDataException("Unexpected battle caption font size.");
        var scratch = new EffectVmMemory(new byte[0x20000]);
        new EffectGraphicsResourceLoader(data, scratch).LoadPlanar(0x088000, 0x9000);
        font = scratch.Bytes.Slice(0x9000, length).ToArray();
        for (var index = 0; index < palette.Length; index++)
            palette[index] = data.ReadByte(0x08DD44 + index);
    }

    public byte[] Render(EffectVmMemory memory)
    {
        ArgumentNullException.ThrowIfNull(memory);
        var pixels = new byte[Width * Height * 4];
        for (var tileY = 0; tileY < 6; tileY++)
        for (var tileX = 0; tileX < 18; tileX++)
        {
            var word = memory.ReadWord(0x35CE + tileY * 64 + tileX * 2);
            for (var y = 0; y < 8; y++)
            for (var x = 0; x < 8; x++)
            {
                var row = y ^ ((word & 32768) != 0 ? 7 : 0);
                var bit = x ^ ((word & 16384) != 0 ? 0 : 7);
                var tile = (word & 1023) * 16 + row * 2;
                if (tile + 1 >= font.Length)
                    throw new InvalidDataException("Battle caption glyph exceeds the converted font.");
                var color = (font[tile] >> bit & 1) | (font[tile + 1] >> bit & 1) << 1;
                if (color == 0) continue;
                color += (word >> 10 & 7) * 4;
                var rgb = palette[color * 2] | palette[color * 2 + 1] << 8;
                var destination = ((tileY * 8 + y) * Width + tileX * 8 + x) * 4;
                for (var channel = 0; channel < 3; channel++)
                {
                    var value = rgb >> (channel * 5) & 31;
                    pixels[destination + channel] = (byte)(value << 3 | value >> 2);
                }
                pixels[destination + 3] = 255;
            }
        }
        return pixels;
    }
}
