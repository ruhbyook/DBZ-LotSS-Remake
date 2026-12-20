using DbzLotss.RemakeCore.Battle;

namespace DbzLotss.RemakeCore.Battle.Power;

public static class CompactCardManager
{
    public const int EntryCount = 5;
    public const int EntryStride = 6;
    public const byte RefillModeRegenerate = 0x80;
    public const byte RefillModeClear = 0x00;
    public const byte RefillModeMessageGate = 0x16;
    public const byte RefillModeClearDefaultMessage = 0x11;
    public const byte RefillModeClearScriptedMessage = 0x17;
    public const byte RefillModeClearNegativeStoryMessage = 0x19;
    public const byte RefillModeClearStoryBit6Message = 0x1D;

    public static readonly IReadOnlyList<byte> DefaultCompactValueProfile =
        new byte[]
        {
            1, 1, 1,
            2, 2, 2, 2,
            3, 3, 3, 3,
            4, 4, 4, 4, 4,
            5, 5, 5, 5, 5,
            6, 6, 6, 6,
            7, 7, 7, 7,
            8, 8, 8
        };

    public static bool IsRefillModeNegative(byte refillMode) => (refillMode & 0x80) != 0;

    public static CompactCardGenerationResult GenerateEntry(
        IReadOnlyList<byte> valueProfile,
        ushort attackRng,
        ushort defenseRng,
        byte styleSeed = 0)
    {
        var profile = ValidateProfile(valueProfile);

        attackRng = CardSetupGenerator.AdvanceRng(attackRng);
        var attack = profile[LowByte(attackRng) & 0x1F];

        defenseRng = CardSetupGenerator.AdvanceRng(defenseRng);
        var defense = profile[LowByte(defenseRng) & 0x1F];

        byte mode;
        do
        {
            // $01:C278: SBC $2F retains the carry from the RNG updater's final ADC #$0011.
            var carry = ((attackRng * 5) & 0xFFFF) + 17 > 0xFFFF;
            attackRng = CardSetupGenerator.AdvanceRng(attackRng);
            mode = (byte)((styleSeed - LowByte(attackRng) - (carry ? 0 : 1)) & 7);
        } while (mode == 7);

        return new CompactCardGenerationResult(
            new CompactCardEntry
            {
                Attack = attack,
                Defense = defense,
                Mode = mode
            },
            attackRng,
            defenseRng);
    }

    public static CompactCardChoiceResult RefillAll(
        IList<CompactCardEntry> entries,
        IReadOnlyList<byte> valueProfile,
        ushort attackRng,
        ushort defenseRng,
        byte styleSeed = 0)
    {
        ValidateMutableEntries(entries);

        for (var i = 0; i < EntryCount; i++)
        {
            var generated = GenerateEntry(valueProfile, attackRng, defenseRng, styleSeed);
            entries[i].CopyFrom(generated.Entry);
            attackRng = generated.AttackRng;
            defenseRng = generated.DefenseRng;
        }

        return new CompactCardChoiceResult(CompactCardSelectionKind.None, -1, attackRng, defenseRng);
    }

    public static CompactCardChoiceResult CompactConsumedEntry(
        IList<CompactCardEntry> entries,
        int consumedIndex,
        byte refillMode,
        IReadOnlyList<byte> valueProfile,
        ushort attackRng,
        ushort defenseRng,
        byte styleSeed = 0)
    {
        ValidateMutableEntries(entries);
        ValidateIndex(consumedIndex);

        entries[consumedIndex].Flags |= CompactCardEntry.ConsumedFlag;

        if (IsRefillModeNegative(refillMode))
        {
            for (var i = 0; i < EntryCount; i++)
            {
                if (!entries[i].IsNegative)
                {
                    continue;
                }

                var generated = GenerateEntry(valueProfile, attackRng, defenseRng, styleSeed);
                entries[i].CopyFrom(generated.Entry);
                entries[i].Flags = CompactCardEntry.RegeneratedFlag;
                entries[i].CompanionWord = CompactCardEntry.RegeneratedCompanionWord;
                attackRng = generated.AttackRng;
                defenseRng = generated.DefenseRng;
            }

            return new CompactCardChoiceResult(CompactCardSelectionKind.None, -1, attackRng, defenseRng);
        }

        for (var i = 0; i < EntryCount; i++)
        {
            if (!entries[i].IsNegative)
            {
                continue;
            }

            if (i == EntryCount - 1)
            {
                MarkNegativeSentinel(entries[i]);
                continue;
            }

            entries[i].CopyFrom(entries[i + 1]);
            MarkNegativeSentinel(entries[i + 1]);
        }

        return new CompactCardChoiceResult(CompactCardSelectionKind.None, -1, attackRng, defenseRng);
    }

