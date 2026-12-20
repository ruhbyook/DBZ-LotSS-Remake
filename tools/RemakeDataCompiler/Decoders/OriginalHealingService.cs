using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

// Message event 0D at 01:D6F1, including its five-state fade/wait sequence.
internal sealed class OriginalHealingService(EffectVmMemory memory)
{
    public void Tick()
    {
        var stage = memory.ReadByte(0x72F);
        switch (stage)
        {
            case 0:
                RestoreParty(); memory.WriteByte(0x716, 0xA1); memory.WriteByte(0x717, 128);
                memory.WriteByte(0x72F, 1); memory.WriteByte(0x725, 64); break;
            case 1: case 3:
                if (memory.ReadByte(0x716) == 0) memory.WriteByte(0x72F, stage + 1);
                break;
            case 2:
                memory.WriteByte(0x725, memory.ReadByte(0x725) - 1);
                if (memory.ReadByte(0x725) != 0) break;
                memory.WriteByte(0x716, 0x61); memory.WriteByte(0x27, memory.ReadByte(0x25)); memory.WriteByte(0x72F, 3); break;
            case 4:
                memory.WriteByte(0x72F, 0); memory.WriteByte(0x725, 0);
                memory.WriteByte(0x72E, 0); memory.WriteByte(0x71B, 128); break;
            default: throw new NotSupportedException("This healing service stage is not mapped.");
        }
    }

    // 01:D718 restores only the two word fields; status and inactive records are untouched.
    internal void RestoreParty()
    {
        for (var slot = 0; slot < 9; slot++)
        {
            var address = 0xB00 + slot * 32;
            if ((memory.ReadByte(address) & 0xC0) != 0xC0) continue;
            memory.WriteWord(address + 3, memory.ReadWord(address + 10));
            memory.WriteWord(address + 5, memory.ReadWord(address + 12));
        }
    }
}
