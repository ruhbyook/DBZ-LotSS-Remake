using System.Text.Json.Serialization;
using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeRuntime;

public sealed record PcRaditzDialogueArtwork(EffectGraphicsResource[] Resources,Dictionary<int,PcBattleUiSprite> Portraits)
{
    public static void Validate(PcRaditzDialogueArtwork? art)
    {
        if(art is null)return;
        if(art.Resources is not{Length:>0}||art.Portraits is null||!art.Portraits.Keys.Order().SequenceEqual(new[]{0,1,2,131})||
            art.Portraits.Values.Any(p=>p is null||p.Width is<1 or>64||p.Height is<1 or>64||p.OriginX is<-64 or>0||p.OriginY is<-64 or>0||p.Pixels is null||p.Pixels.Length!=p.Width*p.Height*4||p.Pixels.Where((v,i)=>i%4==3&&v is not(0 or 255)).Any()))
            throw new InvalidDataException("Invalid native Raditz dialogue artwork.");
        var data=new EffectGraphicsData(art.Resources);
        if(data.ReadWord(0x02E0F2+0x20*4)!=0x0814||data.ReadWord(0x02E0F4+0x20*4)!=0x058C)
            throw new InvalidDataException("Invalid original Raditz dialogue window.");
        foreach(var script in new[]{0x60,0xA8,0x61,0x62})_=PcRaditzDialogueState.Start(data,script,2);
    }
}
public sealed record PcRaditzDialogueTick(long Frame,byte Confirm,byte Cancel);
public sealed class PcRaditzDialogueState
{
    public int Script {get;set;}
    public int Round {get;set;}
    public byte Speed {get;set;}
    public long StartTicks {get;set;}
    public long Frames {get;set;}
    public PcRaditzDialogueTick[] Timeline {get;set;}=[];
    public byte[] Snapshot {get;set;}=[];
    public int? LoadedPortrait {get;set;}
    public bool Confirm {get;set;}
    public bool Cancel {get;set;}
    [JsonIgnore] public int Steps=>Timeline?.Length??0;
    [JsonIgnore] public bool Complete=>Snapshot is{Length:SnapshotLength}&&Snapshot[0x71B]<128;
    [JsonIgnore] public bool AwaitingConfirmation=>Snapshot is{Length:SnapshotLength}&&Snapshot[0x71B]>=128&&
        ((Snapshot[0x71B]&15)==2||(Snapshot[0x71B]&15)==3&&(Snapshot[0x71B]&0x70)==0);
    // Caption-only scratch: mirrored UI state, 32x32 text tiles and retained
    // portrait decompression planes. No CPU, campaign WRAM or video snapshot.
    public const int SnapshotLength=8192+2048+8192;
    public static EffectVmMemory Start(IEffectGraphicsData data,int script,byte speed)
    {
        if(script is not(0x60 or 0xA8 or 0x61 or 0x62)||speed>4)throw new InvalidDataException("Invalid native Raditz message.");
        var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x61,1);m.WriteByte(0x25,2);m.WriteByte(0x27,2);
        m.WriteByte(0xD66,0x20);m.WriteByte(0x1D0,speed);m.WriteByte(0xD86,128);
        new EffectMessageWindows(data,m).PrepareDialogue();new EffectMessageWindows(data,m).Redraw();
        var runner=new EffectBattleVisualScript(data,m);runner.InitializeFieldTable();runner.Start(script);return m;
    }
    public static byte[] Capture(EffectVmMemory m)=>[..m.Bytes.Span.Slice(0,8192),..m.Bytes.Span.Slice(0x3000,2048),..m.Bytes.Span.Slice(0x9000,8192)];
    public EffectVmMemory Memory()
    {
        if(Snapshot is not{Length:SnapshotLength})throw new InvalidDataException("Invalid native Raditz caption scratch.");
        var m=new EffectVmMemory(new byte[0x20000]);for(var i=0;i<8192;i++){m.WriteByte(i,Snapshot[i]);m.WriteByte(0x9000+i,Snapshot[10240+i]);}
        for(var i=0;i<2048;i++)m.WriteByte(0x3000+i,Snapshot[8192+i]);return m;
    }
    private static void Drain(EffectVmMemory m)
    {for(var at=0x800;at<0xB00;at+=8)m.WriteByte(at,0);}
    // A real portrait request is serviced by the existing native UI component;
    // converted portrait pixels replace only the GPU upload/display boundary.
    public static void Execute(IEffectGraphicsData data,EffectVmMemory m,int script,long clock,byte confirm,byte cancel,ref int? loadedPortrait)
    {
        Drain(m);m.WriteWord(0x4F,unchecked((ushort)clock));m.WriteWord(0x51,unchecked((ushort)clock));
        if(m.ReadByte(0xD75)>=128)
        {
            var id=m.ReadByte(0xD01);if(id is not(0 or 1 or 2 or 131))throw new InvalidDataException("Unexpected Raditz caption portrait.");
            new EffectUiPortraits(data,m).RefreshRequested();
            if(m.ReadWord(0x89)>8192)throw new InvalidDataException("Raditz portrait exceeds its bounded caption scratch.");
            loadedPortrait=id;Drain(m);
        }
        var runner=new EffectBattleMessages(data,m,sound:_=>{},messageEvent:gate=>
        {
            var expected=script is 0x60 or 0xA8?18:15;
            if(gate.Kind!=EffectCaptionGateKind.MessageEvent||gate.Value!=expected)throw new InvalidDataException("Unexpected Raditz caption completion event.");
            if(expected==18){m.WriteByte(0xD08,0);m.WriteByte(0xD04,0);m.WriteByte(0xD0C,0);}
            else{m.WriteByte(0x25,2);m.WriteByte(0x24,0x84);}
            m.WriteByte(0x72E,0);m.WriteByte(0x71B,0);
        });
        runner.SetInput(confirm,cancel);runner.ExecuteTick();Drain(m);
    }
    public void Validate(PcRaditzDialogueArtwork art,PcSave s)
    {
        if(Script is not(0x60 or 0xA8 or 0x61 or 0x62)||Speed>4||Frames<0||Frames>long.MaxValue/2||StartTicks<0||StartTicks>s.Ticks||s.Ticks!=StartTicks+Frames||
            Snapshot is not{Length:SnapshotLength}||Timeline is null||Timeline.Length>8192||Timeline.Any(t=>t is null||t.Frame<1||t.Frame>Frames||t.Confirm is not(0 or 128)||t.Cancel is not(0 or 128))||
            !Timeline.Select(t=>t.Frame).SequenceEqual(Timeline.Select(t=>t.Frame).Distinct().Order())||Complete||
            s.Phase!=PcPhase.Battle||s.Story?.Stage!=PcStoryStage.RaditzBattle||s.Battle is not{Encounter:5} b||b.Round!=Round||b.EventCursor!=b.Events.Count||b.Presentation is not null||b.Introduction is not null||b.ScouterScan is not null||s.Dialogue is not null||
            Script is 0x60 or 0xA8&&(Round!=1||b.Events.Count!=0)||Script==0x62&&Round<2)
            throw new InvalidDataException("Invalid saved native Raditz dialogue.");
        var data=new EffectGraphicsData(art.Resources);var m=Start(data,Script,Speed);int? portrait=null;long previous=0;
        foreach(var tick in Timeline)
        {
            var runner=new EffectBattleMessages(data,m);var gate=runner.PendingGate;
            if(!runner.Active||tick.Frame>previous+1&&gate?.Kind is not(EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation))
                throw new InvalidDataException("Saved Raditz caption skipped active source work.");
            Execute(data,m,Script,StartTicks+tick.Frame,tick.Confirm,tick.Cancel,ref portrait);previous=tick.Frame;
        }
        if(Frames>previous&&new EffectBattleMessages(data,m).PendingGate?.Kind is not(EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation))
            throw new InvalidDataException("Saved Raditz caption invented an idle source interval.");
        if(portrait!=LoadedPortrait||!Capture(m).AsSpan().SequenceEqual(Snapshot))throw new InvalidDataException("Saved Raditz caption differs from its source history.");
    }
}
public sealed partial class PcBattleState
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]public PcRaditzDialogueState? RaditzDialogue {get;set;}
}
public sealed partial class PcSession
{
    public bool RaditzDialogueActive=>State.Battle?.RaditzDialogue is not null;
    public bool RaditzDialogueReady=>State.Battle?.RaditzDialogue?.AwaitingConfirmation==true;
    public void BeginRaditzOpening(bool retry=false)=>BeginRaditzDialogue(retry?0xA8:0x60);
    public bool BeginRaditzDialogue(int script)
    {
        if(Data.BattleUi?.RaditzDialogue is not{} art)return false;
        if(State.Phase!=PcPhase.Battle||State.Story?.Stage!=PcStoryStage.RaditzBattle||State.Battle is not{Encounter:5} b||b.RaditzDialogue is not null)
            throw new InvalidOperationException("Raditz dialogue needs its scripted battle owner.");
        var data=new EffectGraphicsData(art.Resources);
        b.RaditzDialogue=new(){Script=script,Round=b.Round,Speed=checked((byte)TextSpeed),StartTicks=State.Ticks,Snapshot=PcRaditzDialogueState.Capture(PcRaditzDialogueState.Start(data,script,checked((byte)TextSpeed)))};
        return true;
    }
    public void ConfirmRaditzDialogue(bool cancel=false)
    {var n=State.Battle?.RaditzDialogue??throw new InvalidOperationException("No Raditz dialogue is active.");if(cancel)n.Cancel=true;else n.Confirm=true;}
    public void TickRaditzDialogue()
    {
        var n=State.Battle?.RaditzDialogue??throw new InvalidOperationException("No Raditz dialogue is active.");
        TickBattleClock();n.Frames++;
        var a=n.Confirm?(byte)128:(byte)0;var b=n.Cancel?(byte)128:(byte)0;n.Confirm=n.Cancel=false;
        // Permanent waiting is presentation time, not an ever-growing replay
        // log. The renderer resolves source4F continuation blink on a clone.
        if(n.AwaitingConfirmation&&(a|b)==0)return;
        if(n.Timeline.Length==8192)throw new InvalidDataException("Raditz dialogue exceeded its bounded active source work.");
        var memory=n.Memory();var portrait=n.LoadedPortrait;
        PcRaditzDialogueState.Execute(new EffectGraphicsData(Data.BattleUi!.RaditzDialogue!.Resources),memory,n.Script,State.Ticks,a,b,ref portrait);
        n.LoadedPortrait=portrait;n.Snapshot=PcRaditzDialogueState.Capture(memory);n.Timeline=[..n.Timeline,new(n.Frames,a,b)];
        if(n.Complete){State.Battle!.RaditzDialogue=null;OnRaditzDialogueCompleted(n.Script);}
    }
    partial void OnRaditzDialogueCompleted(int script);
    private static void ValidateRaditzDialogue(PcSession game)
    {
        if(game.State.Battle?.RaditzDialogue is not{} n)return;
        if(game.ItemActivationActive||game.HandChangeActive||game.CardUtilityActive||game.BattleRecoveryActive||game.DendeRecoveryActive)throw new InvalidDataException("Overlapping Raditz dialogue owner.");
        var art=game.Data.BattleUi?.RaditzDialogue??throw new InvalidDataException("Missing original Raditz dialogue artwork.");n.Validate(art,game.State);
    }
}
