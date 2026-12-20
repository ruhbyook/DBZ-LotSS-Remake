using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

// The one-character King Kai branch at 05:8098..80C9. The original calls
// 03:812D, 03:8F5F, 03:90A6 and 03:9105 before the shared entry tail.
internal sealed class OriginalKingKaiSceneFourBattlePreparation(OriginalEffectData data, EffectVmMemory memory)
{
    internal void Initialize()
    {
        if (memory.Bytes.Length != 0x20000 || memory.ReadByte(0x24) != 4 ||
            memory.ReadByte(0x25) is not (2 or 13) || memory.ReadByte(0x61) != 2 ||
            memory.ReadByte(0x1D6) != 0x80 || memory.ReadByte(0x1E7) != 2 ||
            memory.ReadByte(0x15E8) >= 0x10 || memory.ReadByte(0x1700) != 0 ||
            memory.ReadByte(0xD81) != 0 || memory.ReadByte(0x1BB) != 1 ||
            memory.ReadByte(0xB00) != 0xC0 || memory.ReadByte(0xB16) > 6 ||
            memory.ReadByte(0xB18) != 0x80 || memory.ReadByte(0xB1C) != 0 ||
            memory.ReadByte(0xE00) != 0x40 || memory.ReadByte(0xE16) > 6 ||
            memory.ReadByte(0xE18) != 0 || memory.ReadByte(0xE1C) != 0x55 ||
            Enumerable.Range(1, 8).Any(i => memory.ReadByte(0xB18 + i * 32) >= 128) ||
            Enumerable.Range(1, 4).Any(i => memory.ReadByte(0xE18 + i * 32) >= 128))
            throw new NotSupportedException("Scene-four battle preparation requires its one-character King Kai request: " +
                $"owner={memory.ReadByte(0x24):X2}/{memory.ReadByte(0x25):X2}, " +
                $"1BB={memory.ReadByte(0x1BB):X2}, C40={memory.ReadByte(0xC40):X2}, " +
                $"B={memory.ReadByte(0xB00):X2}/{memory.ReadByte(0xB16):X2}/" +
                $"{memory.ReadByte(0xB18):X2}/{memory.ReadByte(0xB1C):X2}, " +
                $"E={memory.ReadByte(0xE00):X2}/{memory.ReadByte(0xE16):X2}/" +
                $"{memory.ReadByte(0xE18):X2}/{memory.ReadByte(0xE1C):X2}.");

        // 03:812D finds no active identity 0B and increments the retained
        // participation counter. Mode 02 bypasses its special-action arm.
        memory.WriteByte(0x10, 0x0B);
        memory.WriteByte(0x74B, memory.ReadByte(0x74B) + 1);
        // 03:8F5F arms the one active enemy. Its non-five-card branch also
        // sets bit 3 when the active card matches the retained comparison byte.
        memory.WriteByte(0xE18, 0x80 | (memory.ReadByte(0xE16) == memory.ReadByte(0xE1B) ? 8 : 0));
        var cards = new OriginalBattleCardRefresh(data, memory);
        cards.Materialize(0, 0);
        cards.Materialize(1, 0);
    }
}
