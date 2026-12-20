using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeDataCompiler;
// Mechanical development projection of03:BEB8/BF1A/BF2A/BF37. No CPU execution.
public static class PcNamekCrankReference
{
    public static void Execute(EffectVmMemory m)
    {
        void Flag(int value){var slot=0x170+(value>>3);m.WriteByte(slot,m.ReadByte(slot)|(1<<(value&7)));}
        bool Right(int value)=>value==0x24||value==0x26||value==0x29;
        m.WriteByte(0x174,m.ReadByte(0x174)&7);m.WriteByte(0x175,m.ReadByte(0x175)&252);
        m.WriteByte(0x1EA,m.ReadByte(0x1E9));if(m.ReadByte(0x1EA)!=0)Flag(m.ReadByte(0x1EA));
        m.WriteByte(0x1E9,m.ReadByte(0x1E8));if(m.ReadByte(0x1E9)!=0)Flag(m.ReadByte(0x1E9));
        m.WriteByte(0x1E8,m.ReadByte(0x1A0));if(m.ReadByte(0x1E8)!=0)Flag(m.ReadByte(0x1E8));
        if(m.ReadByte(0x1E8)==m.ReadByte(0x1EA))m.WriteByte(0x1EA,0);
        else if(m.ReadByte(0x1E8)==m.ReadByte(0x1E9))m.WriteByte(0x1E9,0);
        else if(m.ReadByte(0x1E9)==m.ReadByte(0x1EA))m.WriteByte(0x1EA,0);
        if(!Right(m.ReadByte(0x1E8))||!Right(m.ReadByte(0x1E9))||!Right(m.ReadByte(0x1EA)))return;
        Flag(0);m.WriteByte(0x183,m.ReadByte(0x183)|64);
    }
}
