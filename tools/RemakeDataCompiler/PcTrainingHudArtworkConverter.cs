using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
namespace DbzLotss.RemakeDataCompiler;
public static class PcTrainingHudArtworkConverter
{
    public static void Upgrade(string rom,string previous,string destination)
    {
        if(File.Exists(destination))throw new IOException("Choose fresh training HUD content.");
        byte[] before;using(var z=ZipFile.OpenRead(previous)){using var s=z.GetEntry("game.json")!.Open();using var m=new MemoryStream();s.CopyTo(m);before=m.ToArray();}
        var game=JsonNode.Parse(before)!.AsObject();var source=File.ReadAllBytes(rom);var planet=PcBattleUiConverter.TrainingPlanetPortrait(source);
        game["BattleUi"]!["RightPortraits"]!["85"]=JsonSerializer.SerializeToNode(planet);
        var parent=Convert.ToHexString(SHA256.HashData(before));var parents=game["PreviousContentIdentities"]!.AsArray();if(!parents.Any(p=>p!.GetValue<string>()==parent))parents.Add(parent);
        var compatible=game["Opening"]!["CompatibleParentIdentities"]!.AsArray();if(!compatible.Any(p=>p!.GetValue<string>()==parent))compatible.Add(parent);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);File.Copy(previous,destination);
        using(var z=ZipFile.Open(destination,ZipArchiveMode.Update)){z.GetEntry("game.json")!.Delete();using var s=z.CreateEntry("game.json",CompressionLevel.Fastest).Open();JsonSerializer.Serialize(s,game);}
        File.WriteAllText(destination+".training-hud.json",JsonSerializer.Serialize(new{Passed=true,ParentIdentity=parent,AddedRightPortrait=85,SourceSprite=planet,RuntimeRequiresRom=false,OtherArchiveEntriesRetained=true},new JsonSerializerOptions{WriteIndented=true}));
    }
}
