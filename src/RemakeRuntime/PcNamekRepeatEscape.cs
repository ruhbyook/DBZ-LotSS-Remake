using System.Text.Json.Serialization;
namespace DbzLotss.RemakeRuntime;

public sealed class PcNamekRepeatEscapeVariant
{
    public PcNamekGuardEscapeFrame[] Entry {get;set;}=[];
    public PcNamekGuardEscapeFrame[] Return {get;set;}=[];
    public byte[] Backdrop {get;set;}=[];
    public byte[] Window {get;set;}=[];
    public byte EntryClock {get;set;}
    public byte EntryCounter {get;set;}
    public byte ReturnClock {get;set;}
    public byte ReturnCounter {get;set;}
}
public sealed class PcNamekRepeatEscapeData
{
    public byte[][] Pictures {get;set;}=[];
    public PcNamekRepeatEscapeVariant Ground {get;set;}=new();
    public PcNamekRepeatEscapeVariant Flying {get;set;}=new();
    public void Validate()
    {
        const int length=256*239*4;
        bool Invalid(PcNamekGuardEscapeFrame f)=>f is null||f.Picture < -3||f.Picture>=Pictures.Length||f.Overlay!=-1||f.Brightness>15||f.Mosaic is <1 or>16||f.Clock>3||f.Counter>4;
        bool Bad(PcNamekRepeatEscapeVariant v,int entries)=>v is null||v.Entry is null||v.Entry.Length!=entries||v.Return is not{Length:235}||
            v.Entry.Any(Invalid)||v.Entry.Any(f=>f.Picture<0)||v.Return.Any(Invalid)||v.Return[0].Picture!=-3||
            v.Backdrop is not{Length:length}||v.Window is not{Length:length}||v.EntryClock>3||v.EntryCounter>4||v.ReturnClock>3||v.ReturnCounter>4;
        if(Pictures is not{Length:>0 and<=256}||Pictures.Any(p=>p is not{Length:length}||Enumerable.Range(0,length/4).Any(i=>p[i*4+3] is not(0 or 255)))||Bad(Ground,34)||Bad(Flying,33))
            throw new InvalidDataException("Invalid repeated Freeza escape presentation.");
    }
}
public sealed partial class PcSession
{
    internal bool RepeatEscapeMosaicActive=>State.Story?.Chase is{RepeatMovie:true,Phase:PcNamekChasePhase.EscapeReturn};
    internal int RepeatEscapeMosaic=>RepeatEscapeMosaicActive&&RepeatEscapeVariant.Return[State.Story!.Chase!.EscapeFrame!.Value] is{Picture:-1} f?f.Mosaic:1;
    public bool RepeatEscapeCancelCanConfirm=>PcRepeatEscapePresentation.Active(this)&&DialogueWaitingForConfirmation;
    private bool RepeatEscapeNeedsTicks=>State.Story?.Chase is{RepeatMovie:true,EscapeFrame:not null};
    private PcNamekRepeatEscapeVariant RepeatEscapeVariant=>State.Story!.Chase!.WasFlying?Data.NamekGuardCinematic!.RepeatEscape!.Flying:Data.NamekGuardCinematic!.RepeatEscape!.Ground;
    private bool TryBeginRepeatEscape()
    {
        if(Data.NamekGuardCinematic?.RepeatEscape is null)return false;
        var n=State.Story!.Chase!;n.RepeatMovie=true;n.Phase=PcNamekChasePhase.EscapeEntry;n.EscapeFrame=0;
        var v=RepeatEscapeVariant;AdvanceGuardFilmClock(v.EntryClock,v.EntryCounter);return true;
    }
    private bool TryBeginRepeatEscapeReturn()
    {
        var n=State.Story!.Chase!;
        if(!n.RepeatMovie)return false;
        n.Phase=PcNamekChasePhase.EscapeReturn;n.EscapeFrame=0;
        var v=RepeatEscapeVariant;AdvanceGuardFilmClock(v.ReturnClock,v.ReturnCounter);return true;
    }
    private bool TickRepeatEscape()
    {
        if(!RepeatEscapeNeedsTicks)return false;
        var n=State.Story!.Chase!;var entry=n.Phase==PcNamekChasePhase.EscapeEntry;var v=RepeatEscapeVariant;
        var f=n.EscapeFrame!.Value;var frames=entry?v.Entry:v.Return;AdvanceGuardFilmClock(frames[f].Clock,frames[f].Counter);
        if(f+1<frames.Length)n.EscapeFrame=f+1;
        else if(entry){n.EscapeFrame=null;n.Phase=PcNamekChasePhase.Escape;StartMessage(274);}
        else{n.EscapeFrame=null;FinishNamekChaseReturn(preserveCounter:true);}
        if(!entry&&f+1==43)State.LastMovedTick=-1;
        return true;
    }
    internal byte[]? RenderRepeatEscape()
    {
        if(State.Story?.Chase is not{RepeatMovie:true} n)return null;
        var v=RepeatEscapeVariant;
        if(n.Phase==PcNamekChasePhase.Escape)return v.Backdrop.ToArray();
        var frame=(n.Phase==PcNamekChasePhase.EscapeEntry?v.Entry:v.Return)[n.EscapeFrame!.Value];
        if(frame.Picture>=0)return Data.NamekGuardCinematic!.RepeatEscape!.Pictures[frame.Picture].ToArray();
        if(frame.Picture==-3)
        {
            var page=Data.Messages.Single(m=>m.Id==274).Operations.First(o=>o.Kind=="text").Pages![^1];
            return PcRepeatEscapePresentation.ComposePage(this,v.Backdrop.ToArray(),page,false);
        }
        if(frame.Picture==-2){var black=new byte[256*239*4];for(var at=3;at<black.Length;at+=4)black[at]=255;return black;}
        return PcBoboReturnRenderer.Fade(PcFieldRenderer.Render(this,256,239),frame.Brightness);
    }
    internal PcDialogueWindow RepeatEscapeWindow=>new(1,64,191,RepeatEscapeVariant.Window);
    private static void ValidateRepeatEscape(PcSave save,PcGameData data)
    {
        var n=save.Story!.Chase??throw new InvalidDataException("Missing repeated escape owner.");
        var timed=n.Phase is PcNamekChasePhase.EscapeEntry or PcNamekChasePhase.EscapeReturn;
        var film=data.NamekGuardCinematic?.RepeatEscape;
        if(n.RepeatMovie&&(film is null||n.Sequence==4||n.Phase is not(PcNamekChasePhase.EscapeEntry or PcNamekChasePhase.Escape or PcNamekChasePhase.EscapeReturn))||
            timed&&(!n.RepeatMovie||n.EscapeFrame is null)||!timed&&n.EscapeFrame is not null)
            throw new InvalidDataException("Invalid saved repeated Freeza escape owner.");
        if(n.EscapeFrame is{} f)
        {
            var v=n.WasFlying?film!.Flying:film!.Ground;
            if(f<0||f>=(n.Phase==PcNamekChasePhase.EscapeEntry?v.Entry.Length:v.Return.Length))
                throw new InvalidDataException("Invalid saved repeated Freeza escape cursor.");
        }
    }
}
public static class PcRepeatEscapePresentation
{
    public static bool Active(PcSession g)=>g.State.Story?.Chase is{RepeatMovie:true,Phase:PcNamekChasePhase.Escape};
    public static bool BattleLayoutActive(PcSession g)=>Active(g)||g.State.Story?.Chase is{RepeatMovie:true,Phase:PcNamekChasePhase.EscapeReturn,EscapeFrame:0};
    public static byte[] Compose(PcSession g,byte[] field)=>ComposePage(g,field,g.VisibleDialoguePage!,g.DialogueTextRevealing);
    internal static byte[] ComposePage(PcSession g,byte[] field,PcDialoguePage page,bool revealing)
        =>PcDialogueRenderer.ComposePage(g,field,page with{Family=1},displayFrame:g.FieldDrawClock,continuation:true,revealing:revealing,windowOverride:g.RepeatEscapeWindow);
}
