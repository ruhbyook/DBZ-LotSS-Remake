using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
internal static class PcNamekZarbonConverter
{
    internal static readonly (int Type,int Pose,int Bank)[] Poses=[(52,0,1),(52,1,1),(52,2,1),(52,3,1),(3,2,0),(52,4,0),(52,5,0),(19,4,1)];
    internal static void Upgrade(string reference,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Preserve previous content.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using var parent=new PcContent(previous,intermediateFormat:30);using var old=ZipFile.OpenRead(previous);using var json=old.GetEntry("game.json")!.Open();
        var game=JsonSerializer.Deserialize<PcGameData>(json)!;if(old.Entries.Count!=game.Images.Count+1)throw new InvalidDataException("Unexpected parent entries.");
        var source=new OriginalEffectData(File.ReadAllBytes(reference));
        if(source.ReadWord(0x06D109+46*2)!=0xD887||source.ReadWord(0x03B6A8+37*2)!=0xBFF1||source.ReadWord(0x038A11+30*2)!=0x8AE3||source.ReadWord(0x038A11+31*2)!=0x8AE6)throw new InvalidDataException("Unexpected Zarbon source.");
        var m=new EffectVmMemory(new byte[0x20000]);new OriginalPlayerConstruction(source,m).Construct(0,7,25);
        game.Zarbon.Vegeta=new(){Id=m.ReadByte(0xB01),Curve=7,Level=m.ReadByte(0xB02),Hp=m.ReadWord(0xB03),Ki=m.ReadWord(0xB05),Bp=m.ReadLong(0xB07),MaxHp=m.ReadWord(0xB0A),MaxKi=m.ReadWord(0xB0C),Experience=m.ReadLong(0xB0F),BattleDefense=(byte)m.ReadByte(0xB17),BattleFavorite=(byte)m.ReadByte(0xB1B)};
        var preserved=game.Images.Count;game.Format="lotss-pc-content-31";game.PreviousContentIdentities=game.PreviousContentIdentities.Append(parent.Identity).Distinct(StringComparer.Ordinal).ToArray();
        try
        {
            using(var archive=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
            {
                void Write(string name,byte[] bytes){using var stream=archive.CreateEntry(name,CompressionLevel.Fastest).Open();stream.Write(bytes);}
                foreach(var image in game.Images)Write(image.Entry,parent.Pixels(image.Id));
                var art=new PcFieldArtConverter(source);var graphics=new OriginalFieldGraphics(source,false);graphics.LoadGroup(1);graphics.LoadGroup(11);graphics.LoadGroup(9);graphics.LoadGroup(15);
                var paletteMemory=new EffectVmMemory(new byte[0x20000]);paletteMemory.WriteByte(0x1D2,1);paletteMemory.WriteByte(0x1D3,11);graphics.LoadPalettes(paletteMemory);
                var vram=graphics.Vram.ToArray();var palette=paletteMemory.Bytes.Span.Slice(0x300,256).ToArray();
                foreach(var pose in Poses)
                {
                    var table=0x020000|source.ReadWord(0x02806C+pose.Type*2);var image=art.Layout(0x020000|source.ReadWord(table+pose.Pose*2),vram,palette,pose.Bank);
                    var id=game.Zarbon.Image(pose.Type,pose.Pose,pose.Bank);var path="images/"+id+".rgba";
                    game.Images.Add(new(id,path,image.Width,image.Height,image.X,image.Y,Convert.ToHexString(SHA256.HashData(image.Pixels)),image.Priority));Write(path,image.Pixels);
                }
                Write("game.json",JsonSerializer.SerializeToUtf8Bytes(game));
            }
            using(var verified=new PcContent(destination+".partial",intermediateFormat:31))Console.WriteLine($"Validated{game.Images.Count} images,{preserved} preserved,eight Zarbon arrival poses and original Vegeta record{game.Zarbon.Vegeta.Id}/{game.Zarbon.Vegeta.Level}.");
            File.Move(destination+".partial",destination);File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{game.Format,Images=game.Images.Count,PreservedImages=preserved,CpuExecuted=false,CopiesCartridge=false,ParentSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(previous))),OutputSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(destination)))},new JsonSerializerOptions{WriteIndented=true}));
        }
        catch{if(File.Exists(destination+".partial"))File.Delete(destination+".partial");throw;}
    }
}
