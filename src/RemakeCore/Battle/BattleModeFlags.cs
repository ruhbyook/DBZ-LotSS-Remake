namespace DbzLotss.RemakeCore.Battle;

public static class BattleModeFlags
{
    public const int FirstExchangeSlotPointer = 0x1400;
    public const int SecondExchangeSlotPointer = 0x1440;

    public const byte ActiveSideSelector = 0x01;
    public const byte AlternateFormulaSource = 0x02;
    public const byte UnknownShortCircuit04 = 0x04;
    public const byte PointerBackedAttackScale = 0x08;
    public const int SpecialDefenseScaleFlowFlag = 0x40;

    public static bool UsesAlternateFormulaSource(int flags)
    {
        return (flags & AlternateFormulaSource) != 0;
    }

    public static bool UsesPointerBackedAttackScale(int flags)
    {
        return (flags & PointerBackedAttackScale) != 0;
    }

    public static byte ResolveAttackCardValue(BattleRecord activeSlot, int flags)
    {
        ArgumentNullException.ThrowIfNull(activeSlot);

        return UsesAlternateFormulaSource(flags)
            ? activeSlot.CardDefense
            : activeSlot.CardAttack;
    }

    public static int ResolveAttackScaleSource(BattleRecord activeSlot, int flags)
    {
        ArgumentNullException.ThrowIfNull(activeSlot);

        return UsesAlternateFormulaSource(flags) || UsesPointerBackedAttackScale(flags)
            ? activeSlot.CardLinkedActionScale
            : activeSlot.ActionScale;
    }

    public static int NormalizeAfterSideFlipRequest(int flags)
    {
        var normalized = flags & 0xFF;
        if (UsesAlternateFormulaSource(normalized))
        {
            normalized ^= ActiveSideSelector;
        }

        return normalized & ActiveSideSelector;
    }

    public static int ToggleResponseSideAndSource(int flags)
    {
        return (flags ^ (ActiveSideSelector | AlternateFormulaSource)) & 0xFF;
    }

    public static int SelectActiveExchangeSlotPointer(int flags)
    {
        return (flags & ActiveSideSelector) == 0
            ? FirstExchangeSlotPointer
            : SecondExchangeSlotPointer;
    }

    public static int SelectOpposingExchangeSlotPointer(int flags)
    {
        return (flags & ActiveSideSelector) == 0
            ? SecondExchangeSlotPointer
            : FirstExchangeSlotPointer;
    }

    public static bool IsActiveExchangeSlotPointer(int slotPointer, int flags)
    {
        return slotPointer == SelectActiveExchangeSlotPointer(flags);
    }

    public static int MarkPointerBackedAttackScale(int flags)
    {
        return (flags | PointerBackedAttackScale) & 0xFF;
    }

    public static int ClearSpecialDefenseScaleFlowFlag(int battleFlowFlags)
    {
        return battleFlowFlags & ~SpecialDefenseScaleFlowFlag & 0xFF;
    }
}
