using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using Cpu=DbzLotss.RemakeDataCompiler.TitleReference.OriginalFieldSourceCpu;
namespace DbzLotss.RemakeDataCompiler;

public static class PcPurpleCometPartnerReference
{
 public sealed record Result(int Action,int Cursor,int Control,int Metadata,int Scale,int Ki,int Flow,int AttackRandom,int DefenseRandom,int PlayerAction);
 public static Result Evaluate(byte[] rom,IReadOnlyList<BattleRecord> enemies,int slot,int listOwner,bool enemySide)
 {
  var source=new OriginalEffectData(rom);var m=new EffectVmMemory(new byte[0x20000]);
  void Write(int a,BattleRecord r){m.WriteByte(a,r.SlotFlags);m.WriteByte(a+1,r.CardId);m.WriteByte(a+2,r.Level);m.WriteWord(a+3,r.CurrentHp);m.WriteWord(a+5,r.CurrentKi);m.WriteWord(a+10,r.MaxHp);m.WriteWord(a+12,r.MaxKi);m.WriteByte(a+18,r.ActionId);m.WriteByte(a+19,r.ActionCursor);m.WriteByte(a+20,r.CardAttack);m.WriteByte(a+21,r.CardDefense);m.WriteByte(a+22,r.Mode);m.WriteByte(a+24,r.Control);m.WriteByte(a+27,r.FavoriteCardStyle);m.WriteByte(a+29,r.ActionMetadata);m.WriteByte(a+30,r.ActionScale);}
  for(int i=0;i<enemies.Count;i++)Write(0xE00+i*32,enemies[i]);Write(0x1440,enemies[slot]);m.WriteByte(0x1400,192);m.WriteByte(0x1401,27);m.WriteByte(0x1412,enemySide?0:41);
  m.WriteByte(0x14C2,enemySide?1:0);m.WriteWord(0x14C5,slot*32);m.WriteWord(0x1A,source.ReadWord(0x02B7D2+listOwner*2));m.WriteByte(0x1C,2);m.WriteWord(0x2F,0x4321);m.WriteWord(0x31,0x9876);
  var resources=Cpu.Run(source,m,0x05865D,stopBefore:0x0586BC,maxInstructions:50000,arithmeticOverflow:true,zeroDirectPageStack:true);
  if(resources.Length!=0)throw new InvalidDataException("Comet rule requested an unexpected graphics resource.");
  var a=0xE00+slot*32;return new(m.ReadByte(a+18),m.ReadByte(a+19),m.ReadByte(a+24),m.ReadByte(a+29),m.ReadByte(a+30),m.ReadWord(a+5),m.ReadByte(0x14C7),m.ReadWord(0x2F),m.ReadWord(0x31),m.ReadByte(0x1412));
 }
}
