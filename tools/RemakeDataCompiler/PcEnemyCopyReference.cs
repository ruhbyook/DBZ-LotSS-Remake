using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;

// Development-only previously translated original handlers. No CPU executes;
// no cartridge/WRAM adapter enters the independent player.
public static class PcEnemyCopyReference
{
    public sealed record Result(int Index,int Id,int Hp,int MaxHp,int Ki,int MaxKi,long Bp,int Level,int Defense,int Favorite,int Flags);
    public static Result Apply(byte[] rom,BattleRecord actor,IReadOnlyList<BattleRecord> players)
    {
        var m=new EffectVmMemory(new byte[0x20000]);var d=new OriginalEffectData(rom);
        void Put(int at,BattleRecord p)
        {
            m.WriteByte(at,p.SlotFlags);m.WriteByte(at+1,p.CardId);m.WriteByte(at+2,p.Level);m.WriteWord(at+3,p.CurrentHp);m.WriteWord(at+5,p.CurrentKi);
            m.WriteWord(at+7,(int)p.BaseBattlePower);m.WriteByte(at+9,(int)(p.BaseBattlePower>>16));m.WriteWord(at+10,p.MaxHp);m.WriteWord(at+12,p.MaxKi);
            m.WriteByte(at+23,p.Defense);m.WriteByte(at+27,p.FavoriteCardStyle);
        }
        Put(0x1440,actor);for(var i=0;i<players.Count;i++)Put(0xB00+i*32,players[i]);
        m.WriteByte(0x14C2,1);m.WriteByte(0xB7,0x5F);var copy=new OriginalBattleCopy(d,m);copy.Apply();
        _=new OriginalBattleResultApplication(d,m).Apply();
        return new(copy.Source!.RecordOffset/32,m.ReadByte(0x1441),m.ReadWord(0x1443),m.ReadWord(0x144A),m.ReadWord(0x1445),m.ReadWord(0x144C),m.ReadLong(0x1447),m.ReadByte(0x1442),m.ReadByte(0x1457),m.ReadByte(0x145B),m.ReadByte(0x1440));
    }
}
