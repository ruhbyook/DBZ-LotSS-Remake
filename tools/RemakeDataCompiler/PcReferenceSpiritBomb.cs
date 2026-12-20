using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;
// Development-only independent original translations, never linked into player.
public static class PcReferenceSpiritBomb
{
    public sealed record RefreshResult(int Action,int Attack,int Defense,int Mode,int Cursor,int Control,int Flags,int Metadata,int Scale,int Charge,int Rescan,int AttackRng,int DefenseRng);
    public static RefreshResult Refresh(byte[] rom,BattleRecord actor,BattleRecord[] enemies,int attack,int defense,int charge,int rescan,bool automatic)
    {
        var m=new EffectVmMemory(new byte[0x20000]);Write(m,0xB00,actor);for(var i=0;i<enemies.Length;i++)Write(m,0xE00+i*32,enemies[i]);m.WriteWord(0x2F,attack);m.WriteWord(0x31,defense);m.WriteByte(0xC37,charge);m.WriteByte(0xD84,rescan);m.WriteByte(0xD81,automatic?128:0);
        new OriginalBattleCardRefresh(new OriginalEffectData(rom),m).Refresh(0,0);
        return new(m.ReadByte(0xB12),m.ReadByte(0xB14),m.ReadByte(0xB15),m.ReadByte(0xB16),m.ReadByte(0xB13),m.ReadByte(0xB18),m.ReadByte(0xB00),m.ReadByte(0xB1D),m.ReadByte(0xB1E),m.ReadByte(0xC37),m.ReadByte(0xD84),m.ReadWord(0x2F),m.ReadWord(0x31));
    }
    private static void Write(EffectVmMemory m,int a,BattleRecord p)
    {
        m.WriteByte(a,p.SlotFlags);m.WriteByte(a+1,p.CardId);m.WriteByte(a+2,p.Level);m.WriteWord(a+3,p.CurrentHp);m.WriteWord(a+5,p.CurrentKi);m.WriteWord(a+7,(int)p.BaseBattlePower);m.WriteByte(a+9,(int)(p.BaseBattlePower>>16));m.WriteWord(a+10,p.MaxHp);m.WriteWord(a+12,p.MaxKi);m.WriteByte(a+14,p.PriorityValue);m.WriteByte(a+18,p.ActionId);m.WriteByte(a+19,p.ActionCursor);m.WriteByte(a+20,p.CardAttack);m.WriteByte(a+21,p.CardDefense);m.WriteByte(a+22,p.Mode);m.WriteByte(a+23,p.Defense);m.WriteByte(a+24,p.Control);m.WriteByte(a+25,p.StatusCounter);m.WriteByte(a+27,p.FavoriteCardStyle);m.WriteByte(a+28,p.OriginalRosterIndex);
    }
    public static (int State,int Hp,int Message) Result(byte[] rom,byte state,int action,int hit,int rank,int damage)
    {
        var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0xC37,state);m.WriteByte(0xB7,action==54?0x55:(state&64)!=0?0x54:0x59);m.WriteByte(0x1400,192);m.WriteByte(0x1401,58);m.WriteByte(0x1420,58);m.WriteWord(0x1403,60000);m.WriteByte(0x1440,64);m.WriteByte(0x1441,6);m.WriteByte(0x1460,6);m.WriteWord(0x1443,500);m.WriteByte(0x14CC,hit);m.WriteByte(0x14CD,rank);m.WriteWord(0x14CF,damage);
        var message=new OriginalBattleResultApplication(new OriginalEffectData(rom),m).Apply();return(m.ReadByte(0xC37),m.ReadWord(0x1443),message);
    }
    public static (int State,int Choice,int Action,int Control) Continue(byte charge,int ki,bool release)
    {
        var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0xC37,charge);m.WriteWord(0xB05,ki);var choice=new OriginalSpiritBombPlanning(m).ContinueCharge(0,release);return(m.ReadByte(0xC37),(int)choice,m.ReadByte(0xB12),m.ReadByte(0xB18));
    }
}
