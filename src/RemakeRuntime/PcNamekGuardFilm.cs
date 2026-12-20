using System.Text.Json.Serialization;
namespace DbzLotss.RemakeRuntime;

public sealed class PcNamekGuardEntryFrame
{
    public int Picture {get;set;}
    public byte Brightness {get;set;}=15;
    public byte Mosaic {get;set;}=1;
    public byte Clock {get;set;}=1;
    public byte Counter {get;set;}=1;
}
public sealed class PcNamekGuardFilmData
{
    public byte[][] Pictures {get;set;}=[];
    public int[] Frames {get;set;}=[];
    public int[] ExitPoses {get;set;}=[];
    public byte[] Clock {get;set;}=[];
    public byte[] Counter {get;set;}=[];
    public byte[] Brightness {get;set;}=[];
    public byte[] DynamicBackdrop {get;set;}=[];
    public byte[] BackgroundRgb {get;set;}=[];
    public PcNamekReturnPause[] Pauses {get;set;}=[];
    public Dictionary<int,int[]> WaitingFrames {get;set;}=[];
    public Dictionary<int,int> WaitingLoopStarts {get;set;}=[];
    public PcNamekGuardEntryFrame[] PreviewEntry {get;set;}=[];
    public byte[] PreviewBackdrop {get;set;}=[];
    public byte[] PreviewWindow {get;set;}=[];
    public byte PreviewClock {get;set;}=1;
    public byte PreviewCounter {get;set;}=1;
    public byte MovieClock {get;set;}=1;
    public byte MovieCounter {get;set;}=1;
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public PcNamekGuardRunnerFilmData? Runner {get;set;}
    public void Validate()
    {
        Runner?.Validate(Pictures.Length);
        const int length=256*239*4;
        if(Pictures is not{Length:>0 and<=2048}||Pictures.Any(p=>p is not{Length:length}||Enumerable.Range(0,length/4).Any(i=>p[i*4+3] is not(0 or 255)||i>=256*175&&p[i*4+3]!=255))||
            ExitPoses is not{Length:64}||ExitPoses.Any(i=>i<0||i>=Pictures.Length)||Frames is not{Length:545}||Frames.Any(i=>i<0||i>=Pictures.Length)||Clock.Length!=545||Counter.Length!=545||Clock.Any(v=>v>3)||Counter.Any(v=>v>3)||
            Brightness.Length!=545||Brightness.Any(v=>v>15)||DynamicBackdrop.Length!=545||DynamicBackdrop.Any(v=>v>1)||BackgroundRgb.Length!=192||
            PreviewEntry is not{Length:204}||PreviewEntry.Any(f=>f is null||f.Picture < -2||f.Picture>=Pictures.Length||f.Brightness>15||f.Mosaic is <1 or>16||f.Clock>3||f.Counter>3)||
            PreviewBackdrop is not{Length:length}||PreviewWindow is not{Length:length}||PreviewClock>3||PreviewCounter>3||MovieClock>3||MovieCounter>3||
            Pauses is not{Length:3}||!Pauses.Select(p=>p.Frame).SequenceEqual(new[]{170,446,470})||Pauses.Any(p=>p.ResumeFrame!=p.Frame+1)||
            !WaitingFrames.Keys.Order().SequenceEqual(Pauses.Select(p=>p.Frame))||!WaitingLoopStarts.Keys.Order().SequenceEqual(WaitingFrames.Keys.Order())||
            WaitingFrames.Any(p=>p.Value is not{Length:>=64 and<=128}||p.Value.Any(i=>i<0||i>=Pictures.Length)||WaitingLoopStarts[p.Key]<0||p.Value.Length-WaitingLoopStarts[p.Key]!=64))
            throw new InvalidDataException("Invalid complete guard transformation artwork.");
    }
}
public sealed partial class PcSession
{
    internal int GuardPreviewMosaic=>State.Story?.Guards?.PreviewEntryFrame is{} frame?Data.NamekGuardCinematic!.FullFilm!.PreviewEntry[frame].Mosaic:1;
    private bool GuardFullCinematicConfirmation=>GuardCinematicConfirmation&&State.Story!.Guards!.FullMovie;
    private void AdvanceGuardFilmClock(byte clockMode,byte counterMode)
    {
        var clock=FieldDrawClock;var counter=FrameCounter;State.Ticks++;
        var next=clockMode switch{0=>clock,1=>clock+1,2=>((clock+2)&~255L)-2,_=>((clock+2)&~255L)-1};
        State.FieldClockOffset=checked((int)(next-State.Ticks));
        var after=counterMode switch{0=>counter,1=>unchecked((ushort)(counter+1)),2=>unchecked((ushort)(counter&0xff00)),3=>unchecked((ushort)((counter&0xff00)|1)),_=>unchecked((ushort)((counter&0xff00)|2))};
        State.FrameCounterOffset=unchecked((ushort)(after-State.Ticks));
    }
    private bool TryBeginGuardPreview()
    {
        if(Data.NamekGuardCinematic?.FullFilm is not{} film)return false;
        var guard=State.Story!.Guards!;guard.Phase=PcNamekGuardPhase.PreviewEntry;guard.PreviewEntryFrame=0;
        AdvanceGuardFilmClock(film.PreviewClock,film.PreviewCounter);return true;
    }
    private bool TickGuardPreviewEntry()
    {
        if(State.Story?.Guards is not{PreviewEntryFrame:{} frame} guard)return false;
        var film=Data.NamekGuardCinematic!.FullFilm!;var current=film.PreviewEntry[frame];AdvanceGuardFilmClock(current.Clock,current.Counter);
        if(frame+1<film.PreviewEntry.Length)guard.PreviewEntryFrame=frame+1;
        else{guard.PreviewEntryFrame=null;guard.Phase=PcNamekGuardPhase.Transformation;StartMessage(276);}
        return true;
    }
    private byte[]? RenderFullGuardScene()
    {
        if(Data.NamekGuardCinematic?.FullFilm is not{} film||State.Story?.Guards is not{} guard)return null;
        if(guard.PreviewEntryFrame is{} entry)
        {
            var frame=film.PreviewEntry[entry];
            if(frame.Picture>=0)return film.Pictures[frame.Picture].ToArray();
            if(frame.Picture==-2){var black=new byte[256*239*4];for(var at=3;at<black.Length;at+=4)black[at]=255;return black;}
            var field=PcFieldRenderer.Render(this,256,239);
            if(entry==0)
            {
                var oldPage=Data.Messages.Single(m=>m.Id==275).Operations.Where(o=>o.Kind=="text").Last().Pages![^1];
                field=PcDialogueRenderer.ComposePage(this,field,oldPage,displayFrame:FieldDrawClock);
            }
            else
            {
                // The portrait OBJ sits behind the text BG's mosaic-clipped hole.
                var overlay=PcDialogueRenderer.ComposePage(this,new byte[256*239*4],new(null,"",Family:2),continuation:false);
                var portrait=Data.DialogueArtwork!.Portraits.Single(p=>p.Id==54);
                for(var y=0;y<portrait.Height;y++)
                {
                    overlay.AsSpan(((portrait.Y+y)*256+portrait.X)*4,portrait.Width*4).Clear();
                    portrait.Pixels.AsSpan(y*portrait.Width*4,portrait.Width*4).CopyTo(field.AsSpan(((portrait.Y+y)*256+portrait.X)*4,portrait.Width*4));
                }
                PcBoboReturnRenderer.Mosaic(overlay,256,239,frame.Mosaic);
                for(var at=0;at<field.Length;at+=4)if(overlay[at+3]!=0)overlay.AsSpan(at,4).CopyTo(field.AsSpan(at,4));
            }
            return PcBoboReturnRenderer.Fade(field,frame.Brightness);
        }
        if(guard.Phase==PcNamekGuardPhase.Transformation)return film.PreviewBackdrop.ToArray();
        if(!guard.FullMovie||guard.CinematicFrame is not{} current)return null;
        var picture=film.Frames[current];
        if(GuardFullCinematicConfirmation)
        {
            var waiting=film.WaitingFrames[current];var loop=film.WaitingLoopStarts[current];var tick=guard.CinematicWaitTicks;
            picture=waiting[tick<waiting.Length?(int)tick:loop+(int)((tick-loop)%(waiting.Length-loop))];
        }
        var result=film.Pictures[picture].ToArray();
        if(current>=471){ApplyGuardExitPose(result,15);return result;}
        if(film.DynamicBackdrop[current]==0)return result;
        var color=((int)(FieldDrawClock+2)&63)*3;var brightness=film.Brightness[current];
        for(var at=0;at<result.Length;at+=4)if(result[at+3]==0)
        {for(var channel=0;channel<3;channel++){result[at+channel]=(byte)(((film.BackgroundRgb[color+channel]>>3)*brightness*17+15)/31);}result[at+3]=255;}
        return result;
    }
    private void ApplyGuardExitPose(byte[] result,int brightness)
    {
        var film=Data.NamekGuardCinematic!.FullFilm!;var phase=(int)(FieldDrawClock+2)&63;
        film.Pictures[film.ExitPoses[phase]].AsSpan(0,256*175*4).CopyTo(result);
        for(var at=0;at<256*175*4;at+=4)
        {
            if(result[at+3]==0){film.BackgroundRgb.AsSpan(phase*3,3).CopyTo(result.AsSpan(at,3));result[at+3]=255;}
            if(brightness!=15)for(var channel=0;channel<3;channel++)result[at+channel]=(byte)(((result[at+channel]>>3)*brightness*17+15)/31);
        }
    }
    private bool TickFullGuardFilm()
    {
        if(State.Story?.Guards is not{FullMovie:true,CinematicFrame:{} frame} guard)return false;
        var film=Data.NamekGuardCinematic!.FullFilm!;AdvanceGuardFilmClock(film.Clock[frame],film.Counter[frame]);
        if(frame+1<film.Frames.Length)guard.CinematicFrame=frame+1;else if(!TryBeginGuardRunnerEntry())BeginGuardRunner();
        return true;
    }
    private static void ValidateFullGuardFilm(PcSave save,PcGameData data)
    {
        var guard=save.Story!.Guards!;var film=data.NamekGuardCinematic?.FullFilm;
        if(guard.PreviewEntryFrame is{} entry&&(film is null||guard.Phase!=PcNamekGuardPhase.PreviewEntry||entry<0||entry>=film.PreviewEntry.Length)||
            guard.Phase==PcNamekGuardPhase.PreviewEntry&&guard.PreviewEntryFrame is null||
            guard.FullMovie&&(film is null||guard.Phase!=PcNamekGuardPhase.Cinematic)||
            guard.CinematicWaitTicks<0||guard.CinematicWaitTicks>save.Ticks||guard.CinematicWaitTicks!=0&&(!guard.FullMovie||!film!.Pauses.Any(p=>p.Frame==guard.CinematicFrame)))
            throw new InvalidDataException("Invalid complete guard movie continuation.");
    }
}
public static class PcGuardPreviewPresentation
{
    public static bool Active(PcSession game)=>game.State.Story?.Guards?.Phase==PcNamekGuardPhase.Transformation && game.Data.NamekGuardCinematic?.FullFilm is not null;
    public static byte[] Compose(PcSession game,byte[] field)
    {
        var page=game.VisibleDialoguePage;
        if(page is null)return field;
        var film=game.Data.NamekGuardCinematic!.FullFilm!;
        return PcDialogueRenderer.ComposePage(game,field,page with{Family=1},displayFrame:game.FieldDrawClock,
            continuation:true,revealing:game.DialogueTextRevealing,windowOverride:new(1,64,191,film.PreviewWindow));
    }
}
