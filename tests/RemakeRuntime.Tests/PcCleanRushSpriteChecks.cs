using System.Reflection;
using System.Text.Json;
using System.Security.Cryptography;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Content.Effects;

// Assisted public rounds and retained active snapshots. Clean sprite art is
// deliberately scoped separately from original timing/gameplay qualification.
internal static class PcCleanRushSpriteChecks
{
 internal static object Run(PcContent content,string root,string output)
 {
 Directory.CreateDirectory(output);
var checks=0;var pictures=0;var changed=0;var rawChecks=0;var futures=0;var paused=0;long protectedPixels=0;var rows=new List<object>();
void Check(bool ok,string reason){checks++;if(!ok)throw new Exception(reason);}
void Golden(string label,byte[] picture)
{
 var expected=label switch
 {
  "before-rush-frame96"=>"291284A4ED09A15576C39331EFE1EC0062B7DC3F9A0F6FCE36771D55B00E3610",
  "before-rush-frame176"=>"2ADE1F3813E027E2C6CE3073EC681D5D23B0223940D180D18D750D1901C64E44",
  "actor40-frame96"=>"6D5DBC847BB03BB65B5C48B1F6E2EC54C7960BF5CD4A7CBAD89833DF3D6AC770",
  "actor42-frame96"=>"89658DE76E9D757B9E24B1936A862F2840922214C80A1C312AB295E884E97255",
  "legacy-finite-frame96"=>"8B1194C6D2CB3F2CB573185A5C46FF673FACBEB8997176C3F22B34E493AC32D2",
  _=>null
 };
 if(expected is not null)Check(Convert.ToHexString(SHA256.HashData(picture))==expected,"Reviewed clean rush picture changed: "+label);
}

PcNativeSelectedSkillMovie Movie(PcSession g)=>(PcNativeSelectedSkillMovie)typeof(PcSession).GetMethod("ActiveNativeSelectedSkill",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(g,null)!;
PcBattleGraphicsResidency Residency(PcNativeSelectedSkillMovie movie)
{var reader=typeof(PcNativeSelectedSkillMovie).GetField("reader",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(movie)!;return PcBattleGraphicsResidency.Capture("",(EffectBattleGraphicsResidency)reader.GetType().GetMethod("CaptureResidency")!.Invoke(reader,null)!);}
void Tick(PcSession g)
{if(g.NativeSelectionGate is{Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation})g.ConfirmNativeSelection();g.TickBattleClock();g.TickMotionAudioRelease();g.TickBattlePresentation();}
string Domain(PcSession g)=>JsonSerializer.Serialize(new{g.State.Party,g.State.Battle!.Enemies,g.State.Hand,g.State.Inventory,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom,g.State.Battle.Events,g.State.Battle.Round});
foreach(var baseline in new[]{"before-rush","before-physical","before-beam","before-v2"})
{
 var input=Path.Combine(root,baseline,"entry.pcsave.json");var bytes=File.ReadAllBytes(input);var g=PcSession.Restore(content,File.ReadAllText(input));var saved=g.Save();
 Check(saved==File.ReadAllText(input),"Old active movie does not restore canonically: "+baseline);var movie=Movie(g);byte[]? previousOam=null;EffectBattleFramePlayer? hooked=null;var edits=0;var same=0;
 for(var frame=0;frame<movie.Frames;frame++)
 {
  var existing=typeof(PcNativeSelectedSkillMovie).GetField("reader",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(movie);
  if(existing is not null)
  {
   var player=(EffectBattleFramePlayer)existing.GetType().GetFields(BindingFlags.Instance|BindingFlags.NonPublic).First(f=>f.FieldType==typeof(EffectBattleFramePlayer)).GetValue(existing)!;
   if(!ReferenceEquals(player,hooked))
   {
    hooked=player;var original=player.ObjectTileLayout;
    player.ObjectTileLayout=memory=>{var projection=original?.Invoke(memory);return video=>{previousOam=video.Oam.ToArray();return projection?.Invoke(video)??video;};};
   }
  }
  var actual=movie.RenderFull(frame).Pixels;var residency=Residency(movie);pictures++;
  if(frame%16==0)
  {
   foreach(var (suffix,raw) in new[]{("memory",residency.Memory),("vram",residency.Vram),("oam",residency.Oam)})
   {Check(raw.SequenceEqual(File.ReadAllBytes(Path.Combine(root,baseline,$"frame{frame}."+suffix))),"Display altered raw "+baseline+"/"+frame+"/"+suffix);rawChecks++;}
  }
  if(frame%4==0)
  {
   var old=File.ReadAllBytes(Path.Combine(root,baseline,$"frame{frame}.rgba"));var differences=0;var bad=0;var mask=new bool[256*239];
   if(previousOam is not null)
   for(var slot=0;slot<128;slot++)
   {
    var a=slot*4;var flags=previousOam[a+3];if((flags&1)!=1||previousOam[a+2]>=24)continue;
    var high=previousOam[512+(slot>>2)]>>((slot&3)*2)&3;var x=previousOam[a]|(high&1)<<8;if(x>=256)x-=512;var y=previousOam[a+1];var size=(high&2)==0?8:16;
    for(var dy=0;dy<size;dy++)for(var dx=0;dx<size;dx++){var xx=x+dx;var yy=(y+dy)&255;if((uint)xx<256&&yy<239)mask[yy*256+xx]=true;}
   }
   for(var i=0;i<256*239;i++)
   {
    var equal=actual.AsSpan(i*4,4).SequenceEqual(old.AsSpan(i*4,4));
    if(!equal){differences++;if(baseline!="before-rush"||!mask[i])bad++;}
    if(!mask[i])protectedPixels++;
   }
   if(bad>0){File.WriteAllBytes(Path.Combine(output,$"failed{frame}.oam"),previousOam!);File.WriteAllBytes(Path.Combine(output,$"failed{frame}.mask"),mask.Select(v=>v?(byte)255:(byte)0).ToArray());}
   Check(bad==0,"Pixels changed outside original rush-body sprite cells: "+baseline+"/"+frame+"/"+bad);
   if(differences>0){changed++;edits++;}else same++;
  }
  if(baseline=="before-rush"&&frame is 0 or 48 or 60 or 96 or 112 or 176 or 192 or 240)File.WriteAllBytes(Path.Combine(output,$"pink-frame{frame}.rgba"),actual);

 }
 Check(g.Save()==saved,"Frame projection changed saved live owner.");
 Check(baseline=="before-rush"?edits>0:edits==0,"Wrong scoped picture amendment: "+baseline);
 foreach(var frame in baseline=="before-rush"?new[]{60,96,112,176}:new[]{96})
 {
  var live=PcSession.Restore(content,saved);for(var n=0;live.State.Battle!.Presentation!.Frame<frame;n++){Check(n<2500,"Bounded live pose seek");Tick(live);}
  var before=live.Save();var actual=PcBattleUiRenderer.Render(live,new(PcBattleUiMode.Commands,0,0,0,0,0,[]));Check(live.Save()==before,"UI drawing changed active save.");var copy=PcSession.Restore(content,before);
  Check(copy.Save()==before&&PcBattleUiRenderer.Render(copy,new(PcBattleUiMode.Commands,0,0,0,0,0,[])).SequenceEqual(actual),"Old active saved picture differs after restore.");
  var label=baseline+"-frame"+frame;File.WriteAllText(Path.Combine(output,label+".pcsave.json"),before);File.WriteAllBytes(Path.Combine(output,label+".rgba"),actual);Golden(label,actual);paused++;
  for(var t=0;t<12;t++){Tick(live);Tick(copy);Check(live.Save()==copy.Save(),"Saved corrected movie future differs.");futures++;}
 }
 Check(bytes.SequenceEqual(File.ReadAllBytes(input)),"Old source save modified.");rows.Add(new{Baseline=baseline,Frames=movie.Frames,ChangedSamples=edits,RetainedSamples=same,Cues=movie.Cues});Console.WriteLine("Checked "+baseline);
}

foreach(var id in new[]{40,42})
{
 var g=PcSession.New(content,1,skipOpening:true);g.State.TestAssisted=true;g.State.Map=16;g.State.WorldPlayerGroup=1;g.State.Flying=true;
 var member=PcFighter.Create(content.Data,10,3,37);member.Hp=member.MaxHp=60000;member.Ki=member.MaxKi=1000;member.Bp=78774;g.State.Party=[member];
 var group=content.Data.Encounters.First(e=>e.Slots.Contains(id));g.BeginBattle(group.Id);var b=g.State.Battle!;
 foreach(var e in b.Enemies){e.Hp=0;e.Ki=0;}var enemy=b.Enemies.First(e=>e.Id==id);enemy.Hp=enemy.MaxHp=60000;enemy.Ki=enemy.MaxKi=1000;enemy.Bp=content.Data.Actor(id).Bp;enemy.Attack=6;enemy.Defense=8;enemy.Style=3;enemy.ActionCursor=0;enemy.Status=0;enemy.BattleRage=255;
 g.State.Hand[0]=new(1,8,0);g.State.AttackRandom=0;g.CommitRound([new(0,0,0,b.Enemies.IndexOf(enemy))]);b=g.State.Battle!;
 var at=b.Events.FindIndex(e=>e.EnemyActor&&e.Action==0);Check(at>=0,"Sibling physical move exists.");
 for(var n=0;b.EventCursor<at;n++){Check(n<20,"Bounded sibling event seek.");g.BeginBattlePresentation();while(g.BattlePresentationActive)Tick(g);}
 g.BeginBattlePresentation();for(var n=0;g.BattlePresentationActive&&b.Presentation?.NativeSkill is null;n++){Check(n<2000,"Bounded sibling selection.");Tick(g);}
 Check(b.Presentation?.NativeSkill is not null&&b.NativeSkills![b.Presentation.Event].Effect==9,"Sibling uses same native rushing strike.");var domain=Domain(g);var movie=Movie(g);
 foreach(var frame in new[]{0,48,60,96,112,176,192,movie.Frames-1}){var picture=movie.RenderFull(frame).Pixels;File.WriteAllBytes(Path.Combine(output,$"actor{id}-frame{frame}.rgba"),picture);Golden($"actor{id}-frame{frame}",picture);pictures++;}
 Check(Domain(g)==domain,"Sibling raster changed battle resources.");
 for(var n=0;b.Presentation!.Frame<96;n++){Check(n<1500,"Bounded sibling saved pose.");Tick(g);}
 var saved=g.Save();var peer=PcSession.Restore(content,saved);Check(peer.Save()==saved,"Sibling active save is canonical.");
 Check(PcBattleUiRenderer.Render(g,new(PcBattleUiMode.Commands,0,0,0,0,0,[])).SequenceEqual(PcBattleUiRenderer.Render(peer,new(PcBattleUiMode.Commands,0,0,0,0,0,[]))),"Sibling saved image differs.");
 File.WriteAllText(Path.Combine(output,$"actor{id}-frame96.pcsave.json"),saved);paused++;
 for(var t=0;t<12;t++){Tick(g);Tick(peer);Check(g.Save()==peer.Save(),"Sibling saved future differs.");futures++;}
 rows.Add(new{Actor=id,Frames=movie.Frames,AssistedPublicRound=true});Console.WriteLine("Checked actor"+id);
}
{
 var g=PcSession.Restore(content,File.ReadAllText(Path.Combine(root,"before-rush/entry.pcsave.json")));var b=g.State.Battle!;var p=b.Presentation!;
 var visual=b.PhysicalVisuals![p.Event];var clip=content.Data.BattleArtwork!.Motion!.Find(visual.Effect,visual.Air,true,visual.Flags,visual.Strong,visual.Result)!.Value;
 p.NativeSkill=null;p.NativeGraphics=null;p.NativeHeader=null;p.MotionClip=clip;p.SkillClip=null;p.PoseTimeline=false;p.Frames=content.Data.BattleArtwork.Motion.Clips[clip].Frames.Length;p.Frame=Math.Min(96,p.Frames-1);b.NativeSkills=null;b.NativeGraphicsResidency=null;
 var saved=g.Save();var peer=PcSession.Restore(content,saved);var picture=PcBattleUiRenderer.Render(g,new(PcBattleUiMode.Commands,0,0,0,0,0,[]));
 Check(PcBattleUiRenderer.Render(peer,new(PcBattleUiMode.Commands,0,0,0,0,0,[])).SequenceEqual(picture),"Legacy finite rush restore picture differs.");Check(peer.Save()==saved,"Legacy finite rush state differs.");
 File.WriteAllText(Path.Combine(output,"legacy-finite-frame96.pcsave.json"),saved);File.WriteAllBytes(Path.Combine(output,"legacy-finite-frame96.rgba"),picture);Golden("legacy-finite-frame96",picture);paused++;pictures++;
 for(var t=0;t<12;t++){Tick(g);Tick(peer);Check(g.Save()==peer.Save(),"Legacy finite rush future differs.");futures++;}
 rows.Add(new{LegacyFiniteRush=true,Clip=clip,Frames=p.Frames});Console.WriteLine("Checked legacy finite rush.");
}

var report=new{Passed=true,Checks=checks,FullPictures=pictures,ChangedSamples=changed,RawSourceSnapshots=rawChecks,ProtectedPixelComparisons=protectedPixels,PausedSaves=paused,SavedFutureTicks=futures,AssistedFixtures=true,NoActualPlayerWrites=true,Rows=rows};
File.WriteAllText(Path.Combine(output,"checks.json"),JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));return report;

 }
}
