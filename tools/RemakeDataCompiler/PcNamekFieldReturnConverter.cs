using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

internal static class PcNamekFieldReturnConverter
{
    internal static void Upgrade(string reference,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Preserve existing content.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using var parent=new PcContent(previous,intermediateFormat:25);using var old=ZipFile.OpenRead(previous);using var json=old.GetEntry("game.json")!.Open();
        var game=JsonSerializer.Deserialize<PcGameData>(json)!;if(old.Entries.Count!=game.Images.Count+1)throw new InvalidDataException("Unexpected parent entries.");
        var source=new OriginalEffectData(File.ReadAllBytes(reference));
        // Native03:ECEF ends throughECD4,overriding the bare map header.
        game.Map(11).ObjectGroup=source.ReadByte(0x03ECE3);
        if(source.ReadWord(0x04D937+18*2)!=130||!Enumerable.Range(0,8).Select(i=>(int)source.ReadByte(0x03ED8C+i)).SequenceEqual(new[]{1,3,4,5,6,11,12,255})||source.ReadWord(0x06D109+28*2)!=0xD6B7)throw new InvalidDataException("Unexpected Namek return source.");
        var names=new PcWorldConverter(source);foreach(var id in new[]{35,36,82})game.ActorTextNames[id]=names.Name(0x02ACE8,id);
        var preserved=game.Images.Count;game.Format="lotss-pc-content-26";game.PreviousContentIdentities=game.PreviousContentIdentities.Append(parent.Identity).Distinct(StringComparer.Ordinal).ToArray();
        try
        {
            using(var archive=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
            {
                void Write(string name,byte[] bytes){using var stream=archive.CreateEntry(name,CompressionLevel.Fastest).Open();stream.Write(bytes);}
                foreach(var image in game.Images)Write(image.Entry,parent.Pixels(image.Id));
                var graphics=new OriginalFieldGraphics(source,false);graphics.LoadGroup(1);graphics.LoadGroup(11);
                var memory=new EffectVmMemory(new byte[0x20000]);memory.WriteByte(0x1D2,1);memory.WriteByte(0x1D3,11);graphics.LoadPalettes(memory);
                var palette=memory.Bytes.Span.Slice(0x300,256).ToArray();var art=new PcFieldArtConverter(source);
                foreach(var spec in new[]{(Kind:"bulma",Type:14,Resource:5),(Kind:"ally",Type:39,Resource:23)})
                {
                    // 03:B31E reloads the resource,then05:C20D applies the
                    // timer's planar-word mask before each upload.
                    var entry=0x0283C4+spec.Resource*4;var pointer=0x0F0000|source.ReadWord(entry);var destinationByte=source.ReadWord(entry+2)*2;
                    new OriginalGraphicsResourceLoader(source,memory).LoadPlanar(pointer,0x9000);var decoded=memory.Bytes.Span.Slice(0x9000,memory.ReadWord(0x89)).ToArray();
                    for(var timer=0;timer<15;timer++)
                    {
                        var vram=graphics.Vram.ToArray();var mask=source.ReadWord(0x05C273+timer*2);
                        for(var i=0;i<decoded.Length;i+=2){var word=(decoded[i]|decoded[i+1]<<8)&mask;vram[destinationByte+i]=(byte)word;vram[destinationByte+i+1]=(byte)(word>>8);}
                        for(var pose=0;pose<2;pose++)
                        {
                            var table=0x020000|source.ReadWord(0x02806C+spec.Type*2);var image=art.Layout(0x020000|source.ReadWord(table+pose*2),vram,palette,1);
                            var id=$"story/namek/field-return/{spec.Kind}/{timer}/{pose}";var path="images/"+id+".rgba";
                            game.Images.Add(new(id,path,image.Width,image.Height,image.X,image.Y,Convert.ToHexString(SHA256.HashData(image.Pixels)),image.Priority));Write(path,image.Pixels);
                        }
                    }
                }
                var map=game.Map(11);
                string Export(string id,int pointer)
                {
                    if(game.Images.Any(i=>i.Id==id))return id;
                    var image=art.Layout(pointer,graphics.Vram.ToArray(),palette,1);var path="images/"+id+".rgba";
                    game.Images.Add(new(id,path,image.Width,image.Height,image.X,image.Y,Convert.ToHexString(SHA256.HashData(image.Pixels)),image.Priority));Write(path,image.Pixels);return id;
                }
                map.Objects=map.Objects.Select(o=>o with{Image=Export($"field/object/1/11/{o.Type}",0x020000|source.ReadWord(0x02802E+o.Type*2))}).ToArray();
                map.Npcs=map.Npcs.Select(n=>n with{Image=Export($"field/npc/1/11/{n.Type}/0",0x020000|source.ReadWord(0x020000|source.ReadWord(0x02806C+n.Type*2)))}).ToArray();
                var playerTable=0x020000|source.ReadWord(0x028000+2);
                foreach(var pose in new[]{game.StandingPoses[1]+2})
                {
                    var id=$"field/player/1/11/{pose}";if(game.Images.Any(i=>i.Id==id))continue;
                    var image=art.Layout(0x020000|source.ReadWord(playerTable+pose*2),graphics.Vram.ToArray(),palette,0);var path="images/"+id+".rgba";
                    game.Images.Add(new(id,path,image.Width,image.Height,image.X,image.Y,Convert.ToHexString(SHA256.HashData(image.Pixels)),image.Priority));Write(path,image.Pixels);
                }
                Write("game.json",JsonSerializer.SerializeToUtf8Bytes(game));
            }
            using(var verified=new PcContent(destination+".partial",intermediateFormat:26))Console.WriteLine($"Validated{game.Images.Count} images,{preserved} preserved,ordinary Namek return/fade and landing images.");
            File.Move(destination+".partial",destination);File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{game.Format,Images=game.Images.Count,PreservedImages=preserved,CpuExecuted=false,CopiesCartridge=false,ParentSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(previous))),OutputSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(destination)))},new JsonSerializerOptions{WriteIndented=true}));
        }
        catch{if(File.Exists(destination+".partial"))File.Delete(destination+".partial");throw;}
    }
}
