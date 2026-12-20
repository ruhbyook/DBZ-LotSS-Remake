using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

/// <summary>The map0A branch of 03:F163/F44B, before controller06 runs.</summary>
internal static class OriginalNamekCaveFieldEvent
{
    internal static bool IsPending(EffectVmMemory memory) =>
        memory.ReadByte(0x1A0) == 10 && memory.ReadByte(0x1A1) == 0 && memory.ReadByte(0x24) == 0 && memory.ReadByte(0x25) == 6 &&
        memory.ReadByte(0x716) == 0 && memory.ReadByte(0x1648) == 0 && memory.ReadByte(0x1BC) == 0x80 &&
        memory.ReadByte(0x1A3) >= 5 && memory.ReadWord(0x1A4) < 1280 && (memory.ReadByte(0x172) & 16) == 0 &&
        memory.ReadByte(0x1671) == 0xB8 && memory.ReadByte(0x1672) == 0x38 && memory.ReadByte(0x1677) == 0 &&
        memory.ReadWord(0x1673) == 1408 && memory.ReadWord(0x1675) == 1024 && memory.ReadByte(0x1DA) == 0;

    internal static bool TryRequest(EffectVmMemory memory)
    {
        if (memory.ReadByte(0x1A0) != 10 || memory.ReadByte(0x1A1) >= 128 ||
            memory.ReadByte(0x716) != 0 || memory.ReadByte(0x24) >= 128 || (memory.ReadByte(0x1BC) & 1) != 0 ||
            memory.ReadByte(0x1A3) < 5 || memory.ReadWord(0x1A4) >= 1280 || (memory.ReadByte(0x172) & 16) != 0)
            return false;
        memory.WriteByte(0x1672, 0x38); memory.WriteByte(0x1671, 0xB8); memory.WriteByte(0x1677, 0);
        memory.WriteWord(0x1673, 1408); memory.WriteWord(0x1675, 1024);
        memory.WriteByte(0x25, 6); memory.WriteByte(0x1DA, 0);
        return true;
    }
}
