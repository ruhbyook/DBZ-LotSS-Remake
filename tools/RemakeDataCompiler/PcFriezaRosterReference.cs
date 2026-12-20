using System.Reflection;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
using Cpu=DbzLotss.RemakeDataCompiler.TitleReference.OriginalFieldSourceCpu;
namespace DbzLotss.RemakeDataCompiler;
public static class PcFriezaRosterReference
{
 public static object Run(string rom,string pack,string output)
 {
  using var content=new PcContent(pack,validateImagePixels:false,deferAnimations:true);var source=new OriginalEffectData(File.ReadAllBytes(rom));var cases=0;var diffs=new List<object>();
  foreach(var level in new[]{33,34,35,48})foreach(var mask in Enumerable.Range(0,32))
  {
   var g=PcSession.New(content,skipOpening:true);g.State.Map=22;g.State.X=2240;g.State.Y=1256;g.State.WorldPlayerGroup=2;g.State.StoredParty=new[]{(0,57),(1,9),(2,2),(3,10),(4,11),(5,12),(6,13),(7,74),(11,97)}.Select(r=>PcFighter.Create(content.Data,r.Item2,r.Item1,r.Item1==2?level:r.Item1==11?1:20)).ToList();
   foreach(var p in g.State.StoredParty){p.Hp=Math.Min(p.MaxHp,37);p.Ki=Math.Min(p.MaxKi,4);if(p.Curve is >=3 and <=7&&(mask&(1<<(p.Curve.Value-3)))!=0){p.Hp=0;p.Unavailable=true;}}
   g.State.Party=g.State.StoredParty.Where(p=>p.Curve!=0&&p.Curve!=2&&p.Hp>0).Select(p=>JsonSerializer.Deserialize<PcFighter>(JsonSerializer.Serialize(p))!).ToList();
   var revive=g.State.StoredParty.Where(p=>p.Curve is >=3 and <=7&&p.Hp==0).Select(p=>p.Curve!.Value).ToArray();g.State.FirstFriezaField=new(){ReviveOrder=revive,WaitingOrder=g.State.Party.Select(p=>p.Curve!.Value).ToArray()};
   var m=new EffectVmMemory(new byte[0x20000]);
   void Write(int at,PcFighter p){var r=p.ToRecord(content.Data);m.WriteByte(at,r.SlotFlags);m.WriteByte(at+1,p.Id);m.WriteByte(at+2,p.Level);m.WriteWord(at+3,p.Hp);m.WriteWord(at+5,p.Ki);m.WriteWord(at+7,(int)p.Bp);m.WriteByte(at+9,(int)(p.Bp>>16));m.WriteWord(at+10,p.MaxHp);m.WriteWord(at+12,p.MaxKi);m.WriteByte(at+14,r.PriorityValue);m.WriteWord(at+15,p.Experience);m.WriteByte(at+17,p.Experience>>16);m.WriteByte(at+27,r.FavoriteCardStyle);m.WriteByte(at+28,p.Curve!.Value);}
   foreach(var p in g.State.StoredParty)Write(0x2800+p.Curve!.Value*32,p);for(var i=0;i<g.State.Party.Count;i++)Write(0xB00+i*32,g.State.Party[i]);m.WriteByte(0x1BB,g.State.Party.Count);for(var i=0;i<revive.Length;i++)m.WriteByte(0x29A0+i,revive[i]);m.WriteByte(0x29A0+revive.Length,255);
   Cpu.Run(source,m,0x03C522,maxInstructions:300000,serviceCall:a=>a is 0x06E837 or 0x06E8EE or 0x03F08D);
   typeof(PcSession).GetMethod("RestorePiccoloArrival",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(g,null);
   var expected=Enumerable.Range(0,m.ReadByte(0x1BB)).Select(i=>{var a=0xB00+i*32;return new{Id=m.ReadByte(a+1),Curve=m.ReadByte(a+28),Level=m.ReadByte(a+2),Hp=m.ReadWord(a+3),MaxHp=m.ReadWord(a+10),Ki=m.ReadWord(a+5),MaxKi=m.ReadWord(a+12),Bp=(long)m.ReadLong(a+7)};}).ToArray();var actual=g.State.Party.Select(p=>new{Id=p.Id,Curve=p.Curve!.Value,Level=p.Level,Hp=p.Hp,MaxHp=p.MaxHp,Ki=p.Ki,MaxKi=p.MaxKi,Bp=p.Bp}).ToArray();cases++;if(JsonSerializer.Serialize(expected)!=JsonSerializer.Serialize(actual))diffs.Add(new{Level=level,Mask=mask,Expected=expected,Actual=actual});
  }
  var result=new{Passed=diffs.Count==0,Cases=cases,Mismatches=diffs.Count,FirstDifferences=diffs.Take(2),OriginalCpuRoutine="03:C522",SkippedInventoryAndFieldGraphicsServices=true,AssistedFixtures=true};File.WriteAllText(output,JsonSerializer.Serialize(result));return new{result.Passed,result.Cases,result.Mismatches};
 }
}
