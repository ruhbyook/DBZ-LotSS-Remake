using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

// 05:9768 and its command-menu reset at 00:91BD. Battle-end cleanup is a separate caller.
public sealed class OriginalBattleMenuRestoration
{
    private readonly EffectVmMemory memory;
    public OriginalBattleMenuRestoration(EffectVmMemory memory)
    {
        ArgumentNullException.ThrowIfNull(memory);
        if (memory.Bytes.Length != 0x20000) throw new ArgumentException("Menu restoration requires all 128 KiB WRAM.", nameof(memory));
        this.memory = memory;
    }

    public void Restore()
    {
        for (var slot = 0; slot < 9; slot++) ClearExpiredStatus(0xB19 + slot * 32);
        for (var slot = 0; slot < 5; slot++) ClearExpiredStatus(0xE19 + slot * 32);
        for (var i = 0; i < 12; i++) memory.WriteByte(0x140 + i, memory.ReadByte(0x17C6 + i));
        memory.WriteWord(0x33, memory.ReadWord(0x17D3)); memory.WriteWord(0x35, memory.ReadWord(0x17D5));
        memory.WriteByte(0x15E8, 0); memory.WriteWord(0x738, 0x8000); memory.WriteByte(0x73A, 7); memory.WriteByte(0x71B, 0);
        ResetCommandMenu(); memory.WriteByte(0x24, 0x82);
    }

    private void ClearExpiredStatus(int address)
    {
        if (memory.ReadByte(address) == 0x80) memory.WriteByte(address, 0);
    }

    private void ResetCommandMenu()
    {
        var selection = memory.ReadByte(0xC42);
        memory.WriteByte(0x4800, (memory.ReadByte(0x1D6) & 0x40) != 0 ? 0x4E : (selection & 0xC0) == 0x40 ? 0x38 : 0x22);
        var counter = (memory.ReadByte(0xC40) + 1) & 255;
        memory.WriteByte(0xC40, counter >= 128 ? 0x80 : counter);
        foreach (var a in new[] { 0xC3A, 0x74B, 0xC38, 0xD81 }) memory.WriteByte(a, 0);
        memory.WriteWord(0x726, 0); memory.WriteByte(0xC41, memory.ReadByte(0xC41) & 0x7F);
        for (var offset = 0; offset < 0x120; offset += 32)
        {
            var actor = 0xB00 + offset;
            if (memory.ReadByte(actor) < 0xC0) continue;
            if (memory.ReadByte(actor + 0x1C) == 0 && (memory.ReadByte(0xC42) & 0x20) != 0)
                memory.WriteByte(0x74B, memory.ReadByte(0x74B) + 1);
            else
            {
                if (memory.ReadByte(actor + 0x1C) == 0) memory.WriteByte(0xC42, memory.ReadByte(0xC42) & 0x5F);
                memory.WriteByte(actor + 0x18, 0);
            }
            memory.WriteByte(actor, memory.ReadByte(actor) & 0xEF);
        }
        // The original reset visits nine records here, unlike its five-slot enemy status loop.
        for (var offset = 0; offset < 0x120; offset += 32)
        { memory.WriteByte(0xE18 + offset, 0); memory.WriteByte(0xE14 + offset, 0); }
        for (var i = 0; i < 128; i++) memory.WriteByte(0x1100 + i, 0);
    }
}
