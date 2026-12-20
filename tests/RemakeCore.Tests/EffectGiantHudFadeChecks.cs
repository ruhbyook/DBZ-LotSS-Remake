using DbzLotss.RemakeCore.Content.Effects;

internal static class EffectGiantHudFadeChecks
{
    internal static void Run()
    {
        var data=new Data();
        foreach(var identity in new[]{16,17,77,0})foreach(var hud in identity==0?new[]{false}:new[]{true,false})
        {
            var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1420,identity);m.WriteByte(0x1429,15);
            m.WriteWord(0x3008,0x2832);m.WriteByte(0x800,0x80);m.WriteWord(0x803,hud?0x3000:0);
            m.WriteByte(0x805,hud?0x7E:0x7F);m.WriteWord(0x806,hud?0x280:16);
            for(var i=0;i<16;i+=2)m.WriteWord(0x10000+i,65535);
            var result=new EffectActorFade(data,m).ExecuteTick(0);
            if(m.ReadWord(0x3008)!=0x2832)throw new Exception("A giant sprite fade changed the battle panel.");
            if(hud)
            {
                if(result.WordsMasked!=0||m.ReadByte(0x1429)!=0)throw new Exception("A background body kept an invalid sprite fade.");
            }
            else if(result.WordsMasked!=8||m.ReadWord(0x10000)!=0||m.ReadByte(0x1429)!=14)
                throw new Exception("A real actor bitmap lost its fade.");
        }
    }
    private sealed class Data:IEffectGraphicsData
    {
        public byte ReadByte(int address)=>address switch{0x059B89=>0,0x059B8A=>0x14,0x0D8210 or 0x0D8211 or 0x0D824D=>128,_=>0};
        public int ReadWord(int address)=>ReadByte(address)|ReadByte(address+1)<<8;
        public int ImpactResourcePointer(byte tier)=>throw new NotSupportedException();
    }
}
