using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeRuntime;

public sealed record PcNativePowerBoostTransition(int Formation,byte BeforeMask,byte AfterMask,long BeforePower,long AfterPower)
{
    internal EffectPowerBoostGraphicsState Input()=>new(Formation,BeforeMask,AfterMask,BeforePower,AfterPower);
    internal void Validate(PcNativeSelectedSkillRequest request)
    {
        var selected=request.Enemies.SingleOrDefault(r=>r.Index==request.Enemy);
        var actor=(request.EnemyAttacks?request.Enemies:request.Party).SingleOrDefault(r=>r.Index==(request.EnemyAttacks?request.Enemy:request.Player));
        if(request.Action!=44||request.Effect!=0x4B||request.Header is null||request.Header.SuperSaiyan||request.Group is not null||request.Copy is not null||request.BodySwitch is not null||request.DefenseBoost is not null||request.PhysicalEntry is not null||request.ProjectileReturn is not null||request.MoonSupport is not null||selected is null||selected.Formation!=Formation||actor is null||actor.Record.BaseBattlePower!=BeforePower)throw new InvalidDataException("Invalid observed native power-boost transition.");
        var expected=actor.Record.ToRecord();if((BeforeMask&(1<<Formation))==0)PcGuardSkills.BoostPower(expected);
        if(expected.BaseBattlePower!=AfterPower)throw new InvalidDataException("Power-boost transition changed its actual BP result.");_ = Input();
    }
}
public sealed partial class PcSession
{
    private static void ValidateNativePowerBoost(PcBattleState battle,int index,PcNativeSelectedSkillRequest request)
    {
        if(request.PowerBoost is not{} transition){if(request.Action==44)throw new InvalidDataException("Captured power boost lost its observed result.");return;}
        transition.Validate(request);var value=battle.Events[index];
        if(value.Kind!=PcBattleEventKind.PowerBoost||value.Damage!=0||value.Missed||value.Ko||request.ActionStartEvent is not{} first||battle.NativeActionCompletions is null||!battle.NativeActionCompletions.Values.Any(c=>c.FirstEvent==first&&c.Actor==value.Actor&&c.EnemyActor==value.EnemyActor&&c.LastEvent>=index&&(c.EnemyActor?c.Enemies:c.Party).Any(r=>r.Index==c.Actor&&r.Record.BaseBattlePower==transition.AfterPower)))throw new InvalidDataException("Power boost differs from its actual event/copyback.");
    }
}
