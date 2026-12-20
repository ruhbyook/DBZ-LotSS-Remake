namespace DbzLotss.RemakeCore.Battle.Actions;

public sealed class ExtractedActionResolver : IActionResolver
{
    private static readonly byte[] RandomFallbackCandidates = { 0x39, 0x30, 0x23, 0x31, 0x32 };
    private readonly ActionResolverContext context;

    public ExtractedActionResolver(ActionResolverContext context)
    {
        this.context = context ?? throw new ArgumentNullException(nameof(context));
    }

    public byte ResolveAction(BattleSide side, BattleRecord record, ActionListEntry entry)
    {
        ArgumentNullException.ThrowIfNull(record);
        ArgumentNullException.ThrowIfNull(entry);

        var cardId = (byte)(record.CardId & 0x7F);
        return cardId switch
        {
            0x02 or 0x18 or 0x1F or 0x22 or 0x23 or 0x24 or 0x63 or 0x67 =>
                AcceptVariant(record, 0x39),
            0x04 or 0x10 or 0x11 or 0x4C or 0x4D or 0x4F => Accept(record, 0x02),
            0x05 => Accept(record, 0x40),
            0x06 => TargetLowByteHpBelow(side, 0x14) ? Accept(record, 0x0D) : NoAction,
            0x07 => TargetLowByteHpBelow(side, 0x32) ? Accept(record, 0x0D) : NoAction,
            0x08 => AcceptVariant(record, RandomBit() ? (byte)0x10 : (byte)0x3B),
            0x0A or 0x41 => OpponentRosterCount(side) >= context.OpponentRosterGateCount ? Accept(record, 0x12) : NoAction,
            0x0B or 0x44 or 0x47 => ActorAtOrBelowHpFraction(record, 10) ? Accept(record, 0x14) : NoAction,
            0x0D or 0x46 or 0x49 => !ActorAtOrBelowHpFraction(record, 10) ? Accept(record, 0x1B) : NoAction,
            0x0E => RandomBit() ? AcceptVariant(record, 0x39) : Accept(record, 0x1C),
            0x0F => ResolveKienzanOrOoazaru(side, record),
            0x12 or 0x15 or 0x19 or 0x1C or 0x20 or 0x34 => AcceptVariant(record, 0x38),
            0x13 => AcceptVariant(record, 0x3B),
            0x14 => Accept(record, 0x1C),
            0x16 => Accept(record, 0x1F),
            0x17 => Accept(record, 0x03),
            0x1A => Accept(record, 0x1A),
            0x21 => Accept(record, RandomBit() ? (byte)0x3F : (byte)0x1F),
            0x26 => Accept(record, RandomBit() ? (byte)0x23 : (byte)0x24),
            0x27 => Accept(record, RandomBit() ? (byte)0x1A : (byte)0x25),
            0x29 => Accept(record, RandomBit() ? (byte)0x02 : (byte)0x1C),
            0x2A => Accept(record, 0x0A),
            0x2C => Accept(record, 0x03),
            0x2D => Accept(record, 0x2A),
            0x2F => ResolveOncePerSlotPowerUp(side, record),
            0x31 or 0x62 => TargetAtOrBelowHalfHp(side) ? Accept(record, 0x2E) : NoAction,
            0x32 => TargetAtOrBelowHalfHp(side) ? Accept(record, 0x2F) : NoAction,
            0x33 => ResolveOncePerSlotPowerUp(side, record),
            0x38 => ResolveDoubleKienzanPowerUpOrFallback(side, record),
            0x39 => ResolveKaioken(side, record),
            0x3A => ResolveSpiritBomb(side, record),
            0x3C or 0x40 => ResolveKienzanOrOncePerSlotGalickGun(side, record),
            0x4A or 0x4B or 0x50 => ResolveStagedGalickGun(record),
            0x52 or 0x54 or 0x61 or 0x68 => AcceptVariant(record, RandomFallbackCandidates[context.Random.NextByte() & 0x03]),
            _ => NoAction
        };
    }

