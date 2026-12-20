namespace DbzLotss.RemakeCore.Battle.Actions;

public static class NormalPhysicalEffectSelector
{
    public const byte Character53EffectId = 0x6B;
    public const byte BpX10PhaseEffectId = 0x5A;
    public const byte FlaggedCardOverlayBaseEffectId = 0x6C;
    public const byte NegativeSpecialBaseEffectId = 0x70;

    private static readonly byte[] GroupTable =
    {
        1, 0, 0, 0, 1, 1, 2, 2,
        3, 0, 0, 1, 1, 2, 2, 3,
        3, 0, 1, 1, 2, 2, 3, 3,
        4, 0, 1, 2, 7, 3, 3, 4,
        4, 1, 2, 2, 7, 3, 4, 4,
        5, 1, 2, 7, 3, 4, 4, 5,
        5, 2, 7, 3, 7, 4, 5, 5,
        6, 2, 3, 7, 4, 5, 5, 6
    };

    private static readonly byte[] EffectTable =
    {
        0x00, 0x01, 0x05, 0x04,
        0x03, 0x03, 0x07, 0x07,
        0x0E, 0x0E, 0x07, 0x0F,
        0x02, 0x02, 0x06, 0x0F,
        0x09, 0x09, 0x06, 0x0A,
        0x0D, 0x0D, 0x08, 0x0A,
        0x0B, 0x0B, 0x0C, 0x0C,
        0x02, 0x03, 0x06, 0x07,
        0x05, 0x05, 0x07, 0x08, 0x00
    };

    private static readonly LowPhysicalEffectProfile[] LowProfiles =
    {
        Low(0x00, 7, "baseline branch physical", "physical-family-00", 0x04),
        Low(0x01, 7, "baseline branch variant", "physical-family-01", null, PhysicalStrongResultGroup.A),
        Low(0x02, 28, "long synchronized impact", "physical-family-02", 0x06),
        Low(0x03, 26, "result-reactive branch physical", "physical-family-03", null, PhysicalStrongResultGroup.B),
        Low(0x04, 7, "baseline branch physical", "physical-family-00", 0x00, PhysicalStrongResultGroup.A),
        Low(0x05, 7, "camera/wait branch variant", "physical-family-04", null, negativeRetryFilterTarget: true),
        Low(0x06, 26, "long synchronized impact", "physical-family-02", 0x02, PhysicalStrongResultGroup.A),
        Low(0x07, 38, "movement-heavy branch physical", "physical-family-05"),
        Low(0x08, 7, "result-reactive synchronized physical", "physical-family-06", null, PhysicalStrongResultGroup.B, negativeRetryFilterTarget: true),
        Low(0x09, 18, "delayed impact/sync physical", "physical-family-07", 0x0A),
        Low(0x0A, 16, "delayed impact/sync physical", "physical-family-07", 0x09, PhysicalStrongResultGroup.A),
        Low(0x0B, 4, "heavy impact/sync physical", "physical-family-08", 0x0C),
        Low(0x0C, 4, "heavy impact/sync physical", "physical-family-08", 0x0B, PhysicalStrongResultGroup.A),
        Low(0x0D, 14, "sync/branch reaction physical", "physical-family-09", null, PhysicalStrongResultGroup.A),
        Low(0x0E, 24, "override sync physical", "physical-family-10", 0x0F),
        Low(0x0F, 23, "override sync physical", "physical-family-10", 0x0E, PhysicalStrongResultGroup.A)
    };

    private static readonly NegativeNormalSpecialEffectProfile[] NegativeProfiles =
    {
        Negative(0x70, 7, "short approach/recoil branch", "negative-physical-family-00", 0x70),
        Negative(0x71, 7, "short approach/recoil branch", "negative-physical-family-00", 0x70),
        Negative(0x72, 7, "fixed-anchor lunge branch", "negative-physical-family-01", 0x72, hasFixedAnchor: true),
        Negative(0x73, 7, "fixed-anchor lunge branch", "negative-physical-family-01", 0x72, hasFixedAnchor: true),
        Negative(0x74, 4, "long multi-pose combo branch", "negative-physical-family-02", 0x74),
        Negative(0x75, 4, "long multi-pose combo branch", "negative-physical-family-02", 0x74),
        Negative(0x76, 4, "orientation-toggle dash branch", "negative-physical-family-03", 0x76),
        Negative(0x77, 4, "orientation-toggle dash branch", "negative-physical-family-03", 0x76),
        Negative(0x78, 0, "multi-step knockback/reposition branch", "negative-physical-family-04", 0x78, hasFixedAnchor: true),
        Negative(0x79, 0, "multi-step knockback/reposition branch", "negative-physical-family-04", 0x78, hasFixedAnchor: true),
        Negative(0x7A, 0, "mirrored rush sequence branch", "negative-physical-family-05", 0x7A),
        Negative(0x7B, 0, "mirrored rush sequence branch", "negative-physical-family-05", 0x7A)
    };

