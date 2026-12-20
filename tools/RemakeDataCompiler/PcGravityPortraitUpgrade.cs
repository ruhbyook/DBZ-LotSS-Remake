using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
namespace DbzLotss.RemakeDataCompiler;

public static class PcGravityPortraitUpgrade
{
    public static void Run(string rom,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Choose fresh gravity portrait content.");
        byte[] before;
        using(var z=ZipFile.OpenRead(previous)){using var s=z.GetEntry("game.json")!.Open();using var m=new MemoryStream();s.CopyTo(m);before=m.ToArray();}
        var game=JsonNode.Parse(before)!;var portrait=PcBattleUiConverter.TrainingShipPortrait(File.ReadAllBytes(rom));
        if(!portrait.Pixels.Where((_,i)=>i%4==3).Any(a=>a!=0))throw new InvalidDataException("Source spaceship portrait is empty.");
        game["BattleUi"]!["RightPortraits"]!["150"]=JsonSerializer.SerializeToNode(portrait);
        var parent=Convert.ToHexString(SHA256.HashData(before));
        foreach(var list in new[]{game["PreviousContentIdentities"]!.AsArray(),game["Opening"]!["CompatibleParentIdentities"]!.AsArray()})
            if(!list.Any(n=>n!.GetValue<string>()==parent))list.Add(parent);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);File.Copy(previous,destination+".partial");
        using(var z=ZipFile.Open(destination+".partial",ZipArchiveMode.Update)){z.GetEntry("game.json")!.Delete();using var s=z.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(s,game);}
        File.Move(destination+".partial",destination);
        File.WriteAllText(destination+".gravity-portrait.json",JsonSerializer.Serialize(new{Passed=true,ParentIdentity=parent,AddedRightPortrait=150,portrait.Width,portrait.Height,portrait.OriginX,portrait.OriginY,PixelSha256=Convert.ToHexString(SHA256.HashData(portrait.Pixels)),RuntimeRequiresRom=false},new JsonSerializerOptions{WriteIndented=true}));
    }
}
