using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeRuntime;

public sealed record PcNativeSelectedSkillRow(int Index, int Formation,
    BattleRecordSnapshot Record);

// Snapshot collections use their existing Populate contract. The save-wide
// flag-set converter cannot populate those read-only collections.
internal sealed class PcNativeBattleRecordSnapshotConverter : System.Text.Json.Serialization.JsonConverter<BattleRecordSnapshot>
{
    public override BattleRecordSnapshot Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        => JsonSerializer.Deserialize<BattleRecordSnapshot>(ref reader)
            ?? throw new JsonException("Missing captured battle record.");

    public override void Write(Utf8JsonWriter writer, BattleRecordSnapshot value, JsonSerializerOptions options)
        => JsonSerializer.Serialize(writer, value);
}
public sealed record PcNativeSelectedSkillResult(int Hits, int Rank, int Damage, byte Companion,
    byte Modifier, byte Latch, byte Staged, byte Flow, byte RepeatCount, byte BranchSelector = 0)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ushort? AttackSeed { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public ushort? DefenseSeed { get; init; }
}

// Saved typed presentation inputs captured before the contact applies any result.
public sealed record PcNativeSelectedSkillRequest(PcNativeSelectedSkillRow[] Party,
    PcNativeSelectedSkillRow[] Enemies, int Player, int Enemy, bool EnemyAttacks,
    byte Action, byte Effect, PcNativeSelectedSkillResult Result,
    EffectOrdinarySkillEnvironment Environment)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public byte CaptionSpeed { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public byte? SpiritBombCharge { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNativeEscapeAttempt? EscapeAttempt { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool StatusSkipped { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNativeGohanReaction? GohanReaction { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNativeHelperSupport? HelperSupport { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNativeCopyTransition? Copy { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNativeBodySwitchTransition? BodySwitch { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNativeDefenseBoostTransition? DefenseBoost { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNativePowerBoostTransition? PowerBoost { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNativeMoonSupport? MoonSupport { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNativeSelectedSkillGroup? Group { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNativePhysicalEntry? PhysicalEntry { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNativeProjectileReturn? ProjectileReturn { get; init; }

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNativeSelectionHeader? Header { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? ActionStartEvent { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool OwnsGraphicsEntry { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool IncludeZoomSetupFrame { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool IncludeImpactClearFrame { get; init; }

    internal EffectOrdinarySkillInput SelectionInput(ushort clock4F, ushort clock51)
        => Header is { Party: { } party, Enemies: { } enemies }
            ? (this with { Party = party, Enemies = enemies }).Input(clock4F, clock51)
            : Input(clock4F, clock51);

    public EffectOrdinarySkillInput Input(ushort entryClock4F, ushort entryClock51)
    {
        _ = HelperSupport?.Input();
        if (Party is null || Enemies is null || Result is null || Environment is null ||
            Party.Length is < 1 or > 9 || Enemies.Length is < 1 or > 5 ||
            Enemies.Any(row => row is null || (uint)row.Formation >= 5) ||
            (PhysicalEntry?.Kind == EffectPhysicalContinuationKind.Pursuit ? Result.Hits != 240 : Result.Hits is < 0 or > 4) ||
            Result.Rank is < 0 or > 4 ||
            Result.Damage is < 0 or > 0xFFFFFF || CaptionSpeed > 4 ||
            (Header is { SuperSaiyan: true } ? Action != 0 || Effect != 0x68 :
             HelperSupport is { } helper ? !((helper.Actor.CardId == 9 && Action == 61 && Effect == 0x5C) ||
                 (helper.Actor.CardId == 83 && Action == 0 && Effect == 0x6B)) :
             GohanReaction is {Rage:false} ? Effect!=0 || Action>80 :
             StatusSkipped ? Effect!=0x15 || Action>80 :
             MoonSupport is not null ? Action != 0 || Effect != 0x5A :
             ProjectileReturn is not null ? EffectProjectileReturnEntry.EffectForAction(Action) != Effect :
             SpiritBombCharge is not null ? Action is not (53 or 54) || Effect is not (0x54 or 0x55 or 0x59) :
             Action == 0 ? Effect >= 0x20 && Effect is not (>= 0x6D and <= 0x6F) : Effect != Action + 31))
            throw new InvalidDataException("Invalid native selected-skill request.");
        if (Group is { } group &&
            (Action != 0 && SpiritBombCharge is null &&
                 !EffectOrdinarySkillInitializer.SupportsGroupedEntry(Effect, Result.Flow, Result.Staged) ||
             group.HeaderEvent < 0 || group.Count < 2 ||
             group.Count > (EnemyAttacks ? Party.Length : Enemies.Length) ||
             group.Ordinal < 0 || group.Ordinal >= group.Count ||
             Result.Flow != group.SourceFlow(Action, Result.RepeatCount)))
            throw new InvalidDataException("Invalid captured native grouped contact.");
        EffectSelectedSkillRecord Row(PcNativeSelectedSkillRow row)
        {
            if (row?.Record is not { } record || record.CurrentHp is < 0 or > 65535 ||
                record.MaxHp is < 0 or > 65535 || record.CurrentKi is < 0 or > 65535 ||
                record.MaxKi is < 0 or > 65535 || record.BaseBattlePower is < 0 or > 0xFFFFFF ||
                record.DefenseScale is < 0 or > 255)
                throw new InvalidDataException("Invalid native selected-skill record.");
            return new(row.Index, row.Formation, record);
        }
        var input = new EffectOrdinarySkillInput(Party.Select(Row), Enemies.Select(Row), Player, Enemy, EnemyAttacks, Action, Effect,
            new(new BattleResultState(Result.Hits, Result.Rank, Result.Damage, Result.Companion),
                Result.Modifier, Result.Latch, Result.Staged, Result.Flow, Result.RepeatCount,
                Result.BranchSelector) { AttackSeed = Result.AttackSeed, DefenseSeed = Result.DefenseSeed }, Environment with { Clock4F = entryClock4F, Clock51 = entryClock51 })
        { BodySwitch = BodySwitch?.Input(Player, Enemy, Enemies.Single(row => row.Index == Enemy).Formation),
            DefenseBoost = DefenseBoost?.Input(), PowerBoost = PowerBoost?.Input(), MoonSupport = MoonSupport?.Input(Player), SpiritBombCharge = SpiritBombCharge, HelperSupport = HelperSupport?.Input(), EscapeAttempt = EscapeAttempt is not null, StatusSkipped = StatusSkipped, GohanReaction = GohanReaction?.Input() };
        if(GohanReaction is {} reaction && !reaction.Input().Supports(input))
            throw new InvalidDataException("Invalid captured Gohan reaction input.");
        if (Group is not null && Action == 0 && !EffectOrdinarySkillInitializer.SupportsPhysical(input))
            throw new InvalidDataException("Invalid captured native physical group entry.");
        if (SpiritBombCharge is { } charge &&
            (EnemyAttacks || !EffectOrdinarySkillInitializer.SupportsSpiritBomb(Action, Effect, charge)))
            throw new InvalidDataException("Invalid captured Spirit Bomb entry.");
        return input;
    }

    internal PcNativeSelectedSkillRequest OwnedCopy()
    {
        if (Environment is null) throw new InvalidDataException("Missing native selected-skill environment.");
        _ = Input(Environment.Clock4F, Environment.Clock51);
        Copy?.Validate(this);
        BodySwitch?.Validate(this);
        DefenseBoost?.Validate(this);
        PowerBoost?.Validate(this);
        MoonSupport?.Validate(this);
        PcNativeSelectedSkillRow CopyRow(PcNativeSelectedSkillRow row) => new(row.Index, row.Formation,
            BattleRecordSnapshot.FromRecord(row.Record.ToRecord()));
        return this with { Party = Party.Select(CopyRow).ToArray(), Enemies = Enemies.Select(CopyRow).ToArray(), Header = Header?.OwnedCopy(), Copy = Copy?.OwnedCopy(), BodySwitch = BodySwitch?.OwnedCopy(), MoonSupport = MoonSupport?.OwnedCopy(), HelperSupport = HelperSupport is null ? null :
                new(BattleRecordSnapshot.FromRecord(HelperSupport.Actor.ToRecord()),
                    BattleRecordSnapshot.FromRecord(HelperSupport.TargetAfter.ToRecord())) };
    }

    public string Identity() => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(this)));

    internal static PcNativeSelectedSkillRequest Capture(BattleRecord[] party, BattleRecord[] enemies,
        IReadOnlyList<int> formations, int actor, bool enemyAttacks, int target,
        BattleResultState result, byte effectiveModifier, byte latch, byte staged,
        byte flow, byte repeatCount, EffectOrdinarySkillEnvironment environment,
        ushort? attackSeed = null, ushort? defenseSeed = null, byte? selectedEffect = null)
    {
        var caster = (enemyAttacks ? enemies : party)[actor];
        return new(party.Select((record, index) => new PcNativeSelectedSkillRow(index, index,
                BattleRecordSnapshot.FromRecord(record))).ToArray(),
            enemies.Select((record, index) => new PcNativeSelectedSkillRow(index, formations[index],
                BattleRecordSnapshot.FromRecord(record))).ToArray(),
            enemyAttacks ? target : actor, enemyAttacks ? actor : target, enemyAttacks,
            caster.ActionId, selectedEffect ?? checked((byte)(caster.ActionId + 31)),
            new(result.HitCount, result.Rank, result.Damage24, result.Companion,
                effectiveModifier, latch, staged, flow, repeatCount)
                { AttackSeed = attackSeed, DefenseSeed = defenseSeed }, environment) { IncludeZoomSetupFrame = true, IncludeImpactClearFrame = true };
    }
}

// This is an active-presentation checkpoint. Pending events retain only their request.
public sealed record PcNativeSelectedSkillPlayback(string ModuleSha256, string RequestSha256,
    ushort EntryClock4F, ushort EntryClock51, int Frames, string? CueKey)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? ReleaseClip { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool SourceFrameCommit { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? InitializedEntrySha256 { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNativeFiniteAudioPlayback? Audio { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? ComponentAudioRun { get; init; }
}

public sealed record PcNativeBattleGraphicsAsset(string Entry, string Sha256)
{
    public const string DefaultEntry = "battle/native-graphics.json";

    public static string EntryFor(string sha256)
    {
        if (sha256 is not { Length: 64 } || sha256.Any(character => !Uri.IsHexDigit(character)))
            throw new InvalidDataException("Invalid native battle graphics checksum.");
        return "battle/native-graphics/" + sha256.ToUpperInvariant() + ".json";
    }

    public void Validate()
    {
        var keyedEntry = EntryFor(Sha256);
        if (Entry != DefaultEntry && Entry != keyedEntry)
            throw new InvalidDataException("Invalid native battle graphics descriptor.");
    }

    internal byte[] ReadVerified(Func<string, byte[]> read)
    {
        Validate();
        var bytes = read(Entry);
        if (!Convert.ToHexString(SHA256.HashData(bytes)).Equals(Sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Native battle graphics checksum failed.");
        return bytes;
    }

    public PcNativeBattleGraphics Load(Func<string, byte[]> read)
        => PcNativeBattleGraphics.Load(ReadVerified(read));
}
