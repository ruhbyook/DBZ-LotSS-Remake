using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
internal static class PcNamekGuruConverter
{
    internal static void Upgrade(string reference,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Preserve previous content.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using var parent=new PcContent(previous,intermediateFormat:29);using var old=ZipFile.OpenRead(previous);using var json=old.GetEntry("game.json")!.Open();
        var game=JsonSerializer.Deserialize<PcGameData>(json)!;if(old.Entries.Count!=game.Images.Count+1)throw new InvalidDataException("Unexpected parent entries.");
        var source=new OriginalEffectData(File.ReadAllBytes(reference));var world=new PcWorldConverter(source);
        if(source.ReadWord(0x06D109+44*2)!=0xD81D||source.ReadWord(0x06D109+45*2)!=0xD82B||source.ReadWord(0x03B6A8+36*2)!=0xBFD3)throw new InvalidDataException("Unexpected Guru entry source.");
        var roomMap=48+source.ReadByte(0x02E3FB+(source.ReadByte(0x02E629+50*5)&31));if(roomMap!=52)throw new InvalidDataException("Unexpected upper room map.");
        game.Rooms.Add(new(50,roomMap,11,896,544,128,120,source.ReadByte(0x0284E4+50),world.Placements(50,true)));
        game.Map(roomMap).PlayerGroup=1;game.Map(roomMap).ObjectGroup=16;
        game.Guru.PoweredIdentities=Enumerable.Range(0,7).Select(i=>source.ReadByte(0x03CFFC+i)).ToArray();
        var m=new EffectVmMemory(new byte[0x20000]);new OriginalPlayerConstruction(source,m).Construct(0,8,36);
        game.Guru.Nail=new(){Id=m.ReadByte(0xB01),Curve=8,Level=m.ReadByte(0xB02),Hp=m.ReadWord(0xB03),Ki=m.ReadWord(0xB05),Bp=m.ReadLong(0xB07),MaxHp=m.ReadWord(0xB0A),MaxKi=m.ReadWord(0xB0C),Experience=m.ReadLong(0xB0F),BattleDefense=(byte)m.ReadByte(0xB17),BattleFavorite=(byte)m.ReadByte(0xB1B)};
        foreach(var id in new[]{34,82,84,97})game.ActorTextNames[id]=world.Name(0x02ACE8,id);
        var preserved=game.Images.Count;game.Format="lotss-pc-content-30";game.PreviousContentIdentities=game.PreviousContentIdentities.Append(parent.Identity).Distinct(StringComparer.Ordinal).ToArray();
        try
        {
            using(var archive=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
            {
                void Write(string name,byte[] bytes){using var stream=archive.CreateEntry(name,CompressionLevel.Fastest).Open();stream.Write(bytes);}
                foreach(var image in game.Images)Write(image.Entry,parent.Pixels(image.Id));
                var art=new PcFieldArtConverter(source);var resources=art.Resources(1,16,true);var roomIndex=game.Rooms.FindIndex(r=>r.Door==50);var room=game.Rooms[roomIndex];
                game.Rooms[roomIndex]=room with{Npcs=room.Npcs.Select(n=>
                {
                    var table=0x020000|source.ReadWord(0x02806C+n.Type*2);
                    for(var pose=0;pose<(n.Type==38?4:2);pose++)
                    {
                        var id=$"field/npc/1/16/{n.Type}/{pose}";if(game.Images.Any(i=>i.Id==id))continue;
                        var image=art.Layout(0x020000|source.ReadWord(table+pose*2),resources.Vram,resources.Palette,1);var path="images/"+id+".rgba";
                        game.Images.Add(new(id,path,image.Width,image.Height,image.X,image.Y,Convert.ToHexString(SHA256.HashData(image.Pixels)),image.Priority));Write(path,image.Pixels);
                    }
                    return n with{Image=$"field/npc/1/16/{n.Type}/0"};
                }).ToArray()};
                // Native65 writes white only to map colors32..95. Preserve
                // palette-zero pixels and all sprite colors/priority metadata.
                var map=game.Map(52);var original=new OriginalFieldMap(source,52,alternate:true);var baseImage=parent.Image(map.Atlas);var flashed=parent.Pixels(map.Atlas).ToArray();
                var scratch=new byte[0x8000];var known=new bool[scratch.Length];var tiles=OriginalGraphicsDecompressor.Decode(source.ReadByte,0x08BF20,scratch,known);var seen=new HashSet<int>();
                for(var y=0;y<map.Height/8;y++)for(var x=0;x<map.Width/8;x++)
                {
                    var index=map.Tiles[y*(map.Width/8)+x];if(!seen.Add(index))continue;var tile=original.Sample(x*8,y*8)!.Value.Tile;
                    if(((tile>>10)&7)<2)continue;
                    for(var yy=0;yy<8;yy++)for(var xx=0;xx<8;xx++)
                    {
                        var tx=(tile&0x4000)!=0?7-xx:xx;var ty=(tile&0x8000)!=0?7-yy:yy;var at=(tile&1023)*32+ty*2;var bit=7-tx;
                        var color=((tiles[at]>>bit)&1)|(((tiles[at+1]>>bit)&1)<<1)|(((tiles[at+16]>>bit)&1)<<2)|(((tiles[at+17]>>bit)&1)<<3);if(color==0)continue;
                        var pixel=((index/(baseImage.Width/8)*8+yy)*baseImage.Width+index%(baseImage.Width/8)*8+xx)*4;flashed[pixel]=flashed[pixel+1]=flashed[pixel+2]=255;
                    }
                }
                var flashPath="images/"+game.Guru.FlashAtlas+".rgba";game.Images.Add(new(game.Guru.FlashAtlas,flashPath,baseImage.Width,baseImage.Height,0,0,Convert.ToHexString(SHA256.HashData(flashed)),baseImage.Priority));Write(flashPath,flashed);
                Write("game.json",JsonSerializer.SerializeToUtf8Bytes(game));
            }
            using(var verified=new PcContent(destination+".partial",intermediateFormat:30))Console.WriteLine($"Validated{game.Images.Count} images,{preserved} preserved,Guru upper room and source Nail record {game.Guru.Nail.Id}/{game.Guru.Nail.Level}/{game.Guru.Nail.Hp}HP.");
            File.Move(destination+".partial",destination);File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{game.Format,Images=game.Images.Count,PreservedImages=preserved,CpuExecuted=false,CopiesCartridge=false,ParentSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(previous))),OutputSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(destination)))},new JsonSerializerOptions{WriteIndented=true}));
        }
        catch{if(File.Exists(destination+".partial"))File.Delete(destination+".partial");throw;}
    }
}
