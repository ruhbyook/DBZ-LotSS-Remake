using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
// Static decoded artwork only. No source CPU, video or sound engine executes.
internal static class PcSecondEndingConverter
{
    internal static void Upgrade(string reference,string previous,string captures,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Preserve previous content packs.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using var parent=new PcContent(previous,43);using var archive=ZipFile.OpenRead(previous);using var doc=archive.GetEntry("game.json")!.Open();var game=JsonSerializer.Deserialize<PcGameData>(doc)!;
        var source=new OriginalEffectData(File.ReadAllBytes(reference));if(source.ReadWord(0x008B54+18*2)!=0x9730||source.ReadWord(0x009731)!=0xB340||source.ReadWord(0x00BB6B)!=0x0B6F)throw new InvalidDataException("Unexpected second-ending source.");
        var images=new Dictionary<string,byte[]>();
        void Image(string id,int w,int h,byte[] p,int ox=0,int oy=0){images.Add(id,p);game.Images.Add(new(id,"images/"+id+".rgba",w,h,ox,oy,Convert.ToHexString(SHA256.HashData(p))));}
        var second=game.Ending.Second=new(){Frame="ending/second/frame",Font="ending/second/font",SmallShip="ending/second/small-ship"};var scenes=new List<PcEndingBackdrop>();
        var painter=new PcFieldArtConverter(source);
        for(var n=0;n<3;n++)
        {
            using var snapshot=JsonDocument.Parse(File.ReadAllText(Path.Combine(captures,$"namek-second-ending-native1850/frame{new[]{256,1024,2048}[n]}/source-last.state.json")));var s=snapshot.RootElement;
            var v=s.GetProperty("Vram").GetBytesFromBase64();var pal=s.GetProperty("Palette").GetBytesFromBase64();var display=s.GetProperty("Display").GetBytesFromBase64();if(v.Length!=65536||pal.Length!=512||(display[5]&7)!=1)throw new InvalidDataException("Expected retained mode1 second-ending artwork.");
            void Pixel(byte[] p,int at,int color){var rgb=pal[(color&255)*2]|pal[(color&255)*2+1]<<8;for(var c=0;c<3;c++){var ch=(rgb>>(c*5))&31;p[at+c]=(byte)((ch<<3)|(ch>>2));}p[at+3]=255;}
            int Color(int tile,int x,int y,int address,int bits){var a=(address+(tile&1023)*bits*8+(y&7)*2)&65535;var bit=7-(x&7);var color=(v[a]>>bit&1)|(v[(a+1)&65535]>>bit&1)<<1;if(bits==4)color|=(v[(a+16)&65535]>>bit&1)<<2|(v[(a+17)&65535]>>bit&1)<<3;return color;}
            (int W,int H,byte[] P) Plane(int layer)
            {
                var sc=display[7+layer];var w=(sc&1)!=0?512:256;var h=(sc&2)!=0?512:256;var map=(sc&252)*512;var graphics=((display[11+layer/2]>>((layer&1)*4))&15)*8192;var bits=layer==2?2:4;var p=new byte[w*h*4];
                for(var y=0;y<h;y++)for(var x=0;x<w;x++){var a=map+(x/256+y/256*(w/256))*2048+(y/8%32*32+x/8%32)*2;var word=v[a&65535]|v[(a+1)&65535]<<8;var c=Color(word,(word&16384)!=0?7-x:x,(word&32768)!=0?7-y:y,graphics,bits);if(c!=0)Pixel(p,(y*w+x)*4,((word>>10)&7)*(1<<bits)+c);}return(w,h,p);
            }
            var ground=Plane(0);var sky=Plane(1);var g=$"ending/second/{n}/ground";var b=$"ending/second/{n}/sky";Image(g,ground.W,ground.H,ground.P);Image(b,sky.W,sky.H,sky.P);var backdrop=new byte[4];Pixel(backdrop,0,0);
            var sprites=new List<string>();var objectPalette=pal.AsSpan(256,256).ToArray();foreach(var address in new[]{0x04EF91,0x04F093,0x04F195,0x04F293,0x04F395,0x04F4A1}){var a=painter.Layout(address,v,objectPalette,0);var id=$"ending/second/{n}/ship/{sprites.Count}";Image(id,a.Width,a.Height,a.Pixels,a.X,a.Y);sprites.Add(id);}scenes.Add(new(g,b,backdrop,sprites.ToArray()));
            if(n==1)
            {
                var a=painter.Layout(0x00FCC1,v,objectPalette,0);Image(second.SmallShip,a.Width,a.Height,a.Pixels,a.X,a.Y);
                second.Stars=Enumerable.Range(0,6).Select(i=>"ending/second/star/"+i).ToArray();for(var i=0;i<6;i++){var star=painter.Layout(source.ReadWord(0x00F77F+i*2),v,objectPalette,0);Image(second.Stars[i],star.Width,star.Height,star.Pixels,star.X,star.Y);}
            }
            if(n==0)
            {
                var border=Plane(2);var p=new byte[256*224*4];for(var y=0;y<160;y++)for(var x=0;x<256;x++)if(x<52||x>=204||y<28||y>=148)border.P.AsSpan((y*border.W+x)*4,4).CopyTo(p.AsSpan((y*256+x)*4,4));Image(second.Frame,256,224,p);
                var font=new byte[128*128*4];for(var tile=0;tile<256;tile++)for(var y=0;y<8;y++)for(var x=0;x<8;x++){var c=Color(tile,x,y,16384,2);if(c!=0)Pixel(font,((tile/16*8+y)*128+tile%16*8+x)*4,c);}Image(second.Font,128,128,font);
            }
        }
        second.Scenes=scenes.ToArray();var credits=new List<PcEndingCredit>();
        void Compile(int pointer,int start,int end)
        {
            var cursor=0x548;var delay=0;var visible=new List<int>();
            for(var t=start;t<end;t++)
            {
                if(t<256||(t&7)!=0)continue;if(delay>0){if(--delay>0)continue;foreach(var i in visible)credits[i]=credits[i] with{End=t};visible.Clear();}
                var c=source.ReadByte(pointer++);if(c==255){var next=source.ReadByte(pointer);if(next==0){pointer--;delay=18;}else if(next==255){pointer++;delay=16;cursor=0x548;}else cursor=(cursor&0xFFC0)+0x88;continue;}
                if(c is >=160 and <232)throw new InvalidDataException("Unconverted second-ending accent command.");
                visible.Add(credits.Count);credits.Add(new(t,end,(cursor%64)/2*8,(cursor/64)*8,c));cursor+=2;
            }
        }
        Compile(0x00BFB4,128,0x3F0);Compile(0x00BFF0,0x3F0,0x6F0);Compile(0x00C052,0x770,0xB6F);second.Credits=credits.ToArray();
        game.Format="lotss-pc-content-44";game.PreviousContentIdentities=game.PreviousContentIdentities.Append(parent.Identity).Distinct(StringComparer.Ordinal).ToArray();
        using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create)){foreach(var item in game.Images){using var stream=output.CreateEntry(item.Entry,CompressionLevel.Fastest).Open();stream.Write(images.TryGetValue(item.Id,out var p)?p:parent.Pixels(item.Id));}using var document=output.CreateEntry("game.json",CompressionLevel.Fastest).Open();document.Write(JsonSerializer.SerializeToUtf8Bytes(game));}
        using(var check=new PcContent(destination+".partial",44))Console.WriteLine($"Validated {game.Images.Count} images; {images.Count} new second-ending images; {credits.Count} glyph placements.");
        File.Move(destination+".partial",destination);File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{game.Format,Images=game.Images.Count,PreservedImages=parent.Data.Images.Count,NewImages=images.Count,CpuExecuted=false,RuntimeCpuRequired=false,SourceCaptureUsed=true,ParentSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(previous))),OutputSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(destination)))},new JsonSerializerOptions{WriteIndented=true}));
    }
}
