using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

internal static class PcSecondEndingVisualConverter
{
    internal static void Upgrade(string romPath,string parentPath,string captureRoot,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".conversion.json"))throw new IOException("Preserve prior ending candidates.");
        var rom=File.ReadAllBytes(romPath);if(Convert.ToHexString(SHA256.HashData(rom))!="F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C")throw new InvalidDataException("Changed second-ending source.");
        var source=new OriginalEffectData(rom);var painter=new PcFieldArtConverter(source);
        using var parent=new PcContent(parentPath,validateImagePixels:false,deferAnimations:true);if(parent.Data.Ending.Second.Native is not null)throw new InvalidDataException("Second-ending owner already exists.");
        var root=Path.Combine(captureRoot,"optional-finishing-hit-source");var report=File.ReadAllBytes(Path.Combine(root,"report.json"));using var document=JsonDocument.Parse(report);var authority=document.RootElement;
        if(!authority.GetProperty("passed").GetBoolean()||authority.GetProperty("romSha256").GetString()!="f5226e5174e8eee85ff4700a99be8e35759f41419c97295c73dd33b3cd16010c"||authority.GetProperty("nativeCoreSha256").GetString()!="ef64641eff824c8ca772b6e71ad144689d4d146f991da850bfa1eeb465125ab2")throw new InvalidDataException("Changed second-ending authority.");
        var provenance=new List<object>();
        (byte[] Picture,byte[] Video,byte[] Palette,JsonElement Registers) Load(int frame)
        {
            var prefix=Path.Combine(root,$"frame{frame:0000}");var row=authority.GetProperty("rows").EnumerateArray().Single(r=>r.GetProperty("frame").GetInt32()==frame);
            var p=File.ReadAllBytes(prefix+".argb32");var m=File.ReadAllBytes(prefix+".wram");var v=File.ReadAllBytes(prefix+".vram");var pal=File.ReadAllBytes(prefix+".cgram");using var regs=JsonDocument.Parse(File.ReadAllBytes(prefix+".registers.json"));
            if(p.Length!=256*239*4||v.Length!=65536||pal.Length!=512||m[0x24]!=18||m[0x25]!=3||!Convert.ToHexString(SHA256.HashData(p)).Equals(row.GetProperty("argbSha256").GetString(),StringComparison.OrdinalIgnoreCase)||!Convert.ToHexString(SHA256.HashData(m)).Equals(row.GetProperty("wramSha256").GetString(),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Changed second-ending observation.");
            provenance.Add(new{Frame=frame,VideoSha256=Convert.ToHexString(SHA256.HashData(v)),PaletteSha256=Convert.ToHexString(SHA256.HashData(pal)),PictureSha256=Convert.ToHexString(SHA256.HashData(p))});return(p,v,pal,regs.RootElement.Clone());
        }
        static void Pixel(byte[] target,int at,byte[] palette,int color)
        {var rgb=palette[color*2]|palette[color*2+1]<<8;for(var c=0;c<3;c++){var v=(rgb>>(c*5))&31;target[at+c]=(byte)((v<<3)|(v>>2));}target[at+3]=255;}
        static int Color(byte[] v,int tile,int x,int y,int graphics,int bits)
        {var a=(graphics+(tile&1023)*bits*8+(y&7)*2)&65535;var b=7-(x&7);var c=(v[a]>>b&1)|(v[(a+1)&65535]>>b&1)<<1;if(bits==4)c|=(v[(a+16)&65535]>>b&1)<<2|(v[(a+17)&65535]>>b&1)<<3;return c;}
        static PcEndingSprite Plane(byte[] video,byte[] palette,JsonElement registers,int layer)
        {
            var size=registers.GetProperty($"BG{layer+1}_SCSIZE").GetInt32();var w=(size&1)!=0?512:256;var h=(size&2)!=0?512:256;
            var map=registers.GetProperty($"BG{layer+1}_SCADDR").GetInt32()*512;var graphics=registers.GetProperty($"BG{layer+1}_TDADDR").GetInt32()*8192;var bits=layer==2?2:4;var p=new byte[w*h*4];
            for(var y=0;y<h;y++)for(var x=0;x<w;x++)
            {var a=(map+(x/256+y/256*(w/256))*2048+(y/8%32*32+x/8%32)*2)&65535;var word=video[a]|video[(a+1)&65535]<<8;var c=Color(video,word,(word&16384)!=0?7-x:x,(word&32768)!=0?7-y:y,graphics,bits);if(c!=0)Pixel(p,(y*w+x)*4,palette,((word>>10)&7)*(1<<bits)+c);}
            return new(w,h,0,0,p);
        }
        PcEndingSprite Layout(int address,byte[] video,byte[] palette)
        {var a=painter.Layout(address,video,palette.AsSpan(256,256).ToArray(),0);return new(a.Width,a.Height,a.X,a.Y,a.Pixels);}
        static byte[] Frame(byte[] picture,byte[] palette,int x0,int y0,int x1,int y1)
        {
            var colors=Enumerable.Range(9,3).Select(i=>palette[i*2]|palette[i*2+1]<<8).ToHashSet();var p=new byte[256*239*4];
            // Only the static eight-pixel border strip and its three colours;
            // no actors, background, captions or source runtime state survive.
            for(var y=y0;y<y1;y++)for(var x=x0;x<x1;x++)
            {if(x>=x0+8&&x<x1-8&&y>=y0+8&&y<y1-8)continue;var at=(y*256+x)*4;var rgb=(picture[at+2]>>3)|((picture[at+1]>>3)<<5)|((picture[at]>>3)<<10);if(!colors.Contains(rgb))continue;p[at]=picture[at+2];p[at+1]=picture[at+1];p[at+2]=picture[at];p[at+3]=255;}
            return p;
        }
        var d=new PcSecondEndingVisualData{FontLevels=Enumerable.Repeat((byte)31,2928).ToArray()};var scenes=new List<PcSecondEndingVisualScene>();
        foreach(var frame in new[]{945,1792,2816})
        {
            var a=Load(frame);var backdrop=new byte[4];Pixel(backdrop,0,a.Palette,0);
            var sprites=new[]{0x04EF91,0x04F093,0x04F195,0x04F293,0x04F395,0x04F4A1}.Select(address=>Layout(address,a.Video,a.Palette)).ToArray();scenes.Add(new(Plane(a.Video,a.Palette,a.Registers,0),backdrop,sprites));
            if(frame==1792)d.Stars=Enumerable.Range(0,6).Select(i=>Layout(source.ReadWord(0x00F77F+i*2),a.Video,a.Palette)).ToArray();
            if(frame==945)
            {
                d.LandscapeFrame=Frame(a.Picture,a.Palette,48,23,208,151);var p=new byte[128*128*4];
                for(var tile=0;tile<256;tile++)for(var y=0;y<8;y++)for(var x=0;x<8;x++){var c=Color(a.Video,tile,x,y,16384,2);if(c!=0)Pixel(p,((tile/16*8+y)*128+tile%16*8+x)*4,a.Palette,c);}d.Font=new(128,128,0,0,p);
            }
        }
        d.Scenes=scenes.ToArray();var approach=Load(2497);d.Approach=Plane(approach.Video,approach.Palette,approach.Registers,0);d.ApproachBackdrop=new byte[4];Pixel(d.ApproachBackdrop,0,approach.Palette,0);d.SmallShip=Layout(0x00FCC1,approach.Video,approach.Palette);d.ApproachFrame=Frame(approach.Picture,approach.Palette,24,15,128,223);
        var credits=new List<PcEndingCredit>();var level=31;
        void Compile(int pointer,int start,int end)
        {
            var cursor=0x548;var delay=0;var visible=new List<int>();
            for(var t=start;t<end;t++)
            {
                d.FontLevels[t]=(byte)level;if(t<256)continue;if(delay is>0 and<4)level=Math.Max(0,level-1);if((t&7)!=0)continue;
                if(delay>0){if(--delay==0){foreach(var index in visible)credits[index]=credits[index] with{End=t+1};visible.Clear();level=31;}continue;}
                var value=source.ReadByte(pointer++);
                if(value==255){var next=source.ReadByte(pointer);if(next==0){pointer--;delay=18;}else if(next==255){pointer++;delay=16;cursor=0x548;}else cursor=(cursor&0xFFC0)+0x88;continue;}
                visible.Add(credits.Count);credits.Add(new(t+1,end,(cursor%64)/2*8,cursor/64*8,value));cursor+=2;
            }
        }
        Compile(0x00BFB4,128,1008);Compile(0x00BFF0,1008,1776);Compile(0x00C052,1904,2927);d.Credits=credits.ToArray();d.Validate();
        using var archive=ZipFile.OpenRead(parentPath);using var stream=archive.GetEntry("game.json")!.Open();var game=JsonNode.Parse(stream)!.AsObject();game["Ending"]!["Second"]!["Native"]=JsonSerializer.SerializeToNode(d);
        foreach(var list in new[]{game["PreviousContentIdentities"]!.AsArray(),game["Opening"]!["CompatibleParentIdentities"]!.AsArray()})if(!list.Any(v=>v!.GetValue<string>()==parent.Identity))list.Add(parent.Identity);
        File.Copy(parentPath,destination);using(var output=ZipFile.Open(destination,ZipArchiveMode.Update)){output.GetEntry("game.json")!.Delete();using var manifest=output.CreateEntry("game.json",CompressionLevel.Optimal).Open();JsonSerializer.Serialize(manifest,game);}
        using var check=new PcContent(destination,validateImagePixels:false,deferAnimations:true);
        File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{Parent=parent.Identity,SecondEndingVersion=1,SourceReportSha256=Convert.ToHexString(SHA256.HashData(report)),Artwork=provenance,RuntimeSnapshotsImported=false,ExistingMediaUnchanged=true,PhysicalTimingQualified=false}));Console.WriteLine("Prepared native second-ending artwork and finite captions.");
    }
}
