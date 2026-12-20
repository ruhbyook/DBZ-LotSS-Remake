using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
using Cpu=DbzLotss.RemakeDataCompiler.TitleReference.OriginalFieldSourceCpu;
namespace DbzLotss.RemakeDataCompiler;
public static class PcNamekLogicReference
{
 public static object Run(string rom,string pack,string output)
 {
  Directory.CreateDirectory(output);using var content=new PcContent(pack,validateImagePixels:false,deferAnimations:true);var source=new OriginalEffectData(File.ReadAllBytes(rom));var checks=0;var dispatches=0;var cases=new List<object>();
  void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
  // Native6A: real inventory scan, found/not-found carry and original flag0 polarity.
  foreach(var inventory in new[]{Array.Empty<int>(),new[]{1},new[]{23},new[]{1,23},new[]{23,1}})
  {
   var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x170,0x7E);m.WriteByte(0x1B2,inventory.Length);for(var i=0;i<inventory.Length;i++){m.WriteByte(0x100+i*2,inventory[i]);m.WriteByte(0x101+i*2,80);}
   Cpu.Run(source,m,0x03D28E,maxInstructions:20000);Check(((m.ReadByte(0x170)&1)!=0)==inventory.Contains(23),"Original Scouter flag0 is set when already owned.");
  }
  Check(source.ReadByte(0x06D4E5)==11&&source.ReadByte(0x06D4E6)==0&&source.ReadWord(0x06D4E7)==0xD4F1,"Held Scouter jumps to shared cleanup, not script end.");
  var cleanup=Convert.FromHexString("0C1F1A80111A70010C06");for(var i=0;i<cleanup.Length;i++)Check(source.ReadByte(0x06D4F1+i)==cleanup[i],"Both arrival branches set31, clear1180/170 and set6.");
  int[] bits=[0,3,7,24,27,29,30];
  foreach(var mask in Enumerable.Range(0,128))foreach(var point in new[]{(850,300),(336,896),(1400,1500)})foreach(var flying in new[]{false,true})
  {
   var flags=bits.Where((_,i)=>(mask&(1<<i))!=0).ToArray();var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1A0,9);m.WriteWord(0x1A2,point.Item1);m.WriteWord(0x1A4,point.Item2);m.WriteByte(0x1BC,flying?1:0);m.WriteByte(0x4F,1);m.WriteByte(0x1649,127);
   foreach(var f in flags)m.WriteByte(0x170+(f>>3),m.ReadByte(0x170+(f>>3))|1<<(f&7));
   Cpu.Run(source,m,0x03F163,maxInstructions:20000,serviceCall:pc=>{if(pc!=0x0089AC)return false;m.WriteWord(0x72C,209);m.WriteByte(0x71B,128);return true;});
   int? script=m.ReadByte(0x1648)>=128?m.ReadByte(0x1D8):null;int? message=m.ReadByte(0x71B)>=128?m.ReadWord(0x72C):null;
   var g=PcSession.New(content,skipOpening:true);g.State.Map=9;g.State.WorldPlayerGroup=1;g.State.X=point.Item1;g.State.Y=point.Item2;g.State.Flying=flying;g.State.NamekField=new(){ReminderTicks=127};foreach(var f in flags)g.State.StoryFlags.Add($"quest:{f}");g.Move(0,0);
   int? native=g.State.Story?.Stage switch{PcStoryStage.NamekVillage=>22,PcStoryStage.NamekCui=>25,PcStoryStage.NamekDodoria=>26,_=>g.State.PendingFieldScript};
   Check(native==script&&g.State.Dialogue?.Script==message&&g.QuestFlag(24)==((m.ReadByte(0x173)&1)!=0),"Original CPU/native first-map request disagreement.");dispatches++;
   cases.Add(new{Flags=flags,X=point.Item1,Y=point.Item2,Flying=flying,Script=script,Message=message});
  }
  var radar=content.Data.Radar!;
  for(var map=0;map<48;map++)Check(radar.MapGroups[map]==source.ReadByte(0x1AF60A+map),"Original radar map group.");
  for(var group=0;group<7;group++)
  {
   var p=0x1A0000|source.ReadWord(0x1AF5C6+group*2);var values=new List<PcRadarBall>();for(var i=0;i<8;i++,p+=5){var ball=source.ReadByte(p);if(ball>=128)break;values.Add(new(ball,source.ReadWord(p+1),source.ReadWord(p+3)));}
   Check(radar.Groups[group].SequenceEqual(values),"Every original Dragon Ball radar identity and location.");
  }
  var radarReference=new PcRadarReference(File.ReadAllBytes(rom));var radarCases=0;
  foreach(var map in Enumerable.Range(0,48))foreach(var owned in new[]{0,1,2,8,32,64,85,127})foreach(var flags in Enumerable.Range(0,8))
  {
   var origin=new PcRadarOrigin{X=1376,Y=784};var expected=radarReference.Resolve(map,null,848,1008,origin,owned,(flags&1)!=0,(flags&2)!=0,(flags&4)!=0);var actual=PcRadarRules.Resolve(radar,map,null,848,1008,origin,owned,(flags&1)!=0,(flags&2)!=0,(flags&4)!=0)!;
   Check(actual.CenterX==expected.CenterX&&actual.CenterY==expected.CenterY&&actual.Points.SequenceEqual(expected.Points)&&actual.Origin!.X==expected.Origin!.X&&actual.Origin.Y==expected.Origin.Y,"Raw source radar world routing, carried balls, and story-dependent markers.");radarCases++;
  }
  foreach(var room in content.Data.Rooms.Where(r=>r.Door<158).GroupBy(r=>(r.Map,r.ExteriorMap)).Select(g=>g.First()))foreach(var owned in new[]{0,1,85,127})foreach(var flags in Enumerable.Range(0,8))
  {
   var origin=new PcRadarOrigin{X=1376,Y=784};var expected=radarReference.Resolve(room.Map,room.ExteriorMap,120,96,origin,owned,(flags&1)!=0,(flags&2)!=0,(flags&4)!=0);var actual=PcRadarRules.Resolve(radar,room.Map,room.ExteriorMap,120,96,origin,owned,(flags&1)!=0,(flags&2)!=0,(flags&4)!=0)!;
   Check(actual.CenterX==expected.CenterX&&actual.CenterY==expected.CenterY&&actual.Points.SequenceEqual(expected.Points),"Raw source room radar locations and ownership.");radarCases++;
  }
  var result=new{Passed=true,Checks=checks,CpuDispatchComparisons=dispatches,ScouterInventoryCases=5,RawSourceRadarCases=radarCases,RadarMaps=48,RadarGroups=7,FirstNamekRadar=radar.Groups[radar.MapGroups[9]],CaveRadar=radar.Groups[radar.MapGroups[10]],CommonArrivalCleanup=true,CpuExecuted=true,NoGameWindow=true,NoAudioDevice=true};
  File.WriteAllText(Path.Combine(output,"source.json"),JsonSerializer.Serialize(result));File.WriteAllText(Path.Combine(output,"dispatches.json"),JsonSerializer.Serialize(cases));return result;
 }
}
