using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
public static class PcSearchEffectConverter
{
    public static void Upgrade(string rom,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Choose fresh Search effect content.");Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using var parent=new PcContent(previous,50);using var zip=ZipFile.OpenRead(previous);using var input=zip.GetEntry("game.json")!.Open();var game=JsonSerializer.Deserialize<PcGameData>(input)!;
        var source=new OriginalEffectData(File.ReadAllBytes(rom));var art=new PcFieldArtConverter(source);var added=new Dictionary<string,byte[]>();var preserved=game.Images.Count;
        game.Search!.ExplosionImages=new string[8];
        for(var family=0;family<2;family++)
        {
            var group=family==0?6:12;var resources=art.Resources(family,group,false);var table=0x020000|source.ReadWord(0x02806C+53*2);
            for(var pose=0;pose<4;pose++)
            {
                var frame=art.Layout(0x020000|source.ReadWord(table+pose*2),resources.Vram,resources.Palette,1);
                var id=$"field/search-explosion/{family}/{pose}";var entry=$"search-effects/{family}-{pose}.rgba";added.Add(entry,frame.Pixels);
                game.Images.Add(new(id,entry,frame.Width,frame.Height,frame.X,frame.Y,Convert.ToHexString(SHA256.HashData(frame.Pixels)),frame.Priority));game.Search.ExplosionImages[family*4+pose]=id;
            }
        }
        game.Format="lotss-pc-content-51";game.PreviousContentIdentities=game.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray();game.Opening!.CompatibleParentIdentities=game.Opening.CompatibleParentIdentities.Append(parent.Identity).Distinct().ToArray();
        using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {
            foreach(var image in game.Images){using var target=output.CreateEntry(image.Entry,CompressionLevel.Fastest).Open();target.Write(added.TryGetValue(image.Entry,out var pixels)?pixels:parent.Pixels(image.Id));}
            using var targetJson=output.CreateEntry("game.json",CompressionLevel.Fastest).Open();targetJson.Write(JsonSerializer.SerializeToUtf8Bytes(game));
        }
        using(var checkedContent=new PcContent(destination+".partial"))Console.WriteLine($"Validated {preserved} preserved images andeight native explosion images.");File.Move(destination+".partial",destination);
        File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{Passed=true,game.Format,PreservedImages=preserved,NewImages=added.Count,OriginalCpuExecuted=false,AudioEngineExecuted=false,RuntimeRequiresRom=false,ParentSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(previous))),OutputSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(destination)))},new JsonSerializerOptions{WriteIndented=true}));
    }
}
