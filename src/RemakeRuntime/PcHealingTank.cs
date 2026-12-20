namespace DbzLotss.RemakeRuntime;

public enum PcHealingTankPhase { Prompt,Entering,Waiting,Closing,Closed,FadeOut,RestoredWait,FadeIn }
public sealed class PcHealingTankState
{
    public PcHealingTankPhase Phase { get; set; }
    public int Timer { get; set; }
    public int Door { get; set; }
    public int OriginX { get; set; }
    public int OriginY { get; set; }
    public int OriginFacing { get; set; }
}

public sealed partial class PcSession
{
    public const string HealingTankAudioCue="field-healing-tank";
    // Native1B moves the first static object fromY48 to88, then resets it.
    public int HealingTankLidY=>State.Story?.HealingTank is{} n?n.Phase switch
    {PcHealingTankPhase.Closing=>48+n.Timer,PcHealingTankPhase.Closed or PcHealingTankPhase.FadeOut or PcHealingTankPhase.RestoredWait=>88,_=>48}:48;
    // One finite field-program effect:11 starts closure,91 ends it40 ticks later.
    public int? HealingTankAudioFrame=>State.Story?.HealingTank is{} n?n.Phase switch
    {
        PcHealingTankPhase.Closing=>n.Timer,PcHealingTankPhase.Closed=>40+n.Timer,
        PcHealingTankPhase.FadeOut=>105+n.Timer,PcHealingTankPhase.RestoredWait=>122+n.Timer,
        PcHealingTankPhase.FadeIn=>187+n.Timer,_=>(int?)null
    }:null;
    public bool HealingTankActive=>State.Story?.HealingTank is not null;
    private bool HealingTankNeedsTicks=>State.Story?.HealingTank is{Phase:not PcHealingTankPhase.Prompt};
    public bool HealingTankHidesPlayer=>State.Story?.HealingTank?.Phase is PcHealingTankPhase.Closed or PcHealingTankPhase.FadeOut or PcHealingTankPhase.RestoredWait;
    public int HealingTankBrightness=>State.Story?.HealingTank is{} n?n.Phase switch
    {PcHealingTankPhase.FadeOut=>16-n.Timer,PcHealingTankPhase.RestoredWait=>0,PcHealingTankPhase.FadeIn=>n.Timer,_=>16}:16;

    private bool TryHealingTankTerrain(int direction)
    {
        if(State.Map!=55||State.RoomDoor is null||State.Flying)return false;
        var map=Data.Map(55);
        if(State.X<8||State.X>=map.Width-8||State.Y<4||State.Y>=map.Height-4||PcInteriorSearchRules.Terrain(map,State.X,State.Y,direction)!=0x40)return false;
        // Original01:850F/8536 blocks this step and requests fieldscript1B.
        // Admission is movement into the tank,not Talk to a missing NPC.
        State.Story=new(){Stage=PcStoryStage.NamekHealingTank,HealingTank=new(){Door=State.RoomDoor.Value,OriginX=State.X,OriginY=State.Y,OriginFacing=direction}};
        StartMessage(212);return true;
    }

    private void ChooseHealingTank(int selection)
    {
        var n=State.Story?.HealingTank;
        if(n is not{Phase:PcHealingTankPhase.Prompt}||State.Dialogue is not{Script:212,Operation:1,Choice:27})throw new InvalidOperationException("No regeneration choice is waiting.");
        State.Dialogue=null;
        if(selection==1){State.Facing=0;State.Story=null;return;}
        n.Phase=PcHealingTankPhase.Entering;n.Timer=0;
    }

