namespace DbzLotss.RemakeCore.Content.Effects;

// Observed A34A outcome. The real resolver owns recipient selection and RNG.
public sealed class EffectDefenseBoostGraphicsState
{
    public EffectDefenseBoostGraphicsState(int formation, byte identity, byte defenseScale, ushort attackSeed)
    {
        if ((uint)formation >= 5) throw new ArgumentOutOfRangeException(nameof(formation));
        Formation = formation;
        Identity = identity;
        DefenseScale = defenseScale;
        AttackSeed = attackSeed;
    }

    public int Formation { get; }
    public byte Identity { get; }
    public byte DefenseScale { get; }
    public ushort AttackSeed { get; }

    public EffectBattleResultCaptionTail CreateResultTail(IEffectGraphicsData data, EffectBattleFramePlayer player)
    {
        ArgumentNullException.ThrowIfNull(data);
        return new(player, memory =>
        {
            // A435/A581 returns50 without changing HP, status, Ki or RNG.
            memory.WriteByte(0xB6, ((memory.ReadByte(0x14C2) & 1) ^ 1) + 3);
            memory.WriteWord(0x1527, 0);
            new EffectBattleVisualScript(data, memory).StartSelected(0x50);
            if (memory.ReadByte(0x1D6) < 0x80)
            {
                memory.WriteByte(0x1640, memory.ReadByte(0x14D5));
                if (memory.ReadByte(0x14D6) != 0) memory.WriteByte(0xB6, 4);
            }
        });
    }

    internal void Apply(IEffectGraphicsData data, EffectVmMemory memory)
    {
        var offset = Formation * 32;
        // Only the persistent enemy byte changes. The selected working1440
        // keeps its previous defense until the real32-byte copyback.
        memory.WriteByte(0xE17 + offset, DefenseScale);
        memory.WriteWord(0x2F, AttackSeed);
        memory.WriteByte(0x14D5, Identity);
        memory.WriteByte(0x1420, Identity);
        memory.WriteByte(0x14D6, offset == memory.ReadWord(0x14C5) ? 1 : 0);
        new EffectBattlePortrait(data, memory).RefreshLeft();
        memory.WriteByte(0x153B, 0);
    }
}
