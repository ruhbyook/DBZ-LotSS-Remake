using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
internal static class PcGinyuFieldConverter
{
    internal static void Upgrade(string reference,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Preserve existing PC assets.");Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using var parent=new PcContent(previous,intermediateFormat:33);using var old=ZipFile.OpenRead(previous);using var input=old.GetEntry("game.json")!.Open();var game=JsonSerializer.Deserialize<PcGameData>(input)!;
        if(old.Entries.Count!=game.Images.Count+1)throw new InvalidDataException("Unexpected parent entries.");var bytes=File.ReadAllBytes(reference);var source=new OriginalEffectData(bytes);
        if(source.ReadWord(0x06D109+47*2)!=0xD8D7||source.ReadWord(0x038A11+37*2)!=0x8AE3||source.ReadWord(0x038A11+40*2)!=0x8AE3)throw new InvalidDataException("Unexpected Ginyu source.");
        var preserved=game.Images.Count;game.Format="lotss-pc-content-34";game.PreviousContentIdentities=game.PreviousContentIdentities.Append(parent.Identity).Distinct(StringComparer.Ordinal).ToArray();
        try
        {
            using(var archive=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
            {
                void Write(string name,byte[] pixels){using var stream=archive.CreateEntry(name,CompressionLevel.Fastest).Open();stream.Write(pixels);}
                void Image(string id,int w,int h,int x,int y,byte[] pixels,byte[]? priority=null){var entry="images/"+id+".rgba";game.Images.Add(new(id,entry,w,h,x,y,Convert.ToHexString(SHA256.HashData(pixels)),priority));Write(entry,pixels);}
                foreach(var image in game.Images)Write(image.Entry,parent.Pixels(image.Id));
                var atlas=parent.Image(game.Map(16).Atlas);var original=parent.Pixels(atlas.Id);
                foreach(var fixedColor in new[]{12,0})
                {
                    var pixels=original.ToArray();for(var i=0;i<pixels.Length;i+=4)for(var c=0;c<3;c++){var channel=((pixels[i+c]>>3)+fixedColor)>>1;pixels[i+c]=(byte)((channel<<3)|(channel>>2));}
                    Image(fixedColor==12?game.GinyuField.FrozenAtlas:game.GinyuField.RestoredAtlas,atlas.Width,atlas.Height,atlas.OriginX,atlas.OriginY,pixels,atlas.Priority);
                }
                var art=new PcFieldArtConverter(source);var resource=art.Resources(1,17,false);var table=0x020000|source.ReadWord(0x02806C+54*2);var actor=art.Layout(0x020000|source.ReadWord(table+3*2),resource.Vram,resource.Palette,0);
                Image(game.GinyuField.FixedActor,actor.Width,actor.Height,actor.X,actor.Y,actor.Pixels,actor.Priority);
                Write("game.json",JsonSerializer.SerializeToUtf8Bytes(game));
            }
            using(var verified=new PcContent(destination+".partial",intermediateFormat:34))Console.WriteLine($"Validated{game.Images.Count} images,{preserved} preserved and source Guldo field effect.");
            File.Move(destination+".partial",destination);File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{game.Format,Images=game.Images.Count,PreservedImages=preserved,CpuExecuted=false,CopiesCartridge=false,ParentSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(previous))),OutputSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(destination)))},new JsonSerializerOptions{WriteIndented=true}));
        }
        catch{if(File.Exists(destination+".partial"))File.Delete(destination+".partial");throw;}
    }
}
