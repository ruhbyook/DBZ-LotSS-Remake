namespace DbzLotss.RemakeCore.Content.Effects;

// Captured selection-message inputs. No gameplay calculation occurs here.
public sealed class EffectBattleSelectionHeader
{
    private readonly byte[] formattedValue;

    public EffectBattleSelectionHeader(ushort visualId, ushort clock4F, ushort clock51,
        byte modifier, ushort? attackSeed = null, ushort? defenseSeed = null,
        ReadOnlySpan<byte> formattedValue = default, bool superSaiyan = false, byte knockoutMask = 0,
        EffectKaiokenGraphicsState? kaioken = null)
    {
        if (formattedValue.Length > 32)
            throw new ArgumentException("Selected result text exceeds its native32-byte buffer.", nameof(formattedValue));
        VisualId = visualId;
        Clock4F = clock4F;
        Clock51 = clock51;
        Modifier = modifier;
        AttackSeed = attackSeed;
        DefenseSeed = defenseSeed;
        this.formattedValue = formattedValue.ToArray();
        SuperSaiyan = superSaiyan;
        KnockoutMask = knockoutMask;
        Kaioken = kaioken;
    }

    public ushort VisualId { get; }
    public ushort Clock4F { get; }
    public ushort Clock51 { get; }
    public byte Modifier { get; }
    public ushort? AttackSeed { get; }
    public ushort? DefenseSeed { get; }
    public bool SuperSaiyan { get; }
    public byte KnockoutMask { get; }
    public EffectKaiokenGraphicsState? Kaioken { get; }
    public byte[] CopyFormattedValue() => (byte[])formattedValue.Clone();

    internal void Write(EffectVmMemory memory)
    {
        memory.WriteWord(0x14E0, VisualId);
        memory.WriteWord(0x4F, Clock4F);
        memory.WriteWord(0x51, Clock51);
        memory.WriteByte(0x14D3, Modifier);
        if (AttackSeed is { } attack) memory.WriteWord(0x2F, attack);
        if (DefenseSeed is { } defense) memory.WriteWord(0x31, defense);
        for (var index = 0; index < formattedValue.Length; index++)
            memory.WriteByte(0x1610 + index, formattedValue[index]);
        if (SuperSaiyan) memory.WriteByte(0x14D2, KnockoutMask);
        Kaioken?.SeedSelection(memory);
    }
}
