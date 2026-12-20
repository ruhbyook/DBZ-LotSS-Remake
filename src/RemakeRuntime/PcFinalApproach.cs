using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeRuntime;

public sealed record PcFinalApproachPortrait(byte[] Indices,ushort[] Palette);
public sealed class PcFinalApproachData
{
    public byte[][] Pictures {get;set;}=[];
    public PcGokuReturnSegment[] Segments {get;set;}=[];
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcFinalPlanningData? Planning {get;set;}
    public EffectGraphicsResource[] Resources {get;set;}=[];
    public Dictionary<int,PcFinalApproachPortrait> Portraits {get;set;}=[];
    public void Validate()
    {
        if(Pictures is not{Length:>0 and<=512}||Pictures.Any(p=>p is not{Length:256*239*4}||Enumerable.Range(0,256*239).Any(i=>p[i*4+3]!=255))||
            Segments is not{Length:2}||!Segments.Select(s=>s.Frames.Length).SequenceEqual(new[]{308,73})||
            Segments.Any(s=>s.Clock.Length!=s.Frames.Length||s.Counter.Length!=s.Frames.Length||s.Clock.Any(v=>v>2)||s.Counter.Any(v=>v>3)||s.Frames.Any(i=>(uint)i>=Pictures.Length))||
            Resources is not{Length:>0}||!Portraits.Keys.Order().SequenceEqual(new[]{0,9,56})||
            Portraits.Values.Any(p=>p.Indices is not{Length:1024}||p.Indices.Any(v=>v>=16)||p.Palette is not{Length:16}))throw new InvalidDataException("Invalid complete final approach artwork.");
        Planning?.Validate();
        _=PcFinalApproachCaption.Create(new EffectGraphicsData(Resources),2,0,0);
    }
}
public sealed class PcFinalApproachState
{
    public int Stage {get;set;}
    public int Frame {get;set;}
    public int TotalFrames {get;set;}
    public byte Confirm {get;set;}
    public byte Cancel {get;set;}
    public PcFinalApproachCaption? Caption {get;set;}
}
public sealed partial class PcSession
{
    private EffectGraphicsData? finalApproachMessages;
    private EffectGraphicsData FinalApproachMessages()=>finalApproachMessages??=new(Data.FinalApproach!.Resources);
    public bool NativeFinalApproachActive=>State.Story?.FinalFrieza?.Approach is not null;
    public bool FinalApproachNeedsConfirmation=>State.Story?.FinalFrieza?.Approach?.Caption?.NeedsConfirmation==true;
    public int? FinalApproachAudioFrame=>State.Story?.FinalFrieza?.Approach is{Stage:0,Frame:>=16 and<102} r?r.Frame-16:null;
    public void ConfirmFinalApproach(){if(NativeFinalApproachActive)State.Story!.FinalFrieza!.Approach!.Confirm=128;}
    public void CancelFinalApproach(){if(NativeFinalApproachActive)State.Story!.FinalFrieza!.Approach!.Cancel=128;}
    private void TickFinalApproach()
    {
        var owner=State.Story!.FinalFrieza!;var r=owner.Approach!;var art=Data.FinalApproach!;r.TotalFrames=checked(r.TotalFrames+1);var sounds=new List<byte>();
        if(r.Stage==1)
        {
            var caption=r.Caption!;
            if(!caption.Complete){caption.Tick(FinalApproachMessages(),r.Confirm,r.Cancel,sounds.Add);SetGokuReturnClocks(caption.Memory());}
            else {caption.TickCompleted();SetGokuReturnClocks(caption.Memory());r.Caption=null;r.Stage=2;r.Frame=0;}
        }
        else
        {
            var segment=art.Segments[r.Stage/2];var clock=FieldDrawClock;var counter=FrameCounter;State.Ticks++;
            var after=segment.Clock[r.Frame] switch{0=>clock,1=>clock+1,_=>((clock+2)&~65535L)-2};
            State.FieldClockOffset=checked((int)(after-State.Ticks));
            var next=segment.Counter[r.Frame] switch{0=>counter,1=>unchecked((ushort)(counter+1)),2=>(ushort)(counter&0xff00),_=>(ushort)((counter&0xff00)|1)};
            State.FrameCounterOffset=unchecked((ushort)(next-State.Ticks));
            if(++r.Frame==segment.Frames.Length)
            {
                if(r.Stage==2){owner.Approach=null;ContinueFinalFriezaDialogue();RegisterNativeSelectionSounds(sounds);return;}
                r.Stage=1;r.Frame=0;owner.Phase=PcFinalFriezaPhase.Introduction;owner.Remaining=0;
                r.Caption=PcFinalApproachCaption.Create(FinalApproachMessages(),checked((byte)TextSpeed),unchecked((ushort)(FieldDrawClock+2)),FrameCounter);
                var m=r.Caption.Memory();
                // The noncombat formation initializer paints the ordinary lower
                // battle frame and its empty text rectangle before script 282.
                for(var i=22*32;i<30*32;i++)
                {
                    var word=Data.BattleUi!.CombatTiles[i];if(i/32 is>=23 and<=28&&i%32 is>=7 and<=24)word|=0x2800;
                    m.WriteWord(0x3000+i*2,word);r.Caption.DisplayWords[i]=word;
                }
                r.Caption.Scratch=PcFinalApproachCaption.Capture(m);
            }
        }
        r.Confirm=r.Cancel=0;RegisterNativeSelectionSounds(sounds);
    }
    internal byte[] RenderFinalApproach()
    {
        var r=State.Story!.FinalFrieza!.Approach!;var art=Data.FinalApproach!;
        if(r.Caption is not{} caption)return art.Pictures[art.Segments[r.Stage/2].Frames[r.Frame]].ToArray();
        var picture=PcFinalFriezaDialogueRenderer.Render(this);PcBattleUiRenderer.Rasterize(Data.BattleUi!,caption.DisplayWords,picture);
        if(caption.DisplayId>=0)
        {
            var image=art.Portraits[caption.ImageId];var palette=art.Portraits[caption.DisplayId].Palette;var x=caption.DisplayId==56?208:16;
            for(var y=0;y<32;y++)for(var column=0;column<32;column++)
            {
                var rgb=palette[image.Indices[y*32+column]];var at=((183+y)*256+x+column)*4;
                for(var c=0;c<3;c++){var v=rgb>>(c*5)&31;picture[at+c]=(byte)(v<<3|v>>2);}picture[at+3]=255;
            }
        }
        return picture;
    }
    private static void ValidateFinalApproach(PcSave s,PcGameData data)
    {
        var n=s.Story!.FinalFrieza!;var r=n.Approach!;
        if(data.FinalApproach is not{} art||r.Stage is<0 or>2||r.Frame<0||r.TotalFrames<r.Frame||r.Confirm is not(0 or 128)||r.Cancel is not(0 or 128)||
            n.IntroFrame is not null||n.Ending is not null||s.Dialogue is not null||
            (r.Stage==0?n.Phase!=PcFinalFriezaPhase.IntroDelay||n.Remaining!=16:n.Phase!=PcFinalFriezaPhase.Introduction||n.Remaining!=0)||
            (r.Stage==1?r.Caption is null||r.Frame!=0:r.Caption is not null||r.Frame>=art.Segments[r.Stage/2].Frames.Length))throw new InvalidDataException("Invalid saved final approach.");
        r.Caption?.Validate();
    }
}
