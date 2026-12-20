using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
internal static class PcPlanningFieldUnderlayConverter
{
    internal static void Upgrade(string rom,string previous,string destination)
    {
        if(File.Exists(destination))throw new IOException("Preserve previous retained-field content.");
        var bytes=File.ReadAllBytes(rom);if(Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()!="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c")throw new InvalidDataException("Changed reference cartridge.");
        var source=new OriginalEffectData(bytes);using var parent=new PcContent(previous,validateImagePixels:false,deferAnimations:true);var asset=new PcPlanningFieldUnderlayData();var cells=0;
        foreach(var map in parent.Data.Maps)
        {
            var original=new OriginalFieldMap(source,checked((byte)map.Id),map.Interior);var words=new ushort[map.Tiles.Max()+1];var known=new bool[words.Length];
            for(var y=0;y<map.Height/8;y++)for(var x=0;x<map.Width/8;x++)
            {
                var index=map.Tiles[y*(map.Width/8)+x];var word=original.Sample(x*8,y*8)!.Value.Tile;
                if(known[index]&&words[index]!=word)throw new InvalidDataException("Changed field atlas identity.");known[index]=true;words[index]=word;cells++;
            }
            asset.AtlasWords.Add(map.Id,words);
        }
        asset.FieldGraphics=new[]{false,true}.Select(alternate=>new OriginalFieldGraphics(source,alternate).Vram.Slice(0x6000,0x8000).ToArray()).ToArray();
        var memory=new EffectVmMemory(new byte[0x20000]);var loader=new OriginalGraphicsResourceLoader(source,memory);
        asset.BattleGraphics=new[]{0x0983FA,0x0CF233}.Select(address=>{loader.LoadPlanar(address,0x9000);return memory.Bytes.Slice(0x9000,memory.ReadWord(0x89)).ToArray();}).ToArray();
        asset.MapPrefixBytes=Enumerable.Range(0,7).Select(index=>{var background=source.ReadWord(0x02E47B+index*2);var entry=0x02E489+(background>>8)*3;loader.LoadRaw(source.ReadWord(entry)|source.ReadByte(entry+2)<<16);return memory.ReadWord(0x89);}).ToArray();
        using var old=ZipFile.OpenRead(previous);using var input=old.GetEntry("game.json")!.Open();var game=JsonNode.Parse(input)!.AsObject();
        if(game["BattleUi"]!["PlanningBackgrounds"]!["RetainedField"] is not null)throw new InvalidDataException("Retained field artwork is already installed.");
        game["BattleUi"]!["PlanningBackgrounds"]!["RetainedField"]=JsonSerializer.SerializeToNode(asset);
        foreach(var list in new[]{game["PreviousContentIdentities"]!.AsArray(),game["Opening"]!["CompatibleParentIdentities"]!.AsArray()})if(!list.Any(v=>v!.GetValue<string>()==parent.Identity))list.Add(parent.Identity);
        File.Copy(previous,destination);using(var zip=ZipFile.Open(destination,ZipArchiveMode.Update)){zip.GetEntry("game.json")!.Delete();using var output=zip.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(output,game);}
        using var check=new PcContent(destination,validateImagePixels:false,deferAnimations:true);
        File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{Passed=true,ContentIdentity=check.Identity,ParentIdentity=parent.Identity,SourceMapCells=cells,SourceMaps=asset.AtlasWords.Count,RuntimeRomOrCore=false,OriginalCpuExecuted=false}));Console.WriteLine("Converted typed field tile words and retained battle underlay artwork.");
    }
    internal static void AddGuardTail(string previous,string prepared,string destination)
    {
        if(File.Exists(destination))throw new IOException("Preserve previous cinematic tail content.");
        using var proof=JsonDocument.Parse(File.ReadAllBytes(prepared));ushort? tile=null;
        foreach(var sample in proof.RootElement.GetProperty("Samples").EnumerateArray())
        {
            var bytes=File.ReadAllBytes(sample.GetProperty("Path").GetString()!);
            if(!Convert.ToHexString(SHA256.HashData(bytes)).Equals(sample.GetProperty("Sha256").GetString(),StringComparison.OrdinalIgnoreCase)||bytes.Length!=65536)throw new InvalidDataException("Changed guard background sample.");
            for(var at=0xC580;at<0xC800;at+=2){var word=(ushort)(bytes[at]|bytes[at+1]<<8);if(tile is{} old&&old!=word)throw new InvalidDataException("Guard transformation tail is not a uniform tile fill.");tile=word;}
        }
        if(tile is null)throw new InvalidDataException("Missing guard background samples.");
        using var parent=new PcContent(previous,validateImagePixels:false,deferAnimations:true);using var oldArchive=ZipFile.OpenRead(previous);using var input=oldArchive.GetEntry("game.json")!.Open();var game=JsonNode.Parse(input)!.AsObject();
        game["BattleUi"]!["PlanningBackgrounds"]!["RetainedField"]!["GuardTransformationTile"]=JsonValue.Create(tile.Value);
        foreach(var list in new[]{game["PreviousContentIdentities"]!.AsArray(),game["Opening"]!["CompatibleParentIdentities"]!.AsArray()})if(!list.Any(v=>v!.GetValue<string>()==parent.Identity))list.Add(parent.Identity);
        File.Copy(previous,destination);using(var zip=ZipFile.Open(destination,ZipArchiveMode.Update)){zip.GetEntry("game.json")!.Delete();using var output=zip.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(output,game);}
        using var check=new PcContent(destination,validateImagePixels:false,deferAnimations:true);
        File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{Passed=true,ContentIdentity=check.Identity,ParentIdentity=parent.Identity,ConvertedTile=tile,RuntimeSnapshots=false,HardcodedPixelMasks=false}));Console.WriteLine("Converted the transformation's retained uniform background tile.");
    }

}
