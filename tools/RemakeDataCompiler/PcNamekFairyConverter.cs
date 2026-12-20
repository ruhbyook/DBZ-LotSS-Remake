using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
internal static class PcNamekFairyConverter
{
    internal static void Upgrade(string reference,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Preserve existing content.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using var parent=new PcContent(previous,intermediateFormat:27);using var old=ZipFile.OpenRead(previous);using var json=old.GetEntry("game.json")!.Open();
        var game=JsonSerializer.Deserialize<PcGameData>(json)!;if(old.Entries.Count!=game.Images.Count+1)throw new InvalidDataException("Unexpected parent entries.");
        var source=new OriginalEffectData(File.ReadAllBytes(reference));
        if(source.ReadWord(0x06D109+31*2)!=0xD74C||source.ReadWord(0x06D109+32*2)!=0xD762||source.ReadByte(0x06D74F)!=46)throw new InvalidDataException("Unexpected fairy source.");
        var preserved=game.Images.Count;game.Format="lotss-pc-content-28";game.PreviousContentIdentities=game.PreviousContentIdentities.Append(parent.Identity).Distinct(StringComparer.Ordinal).ToArray();
        try
        {
            using(var archive=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
            {
                void Write(string name,byte[] bytes){using var stream=archive.CreateEntry(name,CompressionLevel.Fastest).Open();stream.Write(bytes);}
                foreach(var image in game.Images)Write(image.Entry,parent.Pixels(image.Id));
                var graphics=new OriginalFieldGraphics(source,false);graphics.LoadGroup(1);graphics.LoadGroup(12);
                var memory=new EffectVmMemory(new byte[0x20000]);memory.WriteByte(0x1D2,1);memory.WriteByte(0x1D3,12);graphics.LoadPalettes(memory);
                var palette=memory.Bytes.Span.Slice(0x300,256).ToArray();var art=new PcFieldArtConverter(source);
                var entry=0x0283C4+23*4;var destinationByte=source.ReadWord(entry+2)*2;
                new OriginalGraphicsResourceLoader(source,memory).LoadPlanar(0x0F0000|source.ReadWord(entry),0x9000);
                var decoded=memory.Bytes.Span.Slice(0x9000,memory.ReadWord(0x89)).ToArray();
                foreach(var direction in new[]{"in","out"})for(var frame=0;frame<15;frame++)
                {
                    var timer=direction=="in"?14-frame:30-frame;var vram=graphics.Vram.ToArray();var mask=source.ReadWord(0x05C273+timer*2);
                    for(var i=0;i<decoded.Length;i+=2){var word=(decoded[i]|decoded[i+1]<<8)&mask;vram[destinationByte+i]=(byte)word;vram[destinationByte+i+1]=(byte)(word>>8);}
                    for(var pose=0;pose<2;pose++)
                    {
                        var table=0x020000|source.ReadWord(0x02806C+46*2);var image=art.Layout(0x020000|source.ReadWord(table+pose*2),vram,palette,1);
                        var id=$"story/namek/fairy/{direction}/{frame}/{pose}";var path="images/"+id+".rgba";
                        game.Images.Add(new(id,path,image.Width,image.Height,image.X,image.Y,Convert.ToHexString(SHA256.HashData(image.Pixels)),image.Priority));Write(path,image.Pixels);
                    }
                }
                Write("game.json",JsonSerializer.SerializeToUtf8Bytes(game));
            }
            using(var verified=new PcContent(destination+".partial",intermediateFormat:28))Console.WriteLine($"Validated{game.Images.Count} images,{preserved} preserved,60 ordinary fairy fade/pose images.");
            File.Move(destination+".partial",destination);File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{game.Format,Images=game.Images.Count,PreservedImages=preserved,CpuExecuted=false,CopiesCartridge=false,ParentSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(previous))),OutputSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(destination)))},new JsonSerializerOptions{WriteIndented=true}));
        }
        catch{if(File.Exists(destination+".partial"))File.Delete(destination+".partial");throw;}
    }
}