    public const byte NoAction = 0xFF;

    private byte ResolveKienzanOrOoazaru(BattleSide side, BattleRecord record)
    {
        if (AnyOwnRecordHasBit1(side))
        {
            return Accept(record, 0x13);
        }

        return record.CurrentKi < 0x32 ? Accept(record, 0x1E) : NoAction;
    }

    private byte ResolveOncePerSlotPowerUp(BattleSide side, BattleRecord record)
    {
        var mask = GetActorSlotMask(side, record);
        if ((context.SelectorState.PowerUpOnceMask & mask) != 0)
        {
            return NoAction;
        }

        context.SelectorState.PowerUpOnceMask |= mask;
        return TargetAtOrBelowHalfHp(side) ? Accept(record, 0x2C) : NoAction;
    }

    private byte ResolveDoubleKienzanPowerUpOrFallback(BattleSide side, BattleRecord record)
    {
        if (AnyOwnRecordHasBit1(side))
        {
            return Accept(record, 0x32);
        }

        if ((context.SelectorState.PowerUpOnceMask & 0x80) == 0 && context.CanUseFavoritePowerUp(record))
        {
            context.SelectorState.PowerUpOnceMask |= 0x80;
            return Accept(record, 0x2C);
        }

        return AcceptVariant(record, RandomFallbackCandidates[context.Random.NextByte() % RandomFallbackCandidates.Length]);
    }

    private byte ResolveKaioken(BattleSide side, BattleRecord record)
    {
        if (!AnyOpposingRecordHasGreaterBattlePower(side, record.EffectiveBattlePower))
        {
            return NoAction;
        }

        context.SelectorState.KaiokenState = 0x80;
        record.CardId = 0x3A;
        return Accept(record, 0x33);
    }

    private byte ResolveSpiritBomb(BattleSide side, BattleRecord record)
    {
        if ((context.SelectorState.SpiritBombState & 0x80) == 0)
        {
            // The original scans five physical enemy slots, including stale
            // dead/inactive records, and compares their raw 24-bit BP fields.
            var battlePower = record.BaseBattlePower & 0xFFFFFF;
            if (!GetOpposingRecords(side).Take(5).Any(target => (target.BaseBattlePower & 0xFFFFFF) > battlePower))
            {
                return NoAction;
            }

            context.SelectorState.SpiritBombState = 0x80;
            if (CanAfford(record, 0x35, extraCost: 0)) return 0x35;
        }
        else
        {
            var action = (byte)0x35;
            var odd = RandomBit();
            if (!odd || (context.SelectorState.SpiritBombState & 0x8F) >= 0x85)
            {
                context.SelectorState.SpiritBombState |= 0x40;
                if (odd) action = 0x36;
            }

            // Unlike the initial 16-bit affordability check, the charged
            // branch adds ten and compares Ki in the CPU's 8-bit mode.
            var cost = (Math.Max(0, context.GetActionKiCost(action)) + 10) & 0xFF;
            if ((record.CurrentKi & 0xFF) >= cost) return action;
        }
        context.SelectorState.SpiritBombState = 0;
        return NoAction;
    }

    private byte ResolveKienzanOrOncePerSlotGalickGun(BattleSide side, BattleRecord record)
    {
        if (AnyOwnRecordHasBit1(side))
        {
            return Accept(record, 0x13);
        }

        var mask = GetActorSlotMask(side, record);
        if (record.CurrentKi >= 0x3C || (context.SelectorState.GalickGunOnceMask & mask) != 0)
        {
            return NoAction;
        }

        context.SelectorState.GalickGunOnceMask |= mask;
        return Accept(record, 0x1D);
    }

