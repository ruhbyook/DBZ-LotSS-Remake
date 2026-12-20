using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

/// <summary>Ordinary walking map9 branch 03:F163/F3A1, before the owner05 handoff.</summary>
internal static class OriginalNamekFieldEvents
{
    internal static byte? TryRequest(EffectVmMemory m)
    {
        if (m.ReadByte(0x1A0) != 9 || m.ReadByte(0x1A1) >= 128 || m.ReadByte(0x716) != 0 ||
            m.ReadByte(0x24) >= 128 || (m.ReadByte(0x1BC) & 1) != 0) return null;
        byte? script = null;
        var x = m.ReadWord(0x1A2); var y = m.ReadWord(0x1A4);
        if (m.ReadByte(0x170) < 128 && x >= 808 && x < 960 && y >= 256 && y < 400) script = 0x16;
        else if ((m.ReadByte(0x173) & 32) == 0 && (m.ReadByte(0x170) & 1) != 0 && (m.ReadByte(0x173) & 64) != 0)
            script = 0x19;
        else if ((m.ReadByte(0x173) & 8) != 0 && (m.ReadByte(0x170) & 0x89) == 0x89)
        {
            if (((x - 336 + 24) & 65535) < 48 && ((y - 896 + 24) & 65535) < 48)
            {
                if ((m.ReadByte(0x173) & 1) == 0) { m.WriteByte(0x173, m.ReadByte(0x173) | 1); script = 0x1A; }
            }
            else
            {
                m.WriteByte(0x1649, m.ReadByte(0x1649) + 1);
                if (m.ReadByte(0x1649) >= 128)
                {
                    m.WriteByte(0x1649, 0); m.WriteWord(0x72C, 0xD1);
                    m.WriteByte(0x71B, 128); m.WriteByte(0x72A, 0); m.WriteByte(0x25, 1);
                }
            }
        }
        if (script is null) return null;
        if (script == 0x19) m.WriteByte(0x1D3, 11);
        m.WriteByte(0x1D8, script.Value); m.WriteByte(0x1648, 128);
        return script;
    }
}
