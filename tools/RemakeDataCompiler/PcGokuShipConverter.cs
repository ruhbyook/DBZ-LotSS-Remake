using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;
internal static class PcGokuShipConverter
{
    internal static void Upgrade(string reference,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Preserve earlier content outputs.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using var parent=new PcContent(previous,intermediateFormat:20);using var input=ZipFile.OpenRead(previous);using var json=input.GetEntry("game.json")!.Open();
        var game=JsonSerializer.Deserialize<PcGameData>(json)!;if(input.Entries.Count!=game.Images.Count+1)throw new InvalidDataException("Unexpected parent content entries.");
        var preserved=game.Images.Count;game.Format="lotss-pc-content-21";game.PreviousContentIdentities=game.PreviousContentIdentities.Append(parent.Identity).Distinct(StringComparer.Ordinal).ToArray();
        var source=new OriginalEffectData(File.ReadAllBytes(reference));var world=new PcWorldConverter(source);
        // Special ship rooms are selected by the story; they are not ordinary overworld building objects.
        foreach(var door in new[]{158,159})
        {
            if(game.Rooms.Any(r=>r.Door==door))throw new InvalidDataException("Ship room already present.");
            game.Rooms.Add(new(door,door==158?61:62,door==158?21:20,76,112,door==158?80:76,door==158?128:112,source.ReadByte(0x0284E4+door),world.Placements(door,true)));
            var map=game.Map(door==158?61:62);map.PlayerGroup=0;map.ObjectGroup=source.ReadByte(0x0284E4+door);map.Objects=game.Map(door==158?21:20).Objects.ToArray();
        }
        try
        {
            using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
            {
                void Write(string name,byte[] bytes){using var stream=output.CreateEntry(name,CompressionLevel.Fastest).Open();stream.Write(bytes);}
                foreach(var i in game.Images)Write(i.Entry,parent.Pixels(i.Id));
                var m=new EffectVmMemory(new byte[0x20000]);var loader=new OriginalGraphicsResourceLoader(source,m);
                loader.LoadPlanar(0x0983FA,0x9000);var tiles=m.Bytes.Slice(0x9000,m.ReadWord(0x89)).ToArray();loader.LoadRaw(0x0AD200);var length=m.ReadWord(0x89);var rgba=new byte[512*256*4];
                for(var y=0;y<256;y++)for(var x=0;x<512;x++)
                {
                    var cell=x/256*2048+(y/8*32+x/8%32)*2;var tile=cell+1<length?m.ReadWord(0x9000+cell)|0x1000:0;
                    var xx=(x&7)^((tile&0x4000)!=0?7:0);var yy=(y&7)^((tile&0x8000)!=0?7:0);var at=(tile&1023)*32+yy*2;var bit=7-xx;
                    var c=at+17<tiles.Length?((tiles[at]>>bit)&1)|(((tiles[at+1]>>bit)&1)<<1)|(((tiles[at+16]>>bit)&1)<<2)|(((tiles[at+17]>>bit)&1)<<3):0;
                    if(c==0)continue;var index=(((tile>>10)&7)-4)*16+c;if(index is <0 or >=48)continue;var rgb=source.ReadWord(0x08DD84+index*2);var p=(y*512+x)*4;
                    for(var k=0;k<3;k++){var v=rgb>>(k*5)&31;rgba[p+k]=(byte)(v<<3|v>>2);}rgba[p+3]=255;
                }
                var id=game.GokuShip.DepartureGround;var entry="images/"+id+".rgba";game.Images.Add(new(id,entry,512,256,0,0,Convert.ToHexString(SHA256.HashData(rgba))));Write(entry,rgba);
                var art=new PcFieldArtConverter(source);var resources=art.Resources(0,13,true);
                for(var index=0;index<game.Rooms.Count;index++)
                {
                    var room=game.Rooms[index];if(room.Door is not(158 or 159))continue;
                    game.Rooms[index]=room with{Npcs=room.Npcs.Select(n=>
                    {
                        var table=0x020000|source.ReadWord(0x02806C+n.Type*2);var first=$"field/npc/0/13/{n.Type}/0";
                        for(var pose=0;pose<2;pose++)
                        {
                            var name=$"field/npc/0/13/{n.Type}/{pose}";if(game.Images.Any(i=>i.Id==name))continue;
                            var p=art.Layout(0x020000|source.ReadWord(table+pose*2),resources.Vram,resources.Palette,1);var path="images/"+name+".rgba";
                            game.Images.Add(new(name,path,p.Width,p.Height,p.X,p.Y,Convert.ToHexString(SHA256.HashData(p.Pixels)),p.Priority));Write(path,p.Pixels);
                        }
                        return n with{Image=first};
                    }).ToArray()};
                }
                Write("game.json",JsonSerializer.SerializeToUtf8Bytes(game));
            }
            using(var checkedContent=new PcContent(destination+".partial",intermediateFormat:21))Console.WriteLine($"Validated {game.Images.Count} images,{preserved} preserved,two ship rooms and cinematic21 artwork.");
            File.Move(destination+".partial",destination);
            File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{game.Format,Images=game.Images.Count,PreservedImages=preserved,CpuExecuted=false,CopiesCartridge=false,ParentSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(previous))),OutputSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(destination)))},new JsonSerializerOptions{WriteIndented=true}));
        }
        catch{if(File.Exists(destination+".partial"))File.Delete(destination+".partial");throw;}
    }
}
