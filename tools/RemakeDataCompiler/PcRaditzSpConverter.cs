using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcRaditzSpConverter
{
    public static object Upgrade(string rom,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial")||File.Exists(destination+".raditz-sp.json"))
            throw new IOException("Choose a fresh SP artwork destination.");
        var source=new OriginalEffectData(File.ReadAllBytes(rom));var collector=new Collector(source);
        var windows=new Dictionary<int,PcBattleUiWindow>();
        foreach(var id in new[]{0x38,0x39})
        {
            var dimensions=collector.ReadWord(0x02E0F2+id*4);
            windows.Add(id,new(collector.ReadWord(0x02E0F4+id*4),dimensions&255,dimensions>>8,collector.ReadWord(0x02E233+id*3)));
        }
        var frames=0;var checks=0;var gates=0;
        foreach(byte speed in new byte[]{0,1,2,3,4})foreach(var cancel in new[]{false,true})foreach(var fast in new[]{false,true})
        {
            var actual=PcRaditzSpCaption.Start(collector,speed);
            var expected=PcRaditzSpCaption.Start(new Collector(source),speed);
            var native=new EffectBattleMessages(collector,actual,sound:_=>{});
            var oracle=new OriginalBattleMessages(source,expected);var waits=0;var finished=false;
            for(var frame=0;frame<512;frame++)
            {
                var gate=native.PendingGate;
                if(gate is not null&&gate.Kind!=EffectCaptionGateKind.Confirmation)
                    throw new InvalidDataException($"Unexpected source SP gate {gate.Kind}.");
                byte a=0,b=0;
                if(gate is not null&&++waits>2){if(cancel)b=128;else a=128;gates++;}
                else if(fast&&frame==10)a=128;
                foreach(var memory in new[]{actual,expected})
                {memory.WriteWord(0x4F,frame);memory.WriteWord(0x51,frame);memory.WriteByte(0x47,a);memory.WriteByte(0x48,b);}
                native.ExecuteTick();oracle.ExecuteTick();frames++;
                if(!actual.Bytes.Span.Slice(0x3000,2048).SequenceEqual(expected.Bytes.Span.Slice(0x3000,2048))||
                    actual.ReadByte(0x71B)!=expected.ReadByte(0x71B)||actual.ReadWord(0x72A)!=expected.ReadWord(0x72A))
                    throw new InvalidDataException($"SP original caption differs at speed{speed}/B{cancel}/fast{fast}/frame{frame}.");
                checks+=3;
                if(!native.Active){finished=true;break;}
            }
            if(!finished)throw new InvalidDataException("Original SP message never completed.");
        }
        var artwork=new PcRaditzSpArtwork(windows,collector.Export());
        // Exercise the shipped resource-only owner, including frozen gate clocks.
        foreach(byte speed in new byte[]{0,1,2,3,4})
        {
            var state=new PcRaditzSpCaption(0,speed,[]);var complete=false;
            for(var tick=0;tick<512;tick++)
            {
                state.Validate(artwork);_=state.Tiles(artwork,(ushort)tick);
                if(state.Complete(artwork)){complete=true;break;}
                var next=state.Advance(artwork);
                state=next==state?state.Advance(artwork,128):next;
            }
            if(!complete)throw new InvalidDataException("Packaged SP caption failed its bounded completion.");
        }
        using var archive=ZipFile.OpenRead(previous);using var input=archive.GetEntry("game.json")!.Open();
        var document=JsonNode.Parse(input)!.AsObject();
        if(document["BattleUi"]!["RaditzSupport"] is not null)throw new InvalidDataException("SP artwork is already present.");
        using var parent=new PcContent(previous,validateImagePixels:false,deferAnimations:true);
        document["BattleUi"]!["RaditzSupport"]=JsonSerializer.SerializeToNode(artwork);
        foreach(var list in new[]{document["PreviousContentIdentities"]!.AsArray(),document["Opening"]!["CompatibleParentIdentities"]!.AsArray()})
            if(!list.Any(value=>value!.GetValue<string>()==parent.Identity))list.Add(parent.Identity);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);File.Copy(previous,destination+".partial");
        using(var updated=ZipFile.Open(destination+".partial",ZipArchiveMode.Update))
        {updated.GetEntry("game.json")!.Delete();using var output=updated.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(output,document);}
        using(var loaded=new PcContent(destination+".partial",validateImagePixels:false,deferAnimations:true))
            if(loaded.Data.BattleUi!.RaditzSupport is null)throw new InvalidDataException("SP resource roundtrip failed.");
        File.Move(destination+".partial",destination);
        var report=new{Passed=true,SourceFrames=frames,SourceChecks=checks,SourceConfirmationBranches=gates,Resources=artwork.Resources.Length,
            ResourceBytes=artwork.Resources.Sum(resource=>resource.Data.Length),ParentIdentity=parent.Identity,ExistingPayloadsCopied=true,
            CpuExecuted=false,NewImages=0,NewAudio=0,RuntimeRequiresRom=false};
        File.WriteAllText(destination+".raditz-sp.json",JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));return report;
    }
    private sealed class Collector(OriginalEffectData source):IEffectGraphicsData
    {
        private readonly SortedDictionary<int,byte> bytes=[];
        public byte ReadByte(int address){var value=source.ReadByte(address);bytes[EffectGraphicsData.Normalize(address)]=value;return value;}
        public int ReadWord(int address)=>ReadByte(address)|ReadByte(address+1)<<8;
        public int ImpactResourcePointer(byte tier)
        {var at=0x05E0B1+ReadByte(0x1D92B2+tier)*3;return ReadWord(at)|ReadByte(at+2)<<16;}
        public EffectGraphicsResource[] Export()
        {
            var result=new List<EffectGraphicsResource>();var start=-1;var current=new List<byte>();
            foreach(var pair in bytes)
            {if(pair.Key!=start+current.Count){if(current.Count>0)result.Add(new(start,EffectGraphicsResourceKind.LookupTable,current.ToArray()));start=pair.Key;current.Clear();}current.Add(pair.Value);}
            if(current.Count>0)result.Add(new(start,EffectGraphicsResourceKind.LookupTable,current.ToArray()));return result.ToArray();
        }
    }
}
