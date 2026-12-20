using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

// Offline conversion only: ordinary decoded media and records enter the PC pack.
internal static class PcNamekDodoriaConverter
{
    internal static void Upgrade(string reference,string previous,string media,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Preserve existing content outputs.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using var parent=new PcContent(previous,intermediateFormat:19);
        using var old=ZipFile.OpenRead(previous);using var json=old.GetEntry("game.json")!.Open();
        var game=JsonSerializer.Deserialize<PcGameData>(json)!;
        if(old.Entries.Count!=game.Images.Count+1)throw new InvalidDataException("Unexpected parent entries.");
        var preserved=game.Images.Count;game.Format="lotss-pc-content-20";
        game.PreviousContentIdentities=game.PreviousContentIdentities.Append(parent.Identity).Distinct(StringComparer.Ordinal).ToArray();
        try
        {
            using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
            {
                void Write(string name,byte[] bytes){using var stream=output.CreateEntry(name,CompressionLevel.Fastest).Open();stream.Write(bytes);}
                void Image(string id,int w,int h,byte[] rgba,int x=0,int y=0)
                {
                    if(game.Images.Any(i=>i.Id==id))throw new InvalidDataException("Duplicate converted image.");
                    var entry="images/"+id+".rgba";game.Images.Add(new(id,entry,w,h,x,y,Convert.ToHexString(SHA256.HashData(rgba))));Write(entry,rgba);
                }
                foreach(var image in game.Images)Write(image.Entry,parent.Pixels(image.Id));
                using var movie=ZipFile.OpenRead(media);
                using var manifest=movie.GetEntry("manifest.json")?.Open()??throw new InvalidDataException("Missing Dodoria media manifest.");
                var scenes=JsonSerializer.Deserialize<Dictionary<string,string[]>>(manifest)??throw new InvalidDataException("Missing Dodoria frames.");
                if(scenes.Count!=1||!scenes.TryGetValue("confrontation",out var frames)||frames.Length!=195)throw new InvalidDataException("Incomplete Dodoria cinematic.");
                var ids=frames.ToHashSet(StringComparer.Ordinal);
                if(movie.Entries.Count!=ids.Count+1||movie.Entries.Select(e=>e.FullName).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=movie.Entries.Count)throw new InvalidDataException("Unexpected scene media entries.");
                foreach(var id in ids.Order(StringComparer.Ordinal))
                {
                    const string prefix="story/namek/dodoria-movie/";
                    if(!id.StartsWith(prefix,StringComparison.Ordinal)||id.Length!=prefix.Length+64)throw new InvalidDataException("Invalid Dodoria image identity.");
                    using var stream=movie.GetEntry("images/"+id+".rgba")?.Open()??throw new InvalidDataException("Missing scene image.");
                    using var buffer=new MemoryStream();stream.CopyTo(buffer);var rgba=buffer.ToArray();
                    if(rgba.Length!=256*224*4||Convert.ToHexString(SHA256.HashData(rgba))!=id[prefix.Length..])throw new InvalidDataException("Invalid scene image hash/dimensions.");
                    Image(id,256,224,rgba);
                }
                game.NamekDodoria.BeamFrames=frames;
                var source=new OriginalEffectData(File.ReadAllBytes(reference));var art=new PcFieldArtConverter(source);var resources=art.Resources(1,11,false);
                var scratch=new byte[32768];var known=new bool[scratch.Length];
                _=OriginalGraphicsDecompressor.Decode(source.ReadByte,0x088000,scratch,known);
                var entry=0x0283C4+15*4;var pointer=0x0F0000|source.ReadWord(entry);var target=source.ReadWord(entry+2)*2;
                var decoded=OriginalGraphicsDecompressor.Decode(source.ReadByte,pointer,scratch,known);var vram=resources.Vram.ToArray();decoded.CopyTo(vram,target);
                var table=0x020000|source.ReadWord(0x02806C+25*2);var layout=0x020000|source.ReadWord(table);var p=art.Layout(layout,vram,resources.Palette,1);
                Image(game.NamekDodoria.FieldActor,p.Width,p.Height,p.Pixels,p.X,p.Y);game.Images[^1]=game.Images[^1] with{Priority=p.Priority};
                Write("game.json",JsonSerializer.SerializeToUtf8Bytes(game));
            }
            using(var checkedContent=new PcContent(destination+".partial",intermediateFormat:20))Console.WriteLine($"Validated {game.Images.Count} images,{preserved} preserved,195 Dodoria frames and field actor.");
            File.Move(destination+".partial",destination);
            File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{game.Format,Images=game.Images.Count,PreservedImages=preserved,Frames=195,CpuExecuted=false,CopiesCartridge=false,ParentSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(previous))),MediaSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(media))),OutputSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(destination)))},new JsonSerializerOptions{WriteIndented=true}));
        }
        catch{if(File.Exists(destination+".partial"))File.Delete(destination+".partial");throw;}
    }
}
