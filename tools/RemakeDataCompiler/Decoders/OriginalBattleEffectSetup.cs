using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

public sealed class OriginalBattleEffectSetup
{
    private readonly EffectVmMemory memory;

    public OriginalBattleEffectSetup(EffectVmMemory memory)
    {
        this.memory = memory ?? throw new ArgumentNullException(nameof(memory));
        if (memory.Bytes.Length != 0x20000) throw new ArgumentException("Effect setup requires full WRAM.", nameof(memory));
    }

    // 05:C98F. Effect 1E retains B0 and the background-controller phases.
    public IReadOnlyList<OriginalPpuWrite> Start(int effect)
    {
        if ((uint)effect > 255) throw new ArgumentOutOfRangeException(nameof(effect));
        memory.WriteByte(0xB7, effect);
        if (effect is 0x12 or 0x15 or 0x17) memory.WriteByte(0xB0, 0);
        foreach (var address in new[] { 0xB8, 0xB9, 0x1433, 0x1473, 0x1435, 0x1475, 0x1436, 0x1476, 0x14FF, 0x1546,
            0x14D7, 0x153D, 0x1558, 0x1560, 0x1568 }) memory.WriteByte(address, 0);
        if (effect != 0x1E) { memory.WriteByte(0x1507, 0); memory.WriteByte(0x1517, 0); }
        if (memory.ReadByte(0x1480) != 0 || memory.ReadByte(0x14E8) != 2)
        {
            if (memory.ReadByte(0x1480) != 0x69) memory.WriteByte(0x1480, 0x80);
            memory.WriteByte(0x14A0, 0x80);
        }
        for (var address = 0x1502; address <= 0x1505; address++) memory.WriteByte(address, 0);
        memory.WriteByte(0x14C8, 0x18);
        return effect == 0x1E ? [] : [new(0x210B, 0x32)];
    }
}
