using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
using Cpu=DbzLotss.RemakeDataCompiler.TitleReference.OriginalFieldSourceCpu;
namespace DbzLotss.RemakeDataCompiler;
public static class PcNamekBossResultReference
{
 public static object Run(string rom,string output)
 {
  var source=new OriginalEffectData(File.ReadAllBytes(rom));var cases=0;var cpuCases=0;var cpuMismatches=0;var mismatches=new List<object>();
  foreach(var id in new[]{30,31,53,54,55,56})foreach(var hp in new[]{1,19,20,21,29,30,31,49,50,51,299,300,301,520})foreach(var damage in new[]{0,1,2,20,100,65535,65536})foreach(var hit in new[]{0,1})foreach(var rank in new[]{0,1,2,3})
  {
   var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1D6,128);m.WriteByte(0x1440,64);m.WriteByte(0x1441,id);m.WriteWord(0x1443,hp);m.WriteByte(0x14CC,hit);m.WriteByte(0x14CD,rank);m.WriteWord(0x14CF,damage);m.WriteByte(0x14D1,damage>>16);m.WriteByte(0x17C1,id);
   new OriginalBattleResultApplication(source,m).Apply();var target=new BattleRecord{CardId=(byte)id,SlotFlags=64,CurrentHp=hp,MaxHp=520};var result=new BattleResultState(hit,rank,damage);
   PostDamageController.Apply(target,result,BattleSide.Opponent,scenarioId:56);PcFriezaThreshold.Apply(target,result);cases++;
   if((target.CurrentHp,target.SlotFlags)!=(m.ReadWord(0x1443),m.ReadByte(0x1440)))mismatches.Add(new{Id=id,Hp=hp,Damage=damage,Hit=hit,Rank=rank,ExpectedHp=m.ReadWord(0x1443),ActualHp=target.CurrentHp,ExpectedFlags=m.ReadByte(0x1440),ActualFlags=target.SlotFlags});
  }
  foreach(var id in new[]{30,31,53,54,55,56})foreach(var hp in new[]{1,19,20,21,29,30,31,49,50,51,299,300,301,520})
  {
   var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1440,64);m.WriteByte(0x1441,id);m.WriteWord(0x1443,hp);
   Cpu.Run(source,m,0x05A4F5,serviceCall:a=>a==0x1D8C33);
   var target=new BattleRecord{CardId=(byte)id,SlotFlags=64,CurrentHp=hp};PcFriezaThreshold.Apply(target,new(1,2,1));cpuCases++;if((target.CurrentHp,target.SlotFlags)!=(m.ReadWord(0x1443),m.ReadByte(0x1440)))cpuMismatches++;
  }
  var report=new{Passed=mismatches.Count==0&&cpuMismatches==0,Cases=cases,OriginalCpuThresholdCases=cpuCases,OriginalCpuThresholdMismatches=cpuMismatches,Mismatches=mismatches.Count,FirstDifferences=mismatches.Take(12),ComparedOriginalDamageRoutine=true,OriginalThresholdAddress="05:A4F5",NoGameWindow=true,NoAudioDevice=true};File.WriteAllText(output,JsonSerializer.Serialize(report));return report;
 }
}
