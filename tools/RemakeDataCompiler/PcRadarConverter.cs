using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

public static class PcRadarConverter
{
    public static void Upgrade(string rom,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Choose fresh Radar content.");Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using var parent=new PcContent(previous,48);using var zip=ZipFile.OpenRead(previous);using var document=zip.GetEntry("game.json")!.Open();var game=JsonSerializer.Deserialize<PcGameData>(document)!;var added=new Dictionary<string,byte[]>();var preserved=game.Images.Count;
        void Image(string id,int w,int h,byte[] pixels){var entry="radar/"+added.Count+".rgba";added.Add(entry,pixels);game.Images.Add(new(id,entry,w,h,0,0,Convert.ToHexString(SHA256.HashData(pixels))));}
        game.Radar=Resolve(new OriginalEffectData(File.ReadAllBytes(rom)),Image);
        game.Format="lotss-pc-content-49";game.PreviousContentIdentities=game.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray();game.Opening!.CompatibleParentIdentities=game.Opening.CompatibleParentIdentities.Append(parent.Identity).Distinct().ToArray();
        using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {foreach(var image in game.Images){using var target=output.CreateEntry(image.Entry,CompressionLevel.Fastest).Open();target.Write(added.TryGetValue(image.Entry,out var pixels)?pixels:parent.Pixels(image.Id));}using var targetJson=output.CreateEntry("game.json",CompressionLevel.Fastest).Open();targetJson.Write(JsonSerializer.SerializeToUtf8Bytes(game));}
        using(var check=new PcContent(destination+".partial",49))Console.WriteLine($"Validated {preserved} preserved images and{added.Count} ordinary Radar images.");File.Move(destination+".partial",destination);
        File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{Passed=true,game.Format,PreservedImages=preserved,NewImages=added.Count,MapGroups=game.Radar.MapGroups.Length,SignalGroups=game.Radar.Groups.Length,OriginalCpuExecuted=false,AudioEngineExecuted=false,RuntimeRequiresRom=false,ParentSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(previous))),OutputSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(destination)))},new JsonSerializerOptions{WriteIndented=true}));
    }
    public static PcRadarData Resolve(OriginalEffectData source,Action<string,int,int,byte[]> image)
    {
        var r=new PcRadarData{MapGroups=Enumerable.Range(0,48).Select(i=>(int)source.ReadByte(0x1AF60A+i)).ToArray(),Radius=Enumerable.Range(0,24).Select(i=>source.ReadByte(0x1AF35F+i)).ToArray(),Groups=new PcRadarBall[7][]};
        for(var i=0;i<7;i++)
        {var points=new List<PcRadarBall>();var p=0x1A0000|source.ReadWord(0x1AF5C6+i*2);for(var n=0;n<8;n++,p+=5){var ball=source.ReadByte(p);if(ball>=128)break;points.Add(new(ball,source.ReadWord(p+1),source.ReadWord(p+3)));}r.Groups[i]=points.ToArray();}
        var memory=new EffectVmMemory(new byte[0x20000]);new OriginalGraphicsResourceLoader(source,memory).LoadPlanar(0x0CEBE6,0x9000);var tiles=memory.Bytes.Slice(0x9000,memory.ReadWord(0x89)).ToArray();
        if(tiles.Length!=1152)throw new InvalidDataException("Unexpected Radar graphics.");
        r.Faces=new string[8];r.Signals=new string[4];r.Centers=new string[4];
        for(var zoom=0;zoom<4;zoom++)
        {
            var palette=source.ReadWord(0x1AF252+zoom*3)|source.ReadByte(0x1AF254+zoom*3)<<16;
            byte[] Draw(int layout,int w,int h,int center)
            {
                memory.WriteWord(0,layout);memory.WriteByte(2,layout>>16);memory.WriteByte(3,0);memory.WriteByte(0xA,center);memory.WriteByte(0xC,center);memory.WriteByte(0x10,0);memory.WriteByte(0x12,0);memory.WriteWord(0x55,0);
                var count=new OriginalSpriteLayoutWriter(source,memory).AppendFieldLayout();var pixels=new byte[w*h*4];
                for(var i=count-1;i>=0;i--)
                {var tile=memory.ReadByte(0x402+i*4);var flags=memory.ReadByte(0x403+i*4);if(tile>=36||(flags&15)!=0)throw new InvalidDataException("Unexpected Radar sprite.");for(var y=0;y<8;y++)for(var x=0;x<8;x++)
                    {var dx=memory.ReadByte(0x400+i*4)+x;var dy=memory.ReadByte(0x401+i*4)+y;if(dx>=w||dy>=h)continue;var xx=(flags&64)==0?x:7-x;var yy=(flags&128)==0?y:7-y;var offset=tile*32+yy*2;var bit=7-xx;var c=((tiles[offset]>>bit)&1)|(((tiles[offset+1]>>bit)&1)<<1)|(((tiles[offset+16]>>bit)&1)<<2)|(((tiles[offset+17]>>bit)&1)<<3);if(c==0)continue;var color=source.ReadWord(palette+c*2);var dst=(dy*w+dx)*4;pixels[dst]=(byte)(((color&31)<<3)|((color&31)>>2));pixels[dst+1]=(byte)((((color>>5)&31)<<3)|(((color>>5)&31)>>2));pixels[dst+2]=(byte)((((color>>10)&31)<<3)|(((color>>10)&31)>>2));pixels[dst+3]=255;}}
                return pixels;
            }
            for(var alternate=0;alternate<2;alternate++){var id=$"radar/face/{zoom}/{alternate}";r.Faces[zoom*2+alternate]=id;image(id,256,239,Draw(alternate==0?0x1AF63A:0x1AF73C,256,239,128));}
            r.Signals[zoom]=$"radar/signal/{zoom}";r.Centers[zoom]=$"radar/center/{zoom}";image(r.Signals[zoom],8,8,Draw(0x1AF83E,8,8,4));image(r.Centers[zoom],8,8,Draw(0x1AF844,8,8,4));
        }
        return r;
    }
}
