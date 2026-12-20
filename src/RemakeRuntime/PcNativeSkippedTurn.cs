using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeCore.Random;

namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private void CaptureNativeSkippedTurn(BattleRecord[] players,BattleRecord[] enemies,
        int actor,bool enemy,int target,OriginalRandomState random)
    {
        if (Content.NativeBattleGraphics is null || State.Battle!.RaditzStage!=PcRaditzStage.Free ||
            InKingKaiTraining || InGravityTraining || InPiccoloTraining) return;
        var battle=State.Battle;
        var terrain=BattleTerrain;
        var art=Data.BattleArtwork!;
        var environment=new EffectOrdinarySkillEnvironment(checked((byte)State.Map),BattleVisualFlags,
            checked((byte)battle.Encounter),CombatBackgroundIndex(terrain),
            checked((byte)terrain),State.Flying,unchecked((ushort)State.Ticks),FrameCounter,
            State.Party.Any(row=>row.Kaioken is {PreviousActive:true})){BountyCourse=InBountyCourse};
        var request=PcNativeSelectedSkillRequest.Capture(players,enemies,
            battle.Enemies.Select(row=>row.FormationSlot).ToArray(),actor,enemy,target,new(0,0,0),
            battle.RetainedAttackModifier,random.AttackByte,0,8,battle.RepeatedCount,environment,
            random.Attack,random.Defense,0x15) with
        {StatusSkipped=true,OwnsGraphicsEntry=true,CaptionSpeed=checked((byte)TextSpeed)};
        request=request with {Header=new(random.Attack,random.Defense,request.Result.Modifier,0x55,[])
            {Party=request.Party,Enemies=request.Enemies}};
        (battle.NativeSkills??=[]).Add(battle.Events.Count-1,request);
    }

    private static void ValidateNativeSkippedTurn(PcBattleState battle,int index,PcNativeSelectedSkillRequest request)
    {
        if(!request.StatusSkipped)return;
        var value=battle.Events[index];
        if(!request.OwnsGraphicsEntry || request.Header is not {VisualId:0x55,SuperSaiyan:false,Kaioken:null} ||
            request.PhysicalEntry is not null || request.HelperSupport is not null || request.EscapeAttempt is not null ||
            request.Group is not null || request.ProjectileReturn is not null || request.MoonSupport is not null ||
            request.Copy is not null || request.BodySwitch is not null || request.DefenseBoost is not null ||
            request.SpiritBombCharge is not null || value.Kind!=PcBattleEventKind.StatusSkipped ||
            value.Damage!=0 || !value.Missed || value.Ko ||
            !EffectOrdinarySkillInitializer.SupportsSkippedTurn(request.Input(request.Environment.Clock4F,request.Environment.Clock51)))
            throw new InvalidDataException("Captured skipped turn differs from its source status entry.");
    }
}
