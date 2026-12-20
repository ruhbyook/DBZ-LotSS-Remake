using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;

namespace DbzLotss.RemakeDataCompiler;

// Exact pure sourceB90F cursor body, separated from the campaign controller.
internal sealed class OriginalItemCursorGolden(OriginalEffectData data, EffectVmMemory memory)
{
    private int B(int at) => memory.ReadByte(at);
    private void B(int at, int value) => memory.WriteByte(at, value);
    private int W(int at) => memory.ReadWord(at);
    private void W(int at, int value) => memory.WriteWord(at, value);
    internal void DrawCursor()
    {
        var table = 0x02E232 + B(0xD66) * 3; int count = data.ReadByte(table);
        if (count >= 128)
        {
            // 01:B90F uses the active roster count for command 02 and the
            // action count for command 13 before drawing the cursor.
            count = B(0xD66) switch
            {
                2 => B(0x1BB),
                0x0B => B(0x1B3),
                // 01:B970/B99C uses the live party count on command-26's
                // first three-row roster page.
                0x26 when B(0xD63) == 0 && B(0x1BB) is >= 1 and <= 3 => FirstRosterPageCount(),
                0x13 => B(0xC34),
                _ => throw new NotSupportedException("King Kai cursor requested a dynamic layout.")
            };
        }
        B(0xD64, count); if (count == 0) return;
        B(0x10, B(0xD62)); W(4, data.ReadWord((B(0xD6A) >= 128 ? 0x01BF79 : 0x01BF61) + B(0x10) * 2));
        var destination = (data.ReadWord(table + 1) + W(4)) & 65535;
        W(0x3000 + destination, B(0) | (B(0) == 1 ? 0x2800 : 0x2900));
    }

    private int FirstRosterPageCount()
    {
        B(0xF, data.ReadByte(0x01B9E3));
        return B(0x1BB);
    }
}
