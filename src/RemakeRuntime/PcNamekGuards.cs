using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Power;
namespace DbzLotss.RemakeRuntime;

public enum PcNamekGuardPhase { Soldiers,DropReceipt,Wait,FriezaThreat,Transformation,Runner,RunnerEscape,AfterEscape,Aftermath,Cinematic,PreviewEntry,RunnerEntry,EscapeEntry,EscapeReturn }
public sealed class PcNamekGuardState
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? CinematicFrame { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? ReturnFrame {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNativeResultPlayback? ExitCaption {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? PreviewEntryFrame {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool FullMovie {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public long CinematicWaitTicks {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? RunnerEntryFrame {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public long RunnerWaitTicks {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? EscapeEntryFrame {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? EscapeReturnFrame {get;set;}
    public PcNamekGuardPhase Phase { get; set; }
    public int Wave { get; set; }
    public int Timer { get; set; }
    public int OriginX { get; set; }
    public int OriginY { get; set; }
    public int Reward { get; set; }
    public int? Drop { get; set; }
    public PcFighter? Preview { get; set; }
    public PcFighter? Runner { get; set; }
    public int RunnerRounds { get; set; }
}
public static class PcNamekGuardRules
{
    public static int Encounter(int wave)=>new[]{75,70,72}[wave];
    public static int Drop(int wave,int latch)
    {
        var rows=new[]{new[]{5,28,2,2},new[]{10,3,0,0},new[]{4,14,0,0}};var value=latch&15;var selected=-1;
        for(var i=0;i<4;i+=2){if(rows[wave][i]>value){value=15;selected=rows[wave][i+1];}else value-=rows[wave][i];}return selected;
    }
    public static bool Defeated(IReadOnlyList<BattleRecord> players,IReadOnlyList<bool>? roundEntry=null)
    {
        if(roundEntry is not null)
        {
            if(roundEntry.Count!=players.Count)throw new ArgumentException("Round-entry roster length differs.",nameof(roundEntry));
            // Previous-round KOs have left the original active roster by the
            // next hand. Retained PC party members can still be revived. A KO
            // during this round remains present for its original loss check.
            players=players.Where((_,index)=>roundEntry[index]).ToArray();
        }
        BattleRecord? Find(int kind)=>players.FirstOrDefault(p=>p.SlotFlags>=128&&(CardBattlePower.GetOriginalCardAttribute(p.CardId)&127)==kind);
        bool Down(BattleRecord p)=>(p.SlotFlags&64)==0||p.CurrentHp==0;
        var gohan=Find(9);if(gohan is not null)return Down(gohan)&&(Find(0) is not{} goku||Down(goku));
        return players.All(p=>(p.SlotFlags&0xC0)!=0xC0||p.CurrentHp==0);
    }
}
public sealed partial class PcSession
{
    private bool InNamekGuards=>State.Story?.Guards is not null;
    private bool NamekGuardsNeedsTicks=>GuardEscapeNeedsTicks||State.VictoryPresentation?.GuardWave is null&&(GuardRunnerEntryNeedsTicks||State.Story?.Guards?.PreviewEntryFrame is not null||GuardCinematicNeedsTicks||State.Story?.Guards?.Phase is PcNamekGuardPhase.Wait or PcNamekGuardPhase.AfterEscape);
    private void BeginNamekGuards()
    {
        if(State.Map!=24||State.RoomDoor is not null||State.Flying||State.PendingFieldScript!=62)throw new InvalidOperationException("No Namek guard contact.");
        State.PendingFieldScript=null;QuestFlag(0,true);BindNamekChaseField();
        State.Story=new(){Stage=PcStoryStage.NamekGuards,Guards=new(){OriginX=State.X,OriginY=State.Y}};BeginGuardWave();
    }
    private void BeginGuardWave()
    {
        var n=State.Story!.Guards!;n.Timer=0;n.ReturnFrame=null;n.ExitCaption=null;n.Phase=PcNamekGuardPhase.Soldiers;QuestFlag(18+n.Wave,true);State.Story.Scene=null;BeginBattleCore(PcNamekGuardRules.Encounter(n.Wave));
    }
    private void CompleteGuardVictory()
    {
        var battle=State.Battle!;var n=State.Story!.Guards!;RestoreBattlePower();RemoveVegetaSupport(battle);foreach(var p in State.Party)p.BattleDefense=null;
        if(n.Phase==PcNamekGuardPhase.Runner)
        {
            n.Runner=CloneFighter(battle.Enemies.Single());n.RunnerRounds=battle.Round;State.Battle=null;State.Phase=PcPhase.Field;FinishGuardRunner();return;
        }
        if(n.Phase!=PcNamekGuardPhase.Soldiers)throw new InvalidOperationException("No guard reward owner.");
        n.Reward=battle.Enemies.Where(p=>!p.Unavailable).Sum(p=>Data.Actor(State.EnemyCardIdentities[p.FormationSlot]).Experience);
        var drop=n.Reward==0?-1:PcNamekGuardRules.Drop(n.Wave,State.AttackRandom);State.Battle=null;State.Phase=PcPhase.Field;State.EncounterDelay=59;
        if(drop>=0&&State.Inventory.Count<24)
        {
            n.Drop=drop;State.Inventory.Add(new(drop,0));n.Phase=PcNamekGuardPhase.DropReceipt;
            State.Story.Scene=new(){Kind=PcEarlySceneKind.NamekGuards};
            if(State.VictoryPresentation?.GuardWave is null){State.Dialogue=new(){Script=65536+100,SourceKind="item",SourceValue=drop,Money=n.Reward};PumpDialogue();}
        }
        else FinishGuardReward();
    }
    private void FinishGuardReward()
    {
        var n=State.Story!.Guards!;if(n.Reward>0)AwardExperience(n.Reward);n.Reward=0;n.Drop=null;CleanupNamekFieldRecords();n.Wave++;n.Timer=0;n.Phase=PcNamekGuardPhase.Wait;State.Story.Scene=new(){Kind=PcEarlySceneKind.NamekGuards};
        if(n.Wave<=3&&Data.NamekGuardCinematic?.Return is not null)n.ReturnFrame=0;
    }
    private void TickNamekGuards()
    {
        if(TickGuardEscape())return;
        if(TickGuardRunnerEntry())return;
        if(TickGuardPreviewEntry())return;
        if(TickGuardReturn())return;
        if(GuardCinematicActive){TickGuardCinematic();return;}
        var n=State.Story!.Guards!;State.Ticks++;
        if(n.Phase==PcNamekGuardPhase.Wait)
        {
            if(++n.Timer!=32)return;n.Timer=0;
            if(n.Wave<3)BeginGuardWave();else{n.Phase=PcNamekGuardPhase.FriezaThreat;StartMessage(275);}
        }
        else if(n.Phase==PcNamekGuardPhase.AfterEscape)
        {if(++n.Timer!=8)return;n.Timer=0;if(State.Party.Any(p=>p.ToRecord(Data).SlotFlags>=128&&(p.RosterIdentity??p.Curve)==2))QuestFlag(1,true);n.Phase=PcNamekGuardPhase.Aftermath;StartMessage(278);}
        else throw new InvalidOperationException("No timed guard phase.");
    }
    private void ContinueNamekGuardDialogue()
    {
        var n=State.Story!.Guards!;
        switch(n.Phase)
        {
            case PcNamekGuardPhase.DropReceipt:FinishGuardReward();break;
            case PcNamekGuardPhase.FriezaThreat:
                QuestFlag(21,true);n.Phase=PcNamekGuardPhase.Transformation;n.Preview=PcFighter.Create(Data,54);
                var random=Random();n.Preview.Bp=DbzLotss.RemakeCore.Battle.Power.EnemyBattlePowerSetup.Adjust((int)n.Preview.Bp,random.AdvanceAttack(),Data.EnemyBpOffsets);Keep(random);if(!TryBeginGuardPreview())StartMessage(276);break;
            case PcNamekGuardPhase.Transformation:
                // Original event32 requests cinematic1A, then fresh group59.
                // The finite scene preserves its own real dialogue gates.
                // Older packs retain the prior handoff without another reward.
                if(!BeginGuardCinematic())BeginGuardRunner();break;
            case PcNamekGuardPhase.RunnerEscape:FinishGuardRunner();break;
            case PcNamekGuardPhase.Aftermath:BindNamekChaseField();ResetFrameCounterLow(1);State.Story=null;break;
            default:throw new InvalidOperationException("No guard conversation continuation.");
        }
    }
    private void TryGuardRunnerExit()
    {
        if(State.Phase!=PcPhase.Battle||State.Story?.Guards is not{Phase:PcNamekGuardPhase.Runner} n||State.Battle is not{Encounter:89,Round:>=3} battle||battle.EventCursor!=battle.Events.Count)return;
        RestoreBattlePower();RemoveVegetaSupport(battle);n.Runner=CloneFighter(battle.Enemies.Single());n.RunnerRounds=battle.Round-1;State.Battle=null;State.Phase=PcPhase.Field;State.Story.Scene=new(){Kind=PcEarlySceneKind.NamekGuards};
        // 83:DA16 clears01B0 before the withdrawal caption, including saves on277.
        BindNamekChaseField().Encounters=0;
        if(!TryBeginGuardEscapeEntry()){n.Phase=PcNamekGuardPhase.RunnerEscape;StartMessage(277);}
    }
    private void FinishGuardRunner()
    {
        var n=State.Story!.Guards!;BindNamekChaseField();
        // Early KO uses ordinary zero-XP victory and retains encounter history.
        // The timed withdrawal already cleared it in83:DA16 before caption277.
        CleanupNamekFieldRecords();State.NamekField??=new();State.NamekField.RemovedNpcs.Add(100);State.NamekField.GuardsComplete=true;State.EncounterDelay=59;
        State.Story.Scene=new(){Kind=PcEarlySceneKind.NamekGuards};n.Timer=0;if(!TryBeginGuardEscapeReturn())n.Phase=PcNamekGuardPhase.AfterEscape;
    }
    private static void ValidateNamekGuards(PcSave s,PcGameData data)
    {
        var n=s.Story!.Guards;
        if(n is not null){ValidateGuardCinematic(s,data);ValidateFullGuardFilm(s,data);ValidateGuardRunnerEntry(s,data);ValidateGuardEscape(s,data);}
        if(n is not null)ValidateGuardReturn(s,data);
        if(n is null||!Enum.IsDefined(n.Phase)||s.Map!=24||s.RoomDoor is not null||s.Flying||s.PendingFieldScript is not null||s.FirstFriezaField is not null||s.X!=n.OriginX||s.Y!=n.OriginY||n.Wave is <0 or >3||n.Timer<0||s.Story.RemainingTicks!=0||!s.StoryFlags.Contains("quest:0"))throw new InvalidDataException("Invalid Namek guard owner.");
        if(typeof(PcStoryState).GetProperties().Any(p=>p.Name is not(nameof(PcStoryState.Guards) or nameof(PcStoryState.Scene) or nameof(PcStoryState.Stage) or nameof(PcStoryState.RemainingTicks))&&p.GetValue(s.Story) is not null))throw new InvalidDataException("Conflicting guard owner.");
        var battle=n.Phase is PcNamekGuardPhase.Soldiers or PcNamekGuardPhase.Runner;var encounter=n.Phase==PcNamekGuardPhase.Runner?89:n.Wave<3?PcNamekGuardRules.Encounter(n.Wave):-1;
        if(battle?(s.Phase is not(PcPhase.Battle or PcPhase.Victory or PcPhase.Defeat)||s.Battle is not{} b||b.Encounter!=encounter||s.Story.Scene is not null||s.Dialogue is not null):s.Phase!=PcPhase.Field||s.Battle is not null||s.Story.Scene is not{Kind:PcEarlySceneKind.NamekGuards,Frames:0,Step:0,Timer:0,PlayerX:0,PlayerY:0,Takeoff:0,ExitFadeTicks:0,Departure:null} scene||scene.Actors.Count!=0)throw new InvalidDataException("Invalid guard battle/field phase.");
        if(n.Phase!=PcNamekGuardPhase.Wait&&n.Phase!=PcNamekGuardPhase.DropReceipt&&n.Phase!=PcNamekGuardPhase.Soldiers&&n.Wave!=3||n.Phase is PcNamekGuardPhase.Soldiers or PcNamekGuardPhase.DropReceipt&&n.Wave==3||n.Phase==PcNamekGuardPhase.Wait&&n.Wave==0)throw new InvalidDataException("Invalid guard wave progress.");
        var limit=n.Phase==PcNamekGuardPhase.Wait?32:n.Phase==PcNamekGuardPhase.AfterEscape?8:1;if(n.Timer>=limit||n.Reward<0||n.Phase!=PcNamekGuardPhase.DropReceipt&&(n.Reward!=0||n.Drop is not null)||n.Phase==PcNamekGuardPhase.DropReceipt&&(n.Drop is null||s.Inventory.Count==0||s.Inventory[^1].Id!=n.Drop||n.Reward==0))throw new InvalidDataException("Invalid guard reward/timer.");
        if(n.Phase>=PcNamekGuardPhase.Transformation&&!s.StoryFlags.Contains("quest:21"))throw new InvalidDataException("Missing Frieza field hide flag.");
        if(n.Phase==PcNamekGuardPhase.DropReceipt)
        {
            var rewards=new HashSet<int>{0};foreach(var id in data.Encounters.Single(e=>e.Id==PcNamekGuardRules.Encounter(n.Wave)).Slots.Where(id=>id.HasValue))rewards.UnionWith(rewards.Select(x=>x+data.Actor(id!.Value).Experience).ToArray());
            if(!rewards.Contains(n.Reward)||!Enumerable.Range(0,16).Any(latch=>PcNamekGuardRules.Drop(n.Wave,latch)==n.Drop))throw new InvalidDataException("Invalid original guard reward amount/drop.");
        }
        var message=n.Phase switch{PcNamekGuardPhase.DropReceipt=>65536+100,PcNamekGuardPhase.FriezaThreat=>275,PcNamekGuardPhase.Transformation=>276,PcNamekGuardPhase.RunnerEscape=>277,PcNamekGuardPhase.Aftermath=>278,_=>0};
        if(n.Phase==PcNamekGuardPhase.DropReceipt&&s.VictoryPresentation is{GuardWave:not null,Page:PcVictoryPage.Item})
        {if(s.Dialogue is not null)throw new InvalidDataException("Guard drop has two caption owners.");}
        else if(message==0?s.Dialogue is not null:s.Dialogue is not{} d||d.Script!=message||d.Npc is not null||d.Choice is not null||d.PendingGift is not null||d.UnportedEvent is not null||d.WaitTicks!=0||d.TargetValue is not null||d.StopBeforeOperation is not null||d.SourceValue!=n.Drop||d.SourceKind!=(n.Drop is null?null:"item")||d.Money!=n.Reward)throw new InvalidDataException("Invalid guard dialogue.");
        if(n.Phase is PcNamekGuardPhase.Transformation or PcNamekGuardPhase.PreviewEntry?n.Preview is not{Id:54,Hp:520,Ki:360}:n.Preview is not null)throw new InvalidDataException("Invalid Frieza transformation preview.");
        if(n.Runner is{} runner&&(!EnemyHasIdentity(runner,100)||n.RunnerRounds<1)||n.Phase is PcNamekGuardPhase.RunnerEscape or PcNamekGuardPhase.EscapeEntry or PcNamekGuardPhase.EscapeReturn&&(n.Runner is not{Hp:>0}||n.RunnerRounds<2)||n.Phase is PcNamekGuardPhase.AfterEscape or PcNamekGuardPhase.Aftermath&&(n.Runner is null||s.NamekField?.GuardsComplete!=true))throw new InvalidDataException("Invalid actual runner outcome.");
        var flagCount=n.Phase is PcNamekGuardPhase.Soldiers or PcNamekGuardPhase.DropReceipt?n.Wave+1:n.Wave;
        for(var i=18;i<18+Math.Min(flagCount,3);i++)if(!s.StoryFlags.Contains("quest:"+i))throw new InvalidDataException("Missing defeated guard flag.");
    }
}