    public static NormalPhysicalEffectSelection Select(
        byte level,
        byte cardAttackValue,
        byte rng2F,
        byte state01D6 = 0,
        byte state01E7 = 0,
        int sideState17D2 = 0,
        int battleModeFlags14C2 = 0,
        int state17EA = 7,
        bool isCharacter53 = false,
        bool isBpX10Phase = false,
        bool activeCardHighFlag = false,
        bool opposingCardHighFlag = false)
    {
        if (IsNegative(state01D6))
        {
            return new NormalPhysicalEffectSelection(
                SelectNegativeSpecialEffect(battleModeFlags14C2, rng2F, state17EA),
                NormalPhysicalEffectSelectionKind.NegativeSpecial,
                true);
        }

        if (isCharacter53)
        {
            return new NormalPhysicalEffectSelection(Character53EffectId, NormalPhysicalEffectSelectionKind.Character53);
        }

        if (isBpX10Phase)
        {
            return new NormalPhysicalEffectSelection(BpX10PhaseEffectId, NormalPhysicalEffectSelectionKind.BpX10Phase);
        }

        var flaggedBits = (activeCardHighFlag ? 1 : 0) | (opposingCardHighFlag ? 2 : 0);
        if (flaggedBits != 0)
        {
            return new NormalPhysicalEffectSelection(
                (byte)(FlaggedCardOverlayBaseEffectId + flaggedBits),
                NormalPhysicalEffectSelectionKind.FlaggedCardOverlay);
        }

        return new NormalPhysicalEffectSelection(
            SelectTableEffect(level, cardAttackValue, rng2F, state01E7, sideState17D2),
            NormalPhysicalEffectSelectionKind.Table);
    }

    public static byte SelectTableEffect(
        byte level,
        byte cardAttackValue,
        byte rng2F,
        byte state01E7,
        int sideState17D2)
    {
        var tableIndex = ResolveEffectTableIndex(level, cardAttackValue, rng2F, state01E7, sideState17D2);
        var effect = EffectTable[tableIndex];
        while ((effect == 0x05 || effect == 0x08) && IsNegative(state01E7))
        {
            tableIndex++;
            effect = EffectTable[tableIndex];
        }

        return effect == 0x0D && (state01E7 & 0x04) != 0 ? (byte)0x0B : effect;
    }

    public static byte SelectNegativeSpecialEffect(int battleModeFlags14C2, byte rng2F, int state17EA)
    {
        var bucket = state17EA < 4 ? 8 : state17EA < 7 ? 4 : 0;
        return (byte)(NegativeSpecialBaseEffectId | bucket | (battleModeFlags14C2 & 0x01) | (rng2F & 0x02));
    }

    public static bool TryGetLowPhysicalProfile(byte effectId, out LowPhysicalEffectProfile profile)
    {
        foreach (var item in LowProfiles)
        {
            if (item.EffectId == effectId)
            {
                profile = item;
                return true;
            }
        }

        profile = null!;
        return false;
    }

    public static LowPhysicalEffectProfile GetLowPhysicalProfile(byte effectId)
    {
        return TryGetLowPhysicalProfile(effectId, out var profile)
            ? profile
            : throw new ArgumentOutOfRangeException(nameof(effectId), effectId, "Effect id is not a low physical effect.");
    }

    public static IReadOnlyList<LowPhysicalEffectProfile> LowPhysicalProfiles => LowProfiles;

    public static bool TryGetNegativeSpecialProfile(byte effectId, out NegativeNormalSpecialEffectProfile profile)
    {
        foreach (var item in NegativeProfiles)
        {
            if (item.EffectId == effectId)
            {
                profile = item;
                return true;
            }
        }

        profile = null!;
        return false;
    }

    public static NegativeNormalSpecialEffectProfile GetNegativeSpecialProfile(byte effectId)
    {
        return TryGetNegativeSpecialProfile(effectId, out var profile)
            ? profile
            : throw new ArgumentOutOfRangeException(nameof(effectId), effectId, "Effect id is not a negative normal special effect.");
    }

    public static IReadOnlyList<NegativeNormalSpecialEffectProfile> NegativeSpecialProfiles => NegativeProfiles;

