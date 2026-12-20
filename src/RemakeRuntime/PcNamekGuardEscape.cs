using System.Text.Json.Serialization;
namespace DbzLotss.RemakeRuntime;

public sealed class PcNamekGuardEscapeFrame
{
    public int Picture {get;set;}
    public int Overlay {get;set;}=-1;
    public byte Brightness {get;set;}=15;
    public byte Mosaic {get;set;}=1;
    public byte Clock {get;set;}=1;
    public byte Counter {get;set;}=1;
}
public sealed class PcNamekGuardEscapeData
{
    public byte[][] Pictures {get;set;}=[];
    public PcNamekGuardEscapeFrame[] Entry {get;set;}=[];
    public PcNamekGuardEscapeFrame[] Return {get;set;}=[];
    public byte[] Backdrop {get;set;}=[];
    public byte[] Window {get;set;}=[];
    public byte EntryClock {get;set;}=1;
    public byte EntryCounter {get;set;}=1;
    public byte ReturnClock {get;set;}=1;
    public byte ReturnCounter {get;set;}=1;
    public void Validate()
    {
        const int length=256*239*4;
        bool Invalid(PcNamekGuardEscapeFrame f)=>f is null||f.Picture < -3||f.Picture>=Pictures.Length||f.Overlay < -1||f.Overlay>=Pictures.Length||f.Brightness>15||f.Mosaic is <1 or>16||f.Clock>3||f.Counter>4;
        if(Pictures is not{Length:>0 and<=128}||Pictures.Any(p=>p is not{Length:length}||Enumerable.Range(0,length/4).Any(i=>p[i*4+3] is not(0 or 255)))||
            Entry is not{Length:34}||Return is not{Length:254}||Entry.Any(Invalid)||Return.Any(Invalid)||Entry.Any(f=>f.Picture<0)||Return[0].Picture!=-3||
            Backdrop is not{Length:length}||Window is not{Length:length}||EntryClock>3||EntryCounter>4||ReturnClock>3||ReturnCounter>4)
            throw new InvalidDataException("Invalid complete Freeza withdrawal presentation.");
    }
}
public sealed partial class PcSession
{
    public bool GuardEscapeCancelCanConfirm=>PcGuardEscapePresentation.Active(this)&&DialogueWaitingForConfirmation&&(State.Story!.Guards!.Phase==PcNamekGuardPhase.Aftermath||State.Dialogue!.Page==1);
    private bool GuardEscapeNeedsTicks=>State.Story?.Guards is{EscapeEntryFrame:not null} or{EscapeReturnFrame:not null};
    internal int GuardEscapeMosaic=>State.Story?.Guards is{EscapeReturnFrame:{} f}&&Data.NamekGuardCinematic!.Escape!.Return[f].Picture==-1?Data.NamekGuardCinematic.Escape.Return[f].Mosaic:1;
    private bool TryBeginGuardEscapeEntry()
    {
        if(Data.NamekGuardCinematic?.Escape is not{} data)return false;
        var n=State.Story!.Guards!;n.Phase=PcNamekGuardPhase.EscapeEntry;n.EscapeEntryFrame=0;
        AdvanceGuardFilmClock(data.EntryClock,data.EntryCounter);return true;
    }
    private bool TryBeginGuardEscapeReturn()
    {
        if(State.Story!.Guards!.Phase!=PcNamekGuardPhase.RunnerEscape||Data.NamekGuardCinematic?.Escape is not{} data)return false;
        var n=State.Story.Guards;n.Phase=PcNamekGuardPhase.EscapeReturn;n.EscapeReturnFrame=0;
        AdvanceGuardFilmClock(data.ReturnClock,data.ReturnCounter);return true;
    }
    private bool TickGuardEscape()
    {
        if(!GuardEscapeNeedsTicks)return false;
        var n=State.Story!.Guards!;var data=Data.NamekGuardCinematic!.Escape!;var entry=n.EscapeEntryFrame is not null;
        var f=entry?n.EscapeEntryFrame!.Value:n.EscapeReturnFrame!.Value;var frames=entry?data.Entry:data.Return;AdvanceGuardFilmClock(frames[f].Clock,frames[f].Counter);
        if(f+1<frames.Length){if(entry)n.EscapeEntryFrame=f+1;else n.EscapeReturnFrame=f+1;}
        else if(entry){n.EscapeEntryFrame=null;n.Phase=PcNamekGuardPhase.RunnerEscape;StartMessage(277);}
        else
        {
            n.EscapeReturnFrame=null;n.Phase=PcNamekGuardPhase.Aftermath;
            if(State.Party.Any(p=>p.ToRecord(Data).SlotFlags>=128&&(p.RosterIdentity??p.Curve)==2))QuestFlag(1,true);
            StartMessage(278);
        }
        if(!entry&&f+1==43)State.LastMovedTick=-1;
        return true;
    }
    private byte[]? RenderGuardEscape()
    {
        if(Data.NamekGuardCinematic?.Escape is not{} data||State.Story?.Guards is not{} n)return null;
        if(PcGuardEscapePresentation.BattleActive(this))return data.Backdrop.ToArray();
        var frame=n.EscapeEntryFrame is{} entry?data.Entry[entry]:n.EscapeReturnFrame is{} returned?data.Return[returned]:null;
        if(frame is null)return null;
        if(frame.Picture>=0)return data.Pictures[frame.Picture].ToArray();
        if(frame.Picture==-3)
        {
            var page=Data.Messages.Single(m=>m.Id==277).Operations.First(o=>o.Kind=="text").Pages![^1];
            return PcGuardEscapePresentation.ComposePage(this,data.Backdrop.ToArray(),page,false);
        }
        byte[] result;
        if(frame.Picture==-2){result=new byte[256*239*4];for(var at=3;at<result.Length;at+=4)result[at]=255;return result;}
        result=PcBoboReturnRenderer.Fade(PcFieldRenderer.Render(this,256,239),frame.Brightness);
        if(frame.Overlay>=0){var overlay=data.Pictures[frame.Overlay];for(var at=0;at<result.Length;at+=4)if(overlay[at+3]!=0)overlay.AsSpan(at,4).CopyTo(result.AsSpan(at,4));}
        return result;
    }
    private static void ValidateGuardEscape(PcSave save,PcGameData data)
    {
        var n=save.Story!.Guards!;var film=data.NamekGuardCinematic?.Escape;
        if(n.EscapeEntryFrame is{} e&&(film is null||e<0||e>=film.Entry.Length||n.Phase!=PcNamekGuardPhase.EscapeEntry)||
            n.EscapeReturnFrame is{} r&&(film is null||r<0||r>=film.Return.Length||n.Phase!=PcNamekGuardPhase.EscapeReturn)||
            n.Phase==PcNamekGuardPhase.EscapeEntry&&n.EscapeEntryFrame is null||n.Phase==PcNamekGuardPhase.EscapeReturn&&n.EscapeReturnFrame is null||
            n.EscapeEntryFrame is not null&&n.EscapeReturnFrame is not null)
            throw new InvalidDataException("Invalid saved Freeza withdrawal cursor.");
    }
}
public static class PcGuardEscapePresentation
{
    public static bool Active(PcSession g)=>g.State.Story?.Guards?.Phase is (PcNamekGuardPhase.RunnerEscape or PcNamekGuardPhase.Aftermath) && g.Data.NamekGuardCinematic?.Escape is not null;
    public static bool BattleLayoutActive(PcSession g)=>BattleActive(g)||g.State.Story?.Guards?.EscapeReturnFrame==0 && g.Data.NamekGuardCinematic?.Escape is not null;
    public static bool BattleActive(PcSession g)=>Active(g)&&g.State.Story!.Guards!.Phase==PcNamekGuardPhase.RunnerEscape;
    public static byte[] Compose(PcSession g,byte[] field)
    {
        if(BattleActive(g))return ComposePage(g,field,g.VisibleDialoguePage!,g.DialogueTextRevealing);
        return PcDialogueRenderer.ComposePage(g,field,g.VisibleDialoguePage!,displayFrame:g.FieldDrawClock,revealing:g.DialogueTextRevealing);
    }
    internal static byte[] ComposePage(PcSession g,byte[] field,PcDialoguePage page,bool revealing)
        =>PcDialogueRenderer.ComposePage(g,field,page with{Family=1},displayFrame:g.FieldDrawClock,continuation:!BattleActive(g)||g.State.Dialogue!.Page>0,revealing:revealing,
            windowOverride:new(1,64,191,g.Data.NamekGuardCinematic!.Escape!.Window));
}
