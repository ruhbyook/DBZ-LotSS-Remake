using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeRuntime;

public sealed class PcGokuReturnSegment
{
    public int[] Frames {get;set;}=[];
    public byte[] Clock {get;set;}=[];
    public byte[] Counter {get;set;}=[];
}
public sealed class PcGokuReturnVariant
{
    public int Stage {get;set;}
    public byte ClockResidue {get;set;}
    public byte CounterResidue {get;set;}
    public PcGokuReturnSegment Segment {get;set;}=new();
}
public sealed class PcGokuReturnData
{
    public PcGokuReturnCaptionData Captions {get;set;}=new();
    public byte[][] Pictures {get;set;}=[];
    public PcGokuReturnSegment[] Segments {get;set;}=[];
    public PcGokuReturnVariant[] Variants {get;set;}=[];
    public int ChamberBackdrop {get;set;}
    public int[] PowerEntry {get;set;}=[];
    public byte[] ReturnBrightness {get;set;}=[];
    public void Validate()
    {
        Captions.Validate();
        if(Variants.Length>32||Variants.Select(v=>(v.Stage,v.ClockResidue,v.CounterResidue)).Distinct().Count()!=Variants.Length||
            Variants.Any(v=>v.Stage is not(2 or 4)||v.Segment is null||v.Segment.Frames.Length is<192 or>320||
                v.Segment.Clock.Length!=v.Segment.Frames.Length||v.Segment.Counter.Length!=v.Segment.Frames.Length||
                v.Segment.Frames.Any(i=>(uint)i>=Pictures.Length)||v.Segment.Clock.Any(i=>i>2)||v.Segment.Counter.Any(i=>i>1)))
            throw new InvalidDataException("Invalid Goku return loading variant.");
        if(Pictures is not{Length:>0 and<=512}||Pictures.Any(p=>p is not{Length:256*239*4}||Enumerable.Range(0,256*239).Any(i=>p[i*4+3]!=255))||
            Segments is not{Length:4}||!Segments.Select(s=>s.Frames.Length).SequenceEqual(new[]{13,205,284,231})||
            Segments.Any(s=>s.Clock.Length!=s.Frames.Length||s.Counter.Length!=s.Frames.Length||s.Clock.Any(v=>v>2)||s.Counter.Any(v=>v>1)||s.Frames.Any(i=>(uint)i>=Pictures.Length))||
            (uint)ChamberBackdrop>=Pictures.Length||PowerEntry is not{Length:19}||PowerEntry.Any(i=>(uint)i>=Pictures.Length)||
            ReturnBrightness is not{Length:34}||ReturnBrightness.Any(v=>v>15))throw new InvalidDataException("Invalid complete Goku return artwork.");
    }
}
public sealed class PcGokuReturnState
{
    public int Stage {get;set;}
    public int Frame {get;set;}
    public int TotalFrames {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? Variant {get;set;}
    public int CaptionTail {get;set;}
    public byte Confirm {get;set;}
    public byte Cancel {get;set;}
    public PcGokuReturnCaption? Caption {get;set;}
    public PcGokuReturnPower? Power {get;set;}
    public byte[]? ExitDrawing {get;set;}
}
public sealed partial class PcSession
{
    private IEffectGraphicsData? gokuReturnGraphics;
    private EffectGraphicsData? gokuReturnCaptions;
    private IEffectGraphicsData GokuReturnGraphics()=>gokuReturnGraphics??=BattleResultMessageData();
    private EffectGraphicsData GokuReturnCaptions()=>gokuReturnCaptions??=new(Data.LateGoku!.Return!.Captions.Resources);
    public bool NativeGokuReturnActive=>LateGokuMovieActive&&State.Story!.ThirdFrieza!.Return is not null;
    public bool GokuReturnNeedsConfirmation=>NativeGokuReturnActive&&State.Story!.ThirdFrieza!.Return is{} r&&(r.Caption?.NeedsConfirmation==true||r.Power?.NeedsConfirmation==true);
    public void ConfirmGokuReturn(){if(NativeGokuReturnActive)State.Story!.ThirdFrieza!.Return!.Confirm=128;}
    public void CancelGokuReturn(){if(NativeGokuReturnActive)State.Story!.ThirdFrieza!.Return!.Cancel=128;}
    private void StartGokuReturn()
    {
        var n=State.Story!.ThirdFrieza!;n.Phase=PcThirdFriezaPhase.ArrivalPlayback;n.ArrivalFrame=null;n.Return=new();
    }
    private void SetGokuReturnClocks(EffectVmMemory m)
    {
        var clock=FieldDrawClock;State.Ticks=checked(State.Ticks+1);
        var target=unchecked((ushort)(m.ReadWord(0x4F)-2));var delta=unchecked((short)(target-unchecked((ushort)clock)));
        State.FieldClockOffset=checked((int)(clock+delta-State.Ticks));State.FrameCounterOffset=unchecked((ushort)(m.ReadWord(0x51)-State.Ticks));
    }
    private void EnterGokuReturnStage(PcGokuReturnState r,int stage)
    {
        var art=Data.LateGoku!.Return!;var choice=Array.FindIndex(art.Variants,v=>v.Stage==stage&&v.ClockResidue==unchecked((byte)(FieldDrawClock+2))&&v.CounterResidue==unchecked((byte)FrameCounter));
        r.Variant=choice>=0?choice:null;
        r.Stage=stage;r.Frame=0;r.CaptionTail=0;r.Caption=null;r.Power=null;
        if(stage is 1 or 3)r.Caption=PcGokuReturnCaption.Create(GokuReturnCaptions(),stage==1?0:1,
            checked((byte)TextSpeed),unchecked((ushort)(FieldDrawClock+2)),FrameCounter);
        if(stage==5)r.Power=PcGokuReturnPower.Create(Content.NativeBattleGraphics!,GokuReturnGraphics(),Data.NativeBattleGraphics!.Sha256,
            BattleRecordSnapshot.FromRecord(State.Party.Single().ToRecord(Data)),checked((byte)TextSpeed),unchecked((ushort)(FieldDrawClock+2)),FrameCounter);
    }
    private void TickGokuReturn()
    {
        var r=State.Story!.ThirdFrieza!.Return!;var film=Data.LateGoku!.Return!;var sounds=new List<byte>();
        r.TotalFrames=checked(r.TotalFrames+1);
        if(r.Stage is 1 or 3)
        {
            var caption=r.Caption!;
            if(!caption.Complete)caption.Tick(GokuReturnCaptions(),r.Confirm,r.Cancel,sounds.Add);
            else {caption.TickCompleted();r.CaptionTail++;}
            SetGokuReturnClocks(caption.Memory());
            if(r.CaptionTail==(r.Stage==1?1:2))EnterGokuReturnStage(r,r.Stage+1);
        }
        else if(r.Stage==5)
        {
            var power=r.Power!;power.Tick(Content.NativeBattleGraphics!,GokuReturnGraphics(),r.Confirm,r.Cancel,sounds.Add);
            SetGokuReturnClocks(new EffectVmMemory(power.Current.Memory));
            if(power.Complete){r.ExitDrawing=power.Drawing;EnterGokuReturnStage(r,6);}
        }
        else
        {
            var segment=r.Variant is{} variant?film.Variants[variant].Segment:film.Segments[r.Stage/2];AdvanceGuardFilmClock(segment.Clock[r.Frame],segment.Counter[r.Frame]);
            if(++r.Frame==segment.Frames.Length)
            {
                if(r.Stage==6){FinishThirdFriezaArrival();RegisterNativeSelectionSounds(sounds);return;}
                EnterGokuReturnStage(r,r.Stage+1);
            }
        }
        r.Confirm=r.Cancel=0;RegisterNativeSelectionSounds(sounds);
    }
    internal byte[] RenderGokuReturn()
    {
        var r=State.Story!.ThirdFrieza!.Return!;var film=Data.LateGoku!.Return!;
        if(r.Caption is{} caption)return PcGokuReturnCaptionRenderer.Render(Data.BattleUi!,film.Captions,caption,
            caption.Kind==0?PcLateGokuRenderer.Caption():film.Pictures[film.ChamberBackdrop]);
        if(r.Power is{} power)return power.Frames<film.PowerEntry.Length?film.Pictures[film.PowerEntry[power.Frames]].ToArray():power.Render(Content.NativeBattleGraphics!,GokuReturnGraphics());
        if(r.Stage==6&&r.Frame<film.ReturnBrightness.Length)return PcBoboReturnRenderer.Fade(r.ExitDrawing!,film.ReturnBrightness[r.Frame]);
        var segment=r.Variant is{} variant?film.Variants[variant].Segment:film.Segments[r.Stage/2];
        return film.Pictures[segment.Frames[r.Frame]].ToArray();
    }
    private static void ValidateGokuReturn(PcSave s,PcGameData data)
    {
        var n=s.Story?.ThirdFrieza;if(n?.Return is not{} r)return;
        if(n.Phase!=PcThirdFriezaPhase.ArrivalPlayback||n.ArrivalFrame is not null||data.LateGoku?.Return is not{} art||
            r.Stage is<0 or>6||r.Frame<0||r.TotalFrames<r.Frame||r.CaptionTail is<0 or>1||r.Stage!=3&&r.CaptionTail!=0||r.Confirm is not(0 or 128)||r.Cancel is not(0 or 128)||
            (r.Stage is 1 or 3?(r.Caption is null||r.Caption.Kind!=(r.Stage==1?0:1)||r.Power is not null||r.Frame!=0):r.Caption is not null)||
            (r.Stage==5?(r.Power is null||r.Frame!=0):r.Power is not null)||
            (r.Variant is{} variant&&((uint)variant>=art.Variants.Length||art.Variants[variant].Stage!=r.Stage))||
            (r.Stage%2==0&&r.Frame>=(r.Variant is{} index?art.Variants[index].Segment:art.Segments[r.Stage/2]).Frames.Length)||
            (r.Stage==6?(r.ExitDrawing is not{Length:256*239*4}):r.ExitDrawing is not null))throw new InvalidDataException("Invalid complete Goku return owner.");
        r.Caption?.Validate();r.Power?.Validate();
        if(r.Power is{Complete:true})throw new InvalidDataException("Completed power scene retained as active.");
    }
}
