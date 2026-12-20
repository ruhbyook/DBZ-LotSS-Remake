namespace DbzLotss.RemakeCore.Battle.Power;

public sealed class CompactCardEntry
{
    public const byte ConsumedFlag = 0x80;
    public const byte RegeneratedFlag = 0x20;
    public const ushort RegeneratedCompanionWord = 0x05F8;

    public byte Flags { get; set; }

    public ushort CompanionWord { get; set; }

    public byte Attack { get; set; }

    public byte Defense { get; set; }

    public byte Mode { get; set; }

    public bool IsNegative => (Flags & ConsumedFlag) != 0;

    public CompactCardEntry Clone()
    {
        return new CompactCardEntry
        {
            Flags = Flags,
            CompanionWord = CompanionWord,
            Attack = Attack,
            Defense = Defense,
            Mode = Mode
        };
    }

    public void CopyFrom(CompactCardEntry source)
    {
        ArgumentNullException.ThrowIfNull(source);

        Flags = source.Flags;
        CompanionWord = source.CompanionWord;
        Attack = source.Attack;
        Defense = source.Defense;
        Mode = source.Mode;
    }
}

public enum CompactCardSelectionKind
{
    None,
    ModeFive,
    FavoriteStyle,
    GenericAttack,
    GenericDefense,
    GenericAttackFallback
}

public sealed class CompactCardGenerationResult
{
    public CompactCardGenerationResult(
        CompactCardEntry entry,
        ushort attackRng,
        ushort defenseRng)
    {
        Entry = entry ?? throw new ArgumentNullException(nameof(entry));
        AttackRng = attackRng;
        DefenseRng = defenseRng;
    }

    public CompactCardEntry Entry { get; }

    public ushort AttackRng { get; }

    public ushort DefenseRng { get; }
}

public sealed class CompactCardChoiceResult
{
    public CompactCardChoiceResult(
        CompactCardSelectionKind kind,
        int selectedIndex,
        ushort attackRng,
        ushort defenseRng)
    {
        Kind = kind;
        SelectedIndex = selectedIndex;
        AttackRng = attackRng;
        DefenseRng = defenseRng;
    }

    public CompactCardSelectionKind Kind { get; }

    public int SelectedIndex { get; }

    public bool Selected => Kind != CompactCardSelectionKind.None;

    public int SelectedOffset => SelectedIndex < 0 ? -1 : SelectedIndex * CompactCardManager.EntryStride;

    public ushort AttackRng { get; }

    public ushort DefenseRng { get; }
}

public sealed class CompactCardRefillControlResult
{
    public CompactCardRefillControlResult(
        byte refillMode,
        byte messageState,
        bool changed)
    {
        RefillMode = refillMode;
        MessageState = messageState;
        Changed = changed;
    }

    public byte RefillMode { get; }

    public byte MessageState { get; }

    public bool Changed { get; }
}
