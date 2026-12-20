using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Actions;
using DbzLotss.RemakeCore.Battle.Damage;

namespace DbzLotss.RemakeRuntime;

// Immutable observations of actual contacts. No observer is retained in saves.
public sealed record PcGroupedExplosionContactTrace(
    int EventIndex, int HeaderEventIndex, int EnemyIndex, int PlayerIndex,
    int EnemyFormation, int GroupOrdinal, int GroupCount,
    int Map, int Flags, bool Air, int Action, int SelectorKey,
    int RawHits, int RawRank, int RawDamage, int NativeModifier, int EffectiveModifier,
    byte Latch, byte Staged, ushort SourceClock4F, ushort SourceClock51, bool SourcePreviousKaioken,
    string ActorBeforeJson, string TargetBeforeJson,
    string PartyBeforeJson, string EnemiesBeforeJson)
{
    public string TargetAfterJson { get; init; } = "";
    public PcBattleEvent? Event { get; init; }
}

public sealed partial class PcSession
{
    private List<PcGroupedExplosionContactTrace>? groupedExplosionContactTrace;

    public IReadOnlyList<PcGroupedExplosionContactTrace> CommitRoundWithGroupedExplosionTrace(
        IReadOnlyList<PcOrder> orders)
    {
        if (InBountyCourse && !State.Story!.OptionalTraining!.ChoosingCards)
            throw new InvalidOperationException("Choose Atk before selecting course cards.");
        var contacts = new List<PcGroupedExplosionContactTrace>();
        var candidate = new PcSession(Content, JsonSerializer.Deserialize<PcSave>(Save())!)
        {
            groupedExplosionContactTrace = contacts
        };
        candidate.ResolveRound(orders);
        State = candidate.State;
        return Array.AsReadOnly(contacts.ToArray());
    }

    private PcGroupedExplosionContactTrace? CaptureGroupedExplosionContact(
        BattleRecord[] players, BattleRecord[] enemies, int index, bool enemy,
        int targetIndex, ActionListEntry action, BattleResultState result,
        int modifier, byte latch, byte staged, bool grouped, int ordinal, int count)
    {
        if (groupedExplosionContactTrace is null || !grouped || !enemy || action.ActionId != 28)
            return null;
        var battle = State.Battle!;
        var header = battle.Events.FindLastIndex(e => e.Kind == PcBattleEventKind.GroupAttack &&
            e.EnemyActor && e.Actor == index && e.Action == action.ActionId);
        if (header < 0)
            throw new InvalidDataException("Grouped explosion has no actual group header.");
        return new(battle.Events.Count, header, index, targetIndex,
            battle.Enemies[index].FormationSlot, ordinal, count,
            State.Map, Data.BattleArtwork is { } art ? art.MapFlags[State.Map] : -1,
            State.Flying, action.ActionId, action.SelectorKey,
            result.HitCount, result.Rank, result.Damage24, modifier,
            result.HitCount == 0 ? 1 : modifier, latch, staged,
            unchecked((ushort)State.Ticks), FrameCounter, State.Party.Any(fighter => fighter.Kaioken is { PreviousActive: true }),
            JsonSerializer.Serialize(enemies[index]), JsonSerializer.Serialize(players[targetIndex]),
            JsonSerializer.Serialize(players), JsonSerializer.Serialize(enemies));
    }

    private void CompleteGroupedExplosionContact(PcGroupedExplosionContactTrace? before, BattleRecord target)
    {
        if (before is null) return;
        var battle = State.Battle!;
        var value = battle.Events[^1];
        if (battle.Events.Count - 1 != before.EventIndex ||
            value is not { Kind: PcBattleEventKind.Damage, EnemyActor: true, Action: 28 } ||
            value.Actor != before.EnemyIndex || value.Target != before.PlayerIndex)
            throw new InvalidDataException("Grouped explosion observation lost its contact boundary.");
        groupedExplosionContactTrace!.Add(before with
        {
            TargetAfterJson = JsonSerializer.Serialize(target),
            Event = value
        });
    }
}
