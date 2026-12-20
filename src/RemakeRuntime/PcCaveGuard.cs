namespace DbzLotss.RemakeRuntime;

public enum PcCaveGuardPhase { Introduction,Battle,BeforeDisguise,RaditzFade,BetweenForms,SaibamanFadeIn,BeforeReveal,RevealDialogue,AfterReveal,SaibamanFadeOut,BeforeReturn }
public sealed class PcCaveGuardState
{
    public PcCaveGuardPhase Phase {get;set;}
    public int Timer {get;set;}
    public int OriginX {get;set;}
    public int OriginY {get;set;}
    public int Facing {get;set;}
}
public sealed class PcCaveGuardArt { public string[][] Images {get;set;}=[]; }
public sealed partial class PcSession
{
    public bool CaveGuardBattleActive=>State.Story?.CaveGuard?.Phase==PcCaveGuardPhase.Battle&&State.Battle is not null;
    private bool CaveGuardNeedsTicks=>State.Story?.CaveGuard is{Phase:not(PcCaveGuardPhase.Introduction or PcCaveGuardPhase.Battle or PcCaveGuardPhase.RevealDialogue)}&&State.Dialogue is null;
    private bool CaveGuardContact()
    {
        if(State.Map!=2||State.RoomDoor is not null||State.Flying||QuestFlag(10))return false;
        var p=InteractionPoint(State.Facing);return VisibleNpcs.FirstOrDefault(n=>Overlaps(p.X,p.Y,n.X,n.Y,n.HalfWidth,n.HalfHeight))?.Id==49;
    }
    private void BeginCaveGuard()
    {
        if(State.PendingFieldScript!=3||State.Phase!=PcPhase.Field||State.Story is not null||State.Dialogue is not null||!CaveGuardContact())throw new InvalidOperationException("No cave guard contact is ready.");
        State.PendingFieldScript=null;State.Story=new(){Stage=PcStoryStage.CaveGuard,CaveGuard=new(){OriginX=State.X,OriginY=State.Y,Facing=State.Facing}};StartMessage(103);
    }
    private void ContinueCaveGuardDialogue()
    {
        var n=State.Story!.CaveGuard!;
        if(n.Phase==PcCaveGuardPhase.Introduction){n.Phase=PcCaveGuardPhase.Battle;BeginBattleCore(14);return;}
        if(n.Phase!=PcCaveGuardPhase.RevealDialogue)throw new InvalidOperationException("Unexpected cave guard dialogue.");
        n.Phase=PcCaveGuardPhase.AfterReveal;n.Timer=0;
    }
    private void ReturnFromCaveGuardVictory()
    {
        CleanupNamekBattleParty();var n=State.Story!.CaveGuard!;n.Phase=PcCaveGuardPhase.BeforeDisguise;n.Timer=0;
    }
    private void TickCaveGuard()
    {
        if(!CaveGuardNeedsTicks)throw new InvalidOperationException("Cave guard waits for battle or dialogue input.");
        var n=State.Story!.CaveGuard!;State.Ticks++;
        var limit=n.Phase switch{PcCaveGuardPhase.RaditzFade or PcCaveGuardPhase.SaibamanFadeIn or PcCaveGuardPhase.SaibamanFadeOut=>15,PcCaveGuardPhase.BeforeReveal=>24,PcCaveGuardPhase.AfterReveal=>8,_=>16};
        if(++n.Timer<limit)return;n.Timer=0;
        switch(n.Phase)
        {
            case PcCaveGuardPhase.BeforeDisguise:QuestFlag(10,true);n.Phase=PcCaveGuardPhase.RaditzFade;break;
            case PcCaveGuardPhase.RaditzFade:n.Phase=PcCaveGuardPhase.BetweenForms;break;
            case PcCaveGuardPhase.BetweenForms:n.Phase=PcCaveGuardPhase.SaibamanFadeIn;break;
            case PcCaveGuardPhase.SaibamanFadeIn:n.Phase=PcCaveGuardPhase.BeforeReveal;break;
            case PcCaveGuardPhase.BeforeReveal:n.Phase=PcCaveGuardPhase.RevealDialogue;StartMessage(104);break;
            case PcCaveGuardPhase.AfterReveal:n.Phase=PcCaveGuardPhase.SaibamanFadeOut;break;
            case PcCaveGuardPhase.SaibamanFadeOut:n.Phase=PcCaveGuardPhase.BeforeReturn;break;
            case PcCaveGuardPhase.BeforeReturn:State.Story=null;break;
            default:throw new InvalidOperationException("Unexpected cave guard phase.");
        }
    }
    public string? CaveGuardImage
    {
        get
        {
            if(State.Story?.CaveGuard is not{} n||Data.CaveGuardArt is not{} a)return null;
            return n.Phase switch{PcCaveGuardPhase.RaditzFade=>a.Images[0][n.Timer],PcCaveGuardPhase.SaibamanFadeIn=>a.Images[1][n.Timer],PcCaveGuardPhase.BeforeReveal or PcCaveGuardPhase.RevealDialogue or PcCaveGuardPhase.AfterReveal=>a.Images[1][14],PcCaveGuardPhase.SaibamanFadeOut=>a.Images[2][n.Timer],_=>null};
        }
    }
    private void ResumeCaveGuard()
    {if(State.PendingFieldScript==3&&State.Phase==PcPhase.Field&&State.Story is null&&State.Battle is null&&State.Dialogue is null&&CaveGuardContact())StartPendingStory();}
    private static void ValidateCaveGuard(PcGameData data,PcSave state)
    {
        var story=state.Story!;var n=story.CaveGuard;
        if(n is null||!Enum.IsDefined(n.Phase)||state.Map!=2||state.RoomDoor is not null||state.Flying||state.PendingFieldScript is not null||n.OriginX!=state.X||n.OriginY!=state.Y||n.Facing!=state.Facing||story.RemainingTicks!=0||
            state.StoryFlags.Contains("quest:10")!=(n.Phase>=PcCaveGuardPhase.RaditzFade)||
            typeof(PcStoryState).GetProperties().Any(p=>p.Name is not(nameof(PcStoryState.Stage) or nameof(PcStoryState.CaveGuard) or nameof(PcStoryState.RemainingTicks))&&p.GetValue(story) is not null))throw new InvalidDataException("Invalid cave guard owner.");
        var npc=data.Map(2).Npcs.Single(p=>p.Id==49);var x=state.X+(state.Facing==2?-4:state.Facing==3?4:0);var y=state.Y+(state.Facing==0?4:state.Facing==1?-8:0);
        if(!Overlaps(x,y,npc.X,npc.Y,npc.HalfWidth,npc.HalfHeight))throw new InvalidDataException("Cave guard origin is not its contact.");
        var battle=n.Phase==PcCaveGuardPhase.Battle;
        if(battle?(state.Battle?.Encounter!=14||state.Phase is not(PcPhase.Battle or PcPhase.Victory or PcPhase.Defeat)):state.Battle is not null||state.Phase!=PcPhase.Field)throw new InvalidDataException("Invalid cave guard battle phase.");
        var message=n.Phase==PcCaveGuardPhase.Introduction?103:n.Phase==PcCaveGuardPhase.RevealDialogue?104:0;
        if(message==0?state.Dialogue is not null:state.Dialogue is not{} d||d.Script!=message||d.Npc is not null||d.SourceValue is not null||d.SourceKind is not null||d.TargetValue is not null||d.WaitTicks!=0||d.PendingGift is not null||d.Choice is not null||d.UnportedEvent is not null||d.StopBeforeOperation is not null||d.Money!=0||d.LastConditionFlag!=0||d.GiftAttributes is not null)throw new InvalidDataException("Invalid cave guard dialogue.");
        var limit=n.Phase switch{PcCaveGuardPhase.RaditzFade or PcCaveGuardPhase.SaibamanFadeIn or PcCaveGuardPhase.SaibamanFadeOut=>15,PcCaveGuardPhase.BeforeReveal=>24,PcCaveGuardPhase.AfterReveal=>8,PcCaveGuardPhase.Introduction or PcCaveGuardPhase.Battle or PcCaveGuardPhase.RevealDialogue=>1,_=>16};
        if(n.Timer<0||n.Timer>=limit)throw new InvalidDataException("Invalid cave guard timer.");
    }
}
