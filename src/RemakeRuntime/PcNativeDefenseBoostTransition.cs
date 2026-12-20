using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeRuntime;

// Retained before the resolver restores its selected working enemy.
public sealed record PcNativeDefenseBoostTransition(int RecipientIndex, int Formation,
    byte Identity, byte BeforeDefenseScale, byte AfterPrepassDefenseScale, ushort AttackSeed)
{
    internal EffectDefenseBoostGraphicsState Input()
        => new(Formation, Identity, AfterPrepassDefenseScale, AttackSeed);

    internal void Validate(PcNativeSelectedSkillRequest request)
    {
        var recipient = request.Enemies.SingleOrDefault(row => row.Index == RecipientIndex);
        if (request.Action != 37 || request.Effect != 0x44 || request.Header is null ||
            request.Group is not null || request.Copy is not null || request.BodySwitch is not null ||
            request.PhysicalEntry is not null || request.ProjectileReturn is not null || request.Header.SuperSaiyan ||
            recipient is null || recipient.Formation != Formation || recipient.Record.CardId != Identity ||
            recipient.Record.DefenseScale != BeforeDefenseScale ||
            (recipient.Record.SlotFlags & 64) == 0 ||
            AfterPrepassDefenseScale != Math.Min(255, recipient.Record.Defense + 20) ||
            (AttackSeed & 7) != Formation)
            throw new InvalidDataException("Invalid observed defense boost graphical prepass.");
        _ = Input();
    }
}

public sealed partial class PcSession
{
    private static void ValidateNativeDefenseBoost(PcBattleState battle, int index,
        PcNativeSelectedSkillRequest request)
    {
        if (request.DefenseBoost is not { } transition)
        {
            if (request.Action == 37) throw new InvalidDataException("Captured defense boost lost its graphical prepass.");
            return;
        }
        transition.Validate(request);
        var value = battle.Events[index];
        var selected = request.Enemies.Single(row => row.Index == request.Enemy);
        var expected = transition.Formation == selected.Formation
            ? transition.BeforeDefenseScale : transition.AfterPrepassDefenseScale;
        if (value.Kind != PcBattleEventKind.DefenseBoost || value.Damage != 0 || value.Missed || value.Ko ||
            request.ActionStartEvent is not { } first || battle.NativeActionCompletions is null ||
            !battle.NativeActionCompletions.Values.Any(completion => completion.FirstEvent == first &&
                completion.Actor == value.Actor && completion.EnemyActor == value.EnemyActor &&
                completion.LastEvent >= index && completion.Enemies.Any(row => row.Index == transition.RecipientIndex &&
                    row.Formation == transition.Formation && row.Record.DefenseScale == expected)))
            throw new InvalidDataException("Defense boost differs from its actual event and selected-working copyback.");
    }

    private PcBattleHudFrame NativeDefenseBoostPresentationHud(PcBattleHudFrame before)
    {
        if (State.Battle is not { Presentation.NativeSkill: not null } battle ||
            battle.NativeSkills?.GetValueOrDefault(battle.EventCursor) is not { DefenseBoost: not null } request ||
            ActiveNativeSelectedSkill()?.LeftPortraitIdentity(battle.Presentation.Frame) is not { } identity)
            return before;
        var party = before.Party.ToArray();
        // A34A changes the left displayed identity and its portrait, while
        // source1400 HP/Ki/BP remain the selected player's working values.
        party[request.Player] = party[request.Player] with { Id = identity };
        return before with { Party = party };
    }
}
