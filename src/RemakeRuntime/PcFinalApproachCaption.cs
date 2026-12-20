using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeRuntime;

// Native field-script 282, with separate portrait texture, palette and position
// queues. Only caption scratch is saved; no original machine state is supplied.
public sealed class PcFinalApproachCaption
{
    public const int ScratchLength=8192+2048+8192;
    public int LoadedId {get;set;}=-1;
    public int PendingId {get;set;}=-1;
    public int DisplayId {get;set;}=-1;
    public int ImageId {get;set;}=-1;
    public byte[] Scratch {get;set;}=[];
    public ushort[] DisplayWords {get;set;}=new ushort[1024];
    public ushort[]? PendingWords {get;set;}
    public bool LoadedPortrait {get;set;}
    public bool PendingPortrait {get;set;}
    public bool DisplayPortrait {get;set;}
    public int Frames {get;set;}
    public int ActiveSteps {get;set;}
    public static PcFinalApproachCaption Create(IEffectGraphicsData data,byte speed,ushort clock,ushort counter)
        =>new(){Scratch=Capture(Start(data,speed,clock,counter))};
    public static EffectVmMemory Start(IEffectGraphicsData data,byte speed,ushort clock,ushort counter)
    {
        if(speed>4)throw new InvalidDataException("Invalid final approach caption request.");
        var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x61,1);m.WriteByte(0x24,2);m.WriteByte(0x25,5);m.WriteByte(0x27,5);
        m.WriteByte(0xD66,0x20);m.WriteByte(0x733,1);m.WriteWord(0x723,56);m.WriteByte(0x1D0,speed);m.WriteByte(0x1D1,speed);m.WriteByte(0x1BB,1);
        m.WriteWord(0x4F,clock);m.WriteWord(0x51,counter);m.WriteWord(0xD7A,0x2C80);
        var script=new EffectBattleVisualScript(data,m);script.InitializeFieldTable();script.Start(282);return m;
    }
    public static byte[] Capture(EffectVmMemory m)=>[..m.Bytes.Span.Slice(0,8192),..m.Bytes.Span.Slice(0x3000,2048),..m.Bytes.Span.Slice(0x9000,8192)];
    public EffectVmMemory Memory()
    {
        if(Scratch is not{Length:ScratchLength})throw new InvalidDataException("Invalid final approach caption scratch.");
        var m=new EffectVmMemory(new byte[0x20000]);for(var i=0;i<8192;i++){m.WriteByte(i,Scratch[i]);m.WriteByte(0x9000+i,Scratch[10240+i]);}
        for(var i=0;i<2048;i++)m.WriteByte(0x3000+i,Scratch[8192+i]);return m;
    }
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Complete=>Scratch is{Length:ScratchLength}&&Scratch[0x71B]<128;
    [System.Text.Json.Serialization.JsonIgnore]
    public bool NeedsConfirmation=>Scratch is{Length:ScratchLength}&&Scratch[0x71B] is 0x82 or 0x83;
    public byte Tick(IEffectGraphicsData data,byte confirm,byte cancel,Action<byte>? sound=null)
    {
        if(Complete||confirm is not(0 or 128)||cancel is not(0 or 128))throw new InvalidOperationException("final approach caption is not active.");
        var m=Memory();Frames=checked(Frames+1);ImageId=LoadedId;DisplayId=PendingId;PendingId=LoadedId>=0&&m.ReadByte(0xD00)>=128?LoadedId:-1;DisplayPortrait=DisplayId>=0;PendingPortrait=PendingId>=0;
        if(PendingWords is{} pending)DisplayWords=pending;PendingWords=null;
        for(var at=0x800;at<0xB00;at+=8)m.WriteByte(at,0);
        byte advance=1;
        if(m.ReadByte(0xD75)>=128)
        {
            LoadedId=m.ReadByte(0xD01);
            new EffectUiPortraits(data,m).RefreshRequested();LoadedPortrait=true;
        }
        else
        {
            var waiting=NeedsConfirmation;var runner=new EffectBattleMessages(data,m,sound:sound??(_=>{}));runner.SetInput(confirm,cancel);runner.ExecuteTick();
            if(!waiting)ActiveSteps++;
            if(m.ReadByte(0xD75)>=128)advance=0;
            else if(Enumerable.Range(0,96).Any(i=>{var at=0x800+i*8;return m.ReadByte(at)>=128&&m.ReadWord(at+3)==0x3000&&m.ReadByte(at+5)==0x7E&&m.ReadWord(at+6)==0x800;}))PendingWords=Enumerable.Range(0,1024).Select(i=>(ushort)m.ReadWord(0x3000+i*2)).ToArray();
        }
        m.WriteWord(0x4F,m.ReadWord(0x4F)+advance);m.WriteWord(0x51,m.ReadWord(0x51)+advance);Scratch=Capture(m);
        if(ActiveSteps>4096)throw new InvalidDataException("final approach caption exceeded its active bound.");return advance;
    }
    public void TickCompleted()
    {
        if(!Complete)throw new InvalidOperationException("final approach caption is still active.");
        var m=Memory();m.WriteWord(0x4F,m.ReadWord(0x4F)+1);m.WriteWord(0x51,m.ReadWord(0x51)+1);Scratch=Capture(m);Frames=checked(Frames+1);
    }
    public void Validate()
    {
        if(new[]{LoadedId,PendingId,DisplayId,ImageId}.Any(id=>id is not(-1 or 0 or 9 or 56))||DisplayPortrait!=(DisplayId>=0)||PendingPortrait!=(PendingId>=0)||LoadedPortrait!=(LoadedId>=0)||DisplayId>=0&&ImageId<0||Frames<0||ActiveSteps is<0 or>4096||Scratch is not{Length:ScratchLength}||DisplayWords is not{Length:1024}||PendingWords is not null&&PendingWords.Length!=1024||
            Scratch[0x1D0]>5||Scratch[0x71B] is not(0 or 0x80 or 0x81 or 0x82 or 0x83 or 0x84 or 0x85 or 0x86))throw new InvalidDataException("Invalid saved final approach caption.");
    }
}
