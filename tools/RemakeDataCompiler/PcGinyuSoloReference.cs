using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
namespace DbzLotss.RemakeDataCompiler;
public static class PcGinyuSoloReference
{
    public static (BattleRecord Player,BattleRecord Enemy) Repeat(byte[] rom,BattleRecord p,BattleRecord e)
    {
        var m=new EffectVmMemory(new byte[0x20000]);
        void Write(int at,BattleRecord r){m.WriteByte(at,r.SlotFlags);m.WriteByte(at+1,r.CardId);m.WriteByte(at+2,r.Level);m.WriteWord(at+3,r.CurrentHp);m.WriteWord(at+5,r.CurrentKi);m.WriteWord(at+7,(int)r.BaseBattlePower);m.WriteByte(at+9,(int)(r.BaseBattlePower>>16));m.WriteWord(at+10,r.MaxHp);m.WriteWord(at+12,r.MaxKi);m.WriteByte(at+27,r.FavoriteCardStyle);}
        Write(0xB00,p);Write(0x1440,e);m.WriteByte(0xEA3,81);m.WriteByte(0x15F1,2);
        new OriginalBattleSkillSetup(new OriginalEffectData(rom),m).PrepareBodySwitch();
        var ep=BattleRecordSnapshot.FromRecord(e).ToRecord();ep.SlotFlags=(byte)m.ReadByte(0x1440);ep.CardId=(byte)m.ReadByte(0x1441);ep.Level=(byte)m.ReadByte(0x1442);ep.CurrentHp=m.ReadWord(0x1443);ep.CurrentKi=m.ReadWord(0x1445);ep.BaseBattlePower=ep.EffectiveBattlePower=m.ReadLong(0x1447);ep.MaxHp=m.ReadWord(0x144A);ep.MaxKi=m.ReadWord(0x144C);ep.FavoriteCardStyle=(byte)m.ReadByte(0x145B);
        var pp=BattleRecordSnapshot.FromRecord(p).ToRecord();var state=new BattleState{BodySwitchState=m.ReadByte(0x15F1)};state.PlayerRecords.Add(pp);state.OpponentRecords.Add(ep);
        EffectVmBattleSlotCommandExecutor.Execute(new byte[]{0x47},0,state,new(DbzLotss.RemakeCore.Battle.BattleSide.Player,0),new(DbzLotss.RemakeCore.Battle.BattleSide.Opponent,0));return(pp,ep);
    }
    public static (BattleRecord Player,BattleRecord Enemy,int State) Knockout(byte[] rom,BattleRecord p,BattleRecord e,bool playerKo)
    {
        var m=new EffectVmMemory(new byte[0x20000]);
        void Record(int at,BattleRecord r)
        {
            m.WriteByte(at,r.SlotFlags);m.WriteByte(at+1,r.CardId);m.WriteByte(at+2,r.Level);m.WriteWord(at+3,r.CurrentHp);m.WriteWord(at+5,r.CurrentKi);m.WriteWord(at+7,(int)r.BaseBattlePower);m.WriteByte(at+9,(int)(r.BaseBattlePower>>16));m.WriteWord(at+10,r.MaxHp);m.WriteWord(at+12,r.MaxKi);m.WriteByte(at+14,r.PriorityValue);m.WriteByte(at+18,r.ActionId);m.WriteByte(at+19,r.ActionCursor);m.WriteByte(at+20,r.CardAttack);m.WriteByte(at+21,r.CardDefense);m.WriteByte(at+22,r.Mode);m.WriteByte(at+23,r.DefenseScale);m.WriteByte(at+24,r.Control);m.WriteByte(at+25,r.StatusCounter);m.WriteByte(at+27,r.FavoriteCardStyle);m.WriteByte(at+28,r.OriginalRosterIndex);
        }
        Record(0xB00,p);Record(0xE00,e);Record(0x1400,p);Record(0x1440,e);m.WriteByte(0xEA3,81);m.WriteByte(0x14C2,playerKo?1:0);m.WriteByte(0x15F1,2);m.WriteByte(0x15F6,57);m.WriteByte(0x15F7,49);m.WriteByte(0x15F8,0);m.WriteByte(0x15F9,4);
        new OriginalBattleCompletion(new OriginalEffectData(rom),m).PreparePostCopyBackProgress();
        BattleRecord Read(int at)=>new(){SlotFlags=(byte)m.ReadByte(at),CardId=(byte)m.ReadByte(at+1),Level=(byte)m.ReadByte(at+2),CurrentHp=m.ReadWord(at+3),CurrentKi=m.ReadWord(at+5),BaseBattlePower=m.ReadLong(at+7),EffectiveBattlePower=m.ReadLong(at+7),MaxHp=m.ReadWord(at+10),MaxKi=m.ReadWord(at+12),FavoriteCardStyle=(byte)m.ReadByte(at+27)};
        return(Read(0xB00),Read(0xE00),m.ReadByte(0x15F1));
    }
}
