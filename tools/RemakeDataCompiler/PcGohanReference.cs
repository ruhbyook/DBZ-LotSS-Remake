using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;
public static class PcGohanReference
{
    private static void Record(EffectVmMemory m, int at, BattleRecord p)
    {
        m.WriteByte(at, p.SlotFlags); m.WriteByte(at+1, p.CardId); m.WriteByte(at+2, p.Level);
        m.WriteWord(at+3, p.CurrentHp); m.WriteWord(at+5, p.CurrentKi); m.WriteWord(at+7, (int)p.BaseBattlePower);
        m.WriteByte(at+9, (int)(p.BaseBattlePower>>16)); m.WriteWord(at+10, p.MaxHp);
        m.WriteByte(at+18, p.ActionId); m.WriteByte(at+24, p.Control); m.WriteByte(at+25, p.StatusCounter); m.WriteByte(at+19,p.ActionCursor);m.WriteByte(at+27,p.FavoriteCardStyle);
    }
    // Isolated 05:AC26 conditions from OriginalBattleEntry.PrepareGohan, with
    // its unchanged roster search and 40-bit multiplication implementation.
    public static byte Prepare(byte[] rom, byte previous, IReadOnlyList<BattleRecord> players, IReadOnlyList<BattleRecord> enemies)
    {
        var source = new OriginalEffectData(rom); var m = new EffectVmMemory(new byte[0x20000]);
        for (var i=0;i<players.Count;i++) Record(m,0xB00+i*32,players[i]);
        for (var i=0;i<enemies.Count;i++) Record(m,0xE00+i*32,enemies[i]);
        m.WriteByte(0x14EA,previous & 0xC0); if(m.ReadByte(0x14EA)!=0)return (byte)m.ReadByte(0x14EA);
        var actor=new OriginalBattleGokuRoster(source,m).Find(9);
        if(actor==0xC20||m.ReadByte(actor+24)<128)return 0;
        if(m.ReadByte(actor+2)>=11)m.WriteByte(0x14EA,m.ReadByte(0x14EA)|16);
        m.WriteWord(0x17EA,m.ReadWord(actor+7));m.WriteByte(0x17EC,m.ReadByte(actor+9));m.WriteWord(0x17ED,10);
        new OriginalBattleArithmetic(m).Multiply24By16();
        if(m.ReadWord(0x17F2)==0)
            for(var at=0xE00;at<0xEA0;at+=32)
                if((m.ReadByte(at)&64)!=0&&m.ReadLong(at+7)>=m.ReadLong(0x17EF)){m.WriteByte(0x14EA,m.ReadByte(0x14EA)|1);break;}
        for(var at=0xB00;at<0xC20;at+=32)
            if((m.ReadByte(at)&64)!=0&&m.ReadWord(at+3)<20&&m.ReadWord(at+3)*10<m.ReadWord(at+10)){m.WriteByte(0x14EA,m.ReadByte(0x14EA)|2);break;}
        return (byte)m.ReadByte(0x14EA);
    }
    public static int Progress(byte[] rom, BattleRecord actor, bool enemy, byte state, byte latch)
    {
        var m=new EffectVmMemory(new byte[0x20000]); Record(m,enemy?0x1440:0x1400,actor);
        m.WriteByte(0x14C2,enemy?1:0);m.WriteByte(0x14EA,state);m.WriteByte(0x2F,latch);
        return new OriginalBattleCompletion(new OriginalEffectData(rom),m).PreparePostCopyBackProgress().Delta;
    }
    public sealed record Refreshed(int Attack,int Defense,int Mode,int Control,int Flags,int Cursor,int Action,int Metadata,int Scale,int AttackRandom,int DefenseRandom);
    public static Refreshed Refresh(byte[] rom,BattleRecord actor,ushort attack,ushort defense)
    {
        var m=new EffectVmMemory(new byte[0x20000]);Record(m,0xB00,actor);m.WriteWord(0x2F,attack);m.WriteWord(0x31,defense);
        new OriginalBattleCardRefresh(new OriginalEffectData(rom),m).Refresh(0,0);
        return new(m.ReadByte(0xB14),m.ReadByte(0xB15),m.ReadByte(0xB16),m.ReadByte(0xB18),m.ReadByte(0xB00),m.ReadByte(0xB13),m.ReadByte(0xB12),m.ReadByte(0xB1D),m.ReadByte(0xB1E),m.ReadWord(0x2F),m.ReadWord(0x31));
    }
    public static int CompletionKi(byte[] rom, BattleRecord actor)
    {
        var m=new EffectVmMemory(new byte[0x20000]); Record(m,0x1400,actor); Record(m,0xB00,actor);
        new OriginalBattleCompletion(new OriginalEffectData(rom),m).ApplyResourcesAndCopyBack();return m.ReadWord(0x1405);
    }
}
