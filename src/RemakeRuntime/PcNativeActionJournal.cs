using System.Text.Json.Serialization;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeRuntime;

public sealed record PcNativeSelectionHeader(ushort AttackSeed, ushort DefenseSeed,
    byte Modifier, ushort VisualId, byte[] FormattedValue)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool SuperSaiyan { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public byte KnockoutMask { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcNativeKaiokenActivation? Kaioken { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcNativeSelectedSkillRow[]? Party { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcNativeSelectedSkillRow[]? Enemies { get; init; }

    internal EffectBattleSelectionHeader Input(ushort clock4F, ushort clock51)
    {
        if (FormattedValue is null || FormattedValue.Length > 32)
            throw new InvalidDataException("Invalid captured selection formatting.");
        return new(VisualId, clock4F, clock51, Modifier, AttackSeed, DefenseSeed,
            FormattedValue, SuperSaiyan, KnockoutMask, Kaioken?.Input());
    }
    internal PcNativeSelectionHeader OwnedCopy()
    {
        static PcNativeSelectedSkillRow Copy(PcNativeSelectedSkillRow row) =>
            new(row.Index, row.Formation, BattleRecordSnapshot.FromRecord(row.Record.ToRecord()));
        return this with { FormattedValue = (byte[])FormattedValue.Clone(),
            Party = Party?.Select(Copy).ToArray(), Enemies = Enemies?.Select(Copy).ToArray(),
            Kaioken = Kaioken?.OwnedCopy() };
    }
}

// Captured once at the real main-action boundary, after every nested contact,
// Ki debit, upkeep, progress and card refresh. Physical indices stay intact.
public sealed record PcNativeActionCompletion(int FirstEvent, int LastEvent,
    int Actor, bool EnemyActor, int Target, PcNativeSelectedSkillRow[] Party,
    PcNativeSelectedSkillRow[] Enemies, ushort AttackSeed, ushort DefenseSeed)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcNativePowerRestored? PowerRestored { get; init; }

    internal static PcNativeActionCompletion Capture(PcBattleState battle,
        BattleRecord[] players, BattleRecord[] enemies, int firstEvent,
        int actor, bool enemy, int target, ushort attackSeed, ushort defenseSeed)
        => new(firstEvent, battle.Events.Count - 1, actor, enemy, target,
            players.Select((row, index) => new PcNativeSelectedSkillRow(index, index,
                BattleRecordSnapshot.FromRecord(row))).ToArray(),
            enemies.Select((row, index) => new PcNativeSelectedSkillRow(index,
                battle.Enemies[index].FormationSlot, BattleRecordSnapshot.FromRecord(row))).ToArray(),
            attackSeed, defenseSeed);

    internal EffectOrdinarySkillInput After(PcNativeSelectedSkillRequest request)
    {
        if (request.EscapeAttempt is not null || request.PhysicalEntry?.Kind==EffectPhysicalContinuationKind.Pursuit)
            return (request with {Party=Party,Enemies=Enemies}).Input(request.Environment.Clock4F,request.Environment.Clock51);
        var after = request with { Party = Party, Enemies = Enemies,
            Player = EnemyActor ? Target : Actor, Enemy = EnemyActor ? Actor : Target,
            // EE/EF belong to selection. Completion copies actual post-action
            // rows and must not reapply the earlier ready-actor gate.
            GohanReaction = null,
            Action = request.GohanReaction is {Rage:false} ? (byte)0 : request.Action,
            Effect = request.GohanReaction is {Rage:false} ? (byte)0 : request.Effect };
        return after.Input(request.Environment.Clock4F, request.Environment.Clock51);
    }
}

public sealed partial class PcBattleState
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<int, PcNativeActionCompletion>? NativeActionCompletions { get; set; }
}

public sealed partial class PcSession
{
    private void CaptureNativeActionCompletion(BattleRecord[] players, BattleRecord[] enemies,
        int firstEvent, int actor, bool enemy, int target,
        DbzLotss.RemakeCore.Random.OriginalRandomState random,
        PcNativePowerRestored? powerRestored = null)
    {
        var battle = State.Battle!;
        if (Content.NativeBattleGraphics is null || battle.Events.Count == firstEvent) return;
        var completion = PcNativeActionCompletion.Capture(battle, players, enemies,
            firstEvent, actor, enemy, target, random.Attack, random.Defense)
            with { PowerRestored = powerRestored };
        (battle.NativeActionCompletions ??= []).Add(completion.LastEvent, completion);
        if (battle.NativeSkills is null) return;
        foreach (var eventIndex in battle.NativeSkills.Keys
            .Where(index => index >= firstEvent && index <= completion.LastEvent).ToArray())
            battle.NativeSkills[eventIndex] = battle.NativeSkills[eventIndex] with { ActionStartEvent = firstEvent };
    }
}
