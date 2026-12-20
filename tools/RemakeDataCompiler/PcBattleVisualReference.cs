using System.Security.Cryptography;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeDataCompiler;
public sealed class PcBattleVisualReference
{
    private readonly byte[] screens=[0x3C,0x61,0x69,0x73],tiles=[2,3,4,5];
    public void Writes(int frame,IReadOnlyList<OriginalPpuWrite> writes)
    {
        foreach(var w in writes)
            if(w.Register is >=0x2107 and <=0x210A)screens[w.Register-0x2107]=w.Value;
            else if(w.Register is 0x210B or 0x210C){var i=(w.Register-0x210B)*2;tiles[i]=(byte)(w.Value&7);tiles[i+1]=(byte)((w.Value>>4)&7);}
    }
    public string Key(EffectVmMemory m,OriginalVideoMemory v,byte[] palette)
    {
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);hash.AppendData(v.Vram.Span);hash.AppendData(palette);
        Span<byte> words=stackalloc byte[6];words[0]=screens[1];words[1]=tiles[1];words[2]=(byte)m.ReadWord(0x17DB);words[3]=(byte)(m.ReadWord(0x17DB)>>8);words[4]=(byte)m.ReadWord(0x17DD);words[5]=(byte)(m.ReadWord(0x17DD)>>8);hash.AppendData(words);return Convert.ToHexString(hash.GetHashAndReset());
    }
    public (byte[] Pixels,byte[] Depth) Overlay(EffectVmMemory m,OriginalVideoMemory v,byte[] palette)
    {
        var pixels=new byte[256*128*4];var depth=new byte[256*128];var screen=screens[1];var mapBase=(screen>>2)*2048;var columns=(screen&1)!=0?64:32;var rows=(screen&2)!=0?64:32;var tileBase=tiles[1]*8192;var memory=v.Vram.Span;
        for(var y=0;y<128;y++)for(var x=0;x<256;x++)
        {
            var bx=(x+m.ReadWord(0x17DB))&65535;var by=(y+41+m.ReadWord(0x17DD))&65535;var tx=(bx>>3)&(columns-1);var ty=(by>>3)&(rows-1);
            var at=(mapBase+((ty>>5)*(columns>>5)+(tx>>5))*2048+((ty&31)*32+(tx&31))*2)&65535;var word=memory[at]|memory[(at+1)&65535]<<8;
            var xx=(word&0x4000)==0?bx&7:7-(bx&7);var yy=(word&0x8000)==0?by&7:7-(by&7);at=(tileBase+(word&1023)*16+yy*2)&65535;
            var color=(memory[at]>>(7-xx)&1)|(memory[(at+1)&65535]>>(7-xx)&1)<<1;if(color==0)continue;
            var offset=(((word>>10)&7)*4+color)*2;var rgb=palette[offset]|palette[offset+1]<<8;var target=(y*256+x)*4;
            for(var c=0;c<3;c++){var value=rgb>>(c*5)&31;pixels[target+c]=(byte)(value<<3|value>>2);}pixels[target+3]=255;depth[y*256+x]=(byte)((word&8192)==0?7:10);
        }
        return(pixels,depth);
    }
    public byte[] ReferenceScene(EffectVmMemory m,OriginalVideoMemory video,byte[] palette,bool fill)
    {
        var colors=video.Cgram.ToArray();palette.CopyTo(colors,64);if(fill&&(m.ReadByte(0xB0)&2)!=0){colors[0]=palette[0];colors[1]=palette[1];}
        var oam=video.Oam.ToArray();for(var at=m.ReadWord(0x55);at<512;at+=4)oam[at+1]=240;
        var view=new OriginalVideoMemory(video.Vram.Span,colors,oam);var layers=Enumerable.Range(0,4).Select(i=>new OriginalMode0Layer(screens[i],tiles[i],(ushort)m.ReadWord(0x17D7+i*4),(ushort)m.ReadWord(0x17D9+i*4))).ToArray();
        return OriginalMode0Renderer.Render(view,layers,(byte)((m.ReadByte(0xB0)&2)|16),opaqueBackdrop:fill).AsSpan(40*256*4,128*256*4).ToArray();
    }
    public byte[] ReferenceOverlay(EffectVmMemory m,OriginalVideoMemory video,byte[] palette)
    {
        var colors=video.Cgram.ToArray();palette.CopyTo(colors,64);var view=new OriginalVideoMemory(video.Vram.Span,colors,video.Oam.Span);
        var layers=Enumerable.Range(0,4).Select(i=>new OriginalMode0Layer(screens[i],tiles[i],(ushort)m.ReadWord(0x17D7+i*4),(ushort)m.ReadWord(0x17D9+i*4))).ToArray();
        return OriginalMode0Renderer.Render(view,layers,2).AsSpan(40*256*4,128*256*4).ToArray();
    }
}

public sealed class PcBattlePaletteSampler(OriginalEffectData data)
{
    public int[] Selectors {get;}=Enumerable.Range(0,33).Select(i=>(int)data.ReadByte(0x1D95CD+i)).Distinct().Order().ToArray();
    private readonly Dictionary<string,byte[][]> cache=[];
    public byte[][]? Current {get;private set;}
    public void Reset()=>Current=null;
    public int Style(int identity)
    {
        var selector=identity is 0x4B or 0x4F?0:data.ReadByte(0x1D95CD+data.ReadByte(0x1ECB09+identity*4));return Array.IndexOf(Selectors,selector);
    }
    public void Tick(int frame,EffectVmMemory m,OriginalPaletteTick tick)
    {
        if(!tick.Copies.Any(c=>c.Destination<0x280&&c.Destination+c.Length>0x240))return;
        if(m.ReadByte(0x153D)!=0)throw new NotSupportedException("Flash palette variants require their own source owner.");
        var active=(m.ReadByte(0x14C2)&1)==0?0x1400:0x1440;
        var key=string.Join(',',new[]{m.ReadByte(0x51),m.ReadByte(0xB0),m.ReadByte(0xB7),m.ReadByte(0x1E7),m.ReadByte(0x1502),m.ReadByte(0x1503),m.ReadByte(0x1504),m.ReadByte(0x1505),m.ReadByte(active+0x12),m.ReadByte(active+0x1B)});
        if(!cache.TryGetValue(key,out var palettes))
        {
            palettes=new byte[Selectors.Length][];
            for(var style=0;style<Selectors.Length;style++)
            {
                var scratch=new EffectVmMemory(m.Bytes.Span[..0x2000]);scratch.WriteByte(active+0x20,0);scratch.WriteByte(active+0x34,Enumerable.Range(0,33).First(f=>data.ReadByte(0x1D95CD+f)==Selectors[style]));
                new OriginalPaletteAnimation(data,scratch).ExecuteTick();palettes[style]=scratch.Bytes.Slice(0x240,64).ToArray();
            }
            cache.Add(key,palettes);
        }
        Current=palettes;
    }
}
