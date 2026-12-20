using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

public sealed class OriginalBattleNmi(EffectVmMemory memory)
{
    // 00:80EB's busy branch. Full NMI work at 00:8117 remains a separate integration boundary.
    public IReadOnlyList<OriginalPpuWrite> ExecuteBusyTick()
    {
        if (memory.ReadByte(0x57)==0) throw new NotSupportedException("The full non-busy NMI path is not connected.");
        memory.WriteByte(0x29,memory.ReadByte(0x29)&0x7F);
        var writes=new List<OriginalPpuWrite> {new(0x2100,(byte)memory.ReadByte(0x29))};
        if (memory.ReadByte(0x25)==4)
        {
            writes.Add(new(0x212C,(byte)memory.ReadByte(0xB3)));
            writes.Add(new(0x2101,(byte)memory.ReadByte(0xAE)));
        }
        return writes;
    }
}
