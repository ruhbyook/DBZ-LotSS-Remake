using System.Reflection;
using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
using Cpu=DbzLotss.RemakeDataCompiler.TitleReference.OriginalFieldSourceCpu;
namespace DbzLotss.RemakeDataCompiler;
public static class PcNamekNpcAnimationReference
{
 public static object Run(string rom,string pack,string output,bool includeMovies=true)
 {
  Directory.CreateDirectory(output);using var content=new PcContent(pack,validateImagePixels:false,deferAnimations:true);var data=content.Data;var source=new OriginalEffectData(File.ReadAllBytes(rom));var differences=new List<object>();var cases=0;var futures=0;
  foreach(var count in new[]{1,8,9})foreach(var flags in new byte[]{0xC0,0x80,0xE0,0xE4})foreach(var rage in new byte[]{1,63})
  {
   var g=PcSession.New(content,skipOpening:true);g.State.Party=Enumerable.Range(0,count).Select(i=>PcFighter.Create(data,9,1,20)).ToList();var old=g.State.Party[^1];old.BodyFlags=flags;old.PowerCard=(byte?)((flags&32)!=0?6:null);old.BattleRage=rage;old.BattleDefense=29;old.BattleFavorite=6;old.Status=0x85;old.ActionCursor=3;
   var m=new EffectVmMemory(new byte[0x20000]);for(var i=0;i<count;i++){var p=g.State.Party[i];var r=p.ToRecord(data);var a=0xB00+i*32;m.WriteByte(a,r.SlotFlags);m.WriteByte(a+1,p.Id);m.WriteByte(a+2,p.Level);m.WriteWord(a+3,p.Hp);m.WriteWord(a+5,p.Ki);m.WriteWord(a+7,(int)p.Bp);m.WriteByte(a+9,(int)(p.Bp>>16));m.WriteWord(a+10,p.MaxHp);m.WriteWord(a+12,p.MaxKi);m.WriteByte(a+14,r.PriorityValue);m.WriteWord(a+15,p.Experience);m.WriteByte(a+17,p.Experience>>16);m.WriteByte(a+19,p.ActionCursor);m.WriteByte(a+23,r.DefenseScale);m.WriteByte(a+25,p.Status);m.WriteByte(a+27,r.FavoriteCardStyle);m.WriteByte(a+28,1);}
   Cpu.Run(source,m,0x03BB08,maxInstructions:100000);g.State.Story=new(){Stage=PcStoryStage.NamekChild,Child=new(){Phase=PcNamekChildPhase.BeforeSpawn,Ticks=15}};typeof(PcSession).GetMethod("TickNamekChild",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(g,null);var slot=g.State.Story.Child.Slot;var at=0xB00+slot*32;var child=g.State.Party[slot];var rr=child.ToRecord(data);
   var expected=new{Flags=m.ReadByte(at),Id=m.ReadByte(at+1),Level=m.ReadByte(at+2),Hp=m.ReadWord(at+3),Ki=m.ReadWord(at+5),Bp=(long)m.ReadLong(at+7),MaxHp=m.ReadWord(at+10),MaxKi=m.ReadWord(at+12),Rage=m.ReadByte(at+14),Xp=m.ReadLong(at+15),Cursor=m.ReadByte(at+19),Defense=m.ReadByte(at+23),Status=m.ReadByte(at+25),Favorite=m.ReadByte(at+27),Roster=m.ReadByte(at+28)};
   var actual=new{Flags=(int)rr.SlotFlags,Id=child.Id,Level=child.Level,Hp=child.Hp,Ki=child.Ki,Bp=child.Bp,MaxHp=child.MaxHp,MaxKi=child.MaxKi,Rage=(int)rr.PriorityValue,Xp=child.Experience,Cursor=(int)child.ActionCursor,Defense=(int)rr.DefenseScale,Status=(int)child.Status,Favorite=(int)rr.FavoriteCardStyle,Roster=child.RosterIdentity!.Value};cases++;if(JsonSerializer.Serialize(expected)!=JsonSerializer.Serialize(actual))differences.Add(new{Branch="CargoConstructor",Count=count,OldFlags=flags,OldRage=rage,Expected=expected,Actual=actual});
  }
  var foodCases=0;foreach(var flags in new byte[]{0xC0,0x80,0x40,0})foreach(var hp in new[]{0,1})
  {
   var g=PcSession.New(content,skipOpening:true);g.State.GokuShipField=new();g.State.RoomDoor=159;g.State.Map=data.Rooms.Single(r=>r.Door==159).Map;g.State.Party=[PcFighter.Create(data,57,0,20)];var p=g.State.Party[0];p.Hp=hp;p.Ki=0;p.BodyFlags=flags;p.Status=0x85;p.StatusGate=7;g.State.Dialogue=new(){Script=291,Operation=1,Choice=37};var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0xB00,p.ToRecord(data).SlotFlags);m.WriteWord(0xB03,p.Hp);m.WriteWord(0xB05,p.Ki);m.WriteWord(0xB0A,p.MaxHp);m.WriteWord(0xB0C,p.MaxKi);Cpu.Run(source,m,0x01D718,maxInstructions:100000);g.ChooseDialogue(0);foodCases++;cases++;if(p.Hp!=m.ReadWord(0xB03)||p.Ki!=m.ReadWord(0xB05)||p.Status!=0x85||p.StatusGate!=7)differences.Add(new{Branch="ShipFoodHealing",Flags=flags,Hp=hp,ExpectedHp=m.ReadWord(0xB03),ActualHp=p.Hp,ExpectedKi=m.ReadWord(0xB05),ActualKi=p.Ki});
   if(flags==0xC0&&hp==1){PcHealerServiceReference.Begin(m);var ticks=0;while(g.HealerServiceActive){if(g.HealerServiceBrightness!=(m.ReadByte(0x29)&15)||g.HealerServiceMosaic!=15-(m.ReadByte(0x718)&15))throw new InvalidDataException("Food fade differs from original frame services");PcHealerServiceReference.Tick(source,m);g.TickDialogue();ticks++;}if(ticks!=131||g.State.Dialogue is not{Script:292,WaitTicks:0})throw new InvalidDataException("Food source callback timing differs");futures=ticks;}
   if(!(flags==0xC0&&hp==1)&&g.State.Dialogue?.Healer is not{GokuShipFood:true})differences.Add(new{Branch="ShipFoodFadeMissing",Flags=flags,Hp=hp});
  }
  File.WriteAllText(Path.Combine(output,"npc.json"),JsonSerializer.Serialize(new{Passed=differences.Count==0,Cases=cases,Mismatches=differences.Count,FirstDifferences=differences.Take(10),OriginalCpuExecuted=true}));
  var movies=new List<object>();foreach(var id in includeMovies?new[]{27,30,31,37,40,43,46,49,53,54,55,56}:Array.Empty<int>())foreach(var seed in Enumerable.Range(1,16))
  {
   try{
    var g=PcSession.New(content,(ushort)seed,skipOpening:true);g.State.TestAssisted=true;g.State.Map=id>=55?24:10;g.State.X=336;g.State.Y=896;g.State.Dialogue=null;g.State.PendingFieldScript=null;g.State.Party=[PcFighter.Create(data,9,1,30)];var p=g.State.Party[0];p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=500;p.Bp=24000;var enc=data.Encounters.First(e=>e.Slots.Contains(id));g.BeginBattle(enc.Id);foreach(var e in g.State.Battle!.Enemies){e.Hp=e.MaxHp=60000;e.Ki=e.MaxKi=500;e.Attack=(byte)(1+(seed%8));e.Style=5;e.Defense=1;e.Bp=24000;e.ActionCursor=(byte)(seed-1);if(e.Id==49)e.Hp=30000;}g.State.Hand[0]=new(4,1,0);g.CommitRound([new(0,0,0,0)]);var b=g.State.Battle;var attacks=new List<object>();var steps=0;
    while(b.EventCursor<b.Events.Count&&steps<12000){var index=b.EventCursor;var ev=b.Events[index];g.BeginBattlePresentation();var pr=b.Presentation!;attacks.Add(new{Event=index,ev.EnemyActor,ev.Action,ev.Kind,Native=pr.NativeSkill is not null,pr.Frames,Reason=g.NativeGraphicsUnavailableReason});var native=false;var maxFrames=pr.Frames;string? reason=null;while(b.Presentation is {} active&&steps++<12000){native|=active.NativeSkill is not null;maxFrames=Math.Max(maxFrames,active.Frames);reason??=g.NativeGraphicsUnavailableReason;if(g.State.Phase==PcPhase.Battle)g.TickBattleClock();g.TickBattlePresentation();}attacks.Add(new{Event=index,Movie=true,Native=native,Frames=maxFrames,Reason=reason});}
    movies.Add(new{Actor=id,Seed=seed,Passed=steps<12000,Attacks=attacks});File.WriteAllText(Path.Combine(output,"movies-progress.json"),JsonSerializer.Serialize(movies));
   }catch(Exception ex){movies.Add(new{Actor=id,Seed=seed,Error=ex.GetBaseException().Message});}
  }
  File.WriteAllText(Path.Combine(output,"movies.json"),JsonSerializer.Serialize(movies));return new{NpcCases=cases,FoodCases=foodCases,NpcMismatches=differences.Count,AnimationBattles=movies.Count,SourceComparedFadeTicks=futures};
 }
}
