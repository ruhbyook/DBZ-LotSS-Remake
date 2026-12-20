using DbzLotss.RemakeCore.Battle.Power;

namespace DbzLotss.RemakeCore.Battle;

public readonly record struct TurnProgressResult(byte PreviousControl, byte CurrentControl, byte Delta)
{
    public bool NeedsCardRefresh => !TurnControl.IsTerminal70(CurrentControl);
}

/// <summary>The ordinary $85:9F07 progress choice and $85:A02A saturating update.</summary>
public static class TurnProgression
{
    public static byte ResolveDelta(BattleRecord actor, bool actorIsSlot1400, byte flowFlags,
        byte card9State, byte card15State, byte randomLatch, byte profile,
        IReadOnlyList<byte> deltaTable, byte initialDelta = 0x70)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(deltaTable);
        if (actor.HasStatusSkip || (flowFlags & 0x0D) != 0) return initialDelta;
        if (actorIsSlot1400)
        {
            var cardClass = CardBattlePower.GetOriginalCardClass(actor.CardId);
            if (cardClass == 15) return card15State == 0x81 ? initialDelta : (byte)0x40;
            if (cardClass == 9 && (card9State & 0x10) != 0 && (card9State & 3) != 0) return 0x30;
        }
        var index = profile * 4 + (randomLatch & 3);
        if (index >= deltaTable.Count) throw new ArgumentException("Turn profile is outside the delta table.", nameof(profile));
        return deltaTable[index];
    }

    public static TurnProgressResult Apply(BattleRecord actor, byte delta)
    {
        ArgumentNullException.ThrowIfNull(actor);
        var previous = actor.Control;
        actor.Control = TurnControl.AddSaturating70(previous, delta);
        return new(previous, actor.Control, delta);
    }
}
