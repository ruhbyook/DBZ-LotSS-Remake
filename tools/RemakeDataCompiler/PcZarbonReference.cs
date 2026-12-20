using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;
// Offline data/routine oracle;no reference assembly or machine state enters the PC player.
public static class PcZarbonReference
{
    public static bool Defeat(byte[] rom,PcGameData d,PcSave s)
    {
        var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1A0,s.Map);m.WriteByte(0xEA3,s.Battle!.Encounter);
        for(var i=0;i<s.Party.Count;i++){var p=s.Party[i];var a=0xB00+i*32;m.WriteByte(a,p.ToRecord(d).SlotFlags);m.WriteByte(a+1,p.Id);m.WriteByte(a+24,128);}
        return !new OriginalBattleRoster(new OriginalEffectData(rom),m).CheckPlayerDefeat().Zero;
    }
    public static bool Arrival(EffectVmMemory m,int clock)
    {
        void B(int a,int v)=>m.WriteByte(a,v);void W(int a,int v)=>m.WriteWord(a,v);
        void Blink(){B(0x1678,(clock&1)!=0?0:0x83);B(0x167F,(clock&1)!=0?0:0xB4);}
        switch(m.ReadByte(0x1669)&127)
        {
            case 0:
                foreach(var a in new[]{0x1673,0x167A,0x1681})W(a,1000);
                W(0x167A,1256);W(0x1675,948);W(0x167C,984);W(0x1683,948);B(0x1671,0xB4);B(0x1678,0x83);B(0x167F,0xB4);B(0x1677,2);B(0x167E,0xC2);B(0x1685,0xC4);B(0x1669,129);break;
            case 1:
                foreach(var a in new[]{0x1673,0x167A,0x1681})W(a,m.ReadWord(a)-4);
                if(m.ReadWord(0x1673)<876){B(0x1669,130);B(0x1649,48);B(0x1677,0x80);B(0x1685,0xC5);}Blink();break;
            case 2:
                B(0x1649,m.ReadByte(0x1649)-1);if(m.ReadByte(0x1649)>=128){B(0x1649,0);B(0x1669,131);}Blink();break;
            case 3:
                B(0x167F,0);B(0x1677,0x81);W(0x1675,m.ReadWord(0x1675)+1);
                if(m.ReadWord(0x1675)>=984){B(0x1671,0x93);B(0x1677,0x84);B(0x1669,0);B(0x1678,0);return true;}break;
            default:throw new InvalidDataException("Source arrival phase.");
        }
        return false;
    }
    public static byte[] ActorPixels(byte[] rom,int type,int pose,int bank,bool pod=false)
    {
        var source=new OriginalEffectData(rom);var m=new EffectVmMemory(new byte[0x20000]);
        var gfx=new OriginalFieldGraphics(source,false);gfx.LoadGroup(1);gfx.LoadGroup((byte)(pod?17:11));if(pod)gfx.LoadGroup(3);else{gfx.LoadGroup(9);gfx.LoadGroup(15);}m.WriteByte(0x1D2,1);m.WriteByte(0x1D3,pod?17:11);gfx.LoadPalettes(m);
        var table=0x020000|source.ReadWord(0x02806C+type*2);m.WriteWord(0,source.ReadWord(table+pose*2));m.WriteByte(2,2);m.WriteByte(0x10,bank);m.WriteWord(0x0C,128);m.WriteWord(0x0A,112);new OriginalSpriteLayoutWriter(source,m).AppendFieldLayout();
        return OamPixels(m,gfx.Vram.Span,out _);
    }
    internal static byte[] OamPixels(EffectVmMemory m,ReadOnlySpan<byte> tiles,out byte[] priority)
    {
        var pixels=new byte[256*224*4];priority=new byte[256*224];
        for(var cursor=m.ReadWord(0x55)-4;cursor>=0;cursor-=4)
        {
            var packed=m.ReadByte(0x600+(cursor>>4))>>((cursor&12)>>1);var size=(packed&2)!=0?16:8;
            var px=m.ReadByte(0x400+cursor)+((packed&1)!=0?-256:0);var py=m.ReadByte(0x401+cursor);var flags=m.ReadByte(0x403+cursor);var tile=m.ReadByte(0x402+cursor)|((flags&1)<<8);
            for(var yy=0;yy<size;yy++)for(var xx=0;xx<size;xx++)
            {
                var dx=px+xx;var dy=py+yy;if(dx<0||dy<0||dx>=256||dy>=224)continue;
                var x=(flags&64)!=0?size-1-xx:xx;var y=(flags&128)!=0?size-1-yy:yy;var t=((tile&496)|((tile+x/8)&15))+y/8*16;var at=(t&511)*32+(y&7)*2;var bit=7-(x&7);
                var color=((tiles[at]>>bit)&1)|(((tiles[at+1]>>bit)&1)<<1)|(((tiles[at+16]>>bit)&1)<<2)|(((tiles[at+17]>>bit)&1)<<3);if(color==0)continue;
                var bgr=m.ReadWord(0x300+((flags>>1)&7)*32+color*2);var dest=(dy*256+dx)*4;
                for(var c=0;c<3;c++){var channel=(bgr>>(c*5))&31;pixels[dest+c]=(byte)((channel<<3)|(channel>>2));}pixels[dest+3]=255;priority[dest/4]=(byte)(3+((flags>>4)&3)*3);
            }
        }
        return pixels;
    }
}
