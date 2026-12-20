using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
public static class PcBattleMotionConverter
{
    public static void Upgrade(string rom,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial")||File.Exists(destination+".motion.json"))throw new IOException("Choose a fresh content output.");
        using var parent=new PcContent(previous);var d=parent.Data;
        if(d.BattleArtwork is not{} art||art.Poses is null||art.Motion is not null)throw new InvalidDataException("A pose-enabled arena parent is required.");
        var data=new OriginalEffectData(File.ReadAllBytes(rom));var graphics=data.CreateBattleGraphics();
        var bank=new PcBattleMotionData{LevelGroups=Enumerable.Range(0,64).Select(i=>data.ReadByte(0x1D9568+i)).ToArray(),EffectChoices=Enumerable.Range(0,40).Select(i=>data.ReadByte(0x1D95A9+i)).ToArray()};
        var clips=new List<PcMotionClip>();var tracks=new List<PcMotionTrack>();var ids=new Dictionary<string,int>();var unresolved=new List<object>();
        foreach(var flags in art.MapFlags.Distinct().Order())foreach(var air in new[]{false,true})foreach(var enemy in new[]{false,true})foreach(var strong in new[]{false,true})
        {
            var effects=Enumerable.Range(0,48).SelectMany(level=>Enumerable.Range(0,9).SelectMany(attack=>new[]{0,1,2,3,128,129,130,131}.Select(random=>bank.SelectEffect(level+1,attack,random,air,flags,100,100)))).Concat(new[]{19,20}).Distinct().Order();
            foreach(var effect in effects)for(var result=0;result<5;result++)
            {
                try
                {
                    var clip=PcPhysicalMotionReference.Build(data,effect,air,enemy,result,flags,strong,graphics);
                    var hash=Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(clip)));
                    if(!ids.TryGetValue(hash,out var index)){index=clips.Count;clips.Add(clip);ids.Add(hash,index);}
                    tracks.Add(new(effect,air,enemy,flags,strong,result,index));
                }
                catch(Exception ex)when(ex is NotSupportedException or InvalidDataException or InvalidOperationException){unresolved.Add(new{effect,air,enemy,flags,strong,result,reason=ex.Message});}
            }
        }
        bank.Tracks=tracks.ToArray();bank.Clips=clips.ToArray();
        var added=new Dictionary<string,byte[]>();bank.Planes=new string[20][];bank.Backdrops=new PcBattleBackdrop[20];
        for(var arena=0;arena<20;arena++)
        {
            bank.Planes[arena]=new string[4];
            var backdrop=new EffectVmMemory(new byte[0x20000]);new PcBattleBackgroundReference(data,backdrop).InitializeIndex(arena,arena==10?2:0);
            var rgb=backdrop.ReadWord(0x200);byte Expand(int v)=>(byte)((v&31)<<3|(v&31)>>2);bank.Backdrops[arena]=new(Expand(rgb),Expand(rgb>>5),Expand(rgb>>10));
            for(var layer=0;layer<4;layer++)
            {
                var id=$"battle/planes/{arena}/{layer}";var entry="images/"+id+".rgba";var pixels=Plane(data,arena,layer);
                bank.Planes[arena][layer]=id;d.Images.Add(new(id,entry,512,512,0,0,Convert.ToHexString(SHA256.HashData(pixels))));added.Add(entry,pixels);
            }
        }
        art.Motion=bank;d.PreviousContentIdentities=d.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray();
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using(var zip=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {
            foreach(var image in d.Images){using var bytes=zip.CreateEntry(image.Entry,CompressionLevel.Fastest).Open();bytes.Write(added.TryGetValue(image.Entry,out var pixels)?pixels:parent.Pixels(image.Id));}
            using var document=zip.CreateEntry("game.json",CompressionLevel.Fastest).Open();document.Write(JsonSerializer.SerializeToUtf8Bytes(d));
        }
        File.Move(destination+".partial",destination);File.WriteAllText(destination+".motion.json",JsonSerializer.Serialize(new{Converted=tracks.Count,UniqueClips=clips.Count,Frames=clips.Sum(c=>c.Frames.Length),Unresolved=unresolved,Planes=80,CpuExecuted=false,FullBattlePresentationComplete=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Converted {tracks.Count} source physical contexts/{clips.Count} shared clips,80 full scene priority planes; {unresolved.Count} explicit unresolved contexts. Original VM/hardware reference remains offline.");
    }
    public static byte[] Plane(OriginalEffectData data,int arena,int layer)
    {
        var m=new EffectVmMemory(new byte[0x20000]);new PcBattleBackgroundReference(data,m).InitializeIndex(arena,arena==10?2:0);
        var vram=new byte[65536];m.Bytes.Span.Slice(0x18000,0x4000).CopyTo(vram.AsSpan(0x8000));m.Bytes.Span.Slice(0x1C000,0x3000).CopyTo(vram.AsSpan(0xD000));
        var plane=new byte[512*512*4];var near=(layer&1)!=0;var high=layer>=2;
        var screen=near?0x69:0x73;var mapBase=(screen>>2)*2048;var columns=(screen&1)!=0?64:32;var rows=(screen&2)!=0?64:32;
        var tiles=(near?4:5)*8192;var paletteBase=(near?2:3)*32;
        for(var y=0;y<512;y++)for(var x=0;x<512;x++)
        {
            var tx=(x>>3)&(columns-1);var ty=(y>>3)&(rows-1);var map=(mapBase+((ty>>5)*(columns>>5)+(tx>>5))*2048+((ty&31)*32+(tx&31))*2)&65535;
            var word=vram[map]|vram[(map+1)&65535]<<8;if(((word&8192)!=0)!=high)continue;
            var xx=(word&16384)==0?x&7:7-(x&7);var yy=(word&32768)==0?y&7:7-(y&7);var at=(tiles+(word&1023)*16+yy*2)&65535;
            var color=(vram[at]>>(7-xx)&1)|(vram[(at+1)&65535]>>(7-xx)&1)<<1;if(color==0)continue;
            var index=paletteBase+((word>>10)&7)*4+color;var rgb=m.ReadWord(0x200+index*2);var target=(y*512+x)*4;
            for(var c=0;c<3;c++){var v=rgb>>(c*5)&31;plane[target+c]=(byte)(v<<3|v>>2);}plane[target+3]=255;
        }
        return plane;
    }
}
