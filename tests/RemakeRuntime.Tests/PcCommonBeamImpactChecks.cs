using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
internal static class PcCommonBeamImpactChecks
{
    internal static string Run(byte[] rom)
    {
        var data=new OriginalEffectData(rom);var checks=0;var vectors=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);checks++;}
        var entries=new[]{
            (Tier:0x71,Handler:0xE845,Hex:"A9808500EE4615AD4615C9BC90079C46159C581560C99E9002E6004A4A29011865008D5815A04C008C5A15A070008C5C15AD5E1509208D5E1560"),
            (Tier:0x6D,Handler:0xE8DC,Hex:"AD4615C980D01DA9908D5815A050008C5A15A090008C5C15AD5E1509408D5E15EE461560C220AD5C1538E904008D5C15AD5A1538E902008D5A15E220B0069C46159C581560"),
            (Tier:0x69,Handler:0xE9A2,Hex:"AD46154A4AA070009003A090008C5C15A050008C5A15AD5E1509208D5E15A9928D5815A5512903F008EE4615D0039C581560")};
        foreach(var e in entries)
        {
            var pin=Convert.FromHexString(e.Hex);Check(Enumerable.Range(0,pin.Length).Select(i=>data.ReadByte(0x050000+e.Handler+i)).SequenceEqual(pin),"Source impact entry bytes match IDA");
            Check(data.ReadWord(0x05E117+e.Tier*2)==e.Handler,"Source tier table selects the pinned handler");
            foreach(var phase in Enumerable.Range(128,128))foreach(var (y,x) in new[]{(0,0),(1,3),(2,4),(80,144),(65535,65535)})foreach(var clock in new[]{0,1,3,4})foreach(var flags in new[]{0,0x55,0xFF})
            {
                var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0,0x36);m.WriteByte(1,0xA4);m.WriteByte(0x51,clock);m.WriteByte(0x52,0xAB);m.WriteByte(0x1540,e.Tier);m.WriteByte(0x1546,phase);
                for(var i=0x1558;i<0x1570;i++)m.WriteByte(i,0xA3+i%17);m.WriteWord(0x155A,y);m.WriteWord(0x155C,x);m.WriteByte(0x155E,flags);
                var expected=m.Bytes.ToArray();void B(int at,int n)=>expected[at]=(byte)n;void W(int at,int n){B(at,n);B(at+1,n>>8);}
                var next=(phase+1)&255;
                if(e.Handler==0xE845)
                {
                    B(0,next is >=0x9E and <0xBC?0x81:0x80);B(0x1546,next>=0xBC?0:next);B(0x1558,next>=0xBC?0:0x80+(next>=0x9E?1:0)+((next&4)>>2));
                    if(next<0xBC){W(0x155A,76);W(0x155C,112);B(0x155E,flags|32);}
                }
                else if(e.Handler==0xE8DC)
                {
                    W(0x155A,phase==128?80:(y-2)&65535);W(0x155C,phase==128?144:(x-4)&65535);
                    if(phase==128){B(0x1558,144);B(0x155E,flags|64);B(0x1546,129);}
                    else if(y<2){B(0x1546,0);B(0x1558,0);}
                }
                else
                {
                    W(0x155A,80);W(0x155C,(phase/2%2)==0?112:144);B(0x155E,flags|32);
                    B(0x1546,clock%4==0?phase:next);B(0x1558,clock%4!=0&&next==0?0:146);
                }
                var tick=new OriginalImpactAnimation(data,m).ExecuteTick();
                Check(tick.Handler==e.Handler&&tick.PpuWrites.Count==0&&m.Bytes.Span.SequenceEqual(expected),$"IDA impact branch/word borrow/byte wrap/retained state mismatch {e.Handler:X4}/{phase:X2}/{y}/{x}/{clock}/{flags}");vectors++;
            }
        }
        return $"Common-beam impacts: {checks} checks, {vectors} IDA-byte-qualified state vectors covering all enabled phase bytes, coordinate borrow/wrap, flags, cadence and untouched memory. No original CPU, window or audio device.";
    }
}
