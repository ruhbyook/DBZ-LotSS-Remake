using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeDataCompiler;
internal static class PcSummoningConverter
{
    internal static void Upgrade(string reference,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Preserve earlier assets.");Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using var parent=new PcContent(previous,intermediateFormat:37);using var old=ZipFile.OpenRead(previous);using var json=old.GetEntry("game.json")!.Open();var game=JsonSerializer.Deserialize<PcGameData>(json)!;var rom=File.ReadAllBytes(reference);var source=new OriginalEffectData(rom);
        if(source.ReadWord(0x06D109+52*2)!=0xDA33||source.ReadByte(0x03B581)!=0x22||source.ReadWord(0x03B582)!=0xE4D1||source.ReadWord(0x03F88A)!=0xF894)throw new InvalidDataException("Unexpected summoning source.");
        game.Summoning.Coordinates=Enumerable.Range(0,6).Select(i=>new PcSummoningPoint(source.ReadWord(0x03F958+i*4),source.ReadWord(0x03F95A+i*4))).ToArray();
        game.Summoning.TypesByCurve=Enumerable.Range(0,8).Select(i=>(int)source.ReadByte(0x03F970+i)).ToArray();game.Summoning.Poses=Enumerable.Range(0,5).Select(i=>(int)source.ReadByte(0x03F978+i)).ToArray();
        var preserved=game.Images.Count;game.Format="lotss-pc-content-38";game.PreviousContentIdentities=game.PreviousContentIdentities.Append(parent.Identity).Distinct(StringComparer.Ordinal).ToArray();
        var memory=new EffectVmMemory(new byte[0x20000]);var graphics=new OriginalFieldGraphics(source,false);graphics.LoadGroup(1);graphics.LoadGroup(12);memory.WriteByte(0x1D2,1);memory.WriteByte(0x1D3,12);graphics.LoadPalettes(memory);graphics.LoadGroup(23);// 00:8954 indexes BOTH source and destination by caller Y=A0.
        // The older general helper copies the first32 source bytes;do not use it here.
        var colorTable=source.ReadWord(0x06F945+21*3)|source.ReadByte(0x06F947+21*3)<<16;
        for(var i=0;i<32;i++)memory.WriteByte(0x3A0+i,source.ReadByte(colorTable+160+i));
        var palette=memory.Bytes.Span.Slice(0x300,256).ToArray();var art=new PcFieldArtConverter(source);
        try
        {
            using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
            {
                void Write(string path,byte[] bytes){using var stream=output.CreateEntry(path,CompressionLevel.Fastest).Open();stream.Write(bytes);}
                foreach(var image in game.Images)Write(image.Entry,parent.Pixels(image.Id));
                foreach(var type in new[]{19,20,21,22,23,54})foreach(var pose in type==54?new[]{0,1}:new[]{0,1,4,5,6,7})
                {
                    var table=0x020000|source.ReadWord(0x02806C+type*2);var d=art.Layout(0x020000|source.ReadWord(table+pose*2),graphics.Vram.ToArray(),palette,1,pose>=6?64:0,pose>=6);
                    var id=game.Summoning.Art(type,pose);var entry="images/"+id+".rgba";game.Images.Add(new(id,entry,d.Width,d.Height,d.X,d.Y,Convert.ToHexString(SHA256.HashData(d.Pixels)),d.Priority));Write(entry,d.Pixels);
                }
                Write("game.json",JsonSerializer.SerializeToUtf8Bytes(game));
            }
            using(var validated=new PcContent(destination+".partial",intermediateFormat:38))Console.WriteLine($"Validated{game.Images.Count} ordinary images,{preserved} preserved,32 summoning formation images.");
            File.Move(destination+".partial",destination);File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{game.Format,Images=game.Images.Count,PreservedImages=preserved,NewImages=32,CpuExecuted=false,CopiesCartridge=false,ParentSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(previous))),OutputSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(destination)))},new JsonSerializerOptions{WriteIndented=true}));
        }
        catch{if(File.Exists(destination+".partial"))File.Delete(destination+".partial");throw;}
    }
}
