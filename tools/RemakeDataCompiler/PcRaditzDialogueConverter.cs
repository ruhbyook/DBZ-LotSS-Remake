using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

public static class PcRaditzDialogueConverter
{
    public static object Upgrade(string rom,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Choose a fresh Raditz dialogue destination.");
        var source=new OriginalEffectData(File.ReadAllBytes(rom));var collector=new Collector(source);
        if(source.ReadWord(0x06D10B)!=0xD1F0||source.ReadWord(0x0780C0)!=0x85F0||source.ReadWord(0x078150)!=0x8808||
            source.ReadWord(0x01A535)!=0xABDD||source.ReadWord(0x02E0F2+0x20*4)!=0x0814||source.ReadWord(0x02E0F4+0x20*4)!=0x058C)
            throw new InvalidDataException("Original Raditz entry/message pins changed.");
        // Speed3 has its own threshold byte even though the two source runs
        // below bracket default2 and slow4. Retain the whole tiny source row.
        for(var address=0x01CD07;address<=0x01CD0C;address++)_=collector.ReadByte(address);
        var frames=0;var checks=0;var gates=0;var receipts=new List<object>();
        foreach(var script in new[]{0x60,0xA8,0x61,0x62})foreach(byte speed in new byte[]{2,4})
        {
            var actual=PcRaditzDialogueState.Start(collector,script,speed);var expected=ReferenceStart(source,script,speed);int? portrait=null;var done=false;var pages=0;
            for(var tick=1;tick<=8192;tick++)
            {
                var gate=new EffectBattleMessages(collector,actual).PendingGate;byte a=0;
                if(gate?.Kind is EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation){a=128;gates++;pages++;}
                PcRaditzDialogueState.Execute(collector,actual,script,tick,a,0,ref portrait);
                Drain(expected);expected.WriteWord(0x4F,tick);expected.WriteWord(0x51,tick);
                if(expected.ReadByte(0xD75)>=128){new OriginalUiPortraits(source,expected).RefreshRequested();Drain(expected);}
                expected.WriteByte(0x47,a);expected.WriteByte(0x48,0);
                new OriginalBattleMessages(source,expected,null,_=>{},true).ExecuteTick();Drain(expected);
                if(!actual.Bytes.Span.Slice(0x3000,2048).SequenceEqual(expected.Bytes.Span.Slice(0x3000,2048))||actual.ReadByte(0x71B)!=expected.ReadByte(0x71B)||
                    actual.ReadWord(0x72A)!=expected.ReadWord(0x72A)||!actual.Bytes.Span.Slice(0xD00,4).SequenceEqual(expected.Bytes.Span.Slice(0xD00,4)))
                    throw new InvalidDataException($"Native Raditz caption differs from source script{script:X2}/speed{speed}/tick{tick}.");
                checks+=4;frames++;
                if(actual.ReadByte(0x71B)<128){done=true;break;}
            }
            if(!done)throw new InvalidDataException("Original Raditz caption did not complete.");
            receipts.Add(new{Script=script,Speed=speed,Pages=pages,Event=script is 0x60 or 0xA8?18:15,Passed=true});
        }
        // Source palette/OAM portrait service, converted once to a small sprite.
        // Include child131 for the later source62 page; ordinary actor-only
        // portrait dictionaries do not contain this UI identity.
        var portraits=new[]{0,1,2,131}.ToDictionary(id=>id,id=>Portrait(source,id));
        var art=new PcRaditzDialogueArtwork(collector.Export(),portraits);PcRaditzDialogueArtwork.Validate(art);
        // Resource-only execution catches missing reads before packaging.
        foreach(var script in new[]{0x60,0xA8,0x61,0x62})foreach(byte speed in new byte[]{0,1,2,3,4})
        {
            var data=new EffectGraphicsData(art.Resources);var m=PcRaditzDialogueState.Start(data,script,speed);int? portrait=null;var done=false;
            for(var tick=1;tick<=8192;tick++)
            {
                var gate=new EffectBattleMessages(data,m).PendingGate;
                PcRaditzDialogueState.Execute(data,m,script,tick,gate?.Kind is EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation?(byte)128:(byte)0,0,ref portrait);
                if(m.ReadByte(0x71B)<128){done=true;break;}
            }
            if(!done)throw new InvalidDataException("Packaged Raditz caption failed its source completion.");
        }
        using var parent=new PcContent(previous,validateImagePixels:false,deferAnimations:true);
        if(parent.Data.BattleUi?.RaditzDialogue is not null)throw new InvalidDataException("Raditz dialogue already exists.");
        using var zip=ZipFile.OpenRead(previous);using var input=zip.GetEntry("game.json")!.Open();var document=JsonNode.Parse(input)!.AsObject();
        var retained=zip.Entries.Where(e=>e.FullName!="game.json").ToDictionary(e=>e.FullName,e=>{using var stream=e.Open();return Hash(stream);});
        document["BattleUi"]!["RaditzDialogue"]=JsonSerializer.SerializeToNode(art);
        foreach(var list in new[]{document["PreviousContentIdentities"]!.AsArray(),document["Opening"]!["CompatibleParentIdentities"]!.AsArray()})
            if(!list.Any(v=>v!.GetValue<string>()==parent.Identity))list.Add(parent.Identity);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);File.Copy(previous,destination+".partial");
        using(var update=ZipFile.Open(destination+".partial",ZipArchiveMode.Update))
        {update.GetEntry("game.json")!.Delete();using var output=update.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(output,document);}
        using(var check=ZipFile.OpenRead(destination+".partial"))foreach(var pair in retained)
        {using var stream=check.GetEntry(pair.Key)!.Open();if(Hash(stream)!=pair.Value)throw new InvalidDataException("Retained parent media changed.");}
        using(var check=new PcContent(destination+".partial",validateImagePixels:false,deferAnimations:true))PcRaditzDialogueArtwork.Validate(check.Data.BattleUi!.RaditzDialogue);
        File.Move(destination+".partial",destination);
        var report=new{Passed=true,SourceChecks=checks,SourceFrames=frames,SourceGates=gates,Scripts=new[]{0x60,0xA8,0x61,0x62},SourcePortraits=new[]{0,1,2,131},
            SourceWindow=0x20,Receipts=receipts,ParentIdentity=parent.Identity,PreservedPayloads=retained.Count,AllOldPayloadHashesPreserved=true,NewMediaPayloads=0,
            RuntimeRequiresRom=false,OriginalCpuExecuted=false,ResourceReplayPaths=20,SourceComparisonPaths=8,ConnectedHostQualified=false};
        File.WriteAllText(destination+".raditz-dialogue.json",JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));return report;
    }
    private static EffectVmMemory ReferenceStart(OriginalEffectData source,int script,byte speed)
    {
        var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x61,1);m.WriteByte(0x25,2);m.WriteByte(0x27,2);m.WriteByte(0xD66,0x20);m.WriteByte(0x1D0,speed);m.WriteByte(0xD86,128);
        new OriginalMessageWindows(source,m){RetainNativeScratch=true}.PrepareDialogue();new OriginalMessageWindows(source,m){RetainNativeScratch=true}.Redraw();
        var messages=new OriginalBattleVisualScript(source,m);messages.InitializeFieldTable();messages.Start(script);return m;
    }
    private static PcBattleUiSprite Portrait(OriginalEffectData source,int identity)
    {
        var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0xD75,0xA0);m.WriteWord(0xD7A,0x200);m.WriteByte(0xD00,0xA0);m.WriteByte(0xD01,identity);
        m.WriteWord(0xD02,0x20C8);m.WriteByte(0xD86,128);var ui=new OriginalUiPortraits(source,m);ui.RefreshRequested();var vram=new byte[65536];
        foreach(var queue in new[]{0x800,0x808})m.Bytes.Slice(m.ReadWord(queue+3),m.ReadWord(queue+6)).CopyTo(vram.AsMemory(m.ReadWord(queue+1)*2));
        var count=ui.AppendObjects();for(var i=count*4;i<512;i+=4)m.WriteByte(0x401+i,240);
        var pixels=OriginalSpriteLayerRenderer.Render(new(vram,m.Bytes.Slice(0x200,512).ToArray(),m.Bytes.Slice(0x400,544).ToArray()),objectSelection:0);
        var opaque=Enumerable.Range(0,256*224).Where(i=>pixels[i*4+3]!=0).ToArray();if(opaque.Length==0)throw new InvalidDataException("Original Raditz portrait is empty.");
        var left=opaque.Min(i=>i%256);var top=opaque.Min(i=>i/256);var width=opaque.Max(i=>i%256)-left+1;var height=opaque.Max(i=>i/256)-top+1;var sprite=new byte[width*height*4];
        for(var y=0;y<height;y++)pixels.AsSpan(((top+y)*256+left)*4,width*4).CopyTo(sprite.AsSpan(y*width*4));
        return new(width,height,left-32,top-199,sprite);
    }
    private static void Drain(EffectVmMemory m){for(var at=0x800;at<0xB00;at+=8)m.WriteByte(at,0);}
    private static string Hash(Stream stream)=>Convert.ToHexString(SHA256.HashData(stream));
    private sealed class Collector(OriginalEffectData source):IEffectGraphicsData
    {
        private readonly SortedDictionary<int,byte> bytes=[];
        public byte ReadByte(int address){var value=source.ReadByte(address);bytes[EffectGraphicsData.Normalize(address)]=value;return value;}
        public int ReadWord(int address)=>ReadByte(address)|ReadByte(address+1)<<8;
        public int ImpactResourcePointer(byte tier)=>throw new NotSupportedException("Dialogue has no impact resource.");
        public EffectGraphicsResource[] Export()
        {
            var result=new List<EffectGraphicsResource>();var start=-1;var block=new List<byte>();
            foreach(var pair in bytes){if(pair.Key!=start+block.Count){if(block.Count>0)result.Add(new(start,EffectGraphicsResourceKind.LookupTable,block.ToArray()));start=pair.Key;block.Clear();}block.Add(pair.Value);}
            if(block.Count>0)result.Add(new(start,EffectGraphicsResourceKind.LookupTable,block.ToArray()));return result.ToArray();
        }
    }
}
