using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;

namespace DbzLotss.RemakeRuntime;

// Nonsaved pre-application observations of an actual accepted action49.
// The sink lives only in the detached CommitRound transaction.
public sealed record PcPsychoBeamContactTrace(
    int EventIndex, int PlayerIndex, int EnemyIndex, int EnemyFormation,
    bool EnemyCast, bool Grouped, int Map, int Flags, bool Air,
    int Action, int RawHits, int RawRank, int RawDamage,
    int NativeModifier, int EffectiveModifier, byte Latch, byte Staged,
    int RepeatCount, ushort SourceClock4F, ushort SourceClock51,
    bool SourcePreviousKaioken, int DerivedSourceFlow14C7,
    string ActorBeforeJson, string TargetBeforeJson,
    string PartyBeforeJson, string EnemiesBeforeJson)
{
    public string TargetAfterJson { get; init; } = "";
    public PcBattleEvent? Event { get; init; }
}

public sealed partial class PcSession
{
    private List<PcPsychoBeamContactTrace>? psychoBeamContactTrace;

    public IReadOnlyList<PcPsychoBeamContactTrace> CommitRoundWithPsychoBeamTrace(
        IReadOnlyList<PcOrder> orders)
    {
        if (InBountyCourse && !State.Story!.OptionalTraining!.ChoosingCards)
            throw new InvalidOperationException("Choose Atk before selecting course cards.");
        var contacts = new List<PcPsychoBeamContactTrace>();
        var candidate = new PcSession(Content, JsonSerializer.Deserialize<PcSave>(Save())!)
        {
            psychoBeamContactTrace = contacts
        };
        candidate.ResolveRound(orders);
        State = candidate.State;
        return Array.AsReadOnly(contacts.ToArray());
    }

    private PcPsychoBeamContactTrace? CapturePsychoBeamContact(
        BattleRecord[] players, BattleRecord[] enemies, int actorIndex, bool enemy,
        int targetIndex, BattleResultState result, int modifier,
        byte latch, byte staged, int repeatCount, bool grouped)
    {
        if (psychoBeamContactTrace is null) return null;
        var battle = State.Battle!;
        var actor = (enemy ? enemies : players)[actorIndex];
        var target = (enemy ? players : enemies)[targetIndex];
        // 05:844E clears ordinary selection flags. B7AC excludes raw49,
        // 865D retains40 for a nonzero action, and SelectionMessage adds80
        // only for the existing repeated-target return. Group casts are
        // retained in the trace but are outside this first source recipe.
        var flow = 0x40 | (repeatCount > 1 ? 0x80 : 0);
        return new(battle.Events.Count, enemy ? targetIndex : actorIndex,
            enemy ? actorIndex : targetIndex,
            battle.Enemies[enemy ? actorIndex : targetIndex].FormationSlot,
            enemy, grouped, State.Map,
            Data.BattleArtwork is { } art ? art.MapFlags[State.Map] : -1,
            State.Flying, 49, result.HitCount, result.Rank, result.Damage24,
            modifier, result.HitCount == 0 ? 1 : modifier, latch, staged, repeatCount,
            unchecked((ushort)State.Ticks), FrameCounter,
            State.Party.Any(fighter => fighter.Kaioken is { PreviousActive: true }), flow,
            JsonSerializer.Serialize(actor), JsonSerializer.Serialize(target),
            JsonSerializer.Serialize(players), JsonSerializer.Serialize(enemies));
    }

    private void CompletePsychoBeamContact(PcPsychoBeamContactTrace? before, BattleRecord target)
    {
        if (before is null) return;
        var battle = State.Battle!;
        var value = battle.Events[^1];
        if (battle.Events.Count - 1 != before.EventIndex ||
            value is not { Action: 49, Kind: PcBattleEventKind.PsychoBeam } ||
            value.EnemyActor != before.EnemyCast ||
            value.Actor != (before.EnemyCast ? before.EnemyIndex : before.PlayerIndex) ||
            value.Target != (before.EnemyCast ? before.PlayerIndex : before.EnemyIndex))
            throw new InvalidDataException("Psycho Beam observation lost its actual application boundary.");
        psychoBeamContactTrace!.Add(before with
        {
            TargetAfterJson = JsonSerializer.Serialize(target),
            Event = value
        });
    }
}
