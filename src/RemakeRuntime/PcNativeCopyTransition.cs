using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeRuntime;

// Observed once after the real Copy mechanic, before event emission. It owns no
// gameplay callback. D330 still changes the private graphics checkpoint itself.
public sealed record PcNativeCopyTransition(int SourceIndex, BattleRecordSnapshot ActorAfter)
{
    internal PcNativeCopyTransition OwnedCopy() => this with
    {
        ActorAfter = BattleRecordSnapshot.FromRecord(ActorAfter.ToRecord())
    };

    internal void Validate(PcNativeSelectedSkillRequest request)
    {
        if (request.Action != 64 || request.Effect != 0x5F || request.Group is not null ||
            request.PhysicalEntry is not null || request.ProjectileReturn is not null ||
            request.Header is { SuperSaiyan: true } || ActorAfter is null)
            throw new InvalidDataException("Invalid captured Copy transition.");
        var actor = (request.EnemyAttacks ? request.Enemies : request.Party)
            .Single(row => row.Index == (request.EnemyAttacks ? request.Enemy : request.Player)).Record;
        var source = request.Party.SingleOrDefault(row => row.Index == SourceIndex)?.Record;
        var physicalRows = request.Party.OrderBy(row => row.Index).ToArray();
        var records = physicalRows.Select(row => row.Record.ToRecord()).ToArray();
        var selected = BattleRecordFlags.SelectStrongestCopySource(records);
        var selectedIndex = Array.FindIndex(records, row => ReferenceEquals(row, selected));
        if (source is null || selectedIndex < 0 || physicalRows[selectedIndex].Index != SourceIndex ||
            actor.CardId != 5 || ActorAfter.CardId != source.CardId ||
            ActorAfter.QueuedCardId != source.CardId || ActorAfter.PreviousCardId != 5 ||
            ActorAfter.CurrentHp != source.CurrentHp || ActorAfter.MaxHp != source.MaxHp ||
            ActorAfter.CurrentKi != 0 || ActorAfter.BaseBattlePower !=
                (source.BaseBattlePower & 0xFFFFFF) - ((source.BaseBattlePower & 0xFFFFFF) >> 2) ||
            (ActorAfter.ActorPoseState & 128) == 0)
            throw new InvalidDataException("Copy differs from its actual physical source and resolved actor.");
    }

    internal void ValidateSource(EffectCopyAnimationSource source)
    {
        if (source.RecordOffset != SourceIndex * 32 || source.Identity != ActorAfter.CardId ||
            source.CurrentHp != ActorAfter.CurrentHp || source.MaxHp != ActorAfter.MaxHp ||
            source.BattlePower - (source.BattlePower >> 2) != ActorAfter.BaseBattlePower)
            throw new InvalidDataException("Private Copy selected a different captured physical row.");
    }
}

internal sealed record PcNativeCopyDisplay(int Identity, int Hp, int MaxHp, int Bp);

public sealed partial class PcSession
{
    private static void ValidateNativeCopy(PcBattleState battle, int index,
        PcNativeSelectedSkillRequest request)
    {
        if (request.Copy is not { } copy)
        {
            if (request.Action == 64) throw new InvalidDataException("Captured Copy lost its observed transition.");
            return;
        }
        copy.Validate(request);
        var value = battle.Events[index];
        if (value.Kind != PcBattleEventKind.Copy || value.Damage != 0 || value.Missed || value.Ko ||
            request.Header is null || request.ActionStartEvent is not { } first ||
            (battle.NativeActionCompletions is null || !battle.NativeActionCompletions.Values.Any(completion => completion.FirstEvent == first &&
                completion.Actor == value.Actor && completion.EnemyActor == value.EnemyActor &&
                (value.EnemyActor ? completion.Enemies : completion.Party).Any(row =>
                    row.Index == value.Actor && row.Record.CardId == copy.ActorAfter.CardId &&
                    row.Record.CurrentHp == copy.ActorAfter.CurrentHp && row.Record.MaxHp == copy.ActorAfter.MaxHp &&
                    row.Record.BaseBattlePower == copy.ActorAfter.BaseBattlePower && row.Record.CurrentKi == 0))))
            throw new InvalidDataException("Copy differs from its captured action completion.");
        if (battle.Hud is { } hud)
        {
            if ((uint)(index + 1) >= hud.Frames.Count)
                throw new InvalidDataException("Copy lost its post-contact HUD.");
            var after = value.EnemyActor ? hud.Frames[index + 1].Enemies : hud.Frames[index + 1].Party;
            if ((uint)value.Actor >= after.Length || after[value.Actor].Id != copy.ActorAfter.CardId ||
                after[value.Actor].Hp != copy.ActorAfter.CurrentHp || after[value.Actor].MaxHp != copy.ActorAfter.MaxHp ||
                after[value.Actor].Bp != copy.ActorAfter.BaseBattlePower || after[value.Actor].Ki != 0)
                throw new InvalidDataException("Copy differs from its historical display.");
        }
    }

    private PcBattleHudFrame NativeCopyPresentationHud(PcBattleHudFrame before)
    {
        if (State.Battle is not { Presentation.NativeSkill: not null } battle ||
            battle.NativeSkills?.GetValueOrDefault(battle.EventCursor) is not { Copy: not null } request ||
            ActiveNativeSelectedSkill()?.CopyDisplay(battle.Presentation.Frame) is not { } display)
            return before;
        var rows = (request.EnemyAttacks ? before.Enemies : before.Party).ToArray();
        var actor = request.EnemyAttacks ? request.Enemy : request.Player;
        rows[actor] = rows[actor] with { Id = display.Identity, Hp = display.Hp, MaxHp = display.MaxHp, Bp = display.Bp };
        return request.EnemyAttacks ? before with { Enemies = rows } : before with { Party = rows };
    }
}
