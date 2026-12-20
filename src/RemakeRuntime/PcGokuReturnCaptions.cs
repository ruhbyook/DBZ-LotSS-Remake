using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeRuntime;

// Caption-only native scratch and converted UI artwork. No original machine
// state is supplied to the game; field scripts start on owned, empty buffers.
public sealed class PcGokuReturnCaptionData
{
    public EffectGraphicsResource[] Resources {get;set;}=[];
    public ushort[] Palette {get;set;}=[];
    public byte[] ChamberPortrait {get;set;}=[];
    public void Validate()
    {
        if(Resources is not{Length:>0}||Palette is not{Length:32}||ChamberPortrait is not{Length:32*32*4}||
            Enumerable.Range(0,32*32).Any(i=>ChamberPortrait[i*4+3]!=255))throw new InvalidDataException("Invalid Goku return captions.");
        var data=new EffectGraphicsData(Resources);foreach(var kind in new[]{0,1})_=PcGokuReturnCaption.Start(data,kind,2,0,0);
    }
}
public sealed class PcGokuReturnCaption
{
    public const int ScratchLength=8192+2048+8192;
    public int Kind {get;set;}
    public byte[] Scratch {get;set;}=[];
    public ushort[] DisplayWords {get;set;}=new ushort[1024];
    public ushort[]? PendingWords {get;set;}
    public bool LoadedPortrait {get;set;}
    public bool PendingPortrait {get;set;}
    public bool DisplayPortrait {get;set;}
    public int Frames {get;set;}
    public int ActiveSteps {get;set;}
    public static PcGokuReturnCaption Create(IEffectGraphicsData data,int kind,byte speed,ushort clock,ushort counter)
        =>new(){Kind=kind,Scratch=Capture(Start(data,kind,speed,clock,counter))};
    public static EffectVmMemory Start(IEffectGraphicsData data,int kind,byte speed,ushort clock,ushort counter)
    {
        if(kind is<0 or>1||speed>4)throw new InvalidDataException("Invalid Goku caption request.");
        var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x61,0);m.WriteByte(0x24,kind==0?8:7);m.WriteByte(0x25,kind==0?8:7);m.WriteByte(0x27,kind==0?8:7);
        m.WriteByte(0xD66,kind==0?0x22:9);m.WriteByte(0x1D0,speed);m.WriteByte(0x1D1,speed);m.WriteByte(0x1BB,1);
        m.WriteWord(0x4F,clock);m.WriteWord(0x51,counter);m.WriteWord(0xD7A,0x2C80);
        var script=new EffectBattleVisualScript(data,m);script.InitializeFieldTable();script.Start(kind==0?135:102);return m;
    }
    public static byte[] Capture(EffectVmMemory m)=>[..m.Bytes.Span.Slice(0,8192),..m.Bytes.Span.Slice(0x3000,2048),..m.Bytes.Span.Slice(0x9000,8192)];
    public EffectVmMemory Memory()
    {
        if(Scratch is not{Length:ScratchLength})throw new InvalidDataException("Invalid Goku caption scratch.");
        var m=new EffectVmMemory(new byte[0x20000]);for(var i=0;i<8192;i++){m.WriteByte(i,Scratch[i]);m.WriteByte(0x9000+i,Scratch[10240+i]);}
        for(var i=0;i<2048;i++)m.WriteByte(0x3000+i,Scratch[8192+i]);return m;
    }
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Complete=>Scratch is{Length:ScratchLength}&&Scratch[0x71B]<128;
    [System.Text.Json.Serialization.JsonIgnore]
    public bool NeedsConfirmation=>Scratch is{Length:ScratchLength}&&Scratch[0x71B] is 0x82 or 0x83;
    public byte Tick(IEffectGraphicsData data,byte confirm,byte cancel,Action<byte>? sound=null)
    {
        if(Complete||confirm is not(0 or 128)||cancel is not(0 or 128))throw new InvalidOperationException("Goku caption is not active.");
        var m=Memory();Frames++;DisplayPortrait=PendingPortrait;PendingPortrait=LoadedPortrait&&m.ReadByte(0xD00)>=128;
        if(PendingWords is{} pending)DisplayWords=pending;PendingWords=null;
        for(var at=0x800;at<0xB00;at+=8)m.WriteByte(at,0);
        byte advance=1;
        if(m.ReadByte(0xD75)>=128)
        {
            if(m.ReadByte(0xD01)!=0)throw new InvalidDataException("Unexpected return-scene portrait.");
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
        if(ActiveSteps>4096)throw new InvalidDataException("Goku caption exceeded its active bound.");return advance;
    }
    public void TickCompleted()
    {
        if(!Complete)throw new InvalidOperationException("Goku caption is still active.");
        var m=Memory();m.WriteWord(0x4F,m.ReadWord(0x4F)+1);m.WriteWord(0x51,m.ReadWord(0x51)+1);Scratch=Capture(m);Frames++;
        if(Kind==1){DisplayWords=new ushort[1024];PendingWords=null;DisplayPortrait=PendingPortrait=LoadedPortrait=false;}
    }
    public void Validate()
    {
        if(Kind is<0 or>1||Frames<0||ActiveSteps is<0 or>4096||Scratch is not{Length:ScratchLength}||DisplayWords is not{Length:1024}||PendingWords is not null&&PendingWords.Length!=1024||
            Scratch[0x1D0]>5||Scratch[0x71B] is not(0 or 0x80 or 0x81 or 0x82 or 0x83 or 0x84 or 0x85 or 0x86))throw new InvalidDataException("Invalid saved Goku caption.");
    }
}
public static class PcGokuReturnCaptionRenderer
{
    public static byte[] Render(PcBattleUiData font,PcGokuReturnCaptionData art,PcGokuReturnCaption caption,byte[] backdrop)
    {
        if(backdrop.Length!=256*239*4)throw new InvalidDataException("Invalid Goku caption backdrop.");
        var picture=backdrop.ToArray();var ui=new PcBattleUiData{Font=font.Font,Palette=art.Palette};PcBattleUiRenderer.Rasterize(ui,caption.DisplayWords,picture);
        if(caption.Kind==1&&caption.DisplayPortrait)
            for(var y=0;y<32;y++)art.ChamberPortrait.AsSpan(y*32*4,32*4).CopyTo(picture.AsSpan(((159+y)*256+32)*4));
        return caption.Kind==0?PcBoboReturnRenderer.Fade(picture,Math.Clamp(caption.Frames-1,0,15)):picture;
    }
}
