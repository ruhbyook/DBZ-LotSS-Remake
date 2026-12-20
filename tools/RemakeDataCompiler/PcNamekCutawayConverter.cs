using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

internal static class PcNamekCutawayConverter
{
    internal static void Upgrade(string reference,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Preserve existing outputs.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using var parent=new PcContent(previous,intermediateFormat:22);using var archive=ZipFile.OpenRead(previous);using var json=archive.GetEntry("game.json")!.Open();
        var game=JsonSerializer.Deserialize<PcGameData>(json)!;if(archive.Entries.Count!=game.Images.Count+1)throw new InvalidDataException("Unexpected parent entries.");
        var source=new OriginalEffectData(File.ReadAllBytes(reference));var setting=0x040000|source.ReadWord(0x049C32+11*2);var player=0x040000|source.ReadWord(0x0497FC+10*2);
        var actors=new List<PcStoryActor>();var at=0x040000|source.ReadWord(0x049744+10*2);
        while(source.ReadByte(at)<128){if(actors.Count>=9)throw new InvalidDataException("Unterminated cutaway actors.");actors.Add(new(source.ReadByte(at),source.ReadWord(at+1),source.ReadByte(at+3),source.ReadByte(at+4)));at+=5;}
        game.NamekCutaway=new(){Caption=source.ReadWord(0x04D937+17*2),NextCinematic=19,Actors=actors.ToArray(),TrainedIdentities=Enumerable.Range(0,7).Select(i=>(int)source.ReadByte(0x03D249+i)).ToArray(),Setting=new(11,source.ReadByte(setting+4),source.ReadWord(setting),source.ReadWord(setting+2),source.ReadWord(player+1),source.ReadWord(player+3),source.ReadByte(player+7))};
        game.Format="lotss-pc-content-23";game.PreviousContentIdentities=game.PreviousContentIdentities.Append(parent.Identity).Distinct(StringComparer.Ordinal).ToArray();var preserved=game.Images.Count;
        try
        {
            using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
            {
                void Write(string name,byte[] bytes){using var stream=output.CreateEntry(name,CompressionLevel.Fastest).Open();stream.Write(bytes);}
                foreach(var image in game.Images)Write(image.Entry,parent.Pixels(image.Id));
                var art=new PcFieldArtConverter(source);
                // 04:BE5B loads graphics selector6,then BE61 overrides objects
                // with group15 before the second upload and palette install.
                var selector=source.ReadByte(0x04BE5C);var playerGroup=source.ReadByte(0x049CCB+selector*2);var initialObjects=source.ReadByte(0x049CCB+selector*2+1);var objectGroup=source.ReadByte(0x04BE62);
                var graphics=new OriginalFieldGraphics(source,false);graphics.LoadGroup(playerGroup);graphics.LoadGroup(initialObjects);graphics.LoadGroup(objectGroup);
                var paletteMemory=new EffectVmMemory(new byte[0x20000]);paletteMemory.WriteByte(0x1D2,playerGroup);paletteMemory.WriteByte(0x1D3,objectGroup);graphics.LoadPalettes(paletteMemory);
                var vram=graphics.Vram.ToArray();var palette=paletteMemory.Bytes.Span.Slice(0x300,256).ToArray();
                foreach(var type in actors.Select(a=>a.Type).Append(19).Distinct())for(var pose=0;pose<4;pose++)
                {
                    var table=0x020000|source.ReadWord(0x02806C+type*2);var image=art.Layout(0x020000|source.ReadWord(table+pose*2),vram,palette,1);var id=game.NamekCutaway.Image(type,pose);var entry="images/"+id+".rgba";
                    game.Images.Add(new(id,entry,image.Width,image.Height,image.X,image.Y,Convert.ToHexString(SHA256.HashData(image.Pixels)),image.Priority));Write(entry,image.Pixels);
                }
                Write("game.json",JsonSerializer.SerializeToUtf8Bytes(game));
            }
            using(var verified=new PcContent(destination+".partial",intermediateFormat:23))Console.WriteLine($"Validated {game.Images.Count} images,{preserved} preserved and source native67/cutaway data.");
            File.Move(destination+".partial",destination);File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{game.Format,Images=game.Images.Count,PreservedImages=preserved,CpuExecuted=false,CopiesCartridge=false,ParentSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(previous))),OutputSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(destination)))},new JsonSerializerOptions{WriteIndented=true}));
        }
        catch{if(File.Exists(destination+".partial"))File.Delete(destination+".partial");throw;}
    }
}
