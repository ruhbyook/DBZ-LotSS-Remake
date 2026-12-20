using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

// 85:D330..D3D3. Selection reads physical roster records, not the opposing
// working slot. The VM owns DD51's one-byte cursor advance and tick boundary.
internal sealed class OriginalBattleCopy(OriginalEffectData data, EffectVmMemory memory)
{
    internal OriginalCopyAnimationSource? Source { get; private set; }
    internal void Apply()
    {
        var side=memory.ReadByte(0x14C2)&1;
        var active=side==0?0x1400:0x1440;
        memory.WriteByte(active+0x3F,memory.ReadByte(active+1));
        memory.WriteWord(0,0);
        for(var offset=0;offset<0x120;offset+=32)
        {
            var source=0xB00+offset;
            if((memory.ReadByte(source)&0x40)==0 || memory.ReadByte(source+1) is 0x61 or 0x54)continue;
            var hp=memory.ReadWord(source+3);
            if(hp<memory.ReadWord(0))continue;
            memory.WriteWord(0,hp);memory.WriteWord(2,offset);
        }
        // If no record qualified, the original leaves DP02 untouched. Do not
        // invent a zero/target fallback or silently suppress its raw reads.
        var selected=0xB00+memory.ReadWord(2);
        Source=new((ushort)memory.ReadWord(2),(byte)memory.ReadByte(selected+1),
            (ushort)memory.ReadWord(selected+3),(ushort)memory.ReadWord(selected+10),memory.ReadLong(selected+7));
        memory.WriteByte(active+1,memory.ReadByte(selected+1));
        memory.WriteByte(active+0x20,memory.ReadByte(selected+1));
        memory.WriteWord(active+3,memory.ReadWord(selected+3));
        memory.WriteWord(active+10,memory.ReadWord(selected+10));
        var power=memory.ReadLong(selected+7);var quarter=power>>2;
        memory.WriteWord(0x10,quarter);memory.WriteByte(0x12,quarter>>16);
        memory.WriteWord(0x14,power);memory.WriteByte(0x16,power>>16);
        memory.WriteWord(active+7,power-quarter);memory.WriteByte(active+9,(power-quarter)>>16);
        memory.WriteByte(active+0x21,memory.ReadByte(active+0x21)|0x80);
        new OriginalCounterattackPresentation(data,memory).LoadPalette(active);
        memory.WriteByte(0xB6,side+3);
        // Raw JSL operands are 1D:8583/859B; older swapped-operand notes
        // incorrectly called the first helper 1D:8385.
        var portrait=new OriginalBattlePortrait(data,memory);
        if(side==0)portrait.RefreshLeft();else portrait.RefreshRight();
    }
}

public sealed record OriginalCopyAnimationSource(ushort RecordOffset,byte Identity,ushort CurrentHp,ushort MaxHp,int BattlePower);
