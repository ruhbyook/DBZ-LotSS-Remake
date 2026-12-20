using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeDataCompiler;

// Development-only visible-record translation of native67. No CPU execution.
public static class PcPiccoloDepartureReference
{
    public sealed record Fighter(int Curve,int Id,int Level,int Hp,int Ki,int MaxHp,int MaxKi,long Bp,int Experience,int Status,int Cursor,int Defense,int Favorite,bool Unavailable);
    public static Fighter Values(PcGameData data,PcFighter p)
    {var b=p.ToRecord(data);return new(p.Curve!.Value,p.Id,p.Level,p.Hp,p.Ki,p.MaxHp,p.MaxKi,p.Bp,p.Experience,p.Status,p.ActionCursor,b.DefenseScale,b.FavoriteCardStyle,p.Unavailable||p.Hp==0);}
    public static Fighter[] Prepare(byte[] rom,PcGameData data,PcSave state)
    {
        var source=new OriginalEffectData(rom);var m=new EffectVmMemory(new byte[0x20000]);
        void Write(int at,PcFighter p)
        {
            var b=p.ToRecord(data);m.WriteByte(at,b.SlotFlags);m.WriteByte(at+1,p.Id);m.WriteByte(at+2,p.Level);m.WriteWord(at+3,p.Hp);m.WriteWord(at+5,p.Ki);m.WriteWord(at+7,(int)p.Bp);m.WriteByte(at+9,(int)(p.Bp>>16));m.WriteWord(at+10,p.MaxHp);m.WriteWord(at+12,p.MaxKi);m.WriteWord(at+15,p.Experience);m.WriteByte(at+17,p.Experience>>16);m.WriteByte(at+19,p.ActionCursor);m.WriteByte(at+23,b.DefenseScale);m.WriteByte(at+25,p.Status);m.WriteByte(at+27,b.FavoriteCardStyle);m.WriteByte(at+28,p.Curve!.Value);
        }
        foreach(var p in state.StoredParty)Write(0x2800+p.Curve!.Value*32,p);
        Write(0x2840,state.Party.Single());m.WriteByte(0x2841,0x3D);m.WriteByte(0x285B,0);
        for(var identity=3;identity<=6;identity++)
        {
            var at=0x2800+identity*32;if(m.ReadByte(at)>=192||m.ReadByte(at)<128)continue;
            for(var b=0;b<32;b++)m.WriteByte(0xB00+b,m.ReadByte(at+b));
            m.WriteByte(0x10,m.ReadByte(0x2842)-((m.ReadByte(0xB02)+1)&255));m.WriteByte(0xB01,source.ReadByte(0x03D249+identity));
            new OriginalPlayerLevelProgression(source,m,(_,_)=>{}).GrantLevels(0xB00);
            for(var b=0;b<32;b++)m.WriteByte(at+b,m.ReadByte(0xB00+b));
        }
        return state.StoredParty.Select(p=>p.Curve!.Value).Append(2).Distinct().Order().Select(c=>
        {var a=0x2800+c*32;return new Fighter(c,m.ReadByte(a+1),m.ReadByte(a+2),m.ReadWord(a+3),m.ReadWord(a+5),m.ReadWord(a+10),m.ReadWord(a+12),m.ReadLong(a+7),m.ReadLong(a+15),m.ReadByte(a+25),m.ReadByte(a+19),m.ReadByte(a+23),m.ReadByte(a+27),m.ReadByte(a)<192);}).ToArray();
    }
    public static byte[] ActorPixels(byte[] rom,PcNamekCutawayData d,PcNamekCutawayMotion actor,long clock)
    {
        var source=new OriginalEffectData(rom);var m=new EffectVmMemory(new byte[0x20000]);
        var gfx=new OriginalFieldGraphics(source,false);gfx.LoadGroup(0);gfx.LoadGroup(9);gfx.LoadGroup(15);
        m.WriteByte(0x1D2,0);m.WriteByte(0x1D3,15);gfx.LoadPalettes(m);m.WriteWord(0x4F,(int)clock);
        for(var i=0;i<128;i++)m.WriteByte(0x401+i*4,240);
        m.WriteByte(0x1671,actor.ActorType|128);m.WriteWord(0x1673,actor.ActorX);m.WriteWord(0x1675,actor.ActorY);m.WriteByte(0x1677,actor.ActorPose);
        m.WriteByte(0x1678,d.Actors[1].Type|128);m.WriteWord(0x167A,d.Actors[1].X);m.WriteWord(0x167C,actor.OtherY);m.WriteByte(0x167E,actor.OtherPose);
        // Untimed source03:B588 layout selection followed by the existing
        // pure00:85F5 writer. No CPU,scanline engine or emulator assembly.
        for(var offset=0;offset<14;offset+=7)
        {
            var pose=m.ReadByte(0x1677+offset);var table=0x020000|source.ReadWord(0x02806C+(m.ReadByte(0x1671+offset)&63)*2);
            var index=(pose&63)*2;if(pose<128)index+=((int)clock>>3)&2;
            var x=m.ReadWord(0x1673+offset);var y=m.ReadWord(0x1675+offset);if(x>=255||y>=255)continue;
            m.WriteWord(0,source.ReadWord(table+index));m.WriteByte(2,2);m.WriteByte(3,0);m.WriteByte(0x10,1);m.WriteByte(0x12,0);m.WriteWord(0x0C,x);m.WriteWord(0x0A,y);
            new OriginalSpriteLayoutWriter(source,m).AppendFieldLayout();
        }
        var pixels=new byte[256*224*4];var tiles=gfx.Vram.Span;
        for(var cursor=m.ReadWord(0x55)-4;cursor>=0;cursor-=4)
        {
            var packed=m.ReadByte(0x600+(cursor>>4))>>((cursor&12)>>1);var size=(packed&2)!=0?16:8;
            var px=m.ReadByte(0x400+cursor)+((packed&1)!=0?-256:0);var py=m.ReadByte(0x401+cursor);var flags=m.ReadByte(0x403+cursor);var tile=m.ReadByte(0x402+cursor)|((flags&1)<<8);
            for(var yy=0;yy<size;yy++)for(var xx=0;xx<size;xx++)
            {
                var dx=px+xx;var dy=py+yy;if((uint)dx>=256||(uint)dy>=224)continue;
                var x=(flags&64)!=0?size-1-xx:xx;var y=(flags&128)!=0?size-1-yy:yy;var t=((tile&496)|((tile+x/8)&15))+y/8*16;var at=(t&511)*32+(y&7)*2;var bit=7-(x&7);
                var color=((tiles[at]>>bit)&1)|(((tiles[at+1]>>bit)&1)<<1)|(((tiles[at+16]>>bit)&1)<<2)|(((tiles[at+17]>>bit)&1)<<3);if(color==0)continue;
                var bgr=m.ReadWord(0x300+((flags>>1)&7)*32+color*2);var dest=(dy*256+dx)*4;
                for(var c=0;c<3;c++){var channel=(bgr>>(c*5))&31;pixels[dest+c]=(byte)((channel<<3)|(channel>>2));}pixels[dest+3]=255;
            }
        }
        return pixels;
    }
    // Direct translation of04:BE99..BF71 state/word writes,independent of PC motion.
    public static bool Motion(EffectVmMemory m,int clock)
    {
        int B(int a)=>m.ReadByte(a);int W(int a)=>m.ReadWord(a);void SB(int a,int v)=>m.WriteByte(a,v);void SW(int a,int v)=>m.WriteWord(a,v);
        switch(B(0x1220))
        {
            case 0:
                if(W(0x167C)>=0x50){SB(0x1220,B(0x1220)+1);SB(0x167E,B(0x167E)|128);}if((clock&1)==0)SW(0x167C,W(0x167C)+1);break;
            case 1:
                if(W(0x1673)>=0x84){SW(0x1673,W(0x1673)-4);SW(0x1A2,W(0x1A2)-4);break;}
                SB(0x1221,B(0x1221)+1);if(B(0x1221)<0x30){SB(0x1677,0x80);break;}
                SB(0x1A3,0);if(W(0x1675)<0x80){if((clock&1)!=0)SW(0x1675,W(0x1675)+1);SB(0x1677,0x81);}
                else{SB(0x1220,B(0x1220)+1);SB(0x1221,0);SB(0x1671,0x93);SB(0x1677,0x82);}break;
            case 2:
                var ready=B(0x1221)>=0x20;if(ready){m.WriteWord(0x72C,0xCD);SB(0x1220,B(0x1220)+1);}SB(0x1221,B(0x1221)+1);return ready;
            default:throw new InvalidOperationException("No moving source control stage.");
        }
        return false;
    }
}
