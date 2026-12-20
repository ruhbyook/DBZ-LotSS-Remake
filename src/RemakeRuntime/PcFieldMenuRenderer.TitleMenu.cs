namespace DbzLotss.RemakeRuntime;

public static partial class PcFieldMenuRenderer
{
    // Eight pixels per row, low bit on the left. The title uses its own two-tone font.
    private static readonly Dictionary<char, byte[]> TitleLetters = new()
    {
        ['G'] = Convert.FromHexString("3E7F7777077F7F7777777F6E"),
        ['A'] = Convert.FromHexString("1C1C3E3E363677777F7F7777"),
        ['M'] = Convert.FromHexString("636377777F7F6B6B77777777"),
        ['E'] = Convert.FromHexString("7F7F0707073F3F0707077F7F"),
        ['S'] = Convert.FromHexString("3E7F77770F1E3C7877777F3E"),
        ['T'] = Convert.FromHexString("7F7F1C1C1C1C1C1C1C1C1C1C"),
        ['R'] = Convert.FromHexString("3F7F7777777F3F7777777777"),
        ['C'] = Convert.FromHexString("3E7F77770707070777777F3E"),
        ['O'] = Convert.FromHexString("3E7F77777777777777777F3E"),
        ['N'] = Convert.FromHexString("737377777F7F7F7F77776767"),
        ['I'] = Convert.FromHexString("1C1C1C1C1C1C1C1C1C1C1C1C"),
        ['U'] = Convert.FromHexString("777777777777777777777F3E")
    };

    public static byte[] ComposeTitleMenu(byte[] title, int selected, bool canContinue)
    {
        // Center the 224 visible lines of the 239-line frame and replace the credits.
        var pixels = title.AsSpan(7 * 1024, 224 * 1024).ToArray();
        void Pixel(int x, int y, int rgb)
        {
            int i = (256 * y + x) * 4;
            pixels[i] = (byte)(rgb >> 16);
            pixels[i + 1] = (byte)(rgb >> 8);
            pixels[i + 2] = (byte)rgb;
            pixels[i + 3] = 255;
        }
        for (int y = 176; y < 224; y++)
            for (int x = 0; x < 256; x++)
                Pixel(x, y, y is >= 184 and < 216 ? 0 : 0x0000FF);

        void Label(int x, string text)
        {
            foreach (char c in text)
            {
                if (TitleLetters.TryGetValue(c, out var rows))
                    for (int y = 0; y < rows.Length; y++)
                        for (int u = 0; u < 8; u++)
                            if ((rows[y] & (1 << u)) != 0)
                                Pixel(x + u, 192 + y, y < 6 ? 0x7BA5FF : 0xBDEFFF);
                x += 8;
            }
        }
        Label(32, "GAME START");
        if (canContinue) Label(144, "CONTINUE");
        int arrow = selected == 1 && canContinue ? 136 : 24;
        ReadOnlySpan<int> widths = [3, 5, 6, 7, 6, 5, 3];
        for (int y = 0; y < widths.Length; y++)
            for (int x = 0; x < widths[y]; x++)
                Pixel(arrow + x, 193 + y, x == 0 || x >= widths[y] - 2 ? 0xFFFF00 : 0xFF2020);
        return pixels;
    }
}
