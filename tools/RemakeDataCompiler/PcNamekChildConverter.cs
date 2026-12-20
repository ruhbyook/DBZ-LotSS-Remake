using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;
internal static class PcNamekChildConverter
{
    internal static void Populate(PcGameData game,OriginalEffectData source,Action<string,int,int,byte[],int,int> image)
    {
        var art=new PcFieldArtConverter(source);var resources=art.Resources(1,11,true);
        var scratch=new byte[32768];var known=new bool[scratch.Length];
        _=OriginalGraphicsDecompressor.Decode(source.ReadByte,0x088000,scratch,known);
        var entry=0x0283C4+23*4;var pointer=0x0F0000|source.ReadWord(entry);var target=source.ReadWord(entry+2)*2;
        var decoded=OriginalGraphicsDecompressor.Decode(source.ReadByte,pointer,scratch,known);
        var table=0x020000|source.ReadWord(0x02806C+41*2);var layout=0x020000|source.ReadWord(table);
        for(var frame=0;frame<15;frame++)
        {
            var vram=resources.Vram.ToArray();var mask=source.ReadWord(0x05C273+(14-frame)*2);
            // Every source fade tick reloads the resource,ANDs each planar word,
            // then uploads it. Decode those results once into ordinary PC media.
            for(var i=0;i<decoded.Length;i+=2)
            {var word=(decoded[i]|decoded[i+1]<<8)&mask;vram[target+i]=(byte)word;vram[target+i+1]=(byte)(word>>8);}
            var p=art.Layout(layout,vram,resources.Palette,1);
            image($"field/hidden-child/{frame}",p.Width,p.Height,p.Pixels,p.X,p.Y);
            game.Images[^1]=game.Images[^1] with{Priority=p.Priority};
        }
    }
    internal static void Upgrade(string reference,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Preserve existing content outputs.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using var parent=new PcContent(previous,intermediateFormat:16);
        using var old=ZipFile.OpenRead(previous);using var json=old.GetEntry("game.json")!.Open();var game=JsonSerializer.Deserialize<PcGameData>(json)!;
        if(old.Entries.Count!=game.Images.Count+1)throw new InvalidDataException("Unexpected parent entries.");
        var preserved=game.Images.Count;game.Format="lotss-pc-content-19";
        try
        {
            using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
            {
                void Write(string name,byte[] bytes){using var stream=output.CreateEntry(name,CompressionLevel.Fastest).Open();stream.Write(bytes);}
                foreach(var oldImage in game.Images)Write(oldImage.Entry,parent.Pixels(oldImage.Id));
                Populate(game,new OriginalEffectData(File.ReadAllBytes(reference)),(id,w,h,rgba,x,y)=>
                {var entry="images/"+id+".rgba";game.Images.Add(new(id,entry,w,h,x,y,Convert.ToHexString(SHA256.HashData(rgba))));Write(entry,rgba);});
                PcNamekCaveConverter.Populate(game,new OriginalEffectData(File.ReadAllBytes(reference)),(id,w,h,rgba,x,y)=>{var entry="images/"+id+".rgba";game.Images.Add(new(id,entry,w,h,x,y,Convert.ToHexString(SHA256.HashData(rgba))));Write(entry,rgba);});
                PcNamekCuiConverter.Populate(game,new OriginalEffectData(File.ReadAllBytes(reference)),(id,w,h,rgba,x,y)=>{var entry="images/"+id+".rgba";game.Images.Add(new(id,entry,w,h,x,y,Convert.ToHexString(SHA256.HashData(rgba))));Write(entry,rgba);});
                Write("game.json",JsonSerializer.SerializeToUtf8Bytes(game));
            }
            using(var checkedContent=new PcContent(destination+".partial",intermediateFormat:19))Console.WriteLine($"Validated {game.Images.Count} images,{preserved} preserved,15 decoded rescue fade frames.");
            File.Move(destination+".partial",destination);
            File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{game.Format,Images=game.Images.Count,PreservedImages=preserved,CpuExecuted=false,CopiesCartridge=false,ParentSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(previous))),OutputSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(destination)))},new JsonSerializerOptions{WriteIndented=true}));
        }
        catch{if(File.Exists(destination+".partial"))File.Delete(destination+".partial");throw;}
    }
}
