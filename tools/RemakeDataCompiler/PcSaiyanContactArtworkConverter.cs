using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
public static class PcSaiyanContactArtworkConverter
{
    public static void Upgrade(string rom,string previous,string destination,string report)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial")||File.Exists(report))throw new IOException("Choose fresh contact artwork/report paths.");
        var source=new OriginalEffectData(File.ReadAllBytes(rom));
        if(source.ReadWord(0x03D4CB+73*2)!=0xDA69||source.ReadWord(0x03DAB0+73*2)!=0xDC9B||source.ReadByte(0x03DC9B)!=0xA0||source.ReadWord(0x03DC9C)!=0x129||source.ReadWord(0x05C4A2+7*2)!=0xC618||source.ReadWord(0x05C794)!=0xC806||!Enumerable.Range(0,4).Select(i=>source.ReadByte(0x05C84F+i)).SequenceEqual(new byte[]{0x22,0x05,0x0A,0x3B}))throw new InvalidDataException("Unexpected source contact/sequence17 dispatch.");
        byte[] document;using(var zip=ZipFile.OpenRead(previous))using(var s=zip.GetEntry("game.json")!.Open())using(var b=new MemoryStream()){s.CopyTo(b);document=b.ToArray();}
        var root=JsonNode.Parse(document)!.AsObject();if(root["BattleUi"]!["SaiyanContact"] is not null)throw new InvalidDataException("Contact artwork already exists.");
        var page=Resolve(source);root["BattleUi"]!["SaiyanContact"]=JsonSerializer.SerializeToNode(page);var parent=Convert.ToHexString(SHA256.HashData(document));
        foreach(var a in new[]{root["PreviousContentIdentities"]!.AsArray(),root["Opening"]!["CompatibleParentIdentities"]!.AsArray()})if(!a.Any(n=>n?.GetValue<string>()==parent))a.Add(parent);
        var before=Payloads(previous);var partial=destination+".partial";Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        try
        {
            File.Copy(previous,partial);using(var zip=ZipFile.Open(partial,ZipArchiveMode.Update)){zip.GetEntry("game.json")!.Delete();using var stream=zip.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(stream,root);}
            var after=Payloads(partial);if(before.Count!=after.Count||before.Any(k=>!after.TryGetValue(k.Key,out var v)||v!=k.Value))throw new InvalidDataException("Contact upgrade changed existing payloads.");
            using(var check=new PcContent(partial,validateImagePixels:false,deferAnimations:true))if(check.Data.BattleUi?.SaiyanContact is null)throw new InvalidDataException("Contact caption failed strict reload.");File.Move(partial,destination);
        }catch{if(File.Exists(partial))File.Delete(partial);throw;}
        File.WriteAllText(report,JsonSerializer.Serialize(new{Passed=true,Script=297,SourceScene=73,Sequence=0x17,Effects=new[]{0x22,0x05,0x0A,0x3B},ParentIdentity=parent,PreservedNonDocumentPayloads=before.Count,AllNonDocumentPayloadHashesPreserved=true,SetupTicks=page.SetupTicks,ExitTicks=page.ExitTicks,FontSteps=page.Steps.Length,RuntimeRomRequired=false,OriginalCpuExecuted=false},new JsonSerializerOptions{WriteIndented=true}));
    }
    public static PcEncounterCaptionPage Resolve(OriginalEffectData source)
    {
        var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x61,1);m.WriteByte(0x25,2);m.WriteByte(0x27,2);m.WriteByte(0xD66,0x20);m.WriteByte(0x1D0,2);m.WriteByte(0xEA2,0x20);
        new OriginalMessageWindows(source,m).Redraw();var script=new OriginalBattleVisualScript(source,m);script.InitializeFieldTable();script.Start(0x129);var runner=new PcCaptionMessageReference(source,m,null,_=>{},false);
        ushort[] Words(EffectVmMemory x)=>Enumerable.Range(0,1024).Select(i=>(ushort)x.ReadWord(0x3000+i*2)).ToArray();
        var page=new PcEncounterCaptionPage();var steps=new List<PcEncounterCaptionStep>();var setup=0;
        for(int tick=0;tick<2048;tick++)
        {
            m.WriteWord(0x4F,tick);m.WriteByte(0x47,0);m.WriteByte(0x48,0);m.WriteByte(0x800,0);m.WriteByte(0x808,0);var phase=m.ReadByte(0x71B)&15;
            if(phase==3)
            {
                page.Steps=steps.ToArray();page.SetupTicks=setup;page.Continuation=m.ReadWord(0x728);
                var close=new EffectVmMemory(m.Bytes.Span);var exit=new PcCaptionMessageReference(source,close,null,_=>{},false);close.WriteByte(0x47,128);exit.ExecuteTick();close.WriteByte(0x47,0);
                for(int wait=1;wait<=64;wait++){close.WriteByte(0x800,0);close.WriteByte(0x808,0);exit.ExecuteTick();if(close.ReadByte(0x71B)<128){page.ExitTicks=wait;return page;}}
                throw new InvalidDataException("Source contact caption exit did not finish.");
            }
            var before=Words(m);runner.ExecuteTick();
            if(phase==1){var after=Words(m);steps.Add(new(Enumerable.Range(0,1024).Where(i=>before[i]!=after[i]).Select(i=>new PcEncounterCaptionWrite(i,after[i])).ToArray(),m.ReadByte(4) is 254 or 255));}
            else if(steps.Count==0)setup++;
            if(m.ReadByte(0x72E)>=128)throw new InvalidDataException("Unexpected contact caption event.");
            if((m.ReadByte(0x71B)&15)==1&&steps.Count==0)page.Border=Words(m);
        }
        throw new InvalidDataException("Source contact caption did not reach its input gate.");
    }
    private static Dictionary<string,string> Payloads(string path){using var z=ZipFile.OpenRead(path);return z.Entries.Where(e=>e.FullName!="game.json").ToDictionary(e=>e.FullName,e=>{using var s=e.Open();return Convert.ToHexString(SHA256.HashData(s));});}
}
