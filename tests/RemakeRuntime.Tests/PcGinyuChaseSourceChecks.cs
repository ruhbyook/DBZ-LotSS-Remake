using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Content.Effects;

internal static class PcGinyuChaseSourceChecks
{
    internal static string Run(byte[] rom)
    {
        var data=new OriginalEffectData(rom);var checks=0;
        void Check(bool value,string why){checks++;if(!value)throw new InvalidOperationException(why);}
        void Bytes(int address,string expected){var b=Convert.FromHexString(expected);for(var i=0;i<b.Length;i++)Check(data.ReadByte(address+i)==b[i],"IDA source chase bytes at "+address.ToString("X"));}
        Check(data.ReadWord(0x06D109+49*2)==0xD92D,"Source49/script31 pointer");
        Bytes(0x06D92D,"0B0934D91238D91B0A06801B2813E3010713590D01240F221B692D05EF00");
        Bytes(0x03C1DC,"C220ADA20138E908008D8211186910008D8911ADA40138E918008D84118D8B11E220A9808D4116AD73012910F004A92E8002A92B8D40166B");
        Bytes(0x03D26D,"C220AD82118FE02A7EAD84118FE22A7EAD89118FE42A7EAD8B118FE62A7EE2206B");
        Check(data.ReadWord(0x03B6A8+10*2)==0xB863&&data.ReadWord(0x03B6A8+40*2)==0xC1DC&&data.ReadWord(0x03B6A8+105*2)==0xD26D,"Source landing/placement/retention dispatch");
        Bytes(0x03B863,"A9808D69162224A4016B");Bytes(0x03AE66,"221BAC0322B685044CD7AC");
        // Every bitplane word is masked identically. Compare the native rule
        // with the offline original fade helper,without executing a CPU.
        for(var frame=0;frame<15;frame++)
        {
            var memory=new EffectVmMemory(new byte[0x20000]);var actor=data.ReadWord(0x059B89);
            memory.WriteByte(actor+0x29,15-frame);memory.WriteWord(0x803,0x9000);memory.WriteByte(0x805,0x7E);memory.WriteWord(0x806,32);
            for(var i=0;i<32;i++)memory.WriteByte(0x9000+i,255);
            var expected=new OriginalActorFade(data,memory).ExecuteTick(0);var mask=PcGinyuChaseRules.FadeMask(frame);
            Check(expected.Mask==mask*257&&expected.WordsMasked==16,"Original15-tick bitplane dissolve");
            for(var i=0;i<32;i++)Check(memory.ReadByte(0x9000+i)==mask,"Original masked bitplane bytes");
        }
        Check(PcGinyuChaseRules.FadeMask(15)==255,"Completed fade restores unmasked resource");
        foreach(var type in new[]{36,37})foreach(var pose in new[]{0,1})
        {
            var table=data.ReadWord(0x02806C+type*2);var layout=data.ReadWord(0x020000+table+pose*2);var at=0x020000+layout;
            Check(data.ReadByte(at)==0,"Chaser OAM uses8-pixel pieces");
            var pieces=new List<(int X,int Y)>();
            for(var p=at+1;data.ReadByte(p)!=128;p+=4)
            {Check((data.ReadByte(p+2)&0xC0)==0,"Chaser pieces have no tile flips");pieces.Add((unchecked((sbyte)data.ReadByte(p+3)),unchecked((sbyte)data.ReadByte(p))));}
            var minX=pieces.Min(p=>p.X);var minY=pieces.Min(p=>p.Y);
            for(var frame=0;frame<15;frame++)foreach(var piece in pieces)for(var x=0;x<8;x++)for(var y=0;y<8;y++)
                Check(PcGinyuChaseRules.ColumnVisible(frame,piece.X-minX+x,piece.Y-minY+y,type)==((PcGinyuChaseRules.FadeMask(frame)&(1<<(7-x)))!=0),"Native composite masking follows actual per-piece source columns");
        }
        return $"Chase source:{checks} literal script/native dispatch,original15-tick fade andboth poses ofboth chaser OAM layouts pass. Offline source bytes only;no CPU orplayer ROM requirement.";
    }
}
