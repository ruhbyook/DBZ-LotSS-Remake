using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
namespace DbzLotss.RemakeRuntime;

public enum PcThirdFriezaPhase { Introduction,ThirdBattle,DropReceipt,TransformThreat,SurrogateBattle,ArrivalCaption,EarlySurrogateVictory,TransformPlayback,ArrivalPlayback,DendeDeathPlayback,TransformAnnouncement }
public sealed class PcThirdFriezaState
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcTransformationState? Transformation { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcEndingState? Ending { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? ArrivalFrame { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcGokuReturnState? Return {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcIslandBattleEntry? Island {get;set;}
    public PcThirdFriezaPhase Phase { get; set; }
    public int OriginX { get; set; }
    public int OriginY { get; set; }
    public bool Rewarded { get; set; }
    public bool DropAdded { get; set; }
    public bool DendeThreat { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool NativeTransformDialogue {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcDendeDeathPlayback? DendeDeath {get;set;}
    public PcFighter? ThirdOpponent { get; set; }
    public PcFighter? SurrogateOpponent { get; set; }
    public PcBattleState? SuspendedBattle { get; set; }
    public int SurrogateRound { get; set; }
    public int[] ReadyOrder { get; set; }=[];
}
public sealed class PcLateFriezaField
{
    public PcFighter Opponent { get; set; }=new();
    public int Round { get; set; }
    public int[] ReadyOrder { get; set; }=[];
}
public static class PcPsychoBeam
{
    public static BattleResultState Apply(BattleRecord target,BattleResultState result,byte latch)
    {
        if(result.HitCount==0)return new(0,0,result.Damage24);
        StatusCounterMechanics.Apply(target,8,(byte)((latch&1)+1));return new(result.HitCount,2,result.Damage24);
    }
}
public sealed partial class PcSession
{
    private bool InThirdFrieza=>State.Story?.ThirdFrieza is not null;
    private void BeginThirdFrieza()
    {
        if(State.Map!=24||State.RoomDoor is not null||State.PendingFieldScript!=63||State.ChaseField?.FollowingRequested!=true||State.Flying)throw new InvalidOperationException("No following Frieza battle request.");
        State.PendingFieldScript=null;State.ChaseField.FollowingRequested=false;
        var n=new PcThirdFriezaState{OriginX=State.X,OriginY=State.Y};State.Story=new(){Stage=PcStoryStage.NamekThirdFrieza,ThirdFrieza=n};
        BeginBattleCore(85);n.SuspendedBattle=State.Battle;State.Battle=null;State.Phase=PcPhase.Field;State.Story.Scene=new(){Kind=PcEarlySceneKind.NamekThirdFrieza};
        if(State.ChaseField.IslandArrival is{} island)BeginIslandBattleEntry(island);else StartMessage(280);
    }
    private void ContinueThirdFriezaDialogue()
    {
        var n=State.Story!.ThirdFrieza!;
        switch(n.Phase)
        {
            case PcThirdFriezaPhase.Introduction:
                if(BeginIslandBattleClosing())break;
                State.Battle=n.SuspendedBattle!;n.SuspendedBattle=null;State.Phase=PcPhase.Battle;State.Story.Scene=null;n.Phase=PcThirdFriezaPhase.ThirdBattle;break;
            case PcThirdFriezaPhase.DropReceipt:FinishThirdFriezaReward();break;
            case PcThirdFriezaPhase.TransformThreat:
                if(n.NativeTransformDialogue&&(Data.Transformations?.FinalFormFilm is null||n.DendeThreat&&Data.Transformations.FinalFormFilm.Healer is null)){n.Phase=PcThirdFriezaPhase.TransformAnnouncement;StartThirdTransformationText(61);break;}
                goto case PcThirdFriezaPhase.TransformAnnouncement;
            case PcThirdFriezaPhase.TransformAnnouncement:
                if(BeginTransformation(55))n.Phase=PcThirdFriezaPhase.TransformPlayback;else FinishThirdFriezaTransformation();break;
            case PcThirdFriezaPhase.ArrivalCaption:
                if(Data.LateGoku is not null){n.Phase=PcThirdFriezaPhase.ArrivalPlayback;n.ArrivalFrame=0;}else FinishThirdFriezaArrival();break;
            default:throw new InvalidOperationException("No third-form dialogue continuation.");
        }
    }
    private void CompleteThirdFriezaVictory()
    {
        if(State.Story!.ThirdFrieza!.Ending is not null){CompleteOptionalVegetaVictory();return;}
        var n=State.Story!.ThirdFrieza!;var b=State.Battle!;
        if(n.Phase==PcThirdFriezaPhase.ThirdBattle)n.Transformation=PrepareTransformation(b,55);
        RestoreBattlePower();RemoveVegetaSupport(b);foreach(var p in State.Party)p.BattleDefense=null;
        if(n.Phase==PcThirdFriezaPhase.SurrogateBattle)
        {
            n.SurrogateOpponent=CloneFighter(b.Enemies.Single());n.SurrogateRound=b.Round-1;State.Battle=null;State.Phase=PcPhase.Field;n.Phase=PcThirdFriezaPhase.EarlySurrogateVictory;State.Story.Scene=new(){Kind=PcEarlySceneKind.NamekThirdFrieza};return;
        }
        if(n.Phase!=PcThirdFriezaPhase.ThirdBattle||b.Encounter!=85)throw new InvalidOperationException("No third-form victory.");
        n.ThirdOpponent=CloneFighter(b.Enemies.Single());State.Battle=null;State.Phase=PcPhase.Field;State.Story.Scene=new(){Kind=PcEarlySceneKind.NamekThirdFrieza};
        // Strict source thresholds reject both empty rows,including latch0.
        if(Data.BattleDropChoices[b.Encounter][State.AttackRandom&15].Length>0&&State.Inventory.Count<24)
        {
            State.Inventory.Add(new(0,0));n.DropAdded=true;n.Phase=PcThirdFriezaPhase.DropReceipt;State.Dialogue=new(){Script=65536+100,SourceKind="item",SourceValue=0,Money=20000};PumpDialogue();
        }
        else FinishThirdFriezaReward();
    }
    private void FinishThirdFriezaTransformation()
    {
        var n=State.Story!.ThirdFrieza!;var preceding=n.Transformation?.Player;n.Transformation=null;
        if(TryBeginDendeDeath(preceding))return;
        n.DendeDeath=null;
        // 05:983A installs fresh group6E/actor104, not ordinary56.
        n.Phase=PcThirdFriezaPhase.SurrogateBattle;State.Story.Scene=null;BeginBattleCore(110);State.Battle!.Round=2;
    }
    private void FinishThirdFriezaReward()
    {
        var n=State.Story!.ThirdFrieza!;if(n.Rewarded)throw new InvalidOperationException("Third-form XP already granted.");
        AwardExperience(Data.Actor(55).Experience);n.Rewarded=true;
        n.DendeThreat=State.Party.Any(p=>p.ToRecord(Data).SlotFlags>=128&&(p.RosterIdentity??p.Curve)==11);
        n.Phase=PcThirdFriezaPhase.TransformThreat;
        n.NativeTransformDialogue=Data.Messages.Any(m=>m.Id==65536+257);
        if(n.NativeTransformDialogue)StartThirdTransformationText(257);else StartMessage(n.DendeThreat?281:280);
    }
    private void StartThirdTransformationText(int message)
    {StartMessage(65536+message);State.Dialogue!.SourceKind="actor";State.Dialogue.SourceValue=55;}
    private void TryThirdFriezaArrival()
    {
        if(State.Phase!=PcPhase.Battle||State.Story?.ThirdFrieza is not{Phase:PcThirdFriezaPhase.SurrogateBattle} n||State.Battle is not{Encounter:110,Round:>=5} b||b.EventCursor!=b.Events.Count)return;
        n.SurrogateOpponent=CloneFighter(b.Enemies.Single());n.SurrogateRound=b.Round-1;RestoreBattlePower();RemoveVegetaSupport(b);foreach(var p in State.Party)p.BattleDefense=null;
        n.ReadyOrder=State.Party.Where(p=>p.ToRecord(Data).SlotFlags>=192).Select(p=>p.RosterIdentity??p.Curve!.Value).ToArray();
        StoreActiveParty();var goku=CloneFighter(State.StoredParty.Single(p=>(p.RosterIdentity??p.Curve)==0));
        State.Party=[goku];State.Battle=null;State.Phase=PcPhase.Field;QuestFlag(8,true);State.ChaseField!.Encounters=0;State.Region=0; State.FieldEncounterInitialized=false;State.EncounterRate=0;
        State.WorldPlayerGroup=0;n.Phase=PcThirdFriezaPhase.ArrivalCaption;State.Story.Scene=new(){Kind=PcEarlySceneKind.NamekThirdFrieza};
        if(Data.LateGoku?.Return is not null)StartGokuReturn();else StartMessage(135);
        // Caption135 precedes the finite header19 movie. Retain the actual
        // living104; neither the movie nor this handoff awards battle XP.
    }
    private void FinishThirdFriezaArrival()
    {
        var n=State.Story!.ThirdFrieza!;n.ArrivalFrame=null;n.Return=null;
        State.X=1968;State.Y=864;State.Facing=0;State.Flying=false;State.WorldPlayerGroup=0;
        var goku=State.Party.Single(p=>(p.RosterIdentity??p.Curve)==0);GrantScriptedLevels(goku,(49-goku.Level)&255);
        State.LateFriezaField=new(){Opponent=CloneFighter(n.SurrogateOpponent!),Round=n.SurrogateRound,ReadyOrder=n.ReadyOrder.ToArray()};
        State.ChaseField!.Counter=1;State.EncounterDelay=59;State.Story=null;
    }
    private static void ValidateLateFriezaField(PcSave s)
    {
        if(s.LateFriezaField is not{} f)return;
        if(f.Opponent is not{Curve:null,Hp:>0}||!EnemyHasIdentity(f.Opponent,104)||f.Round!=4||f.ReadyOrder is null||f.ReadyOrder.Length is <1 or >9||!f.ReadyOrder.SequenceEqual(f.ReadyOrder.Distinct())||f.ReadyOrder.Any(c=>!s.StoredParty.Any(p=>(p.RosterIdentity??p.Curve)==c))||!s.StoryFlags.Contains("quest:8"))throw new InvalidDataException("Invalid retained late Frieza field.");
    }
    private static void ValidateThirdFrieza(PcSave s,PcGameData data)
    {
        if(s.Story!.ThirdFrieza?.Ending is not null){ValidateEnding(s,data);return;}
        ValidateIslandBattle(s,data);ValidateDendeDeath(s,data);ValidateGokuReturn(s,data);
        var n=s.Story!.ThirdFrieza;
        if(n is null||!Enum.IsDefined(n.Phase)||s.Map!=24||s.RoomDoor is not null||s.Flying||s.PendingFieldScript is not null||s.LateFriezaField is not null||s.FirstFriezaField is not null||s.ChaseField is not{FollowingRequested:false,Encounters:0,Repeats:0}||s.X!=n.OriginX||s.Y!=n.OriginY||s.Story.RemainingTicks!=0)throw new InvalidDataException("Invalid third Frieza owner.");
        if(typeof(PcStoryState).GetProperties().Any(p=>p.Name is not(nameof(PcStoryState.ThirdFrieza) or nameof(PcStoryState.Scene) or nameof(PcStoryState.Stage) or nameof(PcStoryState.RemainingTicks))&&p.GetValue(s.Story) is not null))throw new InvalidDataException("Conflicting third Frieza owner.");
        var arrival=n.Phase is PcThirdFriezaPhase.ArrivalCaption or PcThirdFriezaPhase.ArrivalPlayback;
        if(n.Return is null&&(n.Phase==PcThirdFriezaPhase.ArrivalPlayback?(data.LateGoku is null||n.Ending is not null||n.ArrivalFrame is null or <0||n.ArrivalFrame>=data.LateGoku.Frames.Length):n.ArrivalFrame is not null))throw new InvalidDataException("Invalid late Goku movie frame.");
        var battle=n.Phase is PcThirdFriezaPhase.ThirdBattle or PcThirdFriezaPhase.SurrogateBattle;var group=n.Phase==PcThirdFriezaPhase.ThirdBattle?85:110;
        if(battle?(s.Phase is not(PcPhase.Battle or PcPhase.Victory or PcPhase.Defeat)||s.Battle is not{} b||b.Encounter!=group||b.Enemies.Count!=1||!EnemyHasIdentity(b.Enemies[0],group==85?55:104)||s.Story.Scene is not null||s.Dialogue is not null):s.Phase!=PcPhase.Field||s.Battle is not null||s.Story.Scene is not{Kind:PcEarlySceneKind.NamekThirdFrieza,Frames:0,Step:0,Timer:0,PlayerX:0,PlayerY:0,Takeoff:0,ExitFadeTicks:0,Departure:null} scene||scene.Actors.Count!=0)throw new InvalidDataException("Invalid third Frieza battle/field phase.");
        if(n.Phase==PcThirdFriezaPhase.Introduction?(n.SuspendedBattle is not{Encounter:85,Round:1,EventCursor:0} retained||retained.Events.Count!=0||retained.Enemies.Count!=1||retained.Enemies[0] is not{Id:55,Hp:500,Ki:400}):n.SuspendedBattle is not null)throw new InvalidDataException("Invalid retained third-form introduction.");
        var rewarded=n.Phase>=PcThirdFriezaPhase.TransformThreat;
        if(n.Rewarded!=rewarded||n.DropAdded&&n.Phase<PcThirdFriezaPhase.DropReceipt||n.Phase==PcThirdFriezaPhase.DropReceipt&&(!n.DropAdded||s.Inventory.Count==0||s.Inventory[^1].Id!=0))throw new InvalidDataException("Invalid third-form XP/drop stage.");
        if(n.Phase<PcThirdFriezaPhase.DropReceipt?n.ThirdOpponent is not null:n.ThirdOpponent is not{BodyFlags:0}||!EnemyHasIdentity(n.ThirdOpponent,55)||n.ThirdOpponent.BodyChangeOrigin is null&&n.ThirdOpponent.Hp>50)throw new InvalidDataException("Invalid retained third-form withdrawal.");
        if(arrival?n.SurrogateOpponent is not{Hp:>0}||!EnemyHasIdentity(n.SurrogateOpponent,104)||n.SurrogateRound!=4||s.Party.Count!=1||(s.Party[0].RosterIdentity??s.Party[0].Curve)!=0||s.WorldPlayerGroup!=0||!s.StoryFlags.Contains("quest:8"):n.Phase==PcThirdFriezaPhase.EarlySurrogateVictory?!EnemyHasIdentity(n.SurrogateOpponent,104)||!EnemyDefeated(n.SurrogateOpponent)||n.SurrogateRound is <1 or >3:n.SurrogateOpponent is not null||n.SurrogateRound!=0)throw new InvalidDataException("Invalid actual surrogate outcome.");
        if(arrival&&(n.ReadyOrder is not{Length:>0}||s.StoredParty.All(p=>(p.RosterIdentity??p.Curve)!=0))||n.Phase<PcThirdFriezaPhase.TransformThreat&&n.DendeThreat)throw new InvalidDataException("Invalid arrival prerequisites/threat flag.");
        if(n.ReadyOrder is null||!n.ReadyOrder.SequenceEqual(n.ReadyOrder.Distinct())||n.ReadyOrder.Any(c=>!s.StoredParty.Any(p=>(p.RosterIdentity??p.Curve)==c))||!arrival&&n.ReadyOrder.Length!=0)throw new InvalidDataException("Invalid arrival stored roster.");
        var message=n.Phase switch{PcThirdFriezaPhase.Introduction=>n.Island?.Frame is not null?0:280,PcThirdFriezaPhase.DropReceipt=>65536+100,PcThirdFriezaPhase.TransformThreat=>n.NativeTransformDialogue?65536+257:n.DendeThreat?281:280,PcThirdFriezaPhase.TransformAnnouncement=>65536+61,PcThirdFriezaPhase.ArrivalCaption=>135,_=>0};
        var nativeText=n.NativeTransformDialogue&&n.Phase is PcThirdFriezaPhase.TransformThreat or PcThirdFriezaPhase.TransformAnnouncement;
        if(message==0?s.Dialogue is not null:s.Dialogue is not{} d||d.Script!=message||d.Npc is not null||d.PendingGift is not null||d.UnportedEvent is not null||d.Choice is not null||d.WaitTicks!=0||d.StopBeforeOperation is not null||d.TargetValue is not null||d.SourceKind!=(nativeText?"actor":n.Phase==PcThirdFriezaPhase.DropReceipt?"item":null)||d.SourceValue!=(nativeText?55:n.Phase==PcThirdFriezaPhase.DropReceipt?0:null)||d.Money!=(n.Phase==PcThirdFriezaPhase.DropReceipt?20000:0))throw new InvalidDataException("Invalid third Frieza narration.");
        if(n.Phase==PcThirdFriezaPhase.SurrogateBattle&&s.Battle is{} fight&&(fight.Round is <2 or >5||fight.Round==5&&(s.Phase!=PcPhase.Battle||fight.EventCursor==fight.Events.Count)))throw new InvalidDataException("Invalid surrogate round boundary.");
    }
}
