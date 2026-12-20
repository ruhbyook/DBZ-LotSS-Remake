using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeCore.Random;

namespace DbzLotss.RemakeRuntime;

public sealed record PcNativeEscapeAttempt(bool Pursued, int? Pursuer);

public sealed partial class PcSession
{
    private void CaptureNativeEscapeAttempt(BattleRecord[] players, BattleRecord[] enemies,
        int enemy, int originalTarget, int pursuer, bool pursued, OriginalRandomState random)
    {
        if (Content.NativeBattleGraphics is null || State.Battle!.RaditzStage != PcRaditzStage.Free ||
            InKingKaiTraining || InGravityTraining || InPiccoloTraining) return;
        var battle = State.Battle;
        var player = pursuer < 0 ? originalTarget : pursuer;
        var terrain = BattleTerrain;
        var environment = new EffectOrdinarySkillEnvironment(checked((byte)State.Map),
            BattleVisualFlags,checked((byte)battle.Encounter),
            CombatBackgroundIndex(terrain),
            checked((byte)terrain),State.Flying,unchecked((ushort)State.Ticks),FrameCounter,
            State.Party.Any(row=>row.Kaioken is {PreviousActive:true})) {BountyCourse=InBountyCourse};
        var request = PcNativeSelectedSkillRequest.Capture(players,enemies,
            battle.Enemies.Select(row=>row.FormationSlot).ToArray(),enemy,true,player,new(0,0,0),
            battle.RetainedAttackModifier,random.AttackByte,0,1,battle.RepeatedCount,environment,
            random.Attack,random.Defense,0x16) with
        {
            Action=0, EscapeAttempt=new(pursued,pursuer < 0 ? null : pursuer),
            OwnsGraphicsEntry=true,CaptionSpeed=checked((byte)TextSpeed)
        };
        request = request with {Header=new(random.Attack,random.Defense,request.Result.Modifier,0x5E,[])
            {Party=request.Party,Enemies=request.Enemies}};
        (battle.NativeSkills ??= []).Add(battle.Events.Count-1,request);
    }

    private PcNativeSelectedSkillRequest? CaptureNativePursuit(BattleRecord[] players,BattleRecord[] enemies,
        int actor,int target,BattleResultState result,byte modifier,byte repeated,OriginalRandomState? random)
    {
        var battle=State.Battle!;
        var parentIndex=battle.Events.FindLastIndex(value=>value.Kind==PcBattleEventKind.EscapeAttempt);
        if (random is null || battle.NativeSkills?.GetValueOrDefault(parentIndex) is not
            {EscapeAttempt:{Pursued:true}} parent || parent.Player!=actor || parent.Enemy!=target) return null;
        return PcNativeSelectedSkillRequest.Capture(players,enemies,
            battle.Enemies.Select(row=>row.FormationSlot).ToArray(),actor,false,target,result,modifier,
            random.AttackByte,0,1,repeated,parent.Environment with
            {Clock4F=unchecked((ushort)State.Ticks),Clock51=FrameCounter},random.Attack,random.Defense,0x12) with
        {
            PhysicalEntry=new(EffectPhysicalContinuationKind.Pursuit,0,parentIndex),
            OwnsGraphicsEntry=true,CaptionSpeed=checked((byte)TextSpeed)
        };
    }

    private static void ValidateNativeEscape(PcBattleState battle,int index,PcNativeSelectedSkillRequest request)
    {
        if (request.EscapeAttempt is not { } escape) return;
        var next=index+1;
        var pursuer=escape.Pursuer is {} slot ? request.Party.SingleOrDefault(row=>row.Index==slot)?.Record : null;
        var selectedPursuer=request.Party.FirstOrDefault(row=>(row.Record.SlotFlags&64)!=0 &&
            (CardBattlePowerAttribute(row.Record.CardId)&127)==15)?.Index;
        var canPursue=pursuer is not null && (CardBattlePowerAttribute(pursuer.CardId)&128)==0 && request.Result.Latch<128;
        if (!request.OwnsGraphicsEntry || request.Header is not {VisualId:0x5E,SuperSaiyan:false,Kaioken:null} ||
            request.PhysicalEntry is not null || request.HelperSupport is not null || request.Group is not null ||
            request.ProjectileReturn is not null || request.MoonSupport is not null || request.Copy is not null ||
            request.BodySwitch is not null || request.DefenseBoost is not null || request.SpiritBombCharge is not null ||
            !EffectOrdinarySkillInitializer.SupportsEscape(request.Input(request.Environment.Clock4F,request.Environment.Clock51)) ||
            battle.Events[index].Kind!=PcBattleEventKind.EscapeAttempt || battle.Events[index].Damage!=0 ||
            battle.Events[index].Missed || battle.Events[index].Ko || escape.Pursuer!=selectedPursuer ||
            escape.Pursued!=canPursue || next>=battle.Events.Count ||
            battle.Events[next].Kind!=(escape.Pursued?PcBattleEventKind.Pursuit:PcBattleEventKind.EnemyEscape) ||
            battle.Events[next].Target!=request.Enemy ||
            escape.Pursuer is {} selected && ((uint)selected>=request.Party.Length || request.Player!=selected ||
                pursuer is null || (pursuer.SlotFlags&64)==0 || (CardBattlePowerAttribute(pursuer.CardId)&127)!=15) ||
            escape.Pursued && (escape.Pursuer is null || battle.Events[next].EnemyActor ||
                battle.Events[next].Actor!=escape.Pursuer) ||
            !escape.Pursued && (!battle.Events[next].EnemyActor || battle.Events[next].Actor!=request.Enemy))
            throw new InvalidDataException("Captured escape differs from its source turn.");
    }

    private static void ValidateNativePursuit(PcBattleState battle,int index,PcNativeSelectedSkillRequest request)
    {
        var entry=request.PhysicalEntry!;
        if (entry.ParentEvent!=index-1 || battle.NativeSkills?.GetValueOrDefault(entry.ParentEvent) is not
            {EscapeAttempt:{Pursued:true}} parent || parent.Player!=request.Player || parent.Enemy!=request.Enemy ||
            battle.Events[index].Kind!=PcBattleEventKind.Pursuit || request.Header is not null || request.Group is not null ||
            request.EscapeAttempt is not null || request.Result.Flow!=1 || request.Result.Hits!=240 || request.Result.Rank<1 ||
            !entry.Input().Supports(request.Input(request.Environment.Clock4F,request.Environment.Clock51)))
            throw new InvalidDataException("Captured pursuit lost its original escape entry.");
    }

    private PcBattleEvent? CompleteNativeEscapeExit(PcBattleState battle,int attempt)
    {
        var value=AdvanceEvent();
        if (battle.NativeSkills?.GetValueOrDefault(attempt)?.EscapeAttempt is not {Pursued:false} ||
            battle.NativeGraphicsResidency is null || battle.EventCursor!=attempt+1 ||
            battle.Events[battle.EventCursor].Kind!=PcBattleEventKind.EnemyEscape) return value;
        // The source retires the fleeing actor at this readiness boundary.
        // Both public events belong to that completed animation.
        nativeCompletedGraphicsEvent=battle.EventCursor;
        AdvanceEvent();
        return value;
    }
}
