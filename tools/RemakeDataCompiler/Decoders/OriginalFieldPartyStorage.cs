using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

/// <summary>03:EF29 stores defeated identities and compacts physical roster records before/after battle.</summary>
internal static class OriginalFieldPartyStorage
{
    public static void Execute(EffectVmMemory memory)
    {
        if (memory.Bytes.Length != 0x20000) throw new ArgumentException("Party storage requires complete WRAM.", nameof(memory));
        if (memory.ReadByte(0x1648) >= 128 && memory.ReadByte(0x1D8) == 4) return;
        for (var slot = 0; slot < 9; slot++)
        {
            var address = 0xB00 + slot * 32;
            if (!Removed(memory.ReadByte(address))) continue;
            foreach (var offset in new[] { 24, 25, 18, 19 }) memory.WriteByte(address + offset, 0);
            memory.WriteWord(0, memory.ReadByte(address + 28) * 32); memory.WriteWord(2, slot * 32);
            var destination = 0x2800 + memory.ReadWord(0);
            for (var i = 0; i < 32; i++) memory.WriteByte(destination + i, memory.ReadByte(address + i));
        }
        for (var i = 0; i < 0x120; i++) memory.WriteByte(0x4D00 + i, 0);
        memory.WriteByte(0x10, 0); var output = 0;
        for (var address = 0xB00; address < 0xC20; address += 32)
        {
            if (Removed(memory.ReadByte(address))) { memory.WriteByte(0x10, memory.ReadByte(0x10) + 1); continue; }
            // Inactive records are copied too; only the original 80..BF flag range is removed.
            for (var i = 0; i < 32; i++) memory.WriteByte(0x4D00 + output + i, memory.ReadByte(address + i));
            output += 32;
        }
        memory.WriteByte(0x1BB, memory.ReadByte(0x1BB) - memory.ReadByte(0x10));
        for (var i = 0; i < 0x120; i++) memory.WriteByte(0xB00 + i, memory.ReadByte(0x4D00 + i));
    }

    private static bool Removed(int flags) => (flags & 0xC0) == 0x80;
}
