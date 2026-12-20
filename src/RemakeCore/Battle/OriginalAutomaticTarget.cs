using DbzLotss.RemakeCore.Random;

namespace DbzLotss.RemakeCore.Battle;

public readonly record struct OriginalAutomaticTargetResult(int PreferredIndex, byte Policy, byte? ActionOverride, int RandomAdvances);

/// <summary>Original $85:B2B9 policy dispatch, before the final forward target-validation scan.</summary>
public static class OriginalAutomaticTarget
{
    public static OriginalAutomaticTargetResult Select(byte packedPolicy, BattleSide actorSide, BattleRecord actor,
        IReadOnlyList<BattleRecord> targets, IReadOnlyList<byte> weightedThresholds, IReadOnlyList<byte> cardAttributes,
        OriginalRandomState random)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(targets);
        ArgumentNullException.ThrowIfNull(weightedThresholds);
        ArgumentNullException.ThrowIfNull(cardAttributes);
        ArgumentNullException.ThrowIfNull(random);
        var capacity = actorSide switch
        {
            BattleSide.Player => 5,
            BattleSide.Opponent => 9,
            _ => throw new ArgumentOutOfRangeException(nameof(actorSide))
        };
        if (targets.Count > capacity || cardAttributes.Count < 128)
            throw new ArgumentException("Invalid original target tables.");
        var eligible = Enumerable.Range(0, targets.Count).Where(index =>
            BattleRecordFlags.HasPresent(targets[index].SlotFlags) &&
            (actorSide == BattleSide.Player || targets[index].ControlIsNegative)).ToArray();
        if (eligible.Length == 0) throw new InvalidOperationException("Automatic targeting requires an eligible opposing slot.");
        var staged = OriginalRandomState.Restore(random.Snapshot());
        var policy = (byte)(((staged.AdvanceAttack() & 0x40) != 0 ? packedPolicy >> 4 : packedPolicy) & 15);
        var advances = 1;
        byte? actionOverride = null;
        int index;
        int RandomTarget()
        {
            advances++;
            return eligible[staged.AdvanceAttack() % eligible.Length];
        }
        int Extreme(bool minimum, bool battlePower, long initial, int initialIndex)
        {
            var best = initial;
            var result = initialIndex;
            foreach (var candidate in eligible)
            {
                var record = targets[candidate];
                // The level/HP policy reads the word at +$02, not HP at +$03.
                var value = battlePower ? record.BaseBattlePower & 0xFFFFFF : record.Level | ((record.CurrentHp & 255) << 8);
                if (minimum ? value >= best : value <= best) continue;
                best = value;
                result = candidate;
            }
            return result;
        }
        switch (policy)
        {
            case 0 or 1 or 3 or 6:
                index = RandomTarget();
                break;
            case 2:
                advances++;
                var roll = staged.AdvanceAttack() & 31;
                var row = (eligible.Length - 1) * 8;
                var ordinal = 0;
                while (row + ordinal < weightedThresholds.Count && roll >= weightedThresholds[row + ordinal]) ordinal++;
                if (row + ordinal >= weightedThresholds.Count || ordinal >= eligible.Length)
                    throw new InvalidDataException("Weighted target table selected outside the eligible roster.");
                index = eligible[ordinal];
                break;
            case 4:
                index = Extreme(false, false, 0, 0);
                break;
            case 7:
                index = Extreme(true, false, 0xFFFF, 0);
                break;
            case 5:
                index = Extreme(false, true, 0, 0);
                break;
            case 8:
                index = Extreme(true, true, 0xFFFFFF, 0);
                break;
            case 9 or 10:
                index = 0;
                if (actorSide == BattleSide.Player) { index = RandomTarget(); break; }
                var preferredClass = policy == 9 ? 0 : 9;
                var match = eligible.FirstOrDefault(candidate =>
                {
                    var attribute = cardAttributes[targets[candidate].CardId & 127];
                    return (attribute & 127) == preferredClass;
                }, -1);
                // A normal class-9 match jumps straight to random fallback, not to the next slot.
                if (match >= 0 && preferredClass == 9 && (cardAttributes[targets[match].CardId & 127] & 128) == 0) match = -1;
                index = match >= 0 ? match : RandomTarget();
                break;
            case 11:
                index = 0;
                if (actorSide == BattleSide.Opponent)
                {
                    if (actor.ActionId != 0x2E) { index = RandomTarget(); break; }
                    if (actor.CardAttack == 9) break;
                    index = Extreme(false, true, actor.BaseBattlePower & 0xFFFFFF, -1);
                    if (index >= 0) break;
                }
                actionOverride = actor.Mode != 5 ? (byte)0 : actor.CardAttack < 4 ? (byte)2 : actor.CardAttack < 7 ? (byte)3 : (byte)0x0A;
                index = RandomTarget();
                break;
            default:
                throw new InvalidDataException($"Unknown original target policy {policy}.");
        }
        random.RestoreSnapshot(staged.Snapshot());
        return new(index, policy, actionOverride, advances);
    }
}
