using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
public static class PcOpeningCaptionConverter
{
    public static void Upgrade(string rom,string previous,string destination)
    {
        if(File.Exists(destination)||File.Exists(destination+".partial"))throw new IOException("Choose fresh caption assets.");Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        using var parent=new PcContent(previous,47);using var zip=ZipFile.OpenRead(previous);using var json=zip.GetEntry("game.json")!.Open();var game=JsonSerializer.Deserialize<PcGameData>(json)!;var added=new Dictionary<string,byte[]>();var preserved=game.Images.Count;
        void Image(string id,int w,int h,byte[] pixels,int ox=0,int oy=0){var entry="caption/"+added.Count+".rgba";added.Add(entry,pixels);game.Images.Add(new(id,entry,w,h,ox,oy,Convert.ToHexString(SHA256.HashData(pixels))));}
        var source=new OriginalEffectData(File.ReadAllBytes(rom));var memory=new EffectVmMemory(new byte[0x20000]);var loader=new OriginalGraphicsResourceLoader(source,memory);
        loader.LoadPlanar(0x13EA49,0x9000);var tiles=memory.Bytes.Slice(0x9000,memory.ReadWord(0x89)).ToArray();var lineWhite=source.ReadByte(0x048FC2+4)!=0;
        for(var frame=0;frame<12;frame++)
        {
            var rgba=new byte[256*239*4];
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
                        var dx=left+x;var dy=py+y;if((uint)dx>=256||(uint)dy>=239)continue;var xx=(attributes&64)==0?x:size-1-x;var yy=(attributes&128)==0?y:size-1-y;var t=((tile&0x1F0)|((tile+xx/8)&15))+yy/8*16;var off=((t*32+(yy&7)*2)-0x2000)&65535;var bit=7-(xx&7);if(off+17>=tiles.Length)continue;
                        var c=((tiles[off]>>bit)&1)|(((tiles[off+1]>>bit)&1)<<1)|(((tiles[off+16]>>bit)&1)<<2)|(((tiles[off+17]>>bit)&1)<<3);if(c==0)continue;
                        if(c!=1||((attributes>>1)&7)!=4)throw new InvalidDataException("Opening line uses an unaudited source palette.");Pixel(rgba,(dy*256+dx)*4,lineWhite?32767:0);
                    }
                }
            }
            Image($"story/opening239/lines/{frame}",256,239,rgba,0,0);
        }

        game.Opening!.Lines=Enumerable.Range(0,12).Select(i=>$"story/opening239/lines/{i}").ToArray();
        game.Opening.Caption=Resolve(source,(id,pixels)=>Image(id,8,8,pixels));
        game.Opening.CompatibleParentIdentities=game.Opening.CompatibleParentIdentities.Append(game.Opening.PreservedParentIdentity!).Append(parent.Identity).Distinct().ToArray();
        game.Format="lotss-pc-content-48";game.PreviousContentIdentities=game.PreviousContentIdentities.Append(parent.Identity).Distinct().ToArray();
        using(var output=ZipFile.Open(destination+".partial",ZipArchiveMode.Create))
        {foreach(var image in game.Images){using var stream=output.CreateEntry(image.Entry,CompressionLevel.Fastest).Open();stream.Write(added.TryGetValue(image.Entry,out var pixels)?pixels:parent.Pixels(image.Id));}using var document=output.CreateEntry("game.json",CompressionLevel.Fastest).Open();document.Write(JsonSerializer.SerializeToUtf8Bytes(game));}
        using(var check=new PcContent(destination+".partial",48))Console.WriteLine($"Validated {preserved} preserved images,{added.Count} native caption/239-line assets,seven pages.");File.Move(destination+".partial",destination);
        File.WriteAllText(destination+".conversion.json",JsonSerializer.Serialize(new{Passed=true,game.Format,PreservedImages=preserved,NewImages=added.Count,Height=239,CaptionPages=game.Opening.Caption.Pages.Length,OriginalCpuExecuted=false,AudioEngineExecuted=false,OfflineMessageResolverExecuted=true,OfflineRasterResolverExecuted=true,RuntimeRequiresRom=false,ParentSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(previous))),OutputSha256=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(destination)))},new JsonSerializerOptions{WriteIndented=true}));
    }
    public static PcOpeningCaptionData Resolve(OriginalEffectData source,Action<string,byte[]> image)
    {
        var memory=new EffectVmMemory(new byte[0x20000]);memory.WriteByte(0x1D0,2);memory.WriteByte(0x25,7);var setup=new OriginalOpeningHdma(source,memory).Initialize();
        var fontMemory=new EffectVmMemory(new byte[0x20000]);new OriginalGraphicsResourceLoader(source,fontMemory).LoadPlanar(0x088000,0x9000);var font=fontMemory.Bytes.Slice(0x9000,fontMemory.ReadWord(0x89)).ToArray();
        var palette=new byte[512];for(var i=0;i<64;i++)palette[i]=source.ReadByte(0x08DD44+i);var mode=7;var main=17;var address=0;var low=0;var high=false;
        void Port(int a,byte v){switch(a){case 0x2105:mode=v;break;case 0x212C:main=v;break;case 0x2121:address=v*2;high=false;break;case 0x2122:if(!high)low=v;else{palette[address&510]=(byte)low;palette[address|1]=(byte)(v&127);}address=(address+1)&511;high=!high;break;default:throw new InvalidDataException("Unsupported caption raster.");}}
        var dma=new OriginalDmaTransfers(a=>(byte)memory.ReadByte(a-0x7E0000),Port,_=>{});foreach(var item in setup)if(!dma.WriteRegister((ushort)item.Register,item.Value))Port(item.Register,item.Value);dma.WriteRegister(0x420C,240);dma.ResetHdmaFrame();dma.InitializeHdma();
        var palettes=new byte[239][];for(var y=0;y<239;y++){dma.RunHdmaLine();if(mode!=(y<159?7:9)||main!=(y<159?17:20))throw new InvalidDataException("Unsupported opening caption row split.");palettes[y]=palette.ToArray();}
        if(memory.ReadWord(0x124E)!=0||memory.ReadWord(0x1250)!=0)throw new InvalidDataException("Unexpected caption origin.");
        var images=new Dictionary<string,string>();PcCaptionCell Cell(int at,int word)
        {
            var x=(at%32)*8;var y=(at/32)*8-1;var pixels=new byte[256];
            if((word&0x2000)==0&&(word&1023)!=0)throw new InvalidDataException("Unmapped low-priority caption glyph.");
            for(var yy=0;yy<8;yy++)for(var xx=0;xx<8;xx++)
            {var row=y+yy;if(row<159||row>=239)continue;var line=yy^((word&32768)!=0?7:0);var bit=xx^((word&16384)!=0?0:7);var a=(word&1023)*16+line*2;if(a+1>=font.Length)throw new InvalidDataException("Caption glyph exceeds bundled font.");var color=(font[a]>>bit&1)|(font[a+1]>>bit&1)<<1;if(color==0)continue;color+=(word>>10&7)*4;var p=palettes[row];Pixel(pixels,(yy*8+xx)*4,p[color*2]|p[color*2+1]<<8);}
            var key=Convert.ToHexString(SHA256.HashData(pixels));if(!images.TryGetValue(key,out var id)){id="story/opening/caption/glyph/"+images.Count;images.Add(key,id);image(id,pixels);}return new(id,x,y);
        }
        PcCaptionCell[] Border()=>Enumerable.Range(20*32,10*32).Where(i=>memory.ReadWord(0x3000+i*2)!=0).Select(i=>Cell(i,memory.ReadWord(0x3000+i*2))).ToArray();
        var script=new OriginalBattleVisualScript(source,memory);script.InitializeFieldTable();script.Start(47);var runner=new PcCaptionMessageReference(source,memory);var result=new List<PcOpeningCaptionPage>();var page=new PcOpeningCaptionPage{SetupTicks=8};var steps=new List<PcCaptionStep>();var borderPending=true;
        for(var t=0;t<4096;t++)
        {
            memory.WriteWord(0x4F,t);memory.WriteByte(0x47,0);memory.WriteByte(0x48,0);memory.WriteByte(0x800,0);var phase=memory.ReadByte(0x71B)&15;
            if(phase is 2 or 3)
            {
                page.Steps=steps.ToArray();var arrow=memory.ReadWord(0x728)/2;page.Arrows=[Cell(arrow,0x2929),Cell(arrow,0x292A)];result.Add(page);if(result.Count==7)return new(){Pages=result.ToArray()};
                memory.WriteByte(0x47,128);runner.ExecuteTick();page=new(){SetupTicks=phase==3?8:0};steps=[];borderPending=phase==3;if(!borderPending)page.Border=Border();continue;
            }
            var before=memory.Bytes.Slice(0x3000,2048).ToArray();runner.ExecuteTick();
            if(borderPending){page.Border=Border();borderPending=false;}
            if(phase==1)
            {var cells=Enumerable.Range(20*32,10*32).Where(i=>memory.ReadWord(0x3000+i*2)!=(before[i*2]|before[i*2+1]<<8)).Select(i=>Cell(i,memory.ReadWord(0x3000+i*2))).ToArray();steps.Add(new(cells,memory.ReadByte(4) is 254 or 255));}
        }
        throw new InvalidDataException("Opening caption source did not resolve seven pages.");
    }
    private static void Pixel(byte[] pixels,int at,int rgb){for(var c=0;c<3;c++){var v=(rgb>>(c*5))&31;pixels[at+c]=(byte)(v<<3|v>>2);}pixels[at+3]=255;}
}
