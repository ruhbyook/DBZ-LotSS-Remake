namespace DbzLotss.RemakeRuntime;

public static class PcBattleUiNumbers
{
    internal static string CompactPower(long bp)=>(bp/1000000m).ToString("0.##",System.Globalization.CultureInfo.InvariantCulture)+"M";

    // 06:EA0E uses a wrapping packed byte for level and Rage display.
    public static byte[] ByteGlyphs(int value)
    {
        var remaining = value & 255;
        byte packed = 0;
        while (remaining >= 10)
        {
            remaining -= 10;
            packed = unchecked((byte)(packed + 16));
            if (packed == 0) break;
        }
        packed = (byte)(packed | remaining);
        return [(byte)(0x80 | packed >> 4), (byte)(0x80 | packed & 15)];
    }

    // 06:E969/EA27 stores the million quotient in one byte without BCD
    // conversion, then splits all four packed bytes into eight glyphs.
    // Preserve its observable nibble values above9,999,999.
    public static byte[] PackedGlyphs(int value, int lastDigit, bool leadingZeros, bool zeroDigit = false)
    {
        if ((uint)lastDigit > 7) throw new ArgumentOutOfRangeException(nameof(lastDigit));
        var remaining = value & 0xFFFFFF;
        var millions = remaining / 1000000;
        remaining %= 1000000;
        byte[] digits =
        [
            (byte)(0x80 | remaining % 10),
            (byte)(0x80 | remaining / 10 % 10),
            (byte)(0x80 | remaining / 100 % 10),
            (byte)(0x80 | remaining / 1000 % 10),
            (byte)(0x80 | remaining / 10000 % 10),
            (byte)(0x80 | remaining / 100000),
            (byte)(0x80 | (millions & 15)),
            (byte)(0x80 | (millions >> 4))
        ];
        var first = lastDigit;
        if (!leadingZeros)
            while (first >= (zeroDigit ? 1 : 0) && digits[first] == 0x80) first--;
        var result = new byte[first + 1];
        for (var index = first; index >= 0; index--) result[first - index] = digits[index];
        return result;
    }

    // 01:BF52 ->06:E9DB. Preserve the original packed-byte termination
    // behavior for the full16-bit input range, including thousands wrap.
    public static byte[] WordGlyphs(int value)
    {
        var remaining = value & 65535;
        if (remaining == 0) return [0x80];
        byte upper = 0;
        byte lower = 0;
        while (remaining >= 1000)
        {
            remaining = (remaining - 1000) & 65535;
            upper = unchecked((byte)(upper + 16));
            if (upper == 0) break;
        }
        while (remaining >= 100)
        {
            remaining = (remaining - 100) & 65535;
            upper = unchecked((byte)(upper + 1));
            if (upper == 0) break;
        }
        var units = remaining & 255;
        while (units >= 10)
        {
            units -= 10;
            lower = unchecked((byte)(lower + 16));
            if (lower == 0) break;
        }
        lower = (byte)(lower | units);
        byte[] digits = [(byte)(0x80 | (upper >> 4)), (byte)(0x80 | (upper & 15)),
            (byte)(0x80 | (lower >> 4)), (byte)(0x80 | (lower & 15))];
        return digits.SkipWhile(digit => digit == 0x80).ToArray();
    }

    // 01:AFE4 performs24/16 fixed-point division, then consumes the low
    // result byte with the original signed-subtraction saturation.
    public static ushort[] GaugeTiles(int hp, int maximum)
    {
        var unit = (((maximum & 65535) << 8) / 32) & 65535;
        var numerator = (hp & 65535) << 8;
        var amount = numerator < unit ? 1 : unit == 0 ? 0xFFFFFF : numerator / unit;
        if ((hp & 65535) < (maximum & 65535) && (amount & 65535) >= 32) amount = 31;
        var remaining = amount & 255;
        var tiles = new ushort[4];
        for (var index = 0; index < tiles.Length; index++)
        {
            if (remaining >= 8)
            {
                var next = (remaining - 8) & 255;
                remaining = next >= 128 ? 0 : next;
                tiles[index] = 0x2154;
            }
            else
            {
                tiles[index] = (ushort)(0x2100 | (0x5C - (remaining & 7)));
                remaining = 0;
            }
        }
        return tiles;
    }
}
