using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

// Bounded offline extraction: only three tiny native flash resources and the
// source hand window17. Existing font, graphics, music and movies are retained.
public static class PcHandChangeArtworkConverter
{
    public static void Upgrade(string rom,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Choose a fresh hand-item package.");
        byte[] before;
        using(var archive=ZipFile.OpenRead(previous))using(var input=archive.GetEntry("game.json")!.Open())using(var buffer=new MemoryStream()){input.CopyTo(buffer);before=buffer.ToArray();}
        var root=JsonNode.Parse(before)!.AsObject();var ui=root["BattleUi"]!.Deserialize<PcBattleUiData>()!;
        var field=root["FieldMenuArtwork"]!.Deserialize<PcFieldMenuArtwork>()!;
        var source=new OriginalEffectData(File.ReadAllBytes(rom));var checkedWords=0;
        foreach(var id in new[]{0x29,0x3E,0x3F,0x40})
        {
            var memory=new EffectVmMemory(new byte[0x20000]);var pointer=0x020000|source.ReadWord(0x02DA16+id*2);
            var columns=source.ReadByte(pointer)+1;var rows=source.ReadByte(pointer+1)+1;
            if(columns is<1 or>32||rows is<1 or>32)throw new InvalidDataException("Invalid source hand tile dimensions.");
            OriginalHudResource.Draw(source,memory,id,0,null);
            var words=Enumerable.Range(0,rows).SelectMany(y=>Enumerable.Range(0,columns).Select(x=>(ushort)memory.ReadWord(0x3000+y*64+x*2))).ToArray();
            var key=0xFF00|id;var resolved=new PcBattleUiTiles(columns,rows,words);
            if(ui.Resources.TryGetValue(key,out var old)&&JsonSerializer.Serialize(old)!=JsonSerializer.Serialize(resolved))throw new InvalidDataException("Existing native hand resource differs.");
            foreach(var word in words)if((word&1023)*16+15>=ui.Font.Length)throw new InvalidDataException("Hand resource is outside retained font.");
            ui.Resources[key]=resolved;checkedWords+=words.Length;
        }
        var dimensions=source.ReadWord(0x02E0F2+0x17*4);
        field.Windows[0x17]=new(source.ReadWord(0x02E0F4+0x17*4),dimensions&255,dimensions>>8,source.ReadWord(0x02E233+0x17*3));
        root["BattleUi"]=JsonSerializer.SerializeToNode(ui);root["FieldMenuArtwork"]=JsonSerializer.SerializeToNode(field);
        var parent=Convert.ToHexString(SHA256.HashData(before));
        var parents=root["PreviousContentIdentities"]?.AsArray()??new JsonArray();root["PreviousContentIdentities"]??=parents;
        if(!parents.Any(v=>v!.GetValue<string>()==parent))parents.Add(parent);
        if(root["Opening"] is{} opening)
        {var compatible=opening["CompatibleParentIdentities"]?.AsArray()??new JsonArray();opening["CompatibleParentIdentities"]??=compatible;if(!compatible.Any(v=>v!.GetValue<string>()==parent))compatible.Add(parent);}
        var partial=destination+".partial";Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);File.Copy(previous,partial);
        try
        {
            using(var archive=ZipFile.Open(partial,ZipArchiveMode.Update))
            {archive.GetEntry("game.json")!.Delete();using var output=archive.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(output,root);}
            using(var content=new PcContent(partial,validateImagePixels:false,deferAnimations:true))
                if(!PcFieldMenuRenderer.HandChangeAvailable(PcSession.New(content,skipOpening:true)))throw new InvalidDataException("Native hand artwork failed round trip.");
            File.Move(partial,destination);
        }
        catch{if(File.Exists(partial))File.Delete(partial);throw;}
        File.WriteAllText(destination+".hand-items.json",JsonSerializer.Serialize(new{Passed=true,ParentIdentity=parent,SourceSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(rom))),CheckedWords=checkedWords,SourceWindow=0x17,AddedResources=new[]{0xFF3E,0xFF3F,0xFF40},ExistingNonJsonPayloadsRetained=true,NoSourceCpuExecuted=true,NoRuntimeRomRequired=true},new JsonSerializerOptions{WriteIndented=true}));
    }
}
