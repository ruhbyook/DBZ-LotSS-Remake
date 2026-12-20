using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

public sealed class OriginalBattleFrameCommit
{
    private readonly EffectVmMemory memory;

    public OriginalBattleFrameCommit(EffectVmMemory memory)
    {
        this.memory = memory ?? throw new ArgumentNullException(nameof(memory));
        if (memory.Bytes.Length != 0x20000) throw new ArgumentException("Battle frame commit requires full WRAM.", nameof(memory));
    }

    // 05:830D..8320, after the caller's scanline wait. This neither waits nor performs PPU uploads.
    public void ExecuteTick()
    {
        memory.WriteByte(0xB3, memory.ReadByte(0xAD) < 3 ? 0 : memory.ReadByte(0xB0));
        memory.WriteWord(0xB4, memory.ReadWord(0xB1));
        memory.WriteWord(0x37, memory.ReadWord(0x17D7));
        memory.WriteWord(0x39, memory.ReadWord(0x17D9));
        memory.WriteWord(0x33, memory.ReadWord(0x17DB));
        memory.WriteWord(0x35, memory.ReadWord(0x17DD));
    }
}
