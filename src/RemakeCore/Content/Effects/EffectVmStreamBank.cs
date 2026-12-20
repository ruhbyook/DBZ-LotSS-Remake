namespace DbzLotss.RemakeCore.Content.Effects;

public sealed class EffectVmStreamBank
{
    public const int OriginalEffectEntryCount = 125;
    public const int OriginalActivePointerTableOffset = 0x8000;
    public const int OriginalOpposingPointerTableOffset = 0x80FA;
    public const int OriginalSpecialStream1Offset = 0x81F7;
    public const int OriginalSpecialStream2Offset = 0x821D;
    public const int OriginalSpecialStream3Offset = 0x8240;

    private readonly ReadOnlyMemory<byte> bank;

    public EffectVmStreamBank(
        ReadOnlyMemory<byte> bank,
        int activePointerTableOffset = OriginalActivePointerTableOffset,
        int opposingPointerTableOffset = OriginalOpposingPointerTableOffset,
        int effectEntryCount = OriginalEffectEntryCount)
    {
        if (activePointerTableOffset < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(activePointerTableOffset), activePointerTableOffset, "Pointer-table offset must be non-negative.");
        }

        if (opposingPointerTableOffset < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(opposingPointerTableOffset), opposingPointerTableOffset, "Pointer-table offset must be non-negative.");
        }

        if (effectEntryCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(effectEntryCount), effectEntryCount, "Effect entry count must be positive.");
        }

        this.bank = bank;
        ActivePointerTableOffset = activePointerTableOffset;
        OpposingPointerTableOffset = opposingPointerTableOffset;
        EffectEntryCount = effectEntryCount;
    }

    public int ActivePointerTableOffset { get; }

    public int OpposingPointerTableOffset { get; }

    public int EffectEntryCount { get; }
    internal ReadOnlyMemory<byte> Bank => bank;

    public EffectVmResolvedStream Resolve(
        EffectVmControlState state,
        bool currentActorIsActiveSlot,
        bool allowSpecialStream)
    {
        ArgumentNullException.ThrowIfNull(state);

        if (allowSpecialStream &&
            TryResolveSpecialStream(state.CurrentActorStreamSubstate33, out var specialBaseOffset, out var specialKind))
        {
            return CreateResolvedStream(state, specialBaseOffset, specialKind);
        }

        var effectId = state.CurrentEffectIdB7 & 0xFF;
        if (effectId >= EffectEntryCount)
        {
            throw new ArgumentOutOfRangeException(nameof(state), effectId, "Effect id is outside the configured effect stream pointer table.");
        }

        var tableOffset = currentActorIsActiveSlot ? ActivePointerTableOffset : OpposingPointerTableOffset;
        var pointerOffset = tableOffset + (effectId * 2);
        EnsureRange(pointerOffset, 2, "effect stream pointer table entry");
        var baseOffset = ReadWord(pointerOffset);
        var kind = currentActorIsActiveSlot
            ? EffectVmResolvedStreamKind.ActivePointerTable
            : EffectVmResolvedStreamKind.OpposingPointerTable;
        return CreateResolvedStream(state, baseOffset, kind);
    }

    private EffectVmResolvedStream CreateResolvedStream(
        EffectVmControlState state,
        int baseOffset,
        EffectVmResolvedStreamKind kind)
    {
        EnsureRange(baseOffset, 0, "effect stream base");
        var cursor = state.CurrentActorStreamCursor3536;
        if (cursor is < 0 or > 0xFFFF)
        {
            throw new ArgumentOutOfRangeException(nameof(state), cursor, "Effect stream cursor must be an unsigned 16-bit offset.");
        }

        return new EffectVmResolvedStream(
            bank.Slice(baseOffset),
            baseOffset,
            cursor,
            kind);
    }

    private static bool TryResolveSpecialStream(
        int substate,
        out int baseOffset,
        out EffectVmResolvedStreamKind kind)
    {
        switch (substate & 0xFF)
        {
            case 0x01:
                baseOffset = OriginalSpecialStream1Offset;
                kind = EffectVmResolvedStreamKind.SpecialStream1;
                return true;
            case 0x02:
                baseOffset = OriginalSpecialStream2Offset;
                kind = EffectVmResolvedStreamKind.SpecialStream2;
                return true;
            case 0x03:
                baseOffset = OriginalSpecialStream3Offset;
                kind = EffectVmResolvedStreamKind.SpecialStream3;
                return true;
            default:
                baseOffset = 0;
                kind = EffectVmResolvedStreamKind.DirectSpan;
                return false;
        }
    }

    private int ReadWord(int offset)
    {
        var span = bank.Span;
        return span[offset] | (span[offset + 1] << 8);
    }

    private void EnsureRange(int offset, int length, string label)
    {
        if (offset < 0 || length < 0 || offset > bank.Length - length)
        {
            throw new ArgumentOutOfRangeException(nameof(offset), offset, $"The {label} is outside the effect VM stream bank.");
        }
    }
}

public sealed class EffectVmResolvedStream
{
    public EffectVmResolvedStream(
        ReadOnlyMemory<byte> stream,
        int baseOffset,
        int cursor,
        EffectVmResolvedStreamKind kind)
    {
        Stream = stream;
        BaseOffset = baseOffset;
        Cursor = cursor;
        Kind = kind;
    }

    public ReadOnlyMemory<byte> Stream { get; }

    public int BaseOffset { get; }

    public int Cursor { get; }

    public int AbsoluteCursor => (BaseOffset + Cursor) & 0xFFFF;

    public EffectVmResolvedStreamKind Kind { get; }
}

public enum EffectVmResolvedStreamKind
{
    DirectSpan,
    ActivePointerTable,
    OpposingPointerTable,
    SpecialStream1,
    SpecialStream2,
    SpecialStream3
}
