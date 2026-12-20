using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

// Reads existing reference captures and static resources into ordinary PC images.
// No original instruction interpreter, sound engine or CPU executes here.
internal static class PcEndingConverter
{
    internal static void Upgrade(string reference,string previous,string captures,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Preserve existing packs.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using var parent=new PcContent(previous,42);using var old=ZipFile.OpenRead(previous);using var json=old.GetEntry("game.json")!.Open();var game=JsonSerializer.Deserialize<PcGameData>(json)!;
        var data=new OriginalEffectData(File.ReadAllBytes(reference));
        if(data.ReadWord(0x008B54+17*2)!=0x96A5||data.ReadWord(0x038A11+75*2)!=0x8DE3||data.ReadWord(0x0AF0A0)!=0x1680)throw new InvalidDataException("Unexpected original ending data.");
        using var snapshot=JsonDocument.Parse(File.ReadAllText(Path.Combine(captures,"namek-first-ending-fast-native1814/frame1024/source-last.state.json")));
        var s=snapshot.RootElement;var vram=s.GetProperty("Vram").GetBytesFromBase64();var palette=s.GetProperty("Palette").GetBytesFromBase64();var display=s.GetProperty("Display").GetBytesFromBase64();
        if(vram.Length!=65536||palette.Length!=512||display[5]!=0)throw new InvalidDataException("Expected retained mode0 ending artwork.");
        var images=new Dictionary<string,byte[]>();
        void Image(string id,int w,int h,byte[] pixels,int ox=0,int oy=0){images.Add(id,pixels);game.Images.Add(new(id,"images/"+id+".rgba",w,h,ox,oy,Convert.ToHexString(SHA256.HashData(pixels))));}
        void Pixel(byte[] pixels,int at,int color)
        {var rgb=palette[(color&255)*2]|palette[(color&255)*2+1]<<8;for(var c=0;c<3;c++){var ch=(rgb>>(c*5))&31;pixels[at+c]=(byte)((ch<<3)|(ch>>2));}pixels[at+3]=255;}
        int TileColor(int tile,int x,int y,int baseAddress)
        {var a=(baseAddress+(tile&1023)*16+(y&7)*2)&65535;var bit=7-(x&7);return(vram[a]>>bit&1)|(vram[(a+1)&65535]>>bit&1)<<1;}
        (int W,int H,byte[] Pixels) Plane(int n)
        {
            var sc=display[7+n];var w=(sc&1)!=0?512:256;var h=(sc&2)!=0?512:256;var map=(sc&252)*512;var graphics=((display[11+n/2]>>((n&1)*4))&15)*8192;var rgba=new byte[w*h*4];
            for(var y=0;y<h;y++)for(var x=0;x<w;x++)
            {var cell=map+((x/256)+(y/256)*(w/256))*2048+((y/8%32)*32+x/8%32)*2;var word=vram[cell&65535]|vram[(cell+1)&65535]<<8;var c=TileColor(word,(word&16384)!=0?7-x:x,(word&32768)!=0?7-y:y,graphics);if(c!=0)Pixel(rgba,(y*w+x)*4,n*32+((word>>10)&7)*4+c);}
            return(w,h,rgba);
        }
        var e=game.Ending=new(){Near="ending/first/near",Far="ending/first/far",Frame="ending/first/frame",Font="ending/font",Staff="ending/staff",EndCard="ending/end-card"};
        e.Backdrop=new byte[4];Pixel(e.Backdrop,0,0);
        var near=Plane(2);Image(e.Near,near.W,near.H,near.Pixels);var far=Plane(3);Image(e.Far,far.W,far.H,far.Pixels);
        var frame=Plane(0);var border=new byte[256*224*4];for(var y=0;y<160;y++)for(var x=0;x<256;x++)if(x<28||x>=228||y<28||y>=156)frame.Pixels.AsSpan((y*frame.W+x)*4,4).CopyTo(border.AsSpan((y*256+x)*4,4));Image(e.Frame,256,224,border);
        var font=new byte[128*128*4];for(var tile=0;tile<256;tile++)for(var y=0;y<8;y++)for(var x=0;x<8;x++){var c=TileColor(tile,x,y,16384);if(c!=0)Pixel(font,(((tile/16*8+y)*128)+tile%16*8+x)*4,c);}Image(e.Font,128,128,font);
        var scratch=new EffectVmMemory(new byte[0x20000]);new OriginalGraphicsResourceLoader(data,scratch).LoadRaw(0x0AF0A0);var staff=scratch.Bytes.Slice(0x9000,0x1680).ToArray();var staffPixels=new byte[192*960*4];
        for(var y=0;y<960;y++)for(var x=0;x<192;x++){var at=(y/8*24+x/8)*2;var word=staff[at]|staff[at+1]<<8;var c=TileColor(word,(word&16384)!=0?7-x:x,(word&32768)!=0?7-y:y,16384);if(c!=0)Pixel(staffPixels,(y*192+x)*4,((word>>10)&7)*4+c);}Image(e.Staff,192,960,staffPixels);
        var painter=new PcFieldArtConverter(data);var objectPalette=new byte[512];palette.AsSpan(256,256).CopyTo(objectPalette);
        var layouts=new[]{(0x00BCA7,2),(0x00BC55,2),(0x00BD1B,4),(0x00BCF9,4),(0x00BD4D,0x46),(0x00BD4D,0x48),(0x00BD4D,0x4A)};
        e.Sprites=Enumerable.Range(0,layouts.Length).Select(i=>"ending/actor/"+i).ToArray();
        for(var i=0;i<layouts.Length;i++){var b=painter.Layout(layouts[i].Item1,vram,objectPalette,0,layouts[i].Item2);Image(e.Sprites[i],b.Width,b.Height,b.Pixels,b.X,b.Y);}
        var final=File.ReadAllBytes(Path.Combine(captures,"namek-second-ending-native1850/source-last.rgba"));if(final.Length!=256*224*4)throw new InvalidDataException("Missing retained original end-card pixels.");Image(e.EndCard,256,224,final);
        e.Bob=Enumerable.Range(0,256).Select(i=>{var x=(i*2)&255;if(x>=128)x=0;return(byte)(data.ReadByte(0x0481FE+x)>>6);}).ToArray();
        var credits=new List<PcEndingCredit>();
        void Compile(int pointer,int start,int end)
        {
            var cursor=0x548;var delay=0;var visible=new List<int>();
            for(var t=start;t<end;t++)
            {
                if(t<256||(t&7)!=0)continue;
                if(delay>0){if(--delay>0)continue;foreach(var i in visible)credits[i]=credits[i] with{End=t};visible.Clear();}
                var c=data.ReadByte(pointer++);
                if(c==255){var next=data.ReadByte(pointer);if(next==0){pointer--;delay=18;}else if(next==255){pointer++;delay=16;cursor=0x548;}else cursor=(cursor&0xFFC0)+0x88;continue;}
                if(c>=160)throw new InvalidDataException("Ending text contains an unconverted accent command.");
                visible.Add(credits.Count);credits.Add(new(t,end,(cursor%64)/2*8,(cursor/64)*8,c));cursor+=2;
            }
        }
        Compile(0x00BD87,0,0xF00);Compile(0x00BEC7,0x1FE0,0x2BA0);e.Credits=credits.ToArray();
        game.Format="lotss-pc-content-43";game.PreviousContentIdentities=game.PreviousContentIdentities.Append(parent.Identity).Distinct(StringComparer.Ordinal).ToArray();
        using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {foreach(var item in game.Images){using var stream=output.CreateEntry(item.Entry,CompressionLevel.Fastest).Open();stream.Write(images.TryGetValue(item.Id,out var value)?value:parent.Pixels(item.Id));}using var document=output.CreateEntry("game.json",CompressionLevel.Fastest).Open();document.Write(JsonSerializer.SerializeToUtf8Bytes(game));}
        using(var check=new PcContent(destination+".partial",43))Console.WriteLine($"Validated {game.Images.Count} images, {images.Count} new ending layers/sprites, {e.Credits.Length} converted credit glyph placements.");
        File.Move(destination+".partial",destination);File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{game.Format,Images=game.Images.Count,PreservedImages=parent.Data.Images.Count,NewImages=images.Count,CpuExecuted=false,RuntimeCpuRequired=false,SourceCaptureUsed=true,ParentSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(previous))),OutputSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(destination)))},new JsonSerializerOptions{WriteIndented=true}));
    }
}