    private static int ResolveEffectTableIndex(
        byte level,
        byte cardAttackValue,
        byte rng2F,
        byte state01E7,
        int sideState17D2)
    {
        if ((state01E7 & 0x02) != 0)
        {
            return 0x20 + (rng2F & 0x03);
        }

        var levelBucket = Math.Min((level - 1) & 255, 0x2F) / 6;
        var groupIndex = (levelBucket * 8) | cardAttackValue;
        if (groupIndex >= GroupTable.Length) throw new ArgumentOutOfRangeException(nameof(cardAttackValue), "Card value indexes beyond the extracted physical effect table.");
        var group = GroupTable[groupIndex];
        var tableIndex = group * 4;

        if ((state01E7 & 0x04) == 0)
        {
            if ((sideState17D2 & 0x01) == 0)
            {
                tableIndex += 2;
            }

            if (IsNegative(rng2F))
            {
                tableIndex += 1;
            }
        }

        return tableIndex;
    }

    private static bool IsNegative(byte value) => (value & 0x80) != 0;

    private static LowPhysicalEffectProfile Low(
        byte effectId,
        int weight,
        string workingProfile,
        string streamFamily,
        byte? sharedWithEffectId = null,
        PhysicalStrongResultGroup strongResultGroup = PhysicalStrongResultGroup.None,
        bool negativeRetryFilterTarget = false)
    {
        return new LowPhysicalEffectProfile(
            effectId,
            weight,
            workingProfile,
            streamFamily,
            sharedWithEffectId,
            strongResultGroup,
            negativeRetryFilterTarget);
    }

    private static NegativeNormalSpecialEffectProfile Negative(
        byte effectId,
        int minimumState17EA,
        string workingProfile,
        string streamFamily,
        byte pairBaseEffectId,
        bool hasFixedAnchor = false)
    {
        return new NegativeNormalSpecialEffectProfile(
            effectId,
            minimumState17EA,
            workingProfile,
            streamFamily,
            pairBaseEffectId,
            hasFixedAnchor);
    }
}

public enum NormalPhysicalEffectSelectionKind
{
    Table,
    NegativeSpecial,
    Character53,
    BpX10Phase,
    FlaggedCardOverlay
}

public readonly record struct NormalPhysicalEffectSelection(
    byte EffectId,
    NormalPhysicalEffectSelectionKind Kind,
    bool ForcesBattlePhase2 = false);

public enum PhysicalStrongResultGroup
{
    None,
    A,
    B
}

public sealed class LowPhysicalEffectProfile
{
    public LowPhysicalEffectProfile(
        byte effectId,
        int selectorWeight,
        string workingProfile,
        string streamFamily,
        byte? sharedWithEffectId,
        PhysicalStrongResultGroup strongResultGroup,
        bool negativeRetryFilterTarget)
    {
        EffectId = effectId;
        SelectorWeight = selectorWeight;
        WorkingProfile = workingProfile ?? throw new ArgumentNullException(nameof(workingProfile));
        StreamFamily = streamFamily ?? throw new ArgumentNullException(nameof(streamFamily));
        SharedWithEffectId = sharedWithEffectId;
        StrongResultGroup = strongResultGroup;
        NegativeRetryFilterTarget = negativeRetryFilterTarget;
    }

    public byte EffectId { get; }

    public int SelectorWeight { get; }

    public string WorkingProfile { get; }

    public string StreamFamily { get; }

    public byte? SharedWithEffectId { get; }

    public PhysicalStrongResultGroup StrongResultGroup { get; }

    public bool NegativeRetryFilterTarget { get; }

    public bool IsPresentationOnly => true;
}

public sealed class NegativeNormalSpecialEffectProfile
{
    public NegativeNormalSpecialEffectProfile(
        byte effectId,
        int minimumState17EA,
        string workingProfile,
        string streamFamily,
        byte pairBaseEffectId,
        bool hasFixedAnchor)
    {
        EffectId = effectId;
        MinimumState17EA = minimumState17EA;
        WorkingProfile = workingProfile ?? throw new ArgumentNullException(nameof(workingProfile));
        StreamFamily = streamFamily ?? throw new ArgumentNullException(nameof(streamFamily));
        PairBaseEffectId = pairBaseEffectId;
        HasFixedAnchor = hasFixedAnchor;
    }

    public byte EffectId { get; }

    public int MinimumState17EA { get; }

    public string WorkingProfile { get; }

    public string StreamFamily { get; }

    public byte PairBaseEffectId { get; }

    public bool HasFixedAnchor { get; }

    public bool ActiveOpposingStreamsMirrored => true;

    public bool HasObjectCommands => false;

    public bool HasImpactCommands => false;

    public bool IsPresentationOnly => true;
}
