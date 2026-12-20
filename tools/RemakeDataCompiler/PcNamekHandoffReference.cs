using System.Reflection;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
using Cpu=DbzLotss.RemakeDataCompiler.TitleReference.OriginalFieldSourceCpu;
namespace DbzLotss.RemakeDataCompiler;
public static class PcNamekHandoffReference
{
 public static object Run(string rom,string pack,string output)
 {
  Directory.CreateDirectory(output);using var content=new PcContent(pack,validateImagePixels:false,deferAnimations:true);var data=content.Data;var source=new OriginalEffectData(File.ReadAllBytes(rom));var notes=new List<object>();var mismatches=new List<object>();var cases=0;
  PcFighter Fighter(int curve,int level=20)
  {
   int[] ids=[57,9,2,10,11,12,13,74,34,35,36,97,84];var a=data.Actor(ids[curve]);level=curve==12?0:curve==11?1:curve>=8?a.Level:Math.Min(48,level);var p=new PcFighter{Id=a.Id,Curve=curve,RosterIdentity=curve,Level=level,Hp=a.Hp,MaxHp=a.Hp,Ki=a.Ki,MaxKi=a.Ki,Bp=a.Bp};if(curve<8||curve==11){var row=data.Curves.Single(c=>c.Id==curve).Levels.Single(l=>l.Level==level);p.Hp=p.MaxHp=row.Hp;p.Ki=p.MaxKi=row.Ki;p.Bp=row.Bp;}p.Hp=Math.Min(p.MaxHp,53+curve);p.Ki=Math.Min(p.MaxKi,4+curve);p.Experience=1234+curve;return p;
  }
  void Write(EffectVmMemory m,int at,PcFighter p)
  {
   m.WriteByte(at,p.ToRecord(data).SlotFlags);m.WriteByte(at+1,p.Id);m.WriteByte(at+2,p.Level);m.WriteWord(at+3,p.Hp);m.WriteWord(at+5,p.Ki);m.WriteWord(at+7,(int)p.Bp);m.WriteByte(at+9,(int)(p.Bp>>16));m.WriteWord(at+10,p.MaxHp);m.WriteWord(at+12,p.MaxKi);m.WriteWord(at+15,p.Experience);m.WriteByte(at+17,p.Experience>>16);m.WriteByte(at+19,p.ActionCursor);m.WriteByte(at+25,p.Status);m.WriteByte(at+28,p.RosterIdentity??p.Curve!.Value);
  }
  PcSession Game()
  {
   var g=PcSession.New(content,skipOpening:true);g.State.StoredParty=Enumerable.Range(0,13).Select(c=>Fighter(c)).ToList();g.State.Party=[Fighter(0)];g.State.Inventory=[new(23,68),new(34,38),new(34,38),new(36,38),new(38,38),new(1,64)];
   foreach(var f in Enumerable.Range(0,128))g.State.StoryFlags.Add($"quest:{f}");g.State.StoryFlags.Add("quest:153");return g;
  }
  EffectVmMemory Memory(PcSession g,int map,bool active=false)
  {
   var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1A0,map);foreach(var p in g.State.StoredParty)Write(m,0x2800+p.Curve!.Value*32,p);if(active)for(var i=0;i<g.State.Party.Count;i++)Write(m,0xB00+i*32,g.State.Party[i]);
   m.WriteByte(0x1B2,g.State.Inventory.Count);for(var i=0;i<g.State.Inventory.Count;i++){m.WriteByte(0x100+i*2,g.State.Inventory[i].Id);m.WriteByte(0x101+i*2,g.State.Inventory[i].Attributes);}
   var ready=g.State.Party.Where(p=>p.ToRecord(data).SlotFlags>=192).ToArray();for(var i=0;i<ready.Length;i++)m.WriteByte(0x190+i,ready[i].Curve!.Value);m.WriteByte(0x190+ready.Length,255);return m;
  }
  void Compare(string name,PcSession g,EffectVmMemory m,int variant)
  {
   var flags=Enumerable.Range(0,128).Where(f=>(m.ReadByte(0x170+(f>>3))&(1<<(f&7)))!=0).ToArray();var native=Enumerable.Range(0,128).Where(g.QuestFlag).ToArray();
   var roster=Enumerable.Range(0,9).Select(i=>0xB00+i*32).TakeWhile(a=>m.ReadByte(a)>=128).Select(a=>m.ReadByte(a+28)).ToArray();var actual=g.State.Party.Select(p=>p.RosterIdentity??p.Curve!.Value).ToArray();
   var itemIds=Enumerable.Range(0,m.ReadByte(0x1B2)).Select(i=>m.ReadByte(0x100+i*2)).ToArray();var row=new{Name=name,Variant=variant,SourceFlags=flags,NativeFlags=native,SourceRoster=roster,NativeRoster=actual,SourceItems=itemIds,NativeItems=g.State.Inventory.Select(i=>i.Id).ToArray()};notes.Add(row);cases++;
   if(!flags.SequenceEqual(native)||!roster.SequenceEqual(actual)||!itemIds.SequenceEqual(g.State.Inventory.Select(i=>i.Id)))mismatches.Add(row);
  }
  foreach(var level in new[]{13,33,34,35,36,48})foreach(var ko in new[]{false,true})
  {
   var g=Game();g.State.Party=[Fighter(0,level)];g.State.StoredParty[0]=Fighter(0,level);if(ko){var p=g.State.StoredParty.Single(p=>p.Curve==4);p.Hp=0;p.Unavailable=true;}
   var m=Memory(g,16);g.State.GokuShipField=new(){GravityWins=new byte[10],NamekOrder=[1,3,4,5,6,7]};g.State.Story=new(){Stage=PcStoryStage.NamekTrainingReturn,TrainingReturn=new(){Phase=PcTrainingReturnPhase.TravelRequest}};
   Cpu.Run(source,m,0x03ED9C,maxInstructions:300000);g.TickStory();Compare("Ginyu arrival",g,m,level*2+(ko?1:0));
  }
  foreach(var mask in Enumerable.Range(0,8))
  {
   var g=Game();foreach(var pair in new[]{(9,1),(10,2),(3,4)})if((mask&pair.Item2)==0){var p=g.State.StoredParty.Single(p=>p.Curve==pair.Item1);p.Hp=0;p.Unavailable=true;}
   var m=Memory(g,11);g.State.PiccoloField=new(){Ship=new(){GravityWins=new byte[10]}};g.State.Story=new(){Stage=PcStoryStage.NamekFieldReturn,FieldReturn=new(){Phase=PcNamekFieldReturnPhase.Caption},Scene=new(){Kind=PcEarlySceneKind.NamekFieldReturn}};
   Cpu.Run(source,m,0x03ECEF,maxInstructions:300000);var script=0x060000|source.ReadWord(0x06D109+28*2);if(source.ReadByte(script+4)!=12||source.ReadByte(script+5)!=31)throw new InvalidDataException("Returned-party script prefix changed.");m.WriteByte(0x173,m.ReadByte(0x173)|128);typeof(PcSession).GetMethod("RestoreNamekFieldParty",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(g,null);Compare("Returned Namek party",g,m,mask);
  }
  foreach(var ko in new[]{false,true})
  {
   var g=Game();g.State.Party=[Fighter(1),Fighter(2),Fighter(3),Fighter(7)];if(ko){g.State.Party[2].Hp=0;g.State.Party[2].Unavailable=true;}foreach(var p in g.State.Party)g.State.StoredParty[g.State.StoredParty.FindIndex(s=>s.Curve==p.Curve)]=JsonSerializer.Deserialize<PcFighter>(JsonSerializer.Serialize(p))!;var m=Memory(g,24);
   g.State.Map=22;g.State.Story=new(){Stage=PcStoryStage.NamekMap24,Map24=new(){Phase=PcMap24Phase.FadeOut,Timer=32},Scene=new(){Kind=PcEarlySceneKind.NamekMap24}};
   Cpu.Run(source,m,0x03EEE2,maxInstructions:300000);g.TickStory();Compare("Final Namek field",g,m,ko?1:0);
  }
  var triggerCases=0;var triggerDifferences=new List<object>();
  void Trigger(int map,int x,int y,bool flying,int[] flags)
  {
   var g=Game();g.State.Map=map;g.State.WorldPlayerGroup=map==24?0:1;g.State.X=x;g.State.Y=y;g.State.Flying=flying;g.State.StoryFlags.RemoveWhere(f=>f.StartsWith("quest:")&&int.Parse(f.AsSpan(6))<128);foreach(var f in flags)g.State.StoryFlags.Add($"quest:{f}");
   if(map==24)g.State.LateFriezaField=new(){Opponent=new(){Id=56,Hp=10,MaxHp=10,Bp=1000},ReadyOrder=[0]};
   var m=Memory(g,map);m.WriteWord(0x1A2,x);m.WriteWord(0x1A4,y);m.WriteByte(0x1BC,flying?1:0);m.WriteByte(0x4F,1);m.WriteByte(0xD88,data.Map(map).TerrainAt(x,y));foreach(var f in flags)m.WriteByte(0x170+(f>>3),m.ReadByte(0x170+(f>>3))|1<<(f&7));
   Cpu.Run(source,m,0x03F163,maxInstructions:300000);int? expected=m.ReadByte(0x1648)>=128?m.ReadByte(0x1D8):null;g.Move(0,0);
   int? actual=g.State.PendingFieldScript??(g.State.Story?.Stage switch{PcStoryStage.NamekGuru=>81,PcStoryStage.NamekGinyuDuo=>49,PcStoryStage.NamekGokuCapsule=>50,PcStoryStage.NailDouble=>41,PcStoryStage.NamekFinalFrieza=>64,_=>(int?)null});
   var row=new{Map=map,X=x,Y=y,Flying=flying,Flags=flags,SourceScript=expected,NativeScript=actual,SourceLanding8=(m.ReadByte(0x171)&1)!=0,NativeLanding8=g.QuestFlag(8),SourceLanding9=(m.ReadByte(0x171)&2)!=0,NativeLanding9=g.QuestFlag(9)};if(expected!=actual||map==16&&(g.QuestFlag(8)!=((m.ReadByte(0x171)&1)!=0)||g.QuestFlag(9)!=((m.ReadByte(0x171)&2)!=0)))triggerDifferences.Add(row);triggerCases++;
  }
  foreach(var q2 in new[]{false,true})foreach(var q27 in new[]{false,true})foreach(var flying in new[]{false,true})
   Trigger(11,896,544,flying,new[]{q2?2:-1,q27?27:-1}.Where(f=>f>=0).ToArray());
  foreach(var mask in Enumerable.Range(0,8))foreach(var flying in new[]{false,true})foreach(var point in new[]{(383,2000),(384,2000),(1407,2000),(1408,2000),(800,1535),(800,1536),(800,2559),(800,2560),(1856,736),(2111,991),(2112,991),(1856,992)})
   Trigger(16,point.Item1,point.Item2,flying,new[]{10,14,28,29}.Concat(new[]{31,33,34}.Where((_,i)=>(mask&(1<<i))!=0)).ToArray());
  foreach(var done in new[]{false,true})foreach(var flying in new[]{false,true})foreach(var y in new[]{0,199,200,255})Trigger(34,128,y,flying,done?[3]:[]);
  foreach(var enabled in new[]{false,true})foreach(var flying in new[]{false,true})foreach(var point in new[]{(2047,2560),(2048,2559),(2048,2560),(2303,2815),(2304,2815)})Trigger(24,point.Item1,point.Item2,flying,enabled?[8]:[]);
  var result=new{Passed=mismatches.Count==0&&triggerDifferences.Count==0,Cases=cases,TriggerCases=triggerCases,TriggerDifferences=triggerDifferences,Mismatches=mismatches,Observations=notes,CpuExecuted=true,AssistedFixtures=true,NoGameWindow=true,NoAudioDevice=true};File.WriteAllText(Path.Combine(output,"handoffs.json"),JsonSerializer.Serialize(result));return new{result.Passed,result.Cases,result.TriggerCases,Mismatches=mismatches.Count,TriggerMismatches=triggerDifferences.Count};
 }
}
