using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

internal static class PcOpeningConverter
{
    internal static void Upgrade(string reference,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Choose fresh opening assets;previous content stays intact.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using var parent=new PcContent(previous,46);using var old=ZipFile.OpenRead(previous);using var doc=old.GetEntry("game.json")!.Open();var game=JsonSerializer.Deserialize<PcGameData>(doc)!;
        var added=new Dictionary<string,byte[]>();var preserved=game.Images.Count;
        void Image(string id,int w,int h,byte[] pixels,int ox,int oy)
        {var entry="opening/"+added.Count+".rgba";added.Add(entry,pixels);game.Images.Add(new(id,entry,w,h,ox,oy,Convert.ToHexString(SHA256.HashData(pixels))));}
        Populate(game,new OriginalEffectData(File.ReadAllBytes(reference)),Image);
        game.Opening!.PreservedParentIdentity=parent.Identity;
        game.Format="lotss-pc-content-47";game.PreviousContentIdentities=game.PreviousContentIdentities.Append(parent.Identity).Distinct(StringComparer.Ordinal).ToArray();
        using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {foreach(var image in game.Images){using var stream=output.CreateEntry(image.Entry,CompressionLevel.Fastest).Open();stream.Write(added.TryGetValue(image.Entry,out var pixels)?pixels:parent.Pixels(image.Id));}using var document=output.CreateEntry("game.json",CompressionLevel.Fastest).Open();document.Write(JsonSerializer.SerializeToUtf8Bytes(game));}
        using(var check=new PcContent(destination+".partial",47))Console.WriteLine($"Validated {preserved} preserved images and{added.Count} native opening assets.");
        File.Move(destination+".partial",destination);
        File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{game.Format,PreservedImages=preserved,NewImages=added.Count,Images=game.Images.Count,OriginalCpuExecuted=false,AudioEngineExecuted=false,RuntimeRequiresRom=false,ParentSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(previous))),OutputSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(destination)))},new JsonSerializerOptions{WriteIndented=true}));
    }
    internal static void Populate(PcGameData game,OriginalEffectData source,Action<string,int,int,byte[],int,int> image)
    {
        var data=new PcOpeningData{Lines=Enumerable.Range(0,12).Select(i=>$"story/opening/lines/{i}").ToArray(),Sine=Enumerable.Range(0,128).Select(i=>source.ReadByte(0x0481FE+i)).ToArray(),
            ZoomThresholds=Enumerable.Range(0,8).Select(i=>(int)source.ReadWord(0x040000|source.ReadWord(0x048D27+i*2))).ToArray(),ZoomSteps=Enumerable.Range(0,8).Select(i=>source.ReadByte(0x040002+source.ReadWord(0x048D27+i*2))).ToArray(),
            InitialAngle=source.ReadByte(0x048A8F+4),Music=source.ReadByte(0x049EB8)};
        var memory=new EffectVmMemory(new byte[0x20000]);var loader=new OriginalGraphicsResourceLoader(source,memory);new PcOpeningMapReference(source,memory).LoadMap();data.PaletteZero=memory.ReadWord(0x200);
        var bitmap=new byte[1024*1024*4];
        for(var y=0;y<1024;y++)for(var x=0;x<1024;x++)
        {var tile=memory.ReadByte(0x10000+((y/8)*128+x/8)*2);var color=memory.ReadByte(0x10001+(tile*64+(y&7)*8+(x&7))*2);if(color!=0)Pixel(bitmap,(y*1024+x)*4,memory.ReadWord(0x200+color*2));}
        image(data.Backdrop,1024,1024,bitmap,0,0);
        byte[] Fade(byte command,int initial)
        {var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x716,command);m.WriteByte(0x29,initial);var values=new List<byte>();for(var i=0;i<128&&m.ReadByte(0x716)!=0;i++){new OriginalFrameServices(source,m).ExecuteScreenFade();values.Add((byte)(m.ReadByte(0x29)&15));}if(m.ReadByte(0x716)!=0)throw new InvalidDataException("Unbounded opening fade.");return values.ToArray();}
        data.FadeIn=Fade(0x41,0);data.FadeOut=Fade(0x82,15);data.FieldFade=Fade(0x61,0);
        loader.LoadPlanar(0x13EA49,0x9000);var tiles=memory.Bytes.Slice(0x9000,memory.ReadWord(0x89)).ToArray();var lineWhite=source.ReadByte(0x048FC2+4)!=0;
        for(var frame=0;frame<12;frame++)
        {
            var rgba=new byte[256*224*4];
            for(var part=3;part>=0;part--)
            {
                var entry=0x13EB9F+source.ReadByte(0x048F62+frame*4+part)*8;var pointer=source.ReadWord(entry)|source.ReadByte(entry+2)<<16;var oy=source.ReadWord(entry+3);var ox=source.ReadWord(entry+5);var flags=source.ReadByte(entry+7);
                var size=(source.ReadByte(pointer)&1)==0?8:16;var pieces=new List<int>();for(var i=1;i<1024&&source.ReadByte(pointer+i)!=128;i+=4)pieces.Add(i);
                foreach(var i in pieces.AsEnumerable().Reverse())
                {
                    var py=(oy+(sbyte)source.ReadByte(pointer+i))&255;var px=source.ReadByte(pointer+i+3);if((flags&64)!=0)px=(byte)(248-px);
                    var left=ox+(sbyte)px;var attributes=((source.ReadByte(pointer+i+2)^flags)&254)|(source.ReadByte(pointer+i+2)&1)|(flags&1);var tile=source.ReadByte(pointer+i+1)|((attributes&1)<<8);
                    for(var y=0;y<size;y++)for(var x=0;x<size;x++)
                    {
                        var dx=left+x;var dy=py+y;if((uint)dx>=256||(uint)dy>=224)continue;var xx=(attributes&64)==0?x:size-1-x;var yy=(attributes&128)==0?y:size-1-y;var t=((tile&0x1F0)|((tile+xx/8)&15))+yy/8*16;var off=((t*32+(yy&7)*2)-0x2000)&65535;var bit=7-(xx&7);if(off+17>=tiles.Length)continue;
                        var c=((tiles[off]>>bit)&1)|(((tiles[off+1]>>bit)&1)<<1)|(((tiles[off+16]>>bit)&1)<<2)|(((tiles[off+17]>>bit)&1)<<3);if(c==0)continue;
                        if(c!=1||((attributes>>1)&7)!=4)throw new InvalidDataException("Opening line uses an unaudited source palette.");Pixel(rgba,(dy*256+dx)*4,lineWhite?32767:0);
                    }
                }
            }
            image(data.Lines[frame],256,224,rgba,0,0);
        }
        var heads=new List<PcOpeningHead>();var vram=new byte[65536];var palette=new byte[256];var decoder=new PcFieldArtConverter(source);
        for(var slot=0;slot<3;slot++)
        {
            var at=0x04A062+slot*4;var flags=source.ReadByte(at)|160;var identity=source.ReadByte(at+1);var destination=source.ReadWord(0x04A06E+slot*2);var layout=((destination&0xF00)>>8)+((destination&128)!=0?1:0);
            var pointer=source.ReadWord(0x02A3B4+identity*3)|source.ReadByte(0x02A3B4+identity*3+2)<<16;loader.LoadPlanar(pointer,0x9000);
            var alternate=(source.ReadWord(0x02A57C+identity/8)&source.ReadByte(0x039B9B+(identity&7)))!=0;var start=alternate?0x9100:0x9000;var local=(destination-0x6000)*2;
            memory.Bytes.Span.Slice(start,256).CopyTo(vram.AsSpan(local));memory.Bytes.Span.Slice(start+512,256).CopyTo(vram.AsSpan(local+512));
            var colors=0x090000|source.ReadWord(0x02A284+identity*2);for(var i=0;i<32;i++)palette[(flags&14)*16+i]=source.ReadByte(colors+i);
            var sprite=decoder.Layout(0x020000|source.ReadWord(0x02A264+layout*2),vram,palette,flags&1,flags&15);var id=$"story/opening/head/{slot}";image(id,sprite.Width,sprite.Height,sprite.Pixels,sprite.X,sprite.Y);
            heads.Add(new(id,source.ReadByte(at+3),(source.ReadByte(at+2)-1)&255));
        }
        data.Heads=heads.ToArray();game.Opening=data;
    }
    private static void Pixel(byte[] pixels,int at,int rgb)
    {for(var c=0;c<3;c++){var v=(rgb>>(c*5))&31;pixels[at+c]=(byte)((v<<3)|(v>>2));}pixels[at+3]=255;}
}
