using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
internal static class PcScatteredImpactChecks
{
    internal static string Run(byte[] rom)
    {
        var data=new OriginalEffectData(rom);var checks=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);checks++;}
        var pin=Convert.FromHexString("A004808003A006848400AD4615C980D016A5018D6015A058008C6215A080008C64152000F0801FAD6115D01FAD6015C500900DC904D005A9848D60159C4615601A09808D6015A9088D611560");
        Check(Enumerable.Range(0,pin.Length).All(i=>data.ReadByte(0x05E342+i)==pin[i]),"Scattered impact IDA branch bytes");
        foreach(var handler in new[]{0xE342,0xE347})
        {
            var tier=Enumerable.Range(0,156).First(t=>data.ReadWord(0x05E117+t*2)==handler);
            foreach(var phase in new[]{0x81,0x82,0x89,0x8A,0xFF})foreach(var delay in new[]{0,1,8})foreach(var root in new[]{0,3,4,5,6,0x84})
            {
                var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1540,tier);m.WriteByte(0x1546,phase);m.WriteByte(0x1560,root);m.WriteByte(0x1561,delay);m.WriteByte(0x0E,240);
                var tick=new OriginalImpactAnimation(data,m).ExecuteTick();
                var limit=handler==0xE342?4:6;
                var nextPhase=delay==0?(root>=limit?0:phase):(phase+1)&255;
                var nextRoot=delay==0?(root>=limit?(root==4?0x84:root):(root+1)|128):root;
                Check(tick.Handler==handler&&tick.PpuWrites.Count==0&&m.ReadByte(0x1546)==nextPhase&&m.ReadByte(0x1560)==nextRoot&&m.ReadByte(0x1561)==(delay==0&&root<limit?8:delay),"Scattered root/phase/delay ownership");
                var sprites=delay!=0&&phase<0x8A?7:0;
                Check(m.ReadWord(0x55)==sprites*4,"Scattered impact sprite allocation");
                int[] ys=[100,92,84,92,84,92,100];int[] xs=[112,120,112,128,136,144,140];int[] dy=[1,0,-2,-2,2,0,1];int[] dx=[-2,-4,-3,5,3,4,2];
                for(var i=0;i<sprites;i++)
                {
                    var step=phase&127;
                    Check(m.ReadByte(0x400+i*4)==((xs[i]+dx[i]*step-4)&255)&&m.ReadByte(0x401+i*4)==((ys[i]+dy[i]*step-4)&255)&&m.ReadByte(0x402+i*4)==0x14+i&&m.ReadByte(0x403+i*4)==0x35,"Scattered signed coordinate/tile/attribute");
                }
            }
            var start=new EffectVmMemory(new byte[0x20000]);start.WriteByte(0x1540,tier);start.WriteByte(0x1546,128);start.WriteByte(0x1541,0x10);
            var loaded=new OriginalImpactAnimation(data,start).ExecuteTick();
            Check(loaded.PpuWrites.Count>0&&start.ReadByte(0x1560)==(handler==0xE342?128:132)&&start.ReadByte(0x1561)==8&&start.ReadWord(0x1562)==88&&start.ReadWord(0x1564)==128&&start.ReadByte(0x1546)==129&&start.ReadWord(0x803)==0x800&&start.ReadWord(0x806)==0x800,"Scattered initial root/resource half transfer");
        }
        return $"Scattered impacts: {checks} checks of IDA branches, source entry mapping, signed sprite vectors, root timers, phase wrap and graphics-half initialization; no original CPU or device.";
    }
}
