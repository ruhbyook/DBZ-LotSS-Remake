using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

// 01:C257 is shared by power-on's initial hand and field-card replacement.
internal sealed class OriginalFieldCardDraw(OriginalEffectData data, EffectVmMemory memory)
{
    internal void Draw()
    {
        AdvanceRandom(0x2F); memory.WriteByte(0x10, data.ReadByte(0x01C28E + (memory.ReadByte(0x2F) & 31)));
        AdvanceRandom(0x31); memory.WriteByte(0x11, data.ReadByte(0x01C28E + (memory.ReadByte(0x31) & 31)));
        for (var attempt = 0; attempt < 65536; attempt++)
        {
            var carry = AdvanceRandom(0x2F);
            var style = (memory.ReadByte(0x51) - memory.ReadByte(0x2F) - (carry ? 0 : 1)) & 7;
            if (style == 7) continue;
            memory.WriteByte(0x12, style); return;
        }
        throw new InvalidDataException("Original field card draw failed to select a style.");
    }

    // 01:C236 writes only values, not card flags or other bytes in the six-byte records.
    internal void InitializeHand()
    {
        for (var offset = 0; offset < 30; offset += 6)
        {
            Draw(); memory.WriteByte(0x145 + offset, memory.ReadByte(0x12));
            memory.WriteWord(0x143 + offset, memory.ReadWord(0x10));
        }
    }

    private bool AdvanceRandom(int address)
    {
        var old = memory.ReadWord(address);
        var sum = ((((old << 2) & 65535) + old) & 65535) + 17;
        memory.WriteWord(address, sum); return sum > 65535;
    }
}