    public static void CopyLongRecordToCompactEntry(
        BattleRecord source,
        CompactCardEntry destination,
        ushort companionWord = 0)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);

        destination.Flags = 0;
        destination.CompanionWord = companionWord;
        destination.Attack = source.CardAttack;
        destination.Defense = source.CardDefense;
        destination.Mode = source.Mode;
    }

    public static void InstallCompactEntryIntoActiveRecord(
        CompactCardEntry source,
        BattleRecord destination)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(destination);

        destination.CardAttack = source.Attack;
        destination.CardDefense = source.Defense;
        destination.Mode = source.Mode;
        destination.Control = CompactCardEntry.ConsumedFlag;
        destination.ActionId = 0;
        source.Flags = CompactCardEntry.ConsumedFlag;
    }

    public static CompactCardChoiceResult ChooseForLongRecord(
        IList<CompactCardEntry> entries,
        BattleRecord record,
        byte refillMode,
        IReadOnlyList<byte> valueProfile,
        ushort attackRng,
        ushort defenseRng,
        byte styleSeed = 0)
    {
        ValidateMutableEntries(entries);
        ArgumentNullException.ThrowIfNull(record);

        var selectedIndex = FindHighestAttack(entries, mode: 5);
        var kind = CompactCardSelectionKind.None;
        var installed = false;

        if (selectedIndex >= 0)
        {
            InstallAttackMode(entries[selectedIndex], record);
            kind = CompactCardSelectionKind.ModeFive;
            installed = true;
        }

        if (record.ActionId == 0)
        {
            var favoriteIndex = FindHighestAttack(entries, mode: record.FavoriteCardStyle);
            if (favoriteIndex >= 0)
            {
                selectedIndex = favoriteIndex;
                InstallAttackMode(entries[selectedIndex], record);
                if (entries[selectedIndex].Mode == record.FavoriteCardStyle)
                {
                    record.Control |= TurnControl.OptionalSetupBit;
                }

                kind = CompactCardSelectionKind.FavoriteStyle;
                installed = true;
            }
        }

        if (!installed || record.ActionId == 0 && kind == CompactCardSelectionKind.ModeFive)
        {
            var generic = FindGenericFallback(entries);
            if (generic.Index < 0)
            {
                return new CompactCardChoiceResult(CompactCardSelectionKind.None, -1, attackRng, defenseRng);
            }

            selectedIndex = generic.Index;
            InstallAttackMode(entries[selectedIndex], record);
            kind = generic.Kind;
        }

        var compacted = CompactConsumedEntry(entries, selectedIndex, refillMode, valueProfile, attackRng, defenseRng, styleSeed);
        return new CompactCardChoiceResult(kind, selectedIndex, compacted.AttackRng, compacted.DefenseRng);
    }

    public static bool HasAvailableNonModeFive(IReadOnlyList<CompactCardEntry> entries)
    {
        ValidateEntries(entries);

        for (var i = EntryCount - 1; i >= 0; i--)
        {
            if (!entries[i].IsNegative && entries[i].Mode != 5)
            {
                return true;
            }
        }

        return false;
    }

    public static byte ApplyNegativeRefillMessageGate(byte refillMode, byte currentMessage)
    {
        return IsRefillModeNegative(refillMode) ? RefillModeMessageGate : currentMessage;
    }

    public static CompactCardRefillControlResult ApplyFirstEntryDepletionGate(
        IReadOnlyList<CompactCardEntry> entries,
        byte refillMode,
        byte messageState)
    {
        ValidateEntries(entries);

        return entries[0].IsNegative
            ? new CompactCardRefillControlResult(RefillModeRegenerate, RefillModeMessageGate, changed: true)
            : new CompactCardRefillControlResult(refillMode, messageState, changed: false);
    }

    public static CompactCardRefillControlResult ClearNegativeRefillModeAndSelectMessage(
        byte refillMode,
        byte state01D6,
        byte state0C42,
        byte currentMessage)
    {
        if (!IsRefillModeNegative(refillMode))
        {
            return new CompactCardRefillControlResult(refillMode, currentMessage, changed: false);
        }

        return new CompactCardRefillControlResult(
            RefillModeClear,
            SelectRefillModeClearMessage(state01D6, state0C42),
            changed: true);
    }

    private static byte SelectRefillModeClearMessage(byte state01D6, byte state0C42)
    {
        if ((state01D6 & 0x80) != 0)
        {
            return RefillModeClearNegativeStoryMessage;
        }

        if ((state01D6 & 0x40) != 0)
        {
            return RefillModeClearStoryBit6Message;
        }

        if (state0C42 != 0 && (state0C42 & 0x60) != 0x60)
        {
            return RefillModeClearScriptedMessage;
        }

        return RefillModeClearDefaultMessage;
    }

    private static void InstallAttackMode(CompactCardEntry source, BattleRecord destination)
    {
        destination.CardAttack = source.Attack;
        destination.CardDefense = source.Defense;
        destination.Mode = source.Mode;
        if (source.Mode != 5)
        {
            destination.ActionId = 0;
        }

        destination.Control |= CompactCardEntry.ConsumedFlag;
    }

    private static int FindHighestAttack(IList<CompactCardEntry> entries, byte mode)
    {
        var selectedIndex = -1;
        var bestAttack = -1;
        for (var i = 0; i < EntryCount; i++)
        {
            var entry = entries[i];
            if (entry.IsNegative || entry.Mode != mode || entry.Attack < bestAttack)
            {
                continue;
            }

            selectedIndex = i;
            bestAttack = entry.Attack;
        }

        return selectedIndex;
    }

    private static (int Index, CompactCardSelectionKind Kind) FindGenericFallback(
        IList<CompactCardEntry> entries)
    {
        var bestAttack = -1;
        var bestAttackIndex = -1;
        var bestDefense = -1;
        var bestDefenseIndex = -1;

        for (var i = 0; i < EntryCount; i++)
        {
            var entry = entries[i];
            if (entry.IsNegative)
            {
                continue;
            }

            if (entry.Attack >= bestAttack)
            {
                bestAttack = entry.Attack;
                bestAttackIndex = i;
            }

            if (entry.Defense >= bestDefense)
            {
                bestDefense = entry.Defense;
                bestDefenseIndex = i;
            }
        }

        if (bestAttackIndex < 0)
        {
            return (-1, CompactCardSelectionKind.None);
        }

        if (bestAttack >= 4)
        {
            return (bestAttackIndex, CompactCardSelectionKind.GenericAttack);
        }

        return bestDefense >= 4
            ? (bestDefenseIndex, CompactCardSelectionKind.GenericDefense)
            : (bestAttackIndex, CompactCardSelectionKind.GenericAttackFallback);
    }

    private static IReadOnlyList<byte> ValidateProfile(IReadOnlyList<byte> valueProfile)
    {
        ArgumentNullException.ThrowIfNull(valueProfile);
        if (valueProfile.Count < 32)
        {
            throw new ArgumentException("Compact card value profile must contain at least 32 entries.", nameof(valueProfile));
        }

        return valueProfile;
    }

    private static void ValidateEntries(IReadOnlyList<CompactCardEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        if (entries.Count < EntryCount)
        {
            throw new ArgumentException("Compact card entry list must contain at least five entries.", nameof(entries));
        }
    }

    private static void ValidateMutableEntries(IList<CompactCardEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);
        if (entries.Count < EntryCount)
        {
            throw new ArgumentException("Compact card entry list must contain at least five entries.", nameof(entries));
        }
    }

    private static void ValidateIndex(int index)
    {
        if (index < 0 || index >= EntryCount)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }
    }

    private static void MarkNegativeSentinel(CompactCardEntry entry)
    {
        entry.Flags = CompactCardEntry.ConsumedFlag;
        entry.CompanionWord = 0;
        entry.Attack = 0;
        entry.Defense = 0;
        entry.Mode = 0;
    }

    private static byte LowByte(ushort value) => (byte)(value & 0xFF);
}
