namespace DbzLotss.RemakeCore.Battle.Damage;

public static class DamageFormula
{
    public static DamageFormulaResult Calculate(DamageFormulaInput input)
    {
        ArgumentNullException.ThrowIfNull(input);

        var attackerBp = Math.Max(0, input.AttackerEffectiveBattlePower) & 0xFFFFFF;
        var defenderBp = Math.Max(0, input.DefenderEffectiveBattlePower) & 0xFFFFFF;

        var attackCard = (NormalizeCardValue(input.AttackCardValue) + 4) & 255;
        var attackScale = ResolveAttackScale(
            input.AttackScale,
            input.AttackScaleModifier,
            input.DoubleAttackScale);

        var attackerProduct = attackerBp * attackCard * attackScale;
        var bpDelta = attackerBp - defenderBp;
        var signedNumerator = attackerProduct + bpDelta;
        const long wideMask = 0xFFFFFFFFFF;
        var numerator = signedNumerator & wideMask;

        var defenseCard = (GetAdjustedDefenseCardValue(input.DefenseCardValue, input.DefenseRepeatCounter) + 4) & 255;
        var defenseFactor = defenseCard * (Math.Max(0, input.DefenseScale) & 255) / 10;
        var defenderProduct = defenderBp * defenseFactor;
        var denominator = defenderProduct >> GetDenominatorShift(input.Entry);

        // The original restoring divider yields all ones for a zero divisor; rank precedes 24-bit saturation.
        var quotient = denominator == 0 ? wideMask : numerator / denominator;
        var rank = signedNumerator < 0 || quotient == 0 ? RankFallback(quotient) : RankPositiveDamage(quotient, input.TargetMaxHp);
        var damage = Math.Min(quotient, 0xFFFFFF);

        return new DamageFormulaResult(
            damage,
            rank,
            numerator,
            denominator,
            attackScale,
            defenseFactor);
    }

    public static int NormalizeCardValue(byte value)
    {
        return value == 8 ? 10 : value;
    }

    public static int GetAdjustedDefenseCardValue(byte value, int repeatCounter)
    {
        return Math.Max(0, NormalizeCardValue(value) - Math.Max(0, repeatCounter)) + 1;
    }

    public static int ResolveAttackScale(int baseScale, int attackScaleModifier, bool doubleAttackScale)
    {
        if ((uint)baseScale > byte.MaxValue) throw new ArgumentOutOfRangeException(nameof(baseScale));
        if ((uint)attackScaleModifier > byte.MaxValue) throw new ArgumentOutOfRangeException(nameof(attackScaleModifier));
        // $85:BB89 clears carry once, then executes two 8-bit ADCs without a second CLC.
        var first = baseScale + attackScaleModifier;
        var scale = ((first & 0xFF) + attackScaleModifier + (first > 0xFF ? 1 : 0)) & 0xFF;
        return doubleAttackScale ? (scale << 1) & 0xFF : scale;
    }

    public static int RankPositiveDamage(long damage, int targetMaxHp)
    {
        if (damage <= 0)
        {
            return 0;
        }

        var maxHp = Math.Max(0, targetMaxHp);
        if (damage >= maxHp - maxHp / 4L)
        {
            return 4;
        }

        if (damage >= maxHp / 8L)
        {
            return 3;
        }

        return 2;
    }

    public static int RankFallback(long damage)
    {
        return damage < 20 ? 1 : 0;
    }

    private static int GetDenominatorShift(DamageFormulaEntry entry)
    {
        return entry == DamageFormulaEntry.ShiftBy4 ? 4 : 3;
    }
}
