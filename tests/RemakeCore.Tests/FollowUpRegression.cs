using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;

internal static class FollowUpRegression
{
    public static void Gate()
    {
        var actor = new BattleRecord { CardId = 0, Level = 1, PriorityValue = 1, CardAttack = 5, ActionMetadata = 16 };
        var target = new BattleRecord { Level = 1, PriorityValue = 1 };
        var hit = new BattleResultState(3, 4, 42);
        FollowUpGateResult Run(byte roll = 0xA2, byte effect = 3, byte mode = 0, byte flow = 0x40,
            byte staged = 0, byte flag27 = 0, byte flag28 = 0, BattleResultState? prior = null) =>
            PhysicalFollowUpGate.Evaluate(actor, target, prior ?? hit, effect, roll, mode, flow, staged, flag27, flag28);
        var success = Run();
        Equal(1, success.Count);
        Equal(8, success.ModeFlags);
        Equal(0, success.FlowFlags);
        Equal(0, Run(roll: 6).Count); // Chance = 6; comparison is strictly less.
        Equal(1, Run(roll: 5).Count);
        Equal(0, Run(staged: 2).Count);
        Equal(0, Run(flow: 8).Count);
        Equal(0, Run(mode: 2).Count);
        Equal(0, Run(effect: 0x48).Count);
        actor.CardId = 0x10;
        Equal(0, Run().Count);
        Equal(0, Run(effect: 0x51).Count); // Forced roll still needs the normal-form predicate.
        actor.CardId = 0;
        Equal(1, Run(effect: 0x51, roll: 255).Count);
        Equal(0, Run(flag28: 0x80, prior: new(1, 0, 0)).Count);
        Equal(1, Run(flag28: 0x80, prior: new(0, 0, 0)).Count);
        Equal(0, Run(flag27: 0x20).Count);
        actor.CardId = 0x10;
        actor.ActionMetadata = 255;
        var fallback = Run(flag27: 0x20, prior: new(0, 0, 0));
        Equal(2, fallback.Count);
        Equal(0, fallback.ModeFlags);
        Equal(0x40, fallback.FlowFlags);
        actor.CardId = 0;
        actor.Level = 250;
        actor.PriorityValue = 0;
        actor.CardAttack = 8;
        // 10+250 wraps to 4; subtracting 10 wraps to 250 before the second SEC.
        Equal(1, Run(roll: 23).Count);
        Equal(0, Run(roll: 24).Count);
        Equal(1, Run(effect: 0x2F, roll: 24).Count);
    }

    public static void RepeatTarget()
    {
        var state = new RepeatedTargetState(0xFF, 0, 0);
        state = state.Select(0, 0x20, 0);
        Equal(1, state.Count);
        state = state.Select(8, 0x40, 0); // Changing source does not reset the same target/side.
        Equal(2, state.Count);
        state = state.Select(0, 0x40, 0x20);
        Equal(1, state.Count);
        state = state.Select(1, 0x20, 0x20);
        Equal(1, state.Count);
        Equal(1, state.Side);
        state = state with { Count = 255 };
        Equal(0, state.Select(9, 0x20, 0).Count);
    }

    private static void Equal(long expected, long actual)
    {
        if (expected != actual) throw new InvalidOperationException($"Expected {expected}, actual {actual}.");
    }
}
