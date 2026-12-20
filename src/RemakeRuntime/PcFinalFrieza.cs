namespace DbzLotss.RemakeRuntime;

public enum PcFinalFriezaPhase { IntroDelay,Introduction,Battle,DropReceipt,EndingRequest }
public sealed class PcFinalFriezaState
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcEndingState? Ending { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcFinalApproachState? Approach {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? IntroFrame {get;set;}
    public PcFinalFriezaPhase Phase { get; set; }
    public int OriginX { get; set; }
    public int OriginY { get; set; }
    public int Remaining { get; set; }
    public int InitialPartyCount { get; set; }
    // 05:A9E2: pending deaths in this battle, using the seven source classes.
    // Null preserves older saves; their first round reconstructs known KOs.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public byte? KnockoutMask { get; set; }
    public bool Transformed { get; set; }
    // The source support constructor overwrites physical slot nine. Retain
    // that history after its temporary actor and the battle have been retired.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool SupportDisplacedGoku { get; set; }
    public bool Rewarded { get; set; }
    public bool DropAdded { get; set; }
    public PcFighter? Opponent { get; set; }
}
public sealed partial class PcSession
{
    private bool InFinalFrieza=>State.Story?.FinalFrieza is not null;
    private bool FinalFriezaNeedsTicks=>EndingNeedsTicks||NativeFinalApproachActive||State.Story?.FinalFrieza is{Phase:PcFinalFriezaPhase.IntroDelay}&&State.Dialogue is null;
    private void BeginFinalFrieza()
    {
        if(State.Map!=24||State.RoomDoor is not null||State.Flying||State.PendingFieldScript!=64||State.LateFriezaField is null||State.Party is not{Count:1}||State.Party[0] is not{Hp:>0} goku||(goku.RosterIdentity??goku.Curve)!=0)throw new InvalidOperationException("No final Frieza contact.");
        // 06:DD42 uses group6B only for a noncombat camera introduction. Do
        // not manufacture a combat round, placeholder enemy, reward or heal.
        // Original script06:DD42 begins by clearing01AE, retaining01AF.
        if(State.Scouter is{} scouter)scouter.Counter=0;
        State.PendingFieldScript=null;State.Story=new(){Stage=PcStoryStage.NamekFinalFrieza,FinalFrieza=new(){OriginX=State.X,OriginY=State.Y,Remaining=16,IntroFrame=Data.FinalApproach is null?0:null,Approach=Data.FinalApproach is null?null:new()},Scene=new(){Kind=PcEarlySceneKind.NamekFinalFrieza}};
    }
    private void TickFinalFrieza()
    {
        if(EndingNeedsTicks){TickEnding();return;}
        if(NativeFinalApproachActive){TickFinalApproach();return;}
        var n=State.Story!.FinalFrieza!;State.Ticks++;
        if(n.IntroFrame is{} frame)
        {n.IntroFrame=frame+1==PcFinalFriezaIntro.FrameCount?null:frame+1;return;}
        if(--n.Remaining==0){n.Phase=PcFinalFriezaPhase.Introduction;StartMessage(282);}
    }
    private void ContinueFinalFriezaDialogue()
    {
        var n=State.Story!.FinalFrieza!;
        if(n.Phase==PcFinalFriezaPhase.DropReceipt){FinishFinalFriezaReward();return;}
        if(n.Phase!=PcFinalFriezaPhase.Introduction)throw new InvalidOperationException("No final Frieza dialogue continuation.");
        // 03:C7D1 stores the active (grown) Goku, then restores his record and
        // the waiting ready order. Only HP/maxHP survive from cached104.
        StoreActiveParty();var f=State.LateFriezaField!;
        State.Party=new[]{0}.Concat(f.ReadyOrder).Select(id=>CloneFighter(State.StoredParty.Single(p=>(p.RosterIdentity??p.Curve)==id))).ToList();
        n.InitialPartyCount=State.Party.Count;n.KnockoutMask=0;n.Phase=PcFinalFriezaPhase.Battle;State.Story.Scene=null;BeginBattleCore(86);var b=State.Battle!;b.Round=3;
        // This scripted encounter bypasses ordinary automatic Scouter entry,
        // including a retained intro save with an active effect.
        b.ScouterScan=null;
        if(Data.FinalApproach?.Planning is not null)b.FinalPlanning=new();
        var foe=b.Enemies.Single();foe.Hp=f.Opponent.Hp;foe.MaxHp=f.Opponent.MaxHp;foe.Bp=Data.Actor(56).Bp;
    }
    private void CompleteFinalFriezaVictory()
    {
        if(State.Story!.FinalFrieza!.Ending is not null){CompleteOptionalVegetaVictory();return;}
        var n=State.Story!.FinalFrieza!;var b=State.Battle!;
        if(n.Phase!=PcFinalFriezaPhase.Battle||b.Encounter!=86||!EnemyHasIdentity(b.Enemies.Single(),56)||!EnemyDefeated(b.Enemies.Single()))throw new InvalidOperationException("No final Frieza victory.");
        RestoreBattlePower();RemoveVegetaSupport(b);foreach(var p in State.Party)p.BattleDefense=null;
        n.Opponent=CloneFighter(b.Enemies.Single());State.Battle=null;State.Phase=PcPhase.Field;State.Story.Scene=new(){Kind=PcEarlySceneKind.NamekFinalFrieza};
        if(Data.BattleDropChoices[b.Encounter][State.AttackRandom&15].Length>0&&State.Inventory.Count<24)
        {State.Inventory.Add(new(0,0));n.DropAdded=true;n.Phase=PcFinalFriezaPhase.DropReceipt;State.Dialogue=new(){Script=65536+100,SourceKind="item",SourceValue=0,Money=50000};PumpDialogue();}
        else FinishFinalFriezaReward();
    }
    private void FinishFinalFriezaReward()
    {
        var n=State.Story!.FinalFrieza!;if(n.Rewarded)throw new InvalidOperationException("Final Frieza XP already granted.");
        AwardExperience(Data.Actor(56).Experience);n.Rewarded=true;n.Phase=PcFinalFriezaPhase.EndingRequest;
        // 05:981A requests scene11 after group56 rewards. Preserve this
        // saved boundary; the next native story tick owns the first ending.
    }
    private static void ValidateFinalFrieza(PcSave s,PcGameData data)
    {
        var n=s.Story!.FinalFrieza;
        if(n is not null&&(n.KnockoutMask is >127||n.Phase<PcFinalFriezaPhase.Battle&&n.KnockoutMask is not null))throw new InvalidDataException("Invalid final battle knockout mask.");
        if(n?.IntroFrame is{} intro&&(n.Phase!=PcFinalFriezaPhase.IntroDelay||n.Remaining!=16||intro<0||intro>=PcFinalFriezaIntro.FrameCount))throw new InvalidDataException("Invalid final introduction camera clock.");
        if(n?.Ending is not null){if(n.Approach is not null)throw new InvalidDataException("Conflicting final entrance and ending owners.");ValidateEnding(s,data);return;}
        if(n is null||!Enum.IsDefined(n.Phase)||s.Map!=24||s.RoomDoor is not null||s.Flying||s.PendingFieldScript is not null||s.LateFriezaField is null||s.X!=n.OriginX||s.Y!=n.OriginY||s.Story.RemainingTicks!=0)throw new InvalidDataException("Invalid final Frieza owner.");
        if(s.LateFriezaField.ReadyOrder.Contains(0)||s.LateFriezaField.ReadyOrder.Length>8)throw new InvalidDataException("Invalid final waiting order.");
        if(typeof(PcStoryState).GetProperties().Any(p=>p.Name is not(nameof(PcStoryState.FinalFrieza) or nameof(PcStoryState.Scene) or nameof(PcStoryState.Stage) or nameof(PcStoryState.RemainingTicks))&&p.GetValue(s.Story) is not null))throw new InvalidDataException("Conflicting final Frieza owner.");
        if(n.Phase==PcFinalFriezaPhase.Battle)
        {
            if(s.Phase is not(PcPhase.Battle or PcPhase.Victory or PcPhase.Defeat)||s.Battle is not{Encounter:86,Round:>=3} b||b.Enemies.Count!=1||!EnemyHasIdentity(b.Enemies[0],56)||s.Story.Scene is not null||s.Dialogue is not null)throw new InvalidDataException("Invalid final Frieza battle.");
        }
        else if(s.Phase!=PcPhase.Field||s.Battle is not null||s.Story.Scene is not{Kind:PcEarlySceneKind.NamekFinalFrieza,Frames:0,Step:0,Timer:0,PlayerX:0,PlayerY:0,Takeoff:0,ExitFadeTicks:0,Departure:null} scene||scene.Actors.Count!=0)throw new InvalidDataException("Invalid final Frieza field.");
        if(n.Phase<=PcFinalFriezaPhase.Introduction&&(s.Party is not{Count:1}||s.Party[0].Hp<=0||(s.Party[0].RosterIdentity??s.Party[0].Curve)!=0))throw new InvalidDataException("Invalid final Goku introduction.");
        if(n.Phase==PcFinalFriezaPhase.IntroDelay?n.Remaining is <1 or >16:n.Remaining!=0)throw new InvalidDataException("Invalid final introduction wait.");
        if(n.Phase<PcFinalFriezaPhase.Battle?n.InitialPartyCount!=0||n.Transformed:n.InitialPartyCount is <1 or >9||n.InitialPartyCount!=s.LateFriezaField.ReadyOrder.Length+1)throw new InvalidDataException("Invalid final starting party count.");
        ValidateFinalGokuFormHistory(s,n);
        if(n.Rewarded!=(n.Phase==PcFinalFriezaPhase.EndingRequest)||n.DropAdded&&n.Phase<PcFinalFriezaPhase.DropReceipt||n.Phase==PcFinalFriezaPhase.DropReceipt&&(!n.DropAdded||s.Inventory.Count==0||s.Inventory[^1].Id!=0))throw new InvalidDataException("Invalid final reward receipt.");
        if(n.Phase<PcFinalFriezaPhase.DropReceipt?n.Opponent is not null:n.Opponent is not{Curve:null}||!EnemyHasIdentity(n.Opponent,56)||!EnemyDefeated(n.Opponent))throw new InvalidDataException("Invalid retained final opponent.");
        if(n.Approach is not null){ValidateFinalApproach(s,data);return;}
        var message=n.Phase switch{PcFinalFriezaPhase.Introduction=>282,PcFinalFriezaPhase.DropReceipt=>65536+100,_=>0};
        if(message==0?s.Dialogue is not null:s.Dialogue is not{} d||d.Script!=message||d.Npc is not null||d.PendingGift is not null||d.UnportedEvent is not null||d.Choice is not null||d.WaitTicks!=0||d.StopBeforeOperation is not null||d.TargetValue is not null||d.SourceKind!=(n.Phase==PcFinalFriezaPhase.DropReceipt?"item":null)||d.SourceValue!=(n.Phase==PcFinalFriezaPhase.DropReceipt?0:null)||d.Money!=(n.Phase==PcFinalFriezaPhase.DropReceipt?50000:0))throw new InvalidDataException("Invalid final narration.");
    }
}
