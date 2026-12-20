namespace DbzLotss.RemakeCore.Battle.Damage;

/// <summary>The selected-action result accumulator at $85:B5E3, before the formula and effect prepass.</summary>
public static class BattleResultAccumulator
{
    public static int Calculate(BattleRecord actor, BattleRecord target,
        long actorEffectiveBp, long targetEffectiveBp, byte accuracy,
        byte randomLatch, byte modeFlags, byte stagedMode, byte repeatCounter)
    {
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(target);
        // BEQ at $B5EA enters the same increment-and-return tail as a stopped target.
        if (stagedMode == 2 || (target.StatusCounter & 0x80) != 0) return 1;

        var adjustedTargetAttack = DamageFormula.GetAdjustedDefenseCardValue(target.CardAttack, repeatCounter);
        var count = (modeFlags & 4) != 0 || DamageFormula.NormalizeCardValue(actor.CardAttack) >= adjustedTargetAttack ? 1 : 0;
        // BRA at $B600 skips both comparisons when the fixed-point mode bit is set.
        if ((modeFlags & 4) == 0 && actorEffectiveBp >= targetEffectiveBp) count++;
        // The 8-bit subtraction wraps; CMP replaces its carry before the branch.
        count += accuracy == 0xFF ? 2 : unchecked((byte)(accuracy - target.PriorityValue)) >= (randomLatch & 15) ? 1 : 0;
        return count >= 2 ? count : 0;
    }
}