    private void TickHealingTank()
    {
        var n=State.Story!.HealingTank!;State.Ticks++;
        void Next(PcHealingTankPhase phase){n.Phase=phase;n.Timer=0;}
        switch(n.Phase)
        {
            case PcHealingTankPhase.Entering:
                // Motion5 at06:DFF4:31-count up,2-count down. The source
                // countdown moves30 pixels up andone down,with load/end ticks.
                n.Timer++;
                if(n.Timer is >=3 and <=32){State.Y--;State.Facing=1;State.LastMovedTick=State.Ticks;}
                else if(n.Timer==35){State.Y++;State.Facing=0;State.LastMovedTick=State.Ticks;}
                if(n.Timer==37)Next(PcHealingTankPhase.Waiting);break;
            case PcHealingTankPhase.Waiting:if(++n.Timer==32)Next(PcHealingTankPhase.Closing);break;
            case PcHealingTankPhase.Closing:
                State.X=128;
                if(++n.Timer==40)Next(PcHealingTankPhase.Closed);break;
            case PcHealingTankPhase.Closed:
                // Native1B decrements64 through signed-negative:65 callbacks.
                if(++n.Timer==65)Next(PcHealingTankPhase.FadeOut);break;
            case PcHealingTankPhase.FadeOut:
                if(++n.Timer==17){RestoreAvailableParty();Next(PcHealingTankPhase.RestoredWait);}break;
            case PcHealingTankPhase.RestoredWait:
                if(++n.Timer==65){State.X=128;State.Y=168;State.Facing=0;Next(PcHealingTankPhase.FadeIn);}break;
            case PcHealingTankPhase.FadeIn:
                if(++n.Timer==17)State.Story=null;break;
            default:throw new InvalidOperationException("The tank is waiting for its regeneration choice.");
        }
    }

    private static void ValidateHealingTank(PcGameData data,PcSave s)
    {
        var story=s.Story!;var n=story.HealingTank;
        if(n is null||!Enum.IsDefined(n.Phase)||s.Map!=55||s.RoomDoor!=n.Door||!data.Rooms.Any(r=>r.Door==n.Door&&r.Map==55)||s.Flying||s.Phase!=PcPhase.Field||s.Battle is not null||s.PendingFieldScript is not null||
            n.OriginX<8||n.OriginX>=248||n.OriginY<40||n.OriginY>=252||n.OriginFacing is <0 or >3||story.RemainingTicks!=0||
            typeof(PcStoryState).GetProperties().Any(p=>p.Name is not(nameof(PcStoryState.Stage) or nameof(PcStoryState.HealingTank) or nameof(PcStoryState.RemainingTicks))&&p.GetValue(story) is not null))throw new InvalidDataException("Invalid regeneration tank owner.");
        var map=data.Map(55);
        if(PcInteriorSearchRules.Terrain(map,n.OriginX,n.OriginY,n.OriginFacing)!=0x40)throw new InvalidDataException("Tank origin is not its original terrain trigger.");
        var limit=n.Phase switch{PcHealingTankPhase.Prompt=>1,PcHealingTankPhase.Entering=>37,PcHealingTankPhase.Waiting=>32,PcHealingTankPhase.Closing=>40,PcHealingTankPhase.Closed or PcHealingTankPhase.RestoredWait=>65,_=>17};
        if(n.Timer<0||n.Timer>=limit)throw new InvalidDataException("Invalid regeneration tank timer.");
        var x=n.Phase>=PcHealingTankPhase.Closed||n.Phase==PcHealingTankPhase.Closing&&n.Timer>0?128:n.OriginX;
        var y=n.Phase==PcHealingTankPhase.Prompt?n.OriginY:n.Phase==PcHealingTankPhase.Entering?n.OriginY-Math.Clamp(n.Timer-2,0,30)+(n.Timer>=35?1:0):n.Phase==PcHealingTankPhase.FadeIn?168:n.OriginY-29;
        var facing=n.Phase==PcHealingTankPhase.Prompt||n.Phase==PcHealingTankPhase.Entering&&n.Timer<3?n.OriginFacing:n.Phase==PcHealingTankPhase.Entering&&n.Timer<35?1:0;
        if(s.X!=x||s.Y!=y||s.Facing!=facing)throw new InvalidDataException("Invalid regeneration tank position.");
        if(n.Phase==PcHealingTankPhase.Prompt)
        {
            if(s.Dialogue is not{Script:212} d||d.Npc is not null||d.SourceValue is not null||d.TargetValue is not null||d.SourceKind is not null||d.PendingGift is not null||d.Shop is not null||d.WaitTicks!=0||d.UnportedEvent is not null||d.Money!=0||d.StopBeforeOperation is not null||d.Page!=0||
                d.Operation==0&&d.Choice is not null||d.Operation==1&&d.Choice!=27||d.Operation is <0 or >1)throw new InvalidDataException("Invalid regeneration tank prompt.");
        }
        else if(s.Dialogue is not null)throw new InvalidDataException("Unexpected regeneration tank dialogue.");
    }
}
