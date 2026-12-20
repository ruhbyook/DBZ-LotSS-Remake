namespace DbzLotss.RemakeCore.Content.Effects;

// Values are observed from the already-applied public boost. This object seeds
// graphics scratch and working-record display state without applying gameplay.
public sealed record EffectKaiokenGraphicsState(byte Factor, uint BasePower, uint BoostedPower, bool ActiveBefore = false)
{
    internal void SeedSelection(EffectVmMemory memory)
    {
        var active = (memory.ReadByte(0x14C2) & 1) == 0 ? 0x1400 : 0x1440;
        // OriginalBattleEntry and SelectionMessage.StartPowerBoost precede
        // Selection.Finish. Persistent roster records still own the old row.
        memory.WriteByte(0xC36, ActiveBefore ? 0x80 : 0);
        memory.WriteByte(0x1EF, Factor);
        memory.WriteWord(0,Factor);
        memory.WriteByte(2,0);
        new EffectBattleResultNumber(memory).FormatValue(Factor);
        memory.WriteWord(0x1EB, unchecked((int)BasePower));
        memory.WriteByte(0x1ED, unchecked((int)(BasePower >> 16)));
        memory.WriteWord(0x17EA, unchecked((int)BasePower));
        memory.WriteByte(0x17EC, unchecked((int)(BasePower >> 16)));
        memory.WriteWord(0x17ED, Factor);
        // Retain the source's private product/shift scratch. The displayed BP
        // itself is copied from the observed result of the existing boost.
        new EffectGraphicsArithmetic(memory).Multiply24By16();
        var carry = memory.ReadWord(0x17F1) & 1;
        memory.WriteWord(0x17F1, memory.ReadWord(0x17F1) >> 1);
        memory.WriteWord(0x17EF, (memory.ReadWord(0x17EF) >> 1) | carry << 15);
        memory.WriteWord(active + 7, unchecked((int)BoostedPower));
        memory.WriteByte(active + 9, unchecked((int)(BoostedPower >> 16)));
    }

    // Graphics-only effect52 application, after actors become ready.
    // Ki, BP, HP, progression and the actual party row stay caller-owned.
    public static EffectBattleGraphicsResidency ApplyObservedActivation(
        EffectBattleGraphicsResidency graphics, bool enemy)
    {
        ArgumentNullException.ThrowIfNull(graphics);
        var memory = graphics.CreateMemory();
        memory.WriteByte((enemy ? 0x1440 : 0x1400) + 1, 0x3A);
        memory.WriteByte(0xC36, 0x80);
        memory.WriteByte(0xB6, 3);
        memory.WriteWord(0x1527, 0);
        return new(memory.Bytes.Span, graphics.CreateVideo(), graphics.CopyScreens(), graphics.CopyTiles());
    }
}
