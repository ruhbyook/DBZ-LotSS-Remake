using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
internal static class PcNamekCaveRoutesConverter
{
    internal static readonly int[] Maps=[8,11,12,13,15,19,26,27,35,36,37,38,39,40,41];
    internal static void Upgrade(string reference,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Preserve existing content.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using var parent=new PcContent(previous,intermediateFormat:26);using var old=ZipFile.OpenRead(previous);using var json=old.GetEntry("game.json")!.Open();
        var game=JsonSerializer.Deserialize<PcGameData>(json)!;if(old.Entries.Count!=game.Images.Count+1)throw new InvalidDataException("Unexpected parent entries.");
        var source=new OriginalEffectData(File.ReadAllBytes(reference));var rows=0;
        foreach(var map in Maps)
        {
            // Use the final physical map list. The complete initializer
            // rebuilds it after alias selection;unlocked1B has its own
            // FBD9 south destination312/2728,not locked0D304/2728.
            var list=0x060000|source.ReadWord(0x06FA2D+map*2);var warps=new List<PcWarp>();var ended=false;
            for(var i=0;i<50;i++,list+=10)
            {
                if(source.ReadWord(list)==65535){ended=true;break;}
                var warp=new PcWarp(source.ReadWord(list),source.ReadWord(list+2),source.ReadByte(list+8),source.ReadWord(list+4),source.ReadWord(list+6),source.ReadByte(list+9));
                if(warp.Direction is not(0 or 0x20 or 0x30 or 0x80 or 0xC0)||warp.DestinationMap>=48)throw new InvalidDataException("Unexpected cave route.");
                var target=game.Map(warp.DestinationMap);if(warp.DestinationX>=target.Width||warp.DestinationY>=target.Height)throw new InvalidDataException("Invalid cave destination.");
                warps.Add(warp);
            }
            if(!ended)throw new InvalidDataException("Unterminated cave routes.");game.Map(map).Warps=warps.ToArray();rows+=warps.Count;
        }
        game.Format="lotss-pc-content-27";game.PreviousContentIdentities=game.PreviousContentIdentities.Append(parent.Identity).Distinct(StringComparer.Ordinal).ToArray();
        try
        {
            using(var archive=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
            {
                void Write(string name,byte[] bytes){using var stream=archive.CreateEntry(name,CompressionLevel.Fastest).Open();stream.Write(bytes);}
                foreach(var image in game.Images)Write(image.Entry,parent.Pixels(image.Id));Write("game.json",JsonSerializer.SerializeToUtf8Bytes(game));
            }
            using(var verified=new PcContent(destination+".partial",intermediateFormat:27))Console.WriteLine($"Validated{game.Images.Count} preserved images,{rows} source routes across{Maps.Length} cave/room maps.");
            File.Move(destination+".partial",destination);File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{game.Format,Images=game.Images.Count,PreservedImages=game.Images.Count,WarpMaps=Maps,WarpRecords=rows,CpuExecuted=false,CopiesCartridge=false,ParentSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(previous))),OutputSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(destination)))},new JsonSerializerOptions{WriteIndented=true}));
        }
        catch{if(File.Exists(destination+".partial"))File.Delete(destination+".partial");throw;}
    }
}
