using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

public sealed class OriginalFrameServices(OriginalEffectData data, EffectVmMemory memory)
{
    private int B(int a) => memory.ReadByte(a & 65535);
    private void B(int a,int v) => memory.WriteByte(a & 65535,v);
    private int W(int a) => memory.ReadWord(a & 65535);
    private void W(int a,int v) => memory.WriteWord(a & 65535,v);

    // 00:82D4, after the auto-controller read has completed.
    public void SampleControllers(ushort first,ushort second)
    {
        W(0x43,first); W(0x47,(first^W(0x4B))&first); W(0x4B,first);
        W(0x45,second); W(0x49,(second^W(0x4D))&second); W(0x4D,second);
    }

    public IReadOnlyList<OriginalPpuWrite> ExecuteScreenFade()
    {
        var writes=new List<OriginalPpuWrite>();
        if(B(0x716)==0) return writes;
        void Apply()
        {
            B(0x719,B(0x716)&31); B(0x29,B(0x718)); writes.Add(new(0x2100,(byte)B(0x29)));
        }
        switch(B(0x71A))
        {
            case 0:
                B(0x719,B(0x716)&31); B(0x718,B(0x29)&15); B(0x71A,B(0x716)<128?1:2); break;
            case 1:
                B(0x719,B(0x719)-1); if(B(0x719)!=0) break;
                B(0x718,B(0x718)+1); Apply();
                if(B(0x718)<15) break;
                B(0x71A,3); B(0x719,16); break;
            case 2:
                B(0x719,B(0x719)-1); if(B(0x719)!=0) break;
                B(0x718,B(0x718)-1); Apply();
                if(B(0x718)!=0) break;
                B(0x71A,3); B(0x719,16); break;
            case 3:
                B(0x719,B(0x719)-1); if(B(0x719)<128) break;
                if(B(0x716)<128) B(0x25,B(0x27));
                else { if(B(0x717)<128) B(0x24,B(0x24)|128); B(0x717,0); }
                B(0xD8C,0); B(0x719,0); B(0x716,0); B(0x71A,0); break;
            default: throw new NotSupportedException("Unmapped original screen-fade phase.");
        }
        return writes;
    }

    public IReadOnlyList<OriginalPpuWrite> ExecuteMosaic()
    {
        if((B(0x716)&32)==0) return [];
        B(0,B(0x718)+1); B(0x10,B(0xD8C)>=128?B(0xD8C)&15:15);
        return [new(0x2106,(byte)(((-B(0)&15)<<4)|B(0x10)))];
    }

    // The original compares the SPC echo, not an invented fixed-duration acknowledgement.
    public IReadOnlyList<OriginalPpuWrite> ExecuteSoundCommands(Func<byte,bool> echoMatches)
    {
        ArgumentNullException.ThrowIfNull(echoMatches);
        var writes=new List<OriginalPpuWrite>();
        void Port(int port,int value) => writes.Add(new(port,(byte)value));
        var command=B(0x1306);
        if(command!=0)
        {
            var send=command!=B(0x1307);
            if(!send)
            {
                B(0x1308,B(0x1308)+1);
                if(B(0x1308)==2) Port(0x2140,0);
                else send=B(0x1308)==4;
            }
            if(send)
            {
                Port(0x2140,command); B(0x1307,command);
                if(command==0x88) Port(0x2143,B(0x1318));
                B(0x1306,0); B(0x1308,0);
            }
        }
        if(B(0x1313)!=0)
        {
            if(!echoMatches((byte)B(0x1311)))
            {
                B(0x1313,B(0x1313)+1);
                if(B(0x1313)<3) return writes;
            }
            B(0x1313,0);
        }
        command=B(0x1309);
        if(command==B(0x1311))
        {
            if(command==0) return writes;
            Port(0x2141,0); B(0x1311,0); B(0x1313,B(0x1313)+1); return writes;
        }
        Port(0x2141,command); B(0x1311,command); B(0x1313,B(0x1313)+1);
        for(var i=0;i<7;i++) B(0x1309+i,B(0x130A+i));
        B(0x1310,0); return writes;
    }

    // 00:98D5: eight active UI objects, each refreshing a palette then appending its layout.
    public int ExecuteUiObjects()
    {
        var sprites=0;
        for(var slot=0;slot<32;slot+=4)
        {
            var flags=B(0xD00+slot); if(flags<128) continue;
            B(4,B(0xD01+slot));
            B(3,(B(0x61)==0 && B(0xD86)<128?B(0xD85)*2:flags)&15);
            var table=(flags&0x60)!=0?0xA284:(flags&0x10)!=0?0xA356:0xA398;
            var key=table==0xA398?(B(4)*2)&255:B(4)*2;
            W(0,data.ReadWord(0x020000+table+key)); B(2,9);
            var palette=(B(3)&254)*16;
            for(var i=0;i<32;i+=2) W(0x300+palette+i,data.ReadWord(0x090000+W(0)+i));
            B(0x715,B(0x715)+1);
            B(2,2); W(0,data.ReadWord(0x02A264+B(0xD40+slot/4)*2));
            B(0xA,B(0xD02+slot)-1); B(0xC,B(0xD03+slot)); B(0x10,flags&1); B(0x12,0);
            sprites+=AppendUiLayout();
        }
        return sprites;
    }

    // 00:85F5 differs from the battle sprite writer in clipping, scratch and attributes.
    private int AppendUiLayout()
    {
        var pointer=memory.ReadLong(0); var cursor=W(0x55); var initial=cursor;
        if(cursor>512 || (cursor&3)!=0) throw new InvalidDataException("Invalid UI OAM cursor.");
        int Read(int offset) => data.ReadByte((pointer&0xFF0000)|((pointer+offset)&65535));
        B(4,(Read(0)&1)*2);
        for(var offset=1;offset<65536;offset+=4)
        {
            if(cursor>=512 || Read(offset)==128) { W(0x55,cursor); return (cursor-initial)/4; }
            var y=Read(offset); var sum=y+B(0xA);
            if(y<128 ? sum>=256 : sum<256) continue;
            var screenY=sum&255; if(screenY>=240) continue;
            B(0x401+cursor,screenY); B(0x402+cursor,Read(offset+1)+B(0x12));
            var attributes=Read(offset+2); B(5,attributes&1);
            B(0x403+cursor,((attributes^B(3))&254)|B(5)|B(0x10));
            B(6,0); var x=Read(offset+3); if((B(3)&64)!=0) x=(248-x)&255;
            int screenX;
            if(x<128)
            {
                screenX=x+B(0xC);
                if(screenX>=256) { B(0x401+cursor,240); continue; }
            }
            else
            {
                B(5,(-x)&255); screenX=B(0xC)-B(5); if(screenX<0) B(6,1);
            }
            B(0x400+cursor,screenX);
            var index=(cursor|W(6)|W(4))&15;
            B(0x600+(cursor>>4),(B(0x600+(cursor>>4))&data.ReadByte(0x008599+index))|data.ReadByte(0x008589+index));
            cursor+=4;
        }
        throw new InvalidDataException("Unterminated UI sprite layout.");
    }
}
