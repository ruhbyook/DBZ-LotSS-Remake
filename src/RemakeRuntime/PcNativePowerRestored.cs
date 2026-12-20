using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeRuntime;

// Captured around the actual upkeep call, before progression or card refresh.
// Its enclosing main-action journal retains the final post-action roster.
public sealed record PcNativePowerRestored(int Event, bool PreviousActive,
    BattleRecordSnapshot Before, BattleRecordSnapshot After)
{
    internal static PcNativePowerRestored Capture(int eventIndex, bool previousActive,
        BattleRecordSnapshot before, BattleRecord after)
        => new(eventIndex, previousActive, before, BattleRecordSnapshot.FromRecord(after));
}

public sealed partial class PcSession
{
    private bool CompleteNativePowerRestored(PcBattleState battle, PcBattlePresentation presentation)
    {
        var completion = battle.NativeActionCompletions?.Values.SingleOrDefault(action =>
            action.PowerRestored?.Event == presentation.Event);
        if (completion?.PowerRestored is not { } restored) return false;
        if (battle.NativeGraphicsResidency is { } resident)
        {
            var formation = completion.EnemyActor
                ? completion.Enemies.Single(row => row.Index == completion.Actor).Formation
                : completion.Actor;
            var actor = new EffectSelectedSkillRecord(completion.Actor, formation, restored.After);
            battle.NativeGraphicsResidency = PcBattleGraphicsResidency.Capture(resident.ModuleSha256,
                EffectBattlePowerRestored.ApplyObserved(resident.Graphics(), actor, completion.EnemyActor));
        }
        // An unavailable earlier exit stays unavailable. The notice itself has
        // no new graphics movie, clock advancement or audio request.
        return true;
    }

    private static void ValidateNativePowerRestored(PcBattleState battle,
        PcNativeActionCompletion completion)
    {
        if (completion.PowerRestored is not { } restored) return;
        if (completion.EnemyActor || !restored.PreviousActive ||
            restored.Event < completion.FirstEvent || restored.Event > completion.LastEvent ||
            restored.Before is null || restored.After is null ||
            (uint)restored.Event >= battle.Events.Count)
            throw new InvalidDataException("Invalid captured power-restoration boundary.");
        var notice = battle.Events[restored.Event];
        if (notice.Kind != PcBattleEventKind.PowerRestored || notice.EnemyActor ||
            notice.Actor != completion.Actor || notice.Target != completion.Actor ||
            restored.Before.CardId != 58 || restored.After.CardId != 57 ||
            restored.After.CurrentKi != 0 || restored.After.BaseBattlePower is < 0 or > 0xFFFFFF ||
            restored.After.EffectiveBattlePower != restored.After.BaseBattlePower)
            throw new InvalidDataException("Captured power restoration lost its actual self event.");
        var expected = restored.Before.ToRecord();
        expected.CardId = 57;
        expected.CurrentKi = 0;
        expected.BaseBattlePower = expected.EffectiveBattlePower = restored.After.BaseBattlePower;
        if (JsonSerializer.Serialize(BattleRecordSnapshot.FromRecord(expected)) !=
            JsonSerializer.Serialize(restored.After))
            throw new InvalidDataException("Power restoration changed fields outside its observed upkeep result.");
        var finalActor = completion.Party.SingleOrDefault(row => row.Index == completion.Actor)?.Record;
        if (finalActor is null || finalActor.CardId != restored.After.CardId ||
            finalActor.CurrentKi != restored.After.CurrentKi ||
            finalActor.BaseBattlePower != restored.After.BaseBattlePower)
            throw new InvalidDataException("Power restoration disagrees with its main-action copyback.");
    }
}
