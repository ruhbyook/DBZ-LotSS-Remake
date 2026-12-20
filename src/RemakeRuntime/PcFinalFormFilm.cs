namespace DbzLotss.RemakeRuntime;

// Complete finite pictures for the battle-owned third-to-final-form scene.
// Dialogue before the timed sequence remains native text; party/hand/rewards
// remain in the session and are never part of these pictures.
public sealed class PcHealerTransformFilmData
{
    public byte[][] Pictures {get;set;}=[];
    public int[] Frames {get;set;}=[];
    public byte[] Clock {get;set;}=[];
    public byte[] Counter {get;set;}=[];
    public void Validate()
    {
        const int length=256*239*4;
        if(Pictures is not{Length:>0 and<=838}||Pictures.Any(p=>p is not{Length:length}||Enumerable.Range(0,length/4).Any(i=>p[i*4+3]!=255))||
            Frames is not{Length:838}||Frames[0]!=-1||Frames.Skip(1).Any(i=>i<0||i>=Pictures.Length)||
            Clock is not{Length:838}||Clock.Any(i=>i>1)||Counter is not{Length:838}||Counter.Any(i=>i is not(0 or 1 or 5)))
            throw new InvalidDataException("Invalid healer-route transformation artwork.");
    }
}
public sealed class PcFinalFormFilmData
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcHealerTransformFilmData? Healer {get;set;}
    public byte[][] Pictures {get;set;}=[];
    public int[] Frames {get;set;}=[];
    public byte[] Clock {get;set;}=[];
    public byte[] Counter {get;set;}=[];
    public byte[] Backdrop {get;set;}=[];
    public byte[] Window {get;set;}=[];
    public void Validate()
    {
        Healer?.Validate();
        const int length=256*239*4;
        bool Opaque(byte[]? p)=>p is{Length:length}&&Enumerable.Range(0,length/4).All(i=>p[i*4+3]==255);
        if(Pictures is not{Length:>0 and<=857}||Pictures.Any(p=>!Opaque(p))||
            Frames is not{Length:857}||Frames[0]!=-1||Frames.Skip(1).Any(i=>i<0||i>=Pictures.Length)||
            Clock is not{Length:857}||Clock.Any(i=>i>1)||Counter is not{Length:857}||Counter.Any(i=>i>1)||
            !Opaque(Backdrop)||Window is not{Length:length}||
            Enumerable.Range(0,length/4).Any(i=>Window[i*4+3]!=(i/256<167?0:255)))
            throw new InvalidDataException("Invalid complete final-form transformation artwork.");
    }
}

public sealed partial class PcSession
{
    public bool FinalFormCancelCanConfirm=>PcFinalFormPresentation.Active(this)&&State.Dialogue is{Script:65536+257,Page:1};
    private bool TickFullFinalFormTransformation(PcTransformationState scene)
    {
        var film=Data.Transformations!.FinalFormFilm!;var frame=scene.FullFrame!.Value;
        var clock=scene.Healer?film.Healer!.Clock:film.Clock;
        var counter=scene.Healer?film.Healer!.Counter:film.Counter;
        var length=scene.Healer?film.Healer!.Frames.Length:film.Frames.Length;
        var reset=counter[frame]==5;
        if(reset)ResetFrameCounterLow((byte)((FrameCounter&0xF9)|2));
        AdvanceGuardFilmClock(clock[frame],reset?(byte)1:counter[frame]);
        if(State.ChaseField is{} field)field.Counter=FrameCounter;
        if(frame+1==length)return true;
        scene.FullFrame=frame+1;
        scene.Frame=Math.Min(frame+1,Data.BattleArtwork!.Skills!.Clips[scene.Clip].FrameCount-1);
        return false;
    }
}

public static class PcFinalFormPresentation
{
    public static bool Active(PcSession g)=>
        g.State.Phase==PcPhase.Field&&g.State.Story?.ThirdFrieza is{Phase:
            PcThirdFriezaPhase.TransformThreat or PcThirdFriezaPhase.TransformAnnouncement} owner &&
        g.Data.Transformations?.FinalFormFilm is not null && (!owner.DendeThreat||g.Data.Transformations.FinalFormFilm.Healer is not null);
    public static bool BattleLayoutActive(PcSession g)=>Active(g)||g.ActiveTransformation is{From:55,FullFrame:0};
    public static byte[] LastThreat(PcSession g)
    {
        var film=g.Data.Transformations!.FinalFormFilm!;
        var page=g.Data.Messages.Single(m=>m.Id==65536+257).Operations.Single(o=>o.Kind=="text").Pages![^1];
        return PcDialogueRenderer.ComposePage(g,film.Backdrop.ToArray(),page with{Portrait=55,Family=1},
            displayFrame:g.FieldDrawClock,continuation:true,revealing:false,windowOverride:new(1,64,183,film.Window));
    }
    public static byte[] Render(PcSession g)=>Active(g)?g.Data.Transformations!.FinalFormFilm!.Backdrop.ToArray():
        throw new InvalidOperationException("No final-form battle conversation.");
    public static byte[] Compose(PcSession g,byte[] field)
    {
        if(!Active(g)||g.VisibleDialoguePage is not{} page)return field;
        var film=g.Data.Transformations!.FinalFormFilm!;
        return PcDialogueRenderer.ComposePage(g,field,page with{Portrait=55,Family=1},
            displayFrame:g.FieldDrawClock,continuation:g.State.Story!.ThirdFrieza!.Phase==PcThirdFriezaPhase.TransformThreat,
            revealing:g.DialogueTextRevealing,windowOverride:new(1,64,183,film.Window));
    }
}
