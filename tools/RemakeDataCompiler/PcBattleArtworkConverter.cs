using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

public static class PcBattleArtworkConverter
{
    public static void Upgrade(string romPath,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Choose a fresh content output.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        var source=new OriginalEffectData(File.ReadAllBytes(romPath));using var parent=new PcContent(previous);var d=parent.Data;
        var added=new Dictionary<string,byte[]>();
        void Image(string id,int w,int h,byte[] bytes)
        {var entry="images/"+id+".rgba";d.Images.Add(new(id,entry,w,h,0,0,Convert.ToHexString(SHA256.HashData(bytes))));added.Add(entry,bytes);}
        var a=new PcBattleArtwork{MapFlags=Enumerable.Range(0,64).Select(i=>source.ReadByte(0x02E41B+i)).ToArray(),MapBackgrounds=Enumerable.Range(0,35).Select(i=>source.ReadByte(0x1D9532+i)).ToArray(),LargeActors=Enumerable.Range(0,106).Select(i=>source.ReadByte(0x0D8200+i)).ToArray()};
        a.Backgrounds=Enumerable.Range(0,20).Select(i=>"battle/arena/"+i).ToArray();
        foreach(var index in Enumerable.Range(0,20))Image(a.Backgrounds[index],256,224,Background(source,index));
        var fontMemory=new EffectVmMemory(new byte[0x20000]);new OriginalGraphicsResourceLoader(source,fontMemory).LoadPlanar(0x088000,0x9000);
        var font=fontMemory.Bytes.Slice(0x9000,fontMemory.ReadWord(0x89)).ToArray();
        var cards=new List<string>();var layouts=new List<(string Id,ushort[] Words)>();var memory=new EffectVmMemory(new byte[0x20000]);
        for(var attack=0;attack<9;attack++)for(var defense=0;defense<9;defense++)for(var style=0;style<8;style++)
        {
            for(var at=0x3000;at<0x3800;at++)memory.WriteByte(at,0);memory.WriteWord(0x141,0);memory.WriteByte(0x140,0);memory.WriteByte(0x143,attack);memory.WriteByte(0x144,defense);memory.WriteByte(0x145,style);DrawCard(source,memory,attack,defense,style);
            var positions=Enumerable.Range(0,1024).Where(i=>memory.ReadWord(0x3000+i*2)!=0).ToArray();
            var w=(positions.Max(i=>i%32)+1)*8;var h=(positions.Max(i=>i/32)+1)*8;
            a.CardWidth=Math.Max(a.CardWidth,w);a.CardHeight=Math.Max(a.CardHeight,h);
            var id=$"battle/cards/{attack}/{defense}/{style}";cards.Add(id);layouts.Add((id,Enumerable.Range(0,1024).Select(i=>(ushort)memory.ReadWord(0x3000+i*2)).ToArray()));
        }
        foreach(var layout in layouts)
        {
            var w=a.CardWidth;var h=a.CardHeight;var rgba=new byte[w*h*4];
            for(var y=0;y<h;y++)for(var x=0;x<w;x++)
            {
                var word=layout.Words[(y/8)*32+x/8];var xx=(word&0x4000)==0?x&7:7-(x&7);var yy=(word&0x8000)==0?y&7:7-(y&7);
                var at=(word&1023)*16+yy*2;if(at+1>=font.Length)throw new InvalidDataException("Card glyph outside converted font.");
                var color=(font[at]>>(7-xx)&1)|(font[at+1]>>(7-xx)&1)<<1;if(color==0)continue;
                var palette=((word>>10)&7)*4+color;var rgb=source.ReadWord(0x08DD44+palette*2);Pixel(rgba,(y*w+x)*4,rgb);
            }
            Image(layout.Id,w,h,rgba);
        }
        a.Cards=cards.ToArray();d.BattleArtwork=a;d.Format="lotss-pc-content-52";d.PreviousContentIdentities=d.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray();
        using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {
            foreach(var image in d.Images){using var stream=output.CreateEntry(image.Entry,CompressionLevel.Fastest).Open();stream.Write(added.TryGetValue(image.Entry,out var pixels)?pixels:parent.Pixels(image.Id));}
            using var document=output.CreateEntry("game.json",CompressionLevel.Fastest).Open();document.Write(JsonSerializer.SerializeToUtf8Bytes(d));
        }
        File.Move(destination+".partial",destination);
        Console.WriteLine($"Converted20 original battle backgrounds and648 exact card faces ({a.CardWidth}x{a.CardHeight}); retained{d.Images.Count-added.Count} images. No CPU/audio engine.");
    }
    public static byte[] Background(OriginalEffectData source,int index)
    {
        var memory=new EffectVmMemory(new byte[0x20000]);new PcBattleBackgroundReference(source,memory).InitializeIndex(index,index==10?2:0);
        var vram=new byte[65536];memory.Bytes.Span.Slice(0x18000,0x4000).CopyTo(vram.AsSpan(0x8000));memory.Bytes.Span.Slice(0x1C000,0x3000).CopyTo(vram.AsSpan(0xD000));
        var palette=memory.Bytes.Slice(0x200,512).ToArray();var video=new OriginalVideoMemory(vram,palette,new byte[544]);
        return OriginalMode0Renderer.Render(video,[new(0x3C,2),new(0x61,3),new(0x69,4),new(0x73,5)],12,0,true);
    }
    // Original1D battle-HUD resource composition, without video/game services.
    private static void DrawCard(OriginalEffectData source,EffectVmMemory memory,int attack,int defense,int style)
    {
        OriginalHudResource.Draw(source,memory,0x27,0,8);
        OriginalHudResource.Draw(source,memory,attack+0xF,0,8);
        OriginalHudResource.Draw(source,memory,style==7?0x43:style+0x20,0x82,null);
        OriginalHudResource.Draw(source,memory,defense+0x17,0x104,8);
    }
    private static void Pixel(byte[] p,int at,int rgb)
    {for(var c=0;c<3;c++){var v=rgb>>(c*5)&31;p[at+c]=(byte)(v<<3|v>>2);}p[at+3]=255;}
}
