using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

public sealed class OriginalBattleTransition
{
    private readonly OriginalEffectData data;
    private readonly EffectVmMemory memory;

    public OriginalBattleTransition(OriginalEffectData data, EffectVmMemory memory)
    {
        this.data = data ?? throw new ArgumentNullException(nameof(data));
        this.memory = memory ?? throw new ArgumentNullException(nameof(memory));
        if (memory.Bytes.Length != 0x20000) throw new ArgumentException("Battle transition requires full WRAM.", nameof(memory));
    }

    // 05:82E4..82F4, or the skip to 05:8300. Later updates and scanline waiting are not run here.
    public OriginalBattleFrameGateTick ExecuteFrameGate()
    {
        memory.WriteByte(0xAD, memory.ReadByte(0xAB));
        if ((memory.ReadByte(0x24) & 0x80) != 0 || memory.ReadByte(0x716) != 0) return new(true, null);
        var transition = ExecuteTick();
        return new(transition.SkipRemainingUpdates, transition);
    }

    // 05:9A74. Nonzero states remove the caller's return and jump to 05:8300.
    public OriginalBattleTransitionTick ExecuteTick()
    {
        var state = memory.ReadByte(0x14FC);
        if (state == 0) return new(state, false, []);
        if (state == 0x80)
        {
            memory.WriteByte(0xB0, 0); memory.WriteByte(0x14FC, 0x81);
            return new(state, true, []);
        }
        var writes = new List<OriginalPpuWrite> { new(0x2109, 0x69), new(0x210A, 0x73) };
        if (state < 0x8C)
        {
            // CMP #8C leaves carry clear before SBC #80: the first table index is state-81.
            var step = (state - 0x81) & 255;
            memory.WriteByte(0, step);
            var index = (step * 9) & 255;
            for (var i = 0; i < 9; i++) memory.WriteByte(0x800 + i, data.ReadByte(0x1D8D80 + index + i));
            memory.WriteByte(0x14FC, state + 1);
        }
        else
        {
            writes.Add(new OriginalGraphicsResourceLoader(data, memory).Load(0x08EB84));
            for (var i = 16; i >= 0; i--) memory.WriteByte(0x800 + i, data.ReadByte(0x1D8DE3 + i));
            var length = memory.ReadWord(0x89);
            memory.WriteWord(0x806, length); memory.WriteWord(0x80E, length);
            for (var i = 127; i >= 0; i--) memory.WriteByte(0x280 + i, memory.ReadByte(0x1741 + i));
            memory.WriteWord(0x200, memory.ReadWord(0x2C0));
            memory.WriteByte(0x715, memory.ReadByte(0x715) + 1);
            memory.WriteByte(0x14FC, 0); memory.WriteByte(0x14FE, memory.ReadByte(0x14FE) + 1);
        }
        return new(state, true, writes);
    }
}

public sealed record OriginalBattleTransitionTick(int State, bool SkipRemainingUpdates, IReadOnlyList<OriginalPpuWrite> PpuWrites);
public sealed record OriginalBattleFrameGateTick(bool SkipRemainingUpdates, OriginalBattleTransitionTick? Transition);
