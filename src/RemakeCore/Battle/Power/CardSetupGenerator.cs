namespace DbzLotss.RemakeCore.Battle.Power;

public static class CardSetupGenerator
{
    public static ushort AdvanceRng(ushort value)
    {
        return unchecked((ushort)(value * 5 + 0x0011));
    }

    public static CardSetupResult Generate(
        CardSetupActorPolicy policy,
        IReadOnlyList<IReadOnlyList<byte>> valueProfiles,
        IReadOnlyList<byte> styleTable,
        ushort attackRng,
        ushort defenseRng)
    {
        ArgumentNullException.ThrowIfNull(valueProfiles);
        ArgumentNullException.ThrowIfNull(styleTable);

        if (styleTable.Count < 16)
        {
            throw new ArgumentException("Style table must contain at least 16 entries.", nameof(styleTable));
        }

        var attackProfile = GetProfile(valueProfiles, policy.AttackProfile);
        var defenseProfile = GetProfile(valueProfiles, policy.DefenseProfile);

        attackRng = AdvanceRng(attackRng);
        var attack = attackProfile[LowByte(attackRng) & 0x1F];

        defenseRng = AdvanceRng(defenseRng);
        var defense = defenseProfile[LowByte(defenseRng) & 0x1F];

        defenseRng = AdvanceRng(defenseRng);
        var styleCandidate = styleTable[LowByte(defenseRng) & 0x0F];
        var mode = ResolveMode(
            policy.ModeSeed,
            policy.DefaultMode,
            styleTable,
            LowByte(attackRng),
            styleCandidate,
            ref defenseRng);

        return new CardSetupResult(attack, defense, mode, attackRng, defenseRng);
    }

    private static IReadOnlyList<byte> GetProfile(
        IReadOnlyList<IReadOnlyList<byte>> profiles,
        int index)
    {
        if (index < 0 || index >= profiles.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index), $"Card value profile {index} is not available.");
        }

        var profile = profiles[index];
        if (profile.Count < 32)
        {
            throw new ArgumentException($"Card value profile {index} must contain at least 32 entries.", nameof(profiles));
        }

        return profile;
    }

    private static byte ResolveMode(
        int seed,
        int defaultMode,
        IReadOnlyList<byte> styleTable,
        byte attackRngLow,
        byte styleCandidate,
        ref ushort defenseRng)
    {
        if (seed == 0)
        {
            return styleCandidate;
        }

        if (seed < 3)
        {
            return ShouldForceModeFive(seed, attackRngLow)
                ? (byte)5
                : styleCandidate;
        }

        if (seed == 3)
        {
            var candidate = styleCandidate;
            for (var attempts = 0; attempts < 256 && candidate == defaultMode; attempts++)
            {
                defenseRng = AdvanceRng(defenseRng);
                candidate = styleTable[LowByte(defenseRng) & 0x0F];
            }

            return candidate;
        }

        if ((attackRngLow & 0x80) != 0)
        {
            return checked((byte)defaultMode);
        }

        if (seed == 5)
        {
            return ShouldForceModeFive(2, attackRngLow)
                ? (byte)5
                : styleCandidate;
        }

        return styleCandidate;
    }

    private static bool ShouldForceModeFive(int seed, byte attackRngLow)
    {
        if (seed == 1 && (attackRngLow & 0x80) != 0)
        {
            return false;
        }

        return (attackRngLow & 0x03) < seed;
    }

    private static byte LowByte(ushort value) => (byte)(value & 0xFF);
}

public readonly record struct CardSetupActorPolicy(
    int ActorIndex,
    int AttackProfile,
    int DefenseProfile,
    int ModeSeed,
    int DefaultMode,
    int SetupWord,
    bool UsesPackedProfileNibbles);

public readonly record struct CardSetupResult(
    byte Attack,
    byte Defense,
    byte Mode,
    ushort AttackRng,
    ushort DefenseRng);
