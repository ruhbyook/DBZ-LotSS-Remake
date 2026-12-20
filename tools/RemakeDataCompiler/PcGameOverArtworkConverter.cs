using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

public static class PcGameOverArtworkConverter
{
    public static object Upgrade(string rom,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Choose a fresh GameOver artwork destination.");
        using var parent=new PcContent(previous,validateImagePixels:false,deferAnimations:true);
        if(parent.Data.GameOver is not null)throw new InvalidDataException("Original GameOver assets already exist.");
        using var zip=ZipFile.OpenRead(previous);using var document=zip.GetEntry("game.json")!.Open();var root=JsonNode.Parse(document)!.AsObject();
        var payloads=zip.Entries.Where(e=>e.FullName!="game.json").ToDictionary(e=>e.FullName,e=>{using var input=e.Open();return Hash(input);});
        var added=new Dictionary<string,byte[]>();var frames=new PcGameOverFrame[6][];
        for(var selector=0;selector<6;selector++)
        {
            var decoded=PcGameOverLayerDecoder.Decode(rom,selector);frames[selector]=new PcGameOverFrame[44];
            for(var frame=0;frame<44;frame++)
            {var entry=$"gameover/v1/{selector}/{frame:D2}.rgba";var bytes=decoded.Letters[frame];added.Add(entry,bytes);frames[selector][frame]=new(entry,Hash(bytes));}
        }
        var source=new OriginalEffectData(File.ReadAllBytes(rom));var collector=new Collector(source);var checks=0;var gates=0;
        foreach(byte speed in new byte[]{0,1,2,3,4})foreach(var page in new[]{0,1})
        {
            var memory=PcSession.StartGameOverWarning(collector,speed,page);var original=PcSession.StartGameOverWarning(new Collector(source),speed,page);
            var actual=new EffectBattleMessages(collector,memory,sound:_=>{});var reference=new OriginalBattleMessages(source,original);var completed=false;
            for(var tick=0;tick<2048;tick++)
            {
                byte confirm=actual.PendingGate is null?(byte)0:(byte)128;if(confirm!=0)gates++;
                foreach(var m in new[]{memory,original}){m.WriteWord(0x4F,tick);m.WriteWord(0x51,tick);m.WriteByte(0x47,confirm);m.WriteByte(0x48,0);}
                actual.ExecuteTick();reference.ExecuteTick();
                if(!memory.Bytes.Span.Slice(0x3000,2048).SequenceEqual(original.Bytes.Span.Slice(0x3000,2048))||memory.ReadByte(0x71B)!=original.ReadByte(0x71B))
                    throw new InvalidDataException("Source Namekian loss warning changed.");
                checks+=2;if(!actual.Active){completed=true;break;}
            }
            if(!completed)throw new InvalidDataException("Source loss warning did not complete.");
        }
        var art=new PcGameOverArtwork(frames,collector.Export()){PreludeQualified=false};
        root["GameOver"]=JsonSerializer.SerializeToNode(art);
        foreach(var list in new[]{root["PreviousContentIdentities"]!.AsArray(),root["Opening"]!["CompatibleParentIdentities"]!.AsArray()})
            if(!list.Any(v=>v!.GetValue<string>()==parent.Identity))list.Add(parent.Identity);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);File.Copy(previous,destination+".partial");
        using(var update=ZipFile.Open(destination+".partial",ZipArchiveMode.Update))
        {
            update.GetEntry("game.json")!.Delete();using(var stream=update.CreateEntry("game.json",CompressionLevel.Fastest).Open())JsonSerializer.Serialize(stream,root);
            foreach(var pair in added){using var stream=update.CreateEntry(pair.Key,CompressionLevel.Fastest).Open();stream.Write(pair.Value);}
        }
        using(var check=ZipFile.OpenRead(destination+".partial"))foreach(var pair in payloads)
        {using var stream=check.GetEntry(pair.Key)!.Open();if(Hash(stream)!=pair.Value)throw new InvalidDataException("Retained GameOver parent payload changed.");}
        using(var check=new PcContent(destination+".partial",validateImagePixels:false,deferAnimations:true))
            foreach(var selector in Enumerable.Range(0,6))foreach(var frame in Enumerable.Range(0,44))_=check.GameOverPixels(selector,frame);
        File.Move(destination+".partial",destination);
        var report=new{Passed=true,SourceChecks=checks,SourceWarningGates=gates,WarningMessages=new[]{0x107,0x108},Frames=264,Selectors=6,ParentIdentity=parent.Identity,
            PreservedPayloads=payloads.Count,AllOldPayloadHashesPreserved=true,PartialGameOverIncrement=true,PreludeQualified=false,MissingPreludeFrames=641,
            FullFrameOriginalComparisonClaimed=false,OriginalCpuExecuted=false,RuntimeRequiresRom=false};
        File.WriteAllText(destination+".gameover.json",JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));return report;
    }
    private static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
    private static string Hash(Stream stream)=>Convert.ToHexString(SHA256.HashData(stream));
    private sealed class Collector(OriginalEffectData source):IEffectGraphicsData
    {
        private readonly SortedDictionary<int,byte> bytes=[];
        public byte ReadByte(int address){var value=source.ReadByte(address);bytes[EffectGraphicsData.Normalize(address)]=value;return value;}
        public int ReadWord(int address)=>ReadByte(address)|ReadByte(address+1)<<8;
        public int ImpactResourcePointer(byte tier)=>throw new NotSupportedException("Warning has no impact resource.");
        public EffectGraphicsResource[] Export()
        {
            var result=new List<EffectGraphicsResource>();var start=-1;var block=new List<byte>();
            foreach(var pair in bytes)
            {if(pair.Key!=start+block.Count){if(block.Count>0)result.Add(new(start,EffectGraphicsResourceKind.LookupTable,block.ToArray()));start=pair.Key;block.Clear();}block.Add(pair.Value);}
            if(block.Count>0)result.Add(new(start,EffectGraphicsResourceKind.LookupTable,block.ToArray()));return result.ToArray();
        }
    }
}
