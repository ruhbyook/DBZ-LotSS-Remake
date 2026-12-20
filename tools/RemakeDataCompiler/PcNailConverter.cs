using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
internal static class PcNailConverter
{
    private sealed record Media(string[] Frames,int ReturnX,int ReturnY);
    internal static void Upgrade(string reference,string previous,string destination,string media)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Preserve previous assets.");Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using var parent=new PcContent(previous,intermediateFormat:38);using var old=ZipFile.OpenRead(previous);using var json=old.GetEntry("game.json")!.Open();var game=JsonSerializer.Deserialize<PcGameData>(json)!;var source=new OriginalEffectData(File.ReadAllBytes(reference));
        using var movie=ZipFile.OpenRead(media);using var manifest=movie.GetEntry("manifest.json")!.Open();var clip=JsonSerializer.Deserialize<Media>(manifest)!;
        if(clip.Frames.Length!=220||clip.ReturnX!=1408||clip.ReturnY!=544||movie.Entries.Count!=clip.Frames.Distinct().Count()+1||source.ReadWord(0x04D937+25*2)!=245||source.ReadWord(0x03B6A8+48*2)!=0xC2F2||source.ReadWord(0x03D4CB+52*2)!=0xD8D2)throw new InvalidDataException("Unexpected Nail story/flight source.");
        game.Nail.FlightFrames=clip.Frames;var preserved=game.Images.Count;game.Format="lotss-pc-content-39";game.PreviousContentIdentities=game.PreviousContentIdentities.Append(parent.Identity).Distinct(StringComparer.Ordinal).ToArray();
        var m=new EffectVmMemory(new byte[0x20000]);var graphics=new OriginalFieldGraphics(source,false);graphics.LoadGroup(1);graphics.LoadGroup(12);m.WriteByte(0x1D2,1);m.WriteByte(0x1D3,12);graphics.LoadPalettes(m);var art=new PcFieldArtConverter(source);
        try
        {
            using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
            {
                void Write(string name,byte[] bytes){using var stream=output.CreateEntry(name,CompressionLevel.Fastest).Open();stream.Write(bytes);}
                foreach(var image in game.Images)Write(image.Entry,parent.Pixels(image.Id));
                foreach(var id in clip.Frames.Distinct(StringComparer.Ordinal))
                {
                    const string prefix="story/namek/nail-flight/";if(!id.StartsWith(prefix,StringComparison.Ordinal)||id.Length!=prefix.Length+64)throw new InvalidDataException("Invalid fixed-flight image id.");
                    using var input=movie.GetEntry("images/"+id+".rgba")!.Open();using var bytes=new MemoryStream();input.CopyTo(bytes);var pixels=bytes.ToArray();var hash=Convert.ToHexString(SHA256.HashData(pixels));
                    if(pixels.Length!=256*224*4||hash!=id[prefix.Length..])throw new InvalidDataException("Invalid fixed-flight frame.");var entry="images/"+id+".rgba";game.Images.Add(new(id,entry,256,224,0,0,hash));Write(entry,pixels);
                }
                foreach(var type in new[]{29,39,40,7})foreach(var pose in type==7?new[]{2,3,4,5}:new[]{0,1})
                {
                    var table=0x020000|source.ReadWord(0x02806C+type*2);var d=art.Layout(0x020000|source.ReadWord(table+pose*2),graphics.Vram.ToArray(),m.Bytes.Span.Slice(0x300,256).ToArray(),1);var id=game.Nail.Art(type,pose);var entry="images/"+id+".rgba";game.Images.Add(new(id,entry,d.Width,d.Height,d.X,d.Y,Convert.ToHexString(SHA256.HashData(d.Pixels)),d.Priority));Write(entry,d.Pixels);
                }
                Write("game.json",JsonSerializer.SerializeToUtf8Bytes(game));
            }
            using(var validated=new PcContent(destination+".partial",intermediateFormat:39))Console.WriteLine($"Validated{game.Images.Count} images,{preserved} preserved,220 fixed-flight frames/141 images and10 field poses.");
            File.Move(destination+".partial",destination);File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{game.Format,Images=game.Images.Count,PreservedImages=preserved,NewImages=151,FlightFrames=220,FieldPoses=10,FixedMediaOfflineSourceCpuExecuted=true,ConversionSourceCpuExecuted=false,RuntimeCpuRequired=false,CopiesCartridge=false,ParentSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(previous))),MediaSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(media))),OutputSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(destination)))},new JsonSerializerOptions{WriteIndented=true}));
        }
        catch{if(File.Exists(destination+".partial"))File.Delete(destination+".partial");throw;}
    }
}
