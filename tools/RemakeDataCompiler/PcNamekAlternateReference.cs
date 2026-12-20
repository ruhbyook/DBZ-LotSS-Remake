using System.Reflection;
using DbzLotss.RemakeCore.Battle;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
using Cpu=DbzLotss.RemakeDataCompiler.TitleReference.OriginalFieldSourceCpu;
namespace DbzLotss.RemakeDataCompiler;
public static class PcNamekAlternateReference
{
 public static object Run(string rom,string pack,string output)
 {
  using var content=new PcContent(pack,validateImagePixels:false,deferAnimations:true);var data=content.Data;var source=new OriginalEffectData(File.ReadAllBytes(rom));var cases=0;var differences=new List<object>();
  foreach(var level in new[]{33,40,47,48})foreach(var down in new[]{false,true})foreach(var style in new byte[]{0,3,6})
  {
   var g=PcSession.New(content,skipOpening:true);var p=PcFighter.Create(data,2,2,level);p.Hp=down?0:1;p.Unavailable=down;p.Ki=1;p.Experience=123456;p.BattleFavorite=style;p.Status=0x85;p.ActionCursor=3;g.State.Party=[p];
   var m=new EffectVmMemory(new byte[0x20000]);var r=p.ToRecord(data);m.WriteByte(0xB00,r.SlotFlags);m.WriteByte(0xB01,p.Id);m.WriteByte(0xB02,p.Level);m.WriteWord(0xB03,p.Hp);m.WriteWord(0xB05,p.Ki);m.WriteWord(0xB07,(int)p.Bp);m.WriteByte(0xB09,(int)(p.Bp>>16));m.WriteWord(0xB0A,p.MaxHp);m.WriteWord(0xB0C,p.MaxKi);m.WriteByte(0xB0E,r.PriorityValue);m.WriteWord(0xB0F,p.Experience);m.WriteByte(0xB11,p.Experience>>16);m.WriteByte(0xB13,p.ActionCursor);m.WriteByte(0xB17,r.DefenseScale);m.WriteByte(0xB19,p.Status);m.WriteByte(0xB1B,style);m.WriteByte(0xB1C,2);m.WriteByte(0x1BB,1);
   Cpu.Run(source,m,0x03D1B4,maxInstructions:300000);
   typeof(PcSession).GetMethod("ApplySpecialNamekFusion",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(g,null);r=p.ToRecord(data);
   var expected=new{Id=m.ReadByte(0xB01),Level=m.ReadByte(0xB02),Hp=m.ReadWord(0xB03),MaxHp=m.ReadWord(0xB0A),Ki=m.ReadWord(0xB05),MaxKi=m.ReadWord(0xB0C),Bp=(long)m.ReadLong(0xB07),Experience=m.ReadLong(0xB0F),Flags=m.ReadByte(0xB00),Favorite=m.ReadByte(0xB1B),Defense=m.ReadByte(0xB17),Rage=m.ReadByte(0xB0E),Status=m.ReadByte(0xB19),Cursor=m.ReadByte(0xB13)};
   var actual=new{Id=p.Id,Level=p.Level,Hp=p.Hp,MaxHp=p.MaxHp,Ki=p.Ki,MaxKi=p.MaxKi,Bp=p.Bp,Experience=p.Experience,Flags=(int)r.SlotFlags,Favorite=(int)r.FavoriteCardStyle,Defense=(int)r.DefenseScale,Rage=(int)r.PriorityValue,Status=(int)p.Status,Cursor=(int)p.ActionCursor};cases++;
   if(JsonSerializer.Serialize(expected)!=JsonSerializer.Serialize(actual))differences.Add(new{Branch="SpecialPiccoloFusion",Level=level,Down=down,OldFavorite=style,Expected=expected,Actual=actual});
  }
  foreach(var down in new[]{false,true})foreach(var special in new[]{false,true})
  {
   var g=PcSession.New(content,skipOpening:true);g.State.Party=[PcFighter.Create(data,9,1,35),PcFighter.Create(data,2,2,40),PcFighter.Create(data,97,11,1)];var d=g.State.Party[2];d.Hp=down?0:1;d.Unavailable=down;g.State.Story=new(){Stage=PcStoryStage.NamekFusion,NamekFusion=new(){Phase=PcNamekFusionPhase.BeforeOutcome,Timer=31,Parameter=4}};if(special)g.State.StoryFlags.Add("quest:7");
   var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1BB,3);m.WriteByte(0x164C,11);
   for(var i=0;i<3;i++){var a=0xB00+i*32;var p=g.State.Party[i];m.WriteByte(a,p.ToRecord(data).SlotFlags);m.WriteByte(a+1,p.Id);m.WriteByte(a+2,p.Level);m.WriteWord(a+3,p.Hp);m.WriteWord(a+5,p.Ki);m.WriteByte(a+28,p.Curve!.Value);}
   Cpu.Run(source,m,0x03CF8C,maxInstructions:300000);typeof(PcSession).GetMethod("TickNamekFusion",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(g,null);
   var expected=Enumerable.Range(0,m.ReadByte(0x1BB)).Select(i=>m.ReadByte(0xB1C+i*32)).ToArray();var actual=g.State.Party.Select(p=>p.Curve!.Value).ToArray();cases++;if(!expected.SequenceEqual(actual))differences.Add(new{Branch="DendeFusionRemoval",Down=down,Special=special,Expected=expected,Actual=actual});
  }
  foreach(var survivor in new[]{43,46})foreach(var body in new byte[]{0,2})foreach(var won in new[]{false,true})foreach(var origin in new[]{(1856,736),(1920,896),(2111,991)})
  {
   if(won&&body==2)continue;
   var g=PcSession.New(content,skipOpening:true);g.State.Map=16;g.State.X=origin.Item1;g.State.Y=origin.Item2;g.State.WorldPlayerGroup=1;var p=PcFighter.Create(data,57,0,36);p.Hp=won?37:1;g.State.Party=[p];g.State.StoredParty=[PcFighter.Create(data,9,1,25),PcFighter.Create(data,10,3,25)];var a=new PcGokuCapsuleState{Script=50,OriginX=g.State.X,OriginY=g.State.Y,Survivor=survivor,WaitingOrder=[1,3]};g.State.Story=new(){Stage=PcStoryStage.NamekGinyuSolo,GinyuSolo=new(){Phase=won?PcGinyuSoloPhase.VictorySceneRequest:PcGinyuSoloPhase.DefeatCleanup,Arrival=a,BodyState=body,SoloOutcome=won?null:p}};
   var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1648,128);m.WriteByte(0x1D8,50);m.WriteByte(0xEA3,81);m.WriteByte(0x15FA,won?128:129);m.WriteByte(0x15F1,body);if(survivor==46)m.WriteByte(0x173,16);m.WriteWord(0x1A2,g.State.X);m.WriteWord(0x1A4,g.State.Y);m.WriteByte(0x190,0);m.WriteByte(0x191,1);m.WriteByte(0x192,3);m.WriteByte(0x193,255);
   foreach(var f in g.State.StoredParty){var at=0x2800+f.Curve!.Value*32;m.WriteByte(at,192);m.WriteByte(at+1,f.Id);m.WriteByte(at+2,f.Level);m.WriteWord(at+3,f.Hp);m.WriteWord(at+5,f.Ki);m.WriteByte(at+28,f.Curve.Value);}
   m.WriteByte(0x1180,160);m.WriteByte(0x1181,81);m.WriteWord(0x1182,origin.Item1-8);m.WriteWord(0x1184,origin.Item2-24);m.WriteByte(0x1187,survivor==43?165:164);m.WriteByte(0x1188,survivor==43?83:82);m.WriteWord(0x1189,origin.Item1+8);m.WriteWord(0x118B,origin.Item2-24);var npcMemory=m.Bytes.Span.Slice(0x1180,14).ToArray();
   Cpu.Run(source,m,0x03FD64,maxInstructions:300000);if(!m.Bytes.Span.Slice(0x1180,14).SequenceEqual(npcMemory))throw new InvalidDataException("Original Ginyu return changed its retained physical NPCs");typeof(PcSession).GetMethod("TickGinyuSolo",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(g,null);var camera=PcFieldRenderer.Camera(g);
   var expected=new{Encounter=m.ReadByte(0xEA3),Roster=Enumerable.Range(0,m.ReadByte(0x1BB)).Select(i=>m.ReadByte(0xB1C+i*32)).ToArray(),CameraX=m.ReadWord(0x1A6),CameraY=m.ReadWord(0x1A8)};var actual=new{Encounter=g.State.Story!.GinyuSolo!.NextEncounter,Roster=g.State.Party.Select(f=>f.Curve!.Value).ToArray(),CameraX=camera.X,CameraY=camera.Y};cases++;
   if(JsonSerializer.Serialize(expected)!=JsonSerializer.Serialize(actual))differences.Add(new{Branch="GinyuSoloReturn",Survivor=survivor,Body=body,Victory=won,Expected=expected,Actual=actual});
  }
  foreach(var round in new[]{0,5,6,7,128})foreach(var stock in new[]{Array.Empty<int>(),new[]{33,35,39},Enumerable.Range(33,8).ToArray(),new[]{33,33,34,34,39,39,1}})
  {
   var g=PcSession.New(content,skipOpening:true);g.State.Inventory=stock.Select(id=>new PcInventoryItem(id,data.Items.Single(i=>i.Id==id).Attributes)).ToList();g.State.Story=new(){Stage=PcStoryStage.NamekNail,Nail=new(){Phase=PcNailPhase.AfterBattleWait,Timer=15,RoundIndex=round}};var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1652,round);m.WriteByte(0x1B2,stock.Length);for(var i=0;i<stock.Length;i++){m.WriteByte(0x100+i*2,stock[i]);m.WriteByte(0x101+i*2,data.Items.Single(v=>v.Id==stock[i]).Attributes);}
   Cpu.Run(source,m,0x03D250,maxInstructions:300000);typeof(PcSession).GetMethod("TickNailStory",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(g,null);var expected=Enumerable.Range(0,m.ReadByte(0x1B2)).Select(i=>m.ReadByte(0x100+i*2)).ToArray();cases++;if(!expected.SequenceEqual(g.State.Inventory.Select(i=>i.Id))||g.QuestFlag(0)!=((m.ReadByte(0x170)&1)!=0))differences.Add(new{Branch="NailRoundBonusAndBalls",Round=round,Inventory=stock,Expected=expected,Actual=g.State.Inventory.Select(i=>i.Id).ToArray()});
  }
  foreach(var counter in new[]{0,1,4,5,6})
  {
   var g=PcSession.New(content,skipOpening:true);g.State.Map=17;g.State.Phase=PcPhase.Battle;g.State.Story=new(){Stage=PcStoryStage.NamekCopyFrieza,CopyFrieza=new()};g.State.Battle=new(){Encounter=88,Round=counter+1,Enemies=[new(){Id=99,Hp=120,MaxHp=120,Ki=30,MaxKi=30,Bp=10000}]};var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0xC40,counter);m.WriteByte(0x1648,128);
   Cpu.Run(source,m,0x03D8F5,maxInstructions:300000,shouldStop:pc=>pc is 0x03D579 or 0x03D928);typeof(PcSession).GetMethod("TryFinishCopyFriezaRound",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(g,null);var expected=(m.ReadByte(0x173)&2)!=0;cases++;if(g.State.Story!.CopyFrieza!.TimedExit!=expected||g.QuestFlag(25)!=expected||g.QuestFlag(152)!=((m.ReadByte(0x183)&1)!=0))differences.Add(new{Branch="CopyFriezaTimedReturn",Counter=counter,Expected=expected,Actual=g.State.Story.CopyFrieza.TimedExit});
  }
  var cpuCases=cases;var rawRom=File.ReadAllBytes(rom);
  object Prefix(BattleRecord r)=>new{r.SlotFlags,r.CardId,r.Level,r.CurrentHp,r.CurrentKi,r.BaseBattlePower,r.MaxHp,r.MaxKi,r.FavoriteCardStyle};
  BattleRecord Record(int id,int index,bool player){var r=new BattleRecord{CardId=(byte)id,Level=20,FavoriteCardStyle=(byte)data.Actor(id).Favorite};r.SlotFlags=(byte)(player?192:64);r.CurrentHp=51+index;r.CurrentKi=11+index;r.BaseBattlePower=r.EffectiveBattlePower=10000+index*234;r.MaxHp=200+index;r.MaxKi=40+index;return r;}
  foreach(var pi in Enumerable.Range(0,3))foreach(var ei in Enumerable.Range(0,2))foreach(var selectedPi in Enumerable.Range(0,3))foreach(var selectedEi in Enumerable.Range(0,2))foreach(var ko in new[]{0,1,2,3})
  {
   var ps=new[]{Record(66,0,true),Record(67,1,true),Record(71,2,true)};var es=new[]{Record(49,3,false),Record(43,4,false)};var state=new PcPartyBodyState();PcPartyBodyRules.Stage(ps[pi],es[ei],pi,ei,state);if(ko is 0 or 2){ps[pi].CurrentHp=0;ps[pi].SlotFlags&=191;}if(ko is 1 or 2){es[ei].CurrentHp=0;es[ei].SlotFlags&=191;}
   var expected=PcGinyuPartyReference.Complete(rawRom,ps,es,selectedPi,selectedEi,pi,ei,state.SavedEnemyId,state.SavedEnemyFavorite);PcPartyBodyRules.Complete(ps,es,selectedPi,selectedEi,state);cases++;
   if(JsonSerializer.Serialize(ps.Select(Prefix))!=JsonSerializer.Serialize(expected.Players.Select(Prefix))||JsonSerializer.Serialize(es.Select(Prefix))!=JsonSerializer.Serialize(expected.Enemies.Select(Prefix))||state.State!=expected.State)differences.Add(new{Branch="GinyuBoundBodyKnockout",Player=pi,Enemy=ei,SelectedPlayer=selectedPi,SelectedEnemy=selectedEi,Knockout=ko});
  }
  foreach(var previous in Enumerable.Range(0,3))foreach(var pi in Enumerable.Range(0,3))foreach(var ei in Enumerable.Range(0,2))
  {
   var ps=new[]{Record(66,0,true),Record(67,1,true),Record(71,2,true)};var es=new[]{Record(49,3,false),Record(43,4,false)};var expected=PcGinyuPartyReference.Repeat(rawRom,ps,es,pi,ei,previous);var state=new PcPartyBodyState{State=2,Player=previous};var working=BattleRecordSnapshot.FromRecord(ps[pi]).ToRecord();PcPartyBodyRules.Prepare(ps,es[ei],state);PcGinyuBodyRules.CopyBody(working,ps[pi]);PcPartyBodyRules.Stage(ps[pi],es[ei],pi,ei,state);cases++;
   if(JsonSerializer.Serialize(ps.Select(Prefix))!=JsonSerializer.Serialize(expected.Players.Select(Prefix))||JsonSerializer.Serialize(es.Select(Prefix))!=JsonSerializer.Serialize(expected.Enemies.Select(Prefix)))differences.Add(new{Branch="GinyuRepeatedSwitch",Previous=previous,Player=pi,Enemy=ei});
  }
  var result=new{Passed=differences.Count==0,Cases=cases,Mismatches=differences.Count,FirstDifferences=differences.Take(5),OriginalCpuCases=cpuCases,TranslatedOriginalBodyCases=cases-cpuCases,OriginalCpuExecuted=true,AssistedFixtures=true,NoGameWindow=true,NoAudioDevice=true};File.WriteAllText(output,JsonSerializer.Serialize(result));return new{result.Passed,result.Cases,result.Mismatches,result.FirstDifferences};
 }
}
