using DbzLotss.RemakeCore.Random;

namespace DbzLotss.RemakeCore.Battle;

public static class TurnPrioritySelector
{
    private const byte SpecialActionMarkerBit = 0x08;
    private const byte RandomTieBreakBit = 0x40;

    public static void MarkSpecialActionRecords(
        IReadOnlyList<BattleRecord> playerRecords,
        IReadOnlyList<BattleRecord> opponentRecords)
    {
        ArgumentNullException.ThrowIfNull(playerRecords);
        ArgumentNullException.ThrowIfNull(opponentRecords);

        foreach (var record in playerRecords)
        {
            if (record.IsPlayerPriorityPresent &&
                record.ControlIsNegative &&
                IsSpecialMarkerAction(record.ActionId))
            {
                record.Control |= SpecialActionMarkerBit;
            }
        }

        foreach (var record in opponentRecords)
        {
            if (!record.IsOpponentPriorityPresent || !record.ControlIsNegative)
            {
                continue;
            }

            if (IsSpecialMarkerAction(record.ActionId) ||
                (record.ActionId == 0x1A && record.CardId == 0x27))
            {
                record.Control |= SpecialActionMarkerBit;
            }
        }
    }

    public static bool IsSpecialMarkerAction(byte actionId)
    {
        return actionId is 0x12 or 0x1C or 0x22 or 0x23 or 0x27;
    }

    public static TurnPrioritySelection Select(
        BattleSide side,
        IReadOnlyList<BattleRecord> playerRecords,
        IReadOnlyList<BattleRecord> opponentRecords,
        IRandomSource random)
    {
        ArgumentNullException.ThrowIfNull(playerRecords);
        ArgumentNullException.ThrowIfNull(opponentRecords);
        ArgumentNullException.ThrowIfNull(random);

        return side == BattleSide.Player
            ? SelectFromPlayerRecords(playerRecords, random)
            : SelectFromOpponentRecords(opponentRecords, random);
    }

    private static TurnPrioritySelection SelectFromPlayerRecords(
        IReadOnlyList<BattleRecord> records,
        IRandomSource random)
    {
        var best = PriorityTuple.Zero;
        var selectedIndex = -1;
        var candidateCount = 0;
        var acceptedCount = 0;
        var usedRandomTieBreak = false;

        for (var index = 0; index < records.Count; index++)
        {
            var record = records[index];
            if (!record.IsPlayerPriorityPresent || !record.ControlIsNegative)
            {
                continue;
            }

            candidateCount++;

            if (record.HasStagedF0Marker)
            {
                continue;
            }

            if (ShouldReplaceBest(record, best, random, ref usedRandomTieBreak))
            {
                best = PriorityTuple.From(record);
                selectedIndex = index;
                acceptedCount++;
            }
        }

        return selectedIndex < 0
            ? TurnPrioritySelection.None(BattleSide.Player, candidateCount)
            : new TurnPrioritySelection(
                BattleSide.Player,
                selectedIndex,
                records[selectedIndex],
                candidateCount,
                acceptedCount,
                usedRandomTieBreak);
    }

    private static TurnPrioritySelection SelectFromOpponentRecords(
        IReadOnlyList<BattleRecord> records,
        IRandomSource random)
    {
        var best = PriorityTuple.Zero;
        var selectedIndex = -1;
        var candidateCount = 0;
        var acceptedCount = 0;
        var usedRandomTieBreak = false;

        for (var index = 0; index < records.Count; index++)
        {
            var record = records[index];
            if (!record.IsOpponentPriorityPresent || record.HasTerminalControl70)
            {
                continue;
            }

            candidateCount++;

            if (ShouldReplaceBest(record, best, random, ref usedRandomTieBreak))
            {
                best = PriorityTuple.From(record);
                selectedIndex = index;
                acceptedCount++;
            }
        }

        return selectedIndex < 0
            ? TurnPrioritySelection.None(BattleSide.Opponent, candidateCount)
            : new TurnPrioritySelection(
                BattleSide.Opponent,
                selectedIndex,
                records[selectedIndex],
                candidateCount,
                acceptedCount,
                usedRandomTieBreak);
    }

    private static bool ShouldReplaceBest(
        BattleRecord candidate,
        PriorityTuple best,
        IRandomSource random,
        ref bool usedRandomTieBreak)
    {
        var tuple = PriorityTuple.From(candidate);
        var comparison = tuple.CompareTo(best);
        if (comparison > 0)
        {
            return true;
        }

        if (comparison < 0)
        {
            return false;
        }

        usedRandomTieBreak = true;
        return (random.NextByte() & RandomTieBreakBit) != 0;
    }

    private readonly record struct PriorityTuple(byte CardAttack, byte CardDefense, byte PriorityValue)
        : IComparable<PriorityTuple>
    {
        public static PriorityTuple Zero { get; } = new(0, 0, 0);

        public static PriorityTuple From(BattleRecord record)
        {
            return new PriorityTuple(record.CardAttack, record.CardDefense, record.PriorityValue);
        }

        public int CompareTo(PriorityTuple other)
        {
            var attack = CardAttack.CompareTo(other.CardAttack);
            if (attack != 0)
            {
                return attack;
            }

            var defense = CardDefense.CompareTo(other.CardDefense);
            if (defense != 0)
            {
                return defense;
            }

            return PriorityValue.CompareTo(other.PriorityValue);
        }
    }
}
