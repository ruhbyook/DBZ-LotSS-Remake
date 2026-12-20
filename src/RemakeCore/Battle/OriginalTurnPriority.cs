using DbzLotss.RemakeCore.Random;
using DbzLotss.RemakeCore.Battle.Events;

namespace DbzLotss.RemakeCore.Battle;

public sealed record OriginalPriorityResult(BattleActorRef? Actor, int PlayerCandidates,
    int AcceptedCandidates, int AcceptedOpponents, int RandomTieBreaks);

/// <summary>The combined $85:B20E scan, including its shared best tuple and player-count gate.</summary>
public static class OriginalTurnPriority
{
    public static OriginalPriorityResult Select(IReadOnlyList<BattleRecord> players,
        IReadOnlyList<BattleRecord> opponents, OriginalRandomState random)
    {
        ArgumentNullException.ThrowIfNull(players);
        ArgumentNullException.ThrowIfNull(opponents);
        ArgumentNullException.ThrowIfNull(random);
        if (players.Count > 9 || opponents.Count > 5)
            throw new ArgumentException("Original battle records have nine player and five enemy slots.");
        (byte Attack, byte Defense, byte Rage) best = (0, 0, 0);
        BattleActorRef? selected = null;
        var playerCandidates = 0;
        var accepted = 0;
        var acceptedOpponents = 0;
        var ties = 0;

        void Consider(BattleRecord record, BattleSide side, int index)
        {
            var tuple = (record.CardAttack, record.CardDefense, record.PriorityValue);
            var comparison = tuple.CompareTo(best);
            if (comparison < 0) return;
            if (comparison == 0)
            {
                ties++;
                if ((random.AdvanceAttack() & 0x40) == 0) return;
            }
            best = tuple;
            selected = new(side, index);
            accepted++;
            if (side == BattleSide.Opponent) acceptedOpponents++;
        }

        for (var i = 0; i < players.Count; i++)
        {
            var record = players[i];
            // BIT/BVC tests only bit 6, not the pair of presence/high-marker bits.
            if (!BattleRecordFlags.HasPresent(record.SlotFlags) || !record.ControlIsNegative) continue;
            playerCandidates++;
            if (record.Control >= 0xF0) continue;
            Consider(record, BattleSide.Player, i);
        }
        if (playerCandidates != 0)
        {
            for (var i = 0; i < opponents.Count; i++)
            {
                var record = opponents[i];
                if (!BattleRecordFlags.HasPresent(record.SlotFlags) || record.HasTerminalControl70) continue;
                Consider(record, BattleSide.Opponent, i);
            }
        }
        return new(selected, playerCandidates, accepted, acceptedOpponents, ties);
    }
}
