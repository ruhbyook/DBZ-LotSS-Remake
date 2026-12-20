namespace DbzLotss.RemakeCore.Content.Effects;

// Source04:80A9,8B4E,8BAA..8C4F and8D9E.
internal sealed class EffectSharedZoomMotion(IEffectGraphicsData data, EffectVmMemory memory)
{
    internal void UpdateBackdropPalette()
    {
        if (B(0x121C) < 128) return;
        var mode = (B(0x4F) & 12) >> 2;
        for (var pass = 0; pass < 2; pass++)
        foreach (var (mask, step) in new[] { (31, 1), (0x3E0, 32), (0x7C00, 1024) })
        {
            var target = mode == 0 ? mask : mode == 2 ? 0 : W(0x240) & mask; W(0, target);
            var current = W(0x200) & mask;
            if (mode is 0 or 3)
            { if (current < target) W(0x200, W(0x200) + step); }
            else if (current != 0 && current >= target) W(0x200, W(0x200) - step);
        }
        if (B(0x12DC) < 128) B(0x715, B(0x715) + 1);
    }

    internal void ComputeTransform()
    {
        // 04:80A9 uses a byte sine table and two hardware multiplies per coefficient,
        // with an exact quarter-turn exception. Floating-point trig changes rounding.
        B(1, 0);
        var angle = B(0x1200);
        Coefficient(0x1206, (angle + 64) & 255, W(0x1202), false);
        Coefficient(0x1208, angle, W(0x1202), false);
        Coefficient(0x120A, angle, W(0x1204), true);
        Coefficient(0x120C, (angle + 64) & 255, W(0x1204), false);
    }

    private void Coefficient(int address, int phase, int scale, bool reverse)
    {
        var magnitude = scale;
        if ((phase & 127) != 64)
        {
            var multiplier = data.ReadByte(0x0481FE + (phase & 127));
            B(0, multiplier * (scale & 255) >> 8);
            magnitude = multiplier * (scale >> 8) + W(0);
        }
        W(address, (phase >= 128) != reverse ? -magnitude : magnitude);
    }

    internal bool AdvanceClassTwoZoom()
    {
        var scale = W(0x1202);
        if (scale == 0 || scale >= 32768) return FinishZoom();
        W(0, 0x8D37); W(2, 4);
        var row = data.ReadWord(0x048D37 + (W(0x121D) & 7) * 2); W(0, row);
        if (data.ReadWord(0x040000 + row) >= scale && B(0x121D) < 7) B(0x121D, B(0x121D) + 1);
        W(4, data.ReadByte(0x040002 + row));
        scale = (scale - W(4)) & 65535; W(0x1202, scale); W(0x1204, scale);
        if (scale >= 32768) return FinishZoom();
        var sign = (sbyte)data.ReadByte(0x048A8F + (B(0x121B) & 63));
        if (scale >= 0xE0)
        {
            W(0x1214, W(0x1214) + 1);
            if (sign > 0) W(0x1210, W(0x1210) + 1);
            else if (sign < 0) W(0x1210, W(0x1210) - 1);
        }
        if (scale < 0xF0)
        {
            var angle = W(0x1200);
            if (sign >= 0)
            {
                if (sign != 0 && sign >= angle) W(0x1200, angle + 1);
            }
            else if (angle == 0 || angle >= (ushort)sign) W(0x1200, angle - 1);
        }
        return true;
    }

    // 04:8BAA,8C2B,8C3D share scale/flash timing. Classes5/6
    // rotate in opposite directions once the scale drops below one-to-one.
    internal bool AdvanceStrongImpact(Action<int, int> port, Action<byte> sound, EffectVideoMemory video)
    {
        var scale = W(0x1202);
        if (B(0x121C) is 5 or 6 && scale < 256)
            W(0x1200, W(0x1200) + (B(0x121C) == 5 ? 1 : -1));
        var clock = W(0x4F);
        if (clock < 16) return true;
        if (scale != 0)
        {
            W(0, 0x8D47);
            W(2, 4);
            var row = data.ReadWord(0x048D47 + (W(0x121D) & 7) * 2);
            W(0, row);
            if (data.ReadWord(0x040000 + row) >= scale && B(0x121D) < 7)
                B(0x121D, B(0x121D) + 1);
            W(4, data.ReadByte(0x040002 + row));
            scale = (scale - W(4)) & 65535;
            W(0x1202, scale);
            W(0x1204, scale);
            if (scale < 32768) return true;
            W(0x1202, 0);
            W(0x1204, 0);
        }
        else if ((clock & 255) == 0x35 && (B(0x1303) & 15) != 0)
            sound(B(0x121B) is 0x82 or 0x84 ? (byte)0x20 : (byte)0x1F);
        if ((clock & 255) >= 0x60) return false;
        if ((clock & 7) != 0) return true;
        if ((clock & 8) == 0) port(0x212C, 1);
        else
        {
            port(0x212C, 0);
            port(0x2121, 0);
            port(0x2122, 255);
            port(0x2122, 127);
            video.WriteCgramByte(0, 255);
            video.WriteCgramByte(1, 127);
        }
        return true;
    }

    private bool FinishZoom() { W(0x1202, 0); W(0x1204, 0); return false; }
    private int B(int address) => memory.ReadByte(address);
    private int W(int address) => memory.ReadWord(address);
    private void B(int address, int value) => memory.WriteByte(address, value);
    private void W(int address, int value) => memory.WriteWord(address, value);
}
