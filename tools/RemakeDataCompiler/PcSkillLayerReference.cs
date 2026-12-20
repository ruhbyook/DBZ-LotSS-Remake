using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;
public sealed class PcSkillLayerReference(bool ownsAllBackgrounds=false,bool clipArenaHudRow=false)
{
    private readonly byte[] screens=[0x3C,0x61,0x69,0x73],tiles=[2,3,4,5];
    public bool Flashed {get;private set;}
    public void Palette(int frame,EffectVmMemory m,OriginalPaletteTick tick)=>Flashed=tick.Flashed;
    public void Writes(int frame,IReadOnlyList<OriginalPpuWrite> writes)
    {
        foreach(var w in writes)if(w.Register is >=0x2107 and <=0x210A)screens[w.Register-0x2107]=w.Value;else if(w.Register is 0x210B or 0x210C){var at=(w.Register-0x210B)*2;tiles[at]=(byte)(w.Value&7);tiles[at+1]=(byte)(w.Value>>4&7);}
    }
    public int TerrainMask(EffectVmMemory m)=>ownsAllBackgrounds?0:(m.ReadByte(0xB0)&((screens[2]==0x69&&tiles[2]==4?4:0)|(screens[3]==0x73&&tiles[3]==5?8:0)));
    private int DynamicMask(EffectVmMemory m)=>(m.ReadByte(0xB0)&14)&~TerrainMask(m);
    public string Key(EffectVmMemory m,OriginalVideoMemory v)
    {
        using var hash=System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
        hash.AppendData(v.Vram.Span);hash.AppendData(v.Cgram.Span);hash.AppendData(screens);hash.AppendData(tiles);hash.AppendData(m.Bytes.Span.Slice(0x17D7,16));hash.AppendData([(byte)DynamicMask(m)]);return Convert.ToHexString(hash.GetHashAndReset());
    }
    public (byte[] Pixels,byte[] Depth) Overlay(EffectVmMemory m,OriginalVideoMemory video)
        => Overlay(m,video,null);
    public (byte[] Pixels,byte[] Depth,byte[] Indices) IndexedOverlay(EffectVmMemory m,OriginalVideoMemory video)
    {
        var indices=new byte[256*128];
        var (pixels,depth)=Overlay(m,video,indices);
        return (pixels,depth,indices);
    }
    public (byte[] Pixels, byte[] Depth) UpperOverlay(EffectVmMemory memory, OriginalVideoMemory video)
        => Overlay(memory, video, null, 0, 40);
    public (byte[] Pixels, byte[] Depth, byte[] Indices) IndexedUpperOverlay(EffectVmMemory memory, OriginalVideoMemory video)
    {
        var indices=new byte[256*40];var (pixels,depth)=Overlay(memory,video,indices,0,40);
        return (pixels,depth,indices);
    }

    public string UpperKey(EffectVmMemory memory, OriginalVideoMemory video)
    {
        using var hash = System.Security.Cryptography.IncrementalHash.CreateHash(System.Security.Cryptography.HashAlgorithmName.SHA256);
        var mask = DynamicMask(memory);
        hash.AppendData([(byte)mask]);
        for (var layer = 1; layer < 4; layer++)
        {
            if ((mask & (1 << layer)) == 0) continue;
            hash.AppendData([screens[layer], tiles[layer]]);
            hash.AppendData(memory.Bytes.Span.Slice(0x17D7 + layer * 4, 4));
            hash.AppendData(video.Cgram.Span.Slice(layer * 64, 64));
            hash.AppendData(video.Vram.Span.Slice(tiles[layer] * 8192, 8192));
            var map = (screens[layer] & 0x7C) << 9;
            var length = 2048 << ((screens[layer] & 1) + ((screens[layer] >> 1) & 1));
            var first = Math.Min(length, 65536 - map);
            hash.AppendData(video.Vram.Span.Slice(map, first));
            if (first != length) hash.AppendData(video.Vram.Span.Slice(0, length - first));
        }
        return Convert.ToHexString(hash.GetHashAndReset());
    }