    private byte ResolveStagedGalickGun(BattleRecord record)
    {
        if (TryStageGalickGunBit(record.CurrentKi, Math.Max(0, record.MaxKi) / 8, 0x80) ||
            TryStageGalickGunBit(record.CurrentKi, Math.Max(0, record.MaxKi) / 2, 0x40) ||
            TryStageGalickGunBit(record.CurrentHp & 0xFF, (Math.Max(0, record.MaxHp) & 0xFF) / 8, 0x20) ||
            TryStageGalickGunBit(record.CurrentHp & 0xFF, (Math.Max(0, record.MaxHp) & 0xFF) / 2, 0x10))
        {
            return Accept(record, 0x1D);
        }

        return NoAction;
    }

    private bool TryStageGalickGunBit(int value, int threshold, byte bit)
    {
        if (value >= threshold || (context.SelectorState.StagedGalickGunMask & bit) != 0)
        {
            return false;
        }

        context.SelectorState.StagedGalickGunMask |= bit;
        return true;
    }

    private byte AcceptVariant(BattleRecord record, byte selector)
    {
        var variant = ActionVariantExpander.Expand(selector, record.CardAttack, context.SelectorState.SpiritBombState);
        return Accept(record, variant.ActionId);
    }

    private byte Accept(BattleRecord record, byte actionId)
    {
        return CanAfford(record, actionId, extraCost: 0) ? actionId : NoAction;
    }

    private bool CanAfford(BattleRecord record, byte actionId, int extraCost)
    {
        return record.CurrentKi >= Math.Max(0, context.GetActionKiCost(actionId)) + extraCost;
    }

    private bool RandomBit()
    {
        return (context.Random.NextByte() & 1) != 0;
    }

    private bool TargetLowByteHpBelow(BattleSide side, int threshold)
    {
        var target = FindTarget(GetOpposingRecords(side));
        return target is not null && (target.CurrentHp & 0xFF) < threshold;
    }

    private bool TargetAtOrBelowHalfHp(BattleSide side)
    {
        var target = FindTarget(GetOpposingRecords(side));
        return target is not null && target.CurrentHp <= Math.Max(0, target.MaxHp) / 2;
    }

    private bool ActorAtOrBelowHpFraction(BattleRecord record, int divisor)
    {
        return record.CurrentHp <= Math.Max(0, record.MaxHp) / divisor;
    }

    private bool AnyOwnRecordHasBit1(BattleSide side)
    {
        return GetOwnRecords(side).Any(record => (record.SlotFlags & 0x02) != 0);
    }

    private bool AnyOpposingRecordHasGreaterBattlePower(BattleSide side, long battlePower)
    {
        return GetOpposingRecords(side).Any(record => record.CurrentHp > 0 && record.EffectiveBattlePower > battlePower);
    }

    private int OpponentRosterCount(BattleSide side)
    {
        return GetOpposingRecords(side).Count(record => record.CurrentHp > 0 || record.IsOpponentPriorityPresent || record.IsPlayerPriorityPresent);
    }

    private byte GetActorSlotMask(BattleSide side, BattleRecord record)
    {
        var records = GetOwnRecords(side);
        var index = records.IndexOf(record);
        if (index < 0)
        {
            index = 0;
        }

        return (byte)(1 << Math.Min(index, 7));
    }

    private List<BattleRecord> GetOwnRecords(BattleSide side)
    {
        if (context.BattleState is null)
        {
            return new List<BattleRecord>();
        }

        return side == BattleSide.Player ? context.BattleState.PlayerRecords : context.BattleState.OpponentRecords;
    }

    private List<BattleRecord> GetOpposingRecords(BattleSide side)
    {
        if (context.BattleState is null)
        {
            return new List<BattleRecord>();
        }

        return side == BattleSide.Player ? context.BattleState.OpponentRecords : context.BattleState.PlayerRecords;
    }

    private static BattleRecord? FindTarget(IEnumerable<BattleRecord> records)
    {
        return records.FirstOrDefault(BattleRecordFlags.IsLivingPresent) ??
            records.FirstOrDefault(record => record.CurrentHp > 0);
    }
}
