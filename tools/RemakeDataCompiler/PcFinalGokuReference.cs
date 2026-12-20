using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
// The unchanged pure source controller uses this status declaration. It is
// linked only into offline tooling/tests, never the independent PC player.
namespace DbzLotss.RemakeGame
{
    public enum OriginalBattleStateStatus { WaitingForActors, WaitingForMessage, SubphaseAdvanced, Advanced, WaitingForPresentation, MenuRestored, BattleExited }
}
namespace DbzLotss.RemakeDataCompiler
{
    public static class PcFinalGokuReference
    {
        public static bool Request(byte[] rom,BattleRecord actor,int encounter,byte mask,bool enemy=false)
        {
            var data=new DbzLotss.RemakeGame.OriginalEffectData(rom);var m=new EffectVmMemory(new byte[0x20000]);
            m.WriteByte(0xAC,2);m.WriteByte(0xEA3,encounter);m.WriteByte(0x14D2,mask);m.WriteByte(0x14C2,enemy?1:0);
            m.WriteByte(0xB7,0);m.WriteWord(0xE0A,1000);m.WriteWord(0xE03,1000);
            var at=enemy?0x1440:0x1400;m.WriteByte(at+1,actor.CardId);m.WriteByte(at+2,actor.Level);m.WriteByte(at+27,actor.FavoriteCardStyle);
            new DbzLotss.RemakeGame.OriginalBattleActionPresentation(data,m).Execute();
            return m.ReadByte(0xB7)==0x68&&m.ReadByte(0xAB)==0x1A;
        }
        public static byte KnockoutBit(byte[] rom,byte identity)
        {
            var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1400,192);m.WriteByte(0x1401,identity);m.WriteWord(0x1403,1);
            new DbzLotss.RemakeGame.OriginalBattleResultApplication(new DbzLotss.RemakeGame.OriginalEffectData(rom),m).KnockOut(0x1400);
            return (byte)m.ReadByte(0x14D2);
        }
    }
}
