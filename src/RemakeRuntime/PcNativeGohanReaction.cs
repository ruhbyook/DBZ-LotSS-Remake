using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Actions;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeCore.Random;

namespace DbzLotss.RemakeRuntime;

public sealed record PcNativeGohanReaction(bool Rage,byte State,int Event)
{
    internal EffectGohanReaction Input()=>new(Rage,State);
}

public sealed partial class PcSession
{
    private void CaptureNativeGohanFear(BattleRecord[] players,BattleRecord[] enemies,
        int actor,int target,ActionListEntry action,byte latch,OriginalRandomState random)
    {
        if(Content.NativeBattleGraphics is null || State.Battle!.RaditzStage!=PcRaditzStage.Free ||
            InKingKaiTraining || InGravityTraining || InPiccoloTraining)return;
        var before=CaptureNativeSelectionBefore(players,enemies,actor,false,target,action,latch,random);
        if(before is null)return;
        var battle=State.Battle;var art=Data.BattleArtwork!;var terrain=BattleTerrain;
        var environment=new EffectOrdinarySkillEnvironment(checked((byte)State.Map),BattleVisualFlags,
            checked((byte)battle.Encounter),CombatBackgroundIndex(terrain),
            checked((byte)terrain),State.Flying,unchecked((ushort)State.Ticks),FrameCounter,
            State.Party.Any(row=>row.Kaioken is {PreviousActive:true})){BountyCourse=InBountyCourse};
        var request=PcNativeSelectedSkillRequest.Capture(before.Party.Select(row=>row.Record.ToRecord()).ToArray(),
            before.Enemies.Select(row=>row.Record.ToRecord()).ToArray(),battle.Enemies.Select(row=>row.FormationSlot).ToArray(),
            actor,false,target,new(0,0,0),battle.RetainedAttackModifier,latch,0,0,battle.RepeatedCount,environment,
            random.Attack,random.Defense,0) with {OwnsGraphicsEntry=true,CaptionSpeed=checked((byte)TextSpeed),
                GohanReaction=new(false,battle.GohanState,battle.Events.Count-1)};
        request=request with {Header=new(random.Attack,random.Defense,request.Result.Modifier,0xEE,[])
            {Party=request.Party,Enemies=request.Enemies}};
        (battle.NativeSkills??=[]).Add(battle.Events.Count-1,request);
    }

    private PcNativeSelectedSkillRequest BindNativeGohanRage(PcNativeSelectedSkillRequest request)
    {
        if(request.EnemyAttacks || request.Group is {Ordinal:>0})return request;
        var battle=State.Battle!;var index=(request.Group?.HeaderEvent??battle.Events.Count)-1;
        if(index<0 || battle.Events[index] is not {Kind:PcBattleEventKind.GohanRage,EnemyActor:false} prefix ||
            prefix.Actor!=request.Player || prefix.Target!=request.Enemy || prefix.Action!=request.Action)return request;
        return request with {GohanReaction=new(true,battle.GohanState,index)};
    }

    private static bool NativeGohanRagePrefix(PcBattleState battle,int index)
    {
        if((uint)index>=battle.Events.Count || battle.Events[index].Kind!=PcBattleEventKind.GohanRage)return false;
        var next=index+1;
        if(next<battle.Events.Count&&battle.Events[next].Kind==PcBattleEventKind.GroupAttack)next++;
        return battle.NativeSkills?.GetValueOrDefault(next) is {Header:not null,GohanReaction:{Rage:true} reaction} &&
            reaction.Event==index;
    }

    private static void ValidateNativeGohanReaction(PcBattleState battle,int index,PcNativeSelectedSkillRequest request)
    {
        if(request.GohanReaction is not {} reaction)return;
        if(!request.OwnsGraphicsEntry || request.StatusSkipped || request.Header is not {SuperSaiyan:false,Kaioken:null} ||
            request.Header.Party is null || request.Header.Enemies is null || request.EnemyAttacks ||
            request.PhysicalEntry is not null || request.ProjectileReturn is not null || request.HelperSupport is not null ||
            request.MoonSupport is not null || request.EscapeAttempt is not null || request.Copy is not null ||
            request.BodySwitch is not null || request.DefenseBoost is not null ||
            !reaction.Input().Supports(request.Input(request.Environment.Clock4F,request.Environment.Clock51)))
            throw new InvalidDataException("Captured Gohan reaction lost its selected source entry.");
        var start=reaction.Event;
        if(reaction.Rage)
        {
            if(start<0 || start>=index || start!=(request.Group?.HeaderEvent??index)-1 ||
                request.Group is {Ordinal:>0} || !NativeGohanRagePrefix(battle,start) ||
                battle.Events[start] is not {Kind:PcBattleEventKind.GohanRage,EnemyActor:false} prefix ||
                prefix.Actor!=request.Player || prefix.Target!=request.Enemy || prefix.Action!=request.Action)
                throw new InvalidDataException("Captured Gohan rage lost its original action prefix.");
        }
        else if(start!=index || request.Group is not null || request.SpiritBombCharge is not null ||
            request.Header.VisualId!=0xEE || battle.Events[index] is not {Kind:PcBattleEventKind.GohanFear,Damage:0,Missed:false,Ko:false})
            throw new InvalidDataException("Captured Gohan fear differs from its skipped selected action.");
    }
}
