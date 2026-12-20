using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;

public static class PcHumanTrainingReference
{
    public static void Probe(string reference,string output,bool allFrames=false,int holdTicks=8,int speed=0,Action<PcHumanTrainingSourceFrame>? capture=null,bool writeRasters=true,int initialClock=0)
    {
        if(initialClock is <0 or >65535)throw new ArgumentOutOfRangeException(nameof(initialClock));
        if(speed is <0 or >4)throw new ArgumentOutOfRangeException(nameof(speed));
        if(holdTicks is <1 or >1024)throw new ArgumentOutOfRangeException(nameof(holdTicks));
        if(Directory.Exists(output))throw new IOException("Use fresh training evidence.");Directory.CreateDirectory(output);
        var rom=File.ReadAllBytes(reference);var data=new OriginalEffectData(rom);
        byte[] setupPin=[0xA9,1,0x8D,0xD2,0x17,0x22,0xC8,0x98,5,0x9C,0xC2,0x14,0x9C,0x16,7,0xA9,0x63];
        for(var i=0;i<setupPin.Length;i++)if(data.ReadByte(0x05C4F2+i)!=setupPin[i])throw new InvalidDataException("Unexpected source training setup.");
        var m=new EffectVmMemory(new byte[0x20000]);var video=new OriginalVideoMemory();
        m.WriteByte(0x24,4);m.WriteByte(0x25,7);m.WriteByte(0x121F,0x84);m.WriteByte(0x1303,2);m.WriteByte(0x15E8,0x10);
        m.WriteWord(0x1403,500);m.WriteWord(0x1405,40);m.WriteWord(0x1407,2000);m.WriteWord(0x1443,400);m.WriteWord(0x1445,30);m.WriteWord(0x1447,1800);m.WriteWord(0x144A,800);m.WriteWord(0xE03,400);m.WriteWord(0xE0A,800);
        var screens=new byte[4];var tiles=new byte[4];var scroll=new ushort[8];byte latch=0,mask=0,objects=0,brightness=0;
        void Observe(OriginalVideoRegisterWrite w)
        {
            var a=w.Address;var v=w.Value;
            if(a is >=0x2107 and <=0x210A)screens[a-0x2107]=v;
            else if(a is 0x210B or 0x210C){var i=(a-0x210B)*2;tiles[i]=(byte)(v&7);tiles[i+1]=(byte)(v>>4&7);}
            else if(a is >=0x210D and <=0x2114){var i=a-0x210D;scroll[i]=(ushort)((v<<8)|(i%2==0?(latch&~7)|(scroll[i]>>8&7):latch));latch=v;}
            else if(a==0x212C)mask=v;else if(a==0x2101)objects=v;else if(a==0x2100)brightness=(byte)((v&128)!=0?0:v&15);
            else if(a==0x2105&&v!=0||a==0x2131&&v!=0)throw new NotSupportedException("Unexpected training display mode.");
        }
        var setup=new PcHumanTrainingEntry(data,m,video).Initialize(7);foreach(var w in setup)Observe(w);
        m.WriteWord(0x4F,initialClock);
        m.WriteByte(0x1D0,speed);m.WriteByte(0x1D1,speed);
        var hdma=setup.Where(w=>w.Address is >=0x4330 and <=0x4347).ToArray();
        var frame=new OriginalRetainedBattleFrame(data,new OriginalBattleGraphics(rom),m,video,new OriginalDivisionRegisters(0));
        var requests=new List<PcHumanTrainingSoundRequest>();var messages=new List<object>();var sourceTick=0;var previousMessage=-1;
        // Observe existing callbacks without altering the source controllers.
        // Reflection is confined to offline tooling; no observer enters the player.
        T Member<T>(object instance,string name)=>(T)(instance.GetType().GetField(name,System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance)?.GetValue(instance)??throw new InvalidDataException("Source training observer member changed."));
        var direct=Member<OriginalBattleStateDispatch>(frame,"dispatch");var drawing=Member<OriginalBattleObjectPass>(frame,"drawing");
        foreach(var dispatcher in new[]{direct,Member<OriginalBattleStateDispatch>(drawing,"stateDispatch")})
        {
            var actors=Member<OriginalActorAnimation>(dispatcher,"actors");
            foreach(var slot in new[]{0x1400,0x1440,0x1460,0x1480})
            {
                var actor=actors.Actor(slot);var original=actor.SoundEffectDispatcher;
                actor.SoundEffectDispatcher=id=>
                {
                    var pose=actor.SelectedActorPose21&127;var dynamic=pose is not(6 or 7 or 15 or 12 or 13 or 16);
                    if(id is not(28 or 29)||id!=(dynamic?28+(m.ReadByte(0x4F)&1):pose is 6 or 7 or 15?28:29))throw new InvalidDataException("Unexpected training impact request.");
                    requests.Add(new(sourceTick,id,dynamic));original!(id);
                };
            }
        }
        var prompts=new List<object>();var sounds=new List<object>();var captures=new List<object>();var identities=new HashSet<int>();var idle=new List<object>();var held=0;var count=0;var complete=false;
        for(var tick=0;tick<8192;tick++)
        {
            sourceTick=tick;
            var beforeLatch=m.ReadByte(0x71B);var beforeMessage=m.ReadWord(0x14E4);
            var beforeA=data.ReadByte(0x1EBA2B+m.ReadWord(0x1435));var beforeB=data.ReadByte(0x1EBA95+m.ReadWord(0x1475));
            var waiting=m.ReadByte(0x71B) is 0x82 or 0x83;if(!waiting)held=0;var confirm=waiting&&++held==holdTicks;var heldAt=held;var messageAt=m.ReadWord(0x14E4);
            if(confirm){held=0;prompts.Add(new{Frame=tick,Message=m.ReadWord(0x14E4)});}
            var hudRefresh=false;
            for(var q=0x800;q<0xB00&&m.ReadByte(q)>=128;q+=8)if(m.ReadByte(q+5)==0x7E&&m.ReadWord(q+3)==0x3580&&m.ReadWord(q+1)==0x3EC0)hudRefresh=true;
            var result=frame.Begin(confirm?(ushort)128:(ushort)0,0,_=>true);if(result.Result!=OriginalRetainedFrameResult.WaitingForScanline)throw new InvalidDataException("Unexpected source frame boundary.");
            foreach(var w in result.RegisterWrites)Observe(w);
            var raster=new[]{0xAE,0xAF,0xB3,0xB4,0xB5}.Select(a=>(byte)m.ReadByte(a)).ToArray();
            var layers=Enumerable.Range(0,4).Select(i=>new OriginalMode0Layer(screens[i],tiles[i],scroll[i*2],scroll[i*2+1])).ToArray();
            var shownMask=mask;var shownObjects=objects;var shownBrightness=brightness;var shownHdma=video.HdmaEnable;
            var end=frame.ObserveScanline(180);if(end.Result!=OriginalRetainedFrameResult.Completed)throw new InvalidDataException("Source frame did not complete.");
            foreach(var w in end.RegisterWrites)if(w.Address==0x2141&&w.Value!=0)sounds.Add(new{Frame=tick,Command=w.Value});
            var message=m.ReadWord(0x14E4);if(message!=previousMessage){messages.Add(new{Frame=tick,Message=message});previousMessage=message;}
            identities.Add(m.ReadByte(0x1401));identities.Add(m.ReadByte(0x1441));
            complete=m.ReadByte(0x24)==0x87&&m.ReadByte(0x716)==0;count=tick+1;
            var idleSample=waiting&&heldAt is 1 or 2 or 8 or 16 or 32 or 64 or 128 or 256 or 257 or 512;
            if(capture is not null||allFrames||confirm||tick%40==0||complete||idleSample)
            {
                var pixels=Raster(data,video,hdma,layers,shownMask,shownObjects,shownBrightness,shownHdma,raster,239);
                if(idleSample)
                {
                    var normalized=m.Bytes.ToArray();normalized[0x50]=normalized[0x52]=0;
                    idle.Add(new{Frame=tick,Message=messageAt,Held=heldAt,StreamA=m.ReadWord(0x1435),StreamB=m.ReadWord(0x1475),SubA=m.ReadByte(0x1433),SubB=m.ReadByte(0x1473),Side=m.ReadByte(0x14C2),OpcodeA=beforeA,OpcodeB=beforeB,Raster=Convert.ToHexString(SHA256.HashData(pixels)),State=Convert.ToHexString(SHA256.HashData(normalized)),Clock=m.ReadWord(0x4F),ActorClock=m.ReadWord(0x51),BackgroundX=m.ReadWord(0x33),BackgroundY=m.ReadWord(0x35)});
                }
                var name=$"training-{tick:D4}.rgba";if(writeRasters)File.WriteAllBytes(Path.Combine(output,name),pixels);captures.Add(new{Frame=tick,File=writeRasters?name:null,Sha256=Convert.ToHexString(SHA256.HashData(pixels))});
                capture?.Invoke(new(tick,m.ReadWord(0x14E4),beforeMessage,beforeLatch,m.ReadByte(0x71B),beforeA==0x5F&&beforeB is 0x15 or 0,(m.ReadByte(0x71E)<<8)|m.ReadByte(0x71F),confirm,hudRefresh,end.RegisterWrites.Where(w=>w.Address==0x2141&&w.Value!=0).Select(w=>(int)w.Value).ToArray(),pixels));
            }
            if(complete)break;
        }
        if(!complete||prompts.Count!=4||holdTicks==8&&speed==0&&initialClock==0&&count!=514)throw new InvalidDataException($"Unexpected original exercise: {count} ticks/{prompts.Count} prompts/completed{complete}.");
        var report=new{Passed=true,Frames=count,HoldTicks=holdTicks,TextSpeed=speed,InitialClock=initialClock,ImpactRequests=requests,MessageChanges=messages,SourceEchoForcedReady=true,RastersWritten=writeRasters,IdleSamples=idle,Prompts=prompts,Identities=identities.Order().ToArray(),Sounds=sounds,Captures=captures,Height=239,AllFrames=allFrames,CpuExecuted=false,AudioEngineExecuted=false,RuntimeChanged=false,PlayerFilesTouched=false,CampaignComplete=false};
        File.WriteAllText(Path.Combine(output,"source.json"),JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));Console.WriteLine(JsonSerializer.Serialize(new{report.Passed,report.Frames,PromptCount=prompts.Count,SoundCount=sounds.Count,CaptureCount=captures.Count,report.Identities,report.CpuExecuted,report.RuntimeChanged}));
    }
    internal static byte[] Raster(OriginalEffectData data,OriginalVideoMemory video,OriginalVideoRegisterWrite[] setup,OriginalMode0Layer[] layers,byte mask,byte objects,byte brightness,byte enabled,byte[] raster,int height)
    {
        void Port(int a,byte v){if(a==0x212C)mask=(byte)v;else if(a==0x2101)objects=(byte)v;else throw new NotSupportedException("Unexpected training raster port.");}
        byte Read(int address)
        {
            var bank=address>>16;var off=address&65535;
            if((bank&127)<0x40&&off<0x2000||bank==0x7E)
            {var i=off switch{0xAE=>0,0xAF=>1,0xB3=>2,0xB4=>3,0xB5=>4,_=>-1};if(i<0)throw new NotSupportedException("Unexpected training raster RAM.");return raster[i];}
            return data.ReadByte(address);
        }
        var dma=new OriginalDmaTransfers(Read,Port,_=>{});foreach(var w in setup)if(!dma.WriteRegister((ushort)w.Address,w.Value))throw new InvalidDataException("Unexpected training raster setup.");
        dma.WriteRegister(0x420C,enabled);dma.ResetHdmaFrame();dma.InitializeHdma();var cache=new Dictionary<(byte,byte),byte[]>();var pixels=new byte[256*height*4];
        for(var row=0;row<height;row++)
        {
            dma.RunHdmaLine();if(mask>31||objects>1)throw new NotSupportedException("Unexpected training raster selection.");
            if(!cache.TryGetValue((mask,objects),out var image)){image=OriginalTiledBackgroundRenderer.Render(video,layers,mask,objects,true,renderHeight:height);cache[(mask,objects)]=image;}
            image.AsSpan(row*1024,1024).CopyTo(pixels.AsSpan(row*1024,1024));
        }
        if(brightness!=15)for(var i=0;i<pixels.Length;i++)if((i&3)!=3)pixels[i]=(byte)(pixels[i]*brightness/15);
        return pixels;
    }
}

// Resolved offline display/control observations, not an executable script or player state.
public sealed record PcHumanTrainingSoundRequest(int Frame,int Command,bool ClockDependent);
public sealed record PcHumanTrainingSourceFrame(int Frame,int Message,int PreviousMessage,int PreviousLatch,int Latch,bool MotionReady,int TextProgress,bool Confirmed,bool HudRefresh,int[] Sounds,byte[] Pixels);
