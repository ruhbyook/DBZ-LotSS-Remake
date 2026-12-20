using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
internal static class PcFirstFriezaConverter
{
    private sealed record Clip(string[] Frames);
    internal static void Upgrade(string reference,string previous,string destination,string media)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Preserve existing packs.");Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using var parent=new PcContent(previous,intermediateFormat:40);using var old=ZipFile.OpenRead(previous);using var json=old.GetEntry("game.json")!.Open();var game=JsonSerializer.Deserialize<PcGameData>(json)!;var source=new OriginalEffectData(File.ReadAllBytes(reference));
        using var movie=ZipFile.OpenRead(media);using var manifest=movie.GetEntry("manifest.json")!.Open();var clip=JsonSerializer.Deserialize<Clip>(manifest)!;
        if(clip.Frames.Length!=165||movie.Entries.Count!=107||source.ReadWord(0x03B6A8+53*2)!=0xC522||source.ReadWord(0x03B6A8+58*2)!=0xC695||source.ReadWord(0x03D4CB+54*2)!=0xD8B8||source.ReadWord(0x038A11+53*2)!=0x8C9E)throw new InvalidDataException("Unexpected first-Frieza/fusion source.");
        game.FirstFrieza.FusionFrames=clip.Frames;game.FirstFrieza.ArrivalPower=Enumerable.Range(0,256).Select(level=>{var a=0x03C5BA+unchecked((byte)((level-33)*3));return(long)(source.ReadWord(a)|source.ReadByte(a+2)<<16);}).ToArray();
        game.Format="lotss-pc-content-41";game.PreviousContentIdentities=game.PreviousContentIdentities.Append(parent.Identity).Distinct(StringComparer.Ordinal).ToArray();var preserved=game.Images.Count;
        try
        {
            using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
            {
                void Write(string name,byte[] bytes){using var stream=output.CreateEntry(name,CompressionLevel.Fastest).Open();stream.Write(bytes);}
                foreach(var image in game.Images)Write(image.Entry,parent.Pixels(image.Id));
                foreach(var id in clip.Frames.Distinct(StringComparer.Ordinal))
                {
                    const string prefix="story/namek/fusion/";if(!id.StartsWith(prefix,StringComparison.Ordinal)||id.Length!=prefix.Length+64)throw new InvalidDataException("Invalid fusion media id.");using var input=movie.GetEntry("images/"+id+".rgba")!.Open();using var bytes=new MemoryStream();input.CopyTo(bytes);var pixels=bytes.ToArray();var hash=Convert.ToHexString(SHA256.HashData(pixels));if(pixels.Length!=256*224*4||hash!=id[prefix.Length..])throw new InvalidDataException("Invalid fusion pixels.");var entry="images/"+id+".rgba";game.Images.Add(new(id,entry,256,224,0,0,hash));Write(entry,pixels);
                }
                var gfx=new OriginalFieldGraphics(source,false);gfx.LoadGroup(2);gfx.LoadGroup(19);var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1D2,2);m.WriteByte(0x1D3,19);gfx.LoadPalettes(m);var art=new PcFieldArtConverter(source);var table=0x020000|source.ReadWord(0x028004);
                for(var pose=0;pose<25;pose++)
                {
                    var image=art.Layout(0x020000|source.ReadWord(table+pose*2),gfx.Vram.ToArray(),m.Bytes.Span.Slice(0x300,256).ToArray(),0);var id=$"field/player/2/19/{pose}";var entry="images/"+id+".rgba";game.Images.Add(new(id,entry,image.Width,image.Height,image.X,image.Y,Convert.ToHexString(SHA256.HashData(image.Pixels)),image.Priority));Write(entry,image.Pixels);
                }
                Write("game.json",JsonSerializer.SerializeToUtf8Bytes(game));
            }
            using(var check=new PcContent(destination+".partial",intermediateFormat:41))Console.WriteLine($"Validated {game.Images.Count} images/{preserved} preserved,165 fixed fusion frames/106 images and25 Piccolo field poses.");
            File.Move(destination+".partial",destination);File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{game.Format,Images=game.Images.Count,PreservedImages=preserved,FusionFrames=165,NewImages=131,FixedMediaOfflineSourceCpuExecuted=true,ConversionCpuExecuted=false,RuntimeCpuRequired=false,ParentSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(previous))),MediaSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(media))),OutputSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(destination)))},new JsonSerializerOptions{WriteIndented=true}));
        }
        catch{if(File.Exists(destination+".partial"))File.Delete(destination+".partial");throw;}
    }
}