    private (byte[] Pixels,byte[] Depth) Overlay(EffectVmMemory m,OriginalVideoMemory video,byte[]? indices,
        int firstRow = 40, int height = 128)
    {
        var pixels=new byte[256*height*4];var depth=new byte[256*height];var memory=video.Vram.Span;var palette=video.Cgram.Span;var mask=DynamicMask(m);
        for(var layer=1;layer<4;layer++)
        {
            if((mask&(1<<layer))==0)continue;var screen=screens[layer];var mapBase=(screen>>2)*2048;var columns=(screen&1)!=0?64:32;var rows=(screen&2)!=0?64:32;var tileBase=tiles[layer]*8192;var sx=m.ReadWord(0x17D7+layer*4);var sy=m.ReadWord(0x17D9+layer*4);
            for(var y=0;y<(clipArenaHudRow&&firstRow==40?127:height);y++)for(var x=0;x<256;x++)
            {
                var bx=(x+sx)&65535;var by=(y+firstRow+1+sy)&65535;var tx=(bx>>3)&(columns-1);var ty=(by>>3)&(rows-1);var at=(mapBase+((ty>>5)*(columns>>5)+(tx>>5))*2048+((ty&31)*32+(tx&31))*2)&65535;var word=memory[at]|memory[(at+1)&65535]<<8;
                var level=(byte)(layer switch{1=>(word&8192)==0?7:10,2=>(word&8192)==0?2:5,_=>(word&8192)==0?1:4});var target=y*256+x;if(level<=depth[target])continue;
                var xx=(word&0x4000)==0?bx&7:7-(bx&7);var yy=(word&0x8000)==0?by&7:7-(by&7);at=(tileBase+(word&1023)*16+yy*2)&65535;var color=(memory[at]>>(7-xx)&1)|(memory[(at+1)&65535]>>(7-xx)&1)<<1;if(color==0)continue;
                var offset=(layer*32+((word>>10)&7)*4+color)*2;var rgb=palette[offset]|palette[offset+1]<<8;
                if(indices is not null)indices[target]=(byte)(offset/2);
                for(var c=0;c<3;c++){var value=rgb>>(c*5)&31;pixels[target*4+c]=(byte)(value<<3|value>>2);}pixels[target*4+3]=255;depth[target]=level;
            }
        }
        return(pixels,depth);
    }
    public byte[] UpperBackground(EffectVmMemory memory, OriginalVideoMemory video)
    {
        var oam = video.Oam.ToArray();
        for (var at = 0; at < 512; at += 4) oam[at + 1] = 240;
        var backgroundVideo = new OriginalVideoMemory(video.Vram.Span, video.Cgram.Span, oam);
        var layers = Enumerable.Range(0, 4).Select(index => new OriginalMode0Layer(screens[index], tiles[index],
            (ushort)memory.ReadWord(0x17D7 + index * 4), (ushort)memory.ReadWord(0x17D9 + index * 4))).ToArray();
        return OriginalMode0Renderer.Render(backgroundVideo, layers, (byte)DynamicMask(memory))
            .AsSpan(0, 40 * 256 * 4).ToArray();
    }

    public byte[] ReferenceUpper(EffectVmMemory memory, OriginalVideoMemory video, bool fill)
    {
        var oam = video.Oam.ToArray();
        for (var at = memory.ReadWord(0x55); at < 512; at += 4) oam[at + 1] = 240;
        var displayed = new OriginalVideoMemory(video.Vram.Span, video.Cgram.Span, oam);
        var backgrounds = Enumerable.Range(0, 4).Select(index => new OriginalMode0Layer(screens[index], tiles[index],
            (ushort)memory.ReadWord(0x17D7 + index * 4), (ushort)memory.ReadWord(0x17D9 + index * 4))).ToArray();
        return OriginalMode0Renderer.Render(displayed, backgrounds, (byte)(DynamicMask(memory) | 16), opaqueBackdrop: fill)
            .AsSpan(0, 40 * 256 * 4).ToArray();
    }

    public byte[] Reference(EffectVmMemory m,OriginalVideoMemory v,bool actors=false,bool fill=false)
    {
        var oam=v.Oam.ToArray();for(var at=actors?m.ReadWord(0x55):0;at<512;at+=4)oam[at+1]=240;
        var video=new OriginalVideoMemory(v.Vram.Span,v.Cgram.Span,oam);var layers=Enumerable.Range(0,4).Select(i=>new OriginalMode0Layer(screens[i],tiles[i],(ushort)m.ReadWord(0x17D7+i*4),(ushort)m.ReadWord(0x17D9+i*4))).ToArray();
        var rgba=OriginalMode0Renderer.Render(video,layers,(byte)(DynamicMask(m)|(actors?16:0)),opaqueBackdrop:fill).AsSpan(40*256*4,128*256*4).ToArray();
        // 1D8045/8052 and the observed mode04 HDMA switch to HUD at167.
        // New complete-arena owners retain that viewport; older producers
        // keep their original128-row convention through the defaultfalse.
        if(clipArenaHudRow)rgba.AsSpan(127*256*4,256*4).Clear();return rgba;
    }
}
