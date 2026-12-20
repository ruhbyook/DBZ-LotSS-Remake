using DbzLotss.RemakeRuntime;
using System.Text.Json;
using System.Security.Cryptography;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
 internal static object VerifyEarthDragon(PcContent content,string previous,string source,string output)
 {
  if(Directory.Exists(output))throw new IOException("Choose fresh dragon check output.");Directory.CreateDirectory(output);
  using var old=new PcContent(previous,validateImagePixels:false,deferAnimations:true);var checks=0;var futureChecks=0;var pixelsCompared=0;var migrated=0;
  void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
  PcSession Fixture(PcContent c){var g=PcSession.New(c,skipOpening:true);g.State.TestAssisted=true;g.State.Map=7;g.State.X=128;g.State.Y=95;g.State.Facing=1;g.State.Party=[PcFighter.Create(c.Data,57,0,9)];g.State.StoredParty=[PcFighter.Create(c.Data,0,0,8),PcFighter.Create(c.Data,9,1,9),PcFighter.Create(c.Data,1,2,6)];g.State.KingKaiStage=3;g.State.KingKaiCardsUsed=16;g.State.StoryFlags.UnionWith(["quest:0","quest:3","quest:208","chapter:king-kai"]);g.Talk();for(var n=0;n<30&&g.State.Story?.Scene?.Kind!=PcEarlySceneKind.Revival;n++)g.AdvanceDialogue();return g;}
  string Resources(PcSession g)=>JsonSerializer.Serialize(new{g.State.Party,g.State.StoredParty,g.State.Inventory,g.State.Hand,g.State.Zeni,g.State.KingKaiCardsUsed,g.State.AttackRandom,g.State.DefenseRandom});
  using var host=new PcGameHost(content,string.Empty);host.title=false;host.session=Fixture(content);var game=host.session;var resources=Resources(game);var movie=content.Data.EarthReturn.DragonMovie!;
  Check(game.EarthDragonActive&&game.State.Story!.Scene!.DragonFrame==0,"Actual Kai departure/caption7 enters the corrected dragon movie.");
  var seen=new HashSet<int>();var holds=new HashSet<int>();var saved=new List<string>();
  for(var step=0;game.EarthDragonActive&&step<1000;step++){
   var f=game.State.Story!.Scene!.DragonFrame!.Value;seen.Add(f);var before=game.Save();var actual=PcEarlyStoryRenderer.Render(game);var original=File.ReadAllBytes(Path.Combine(source,$"frame-{f:D4}.rgba"));Check(actual.SequenceEqual(original),$"Source scene frame{f} matches exactly.");pixelsCompared+=256*239;
   Check(PcDialogueRenderer.Compose(game,actual).SequenceEqual(actual),"Ordinary field dialogue cannot cover the original dragon panel.");Check(game.Save()==before,"Dragon rendering is read-only.");
   if(f%40==0||game.EarthDragonWaiting&&holds.Add(movie.Holds.Single(h=>f>=h.Start&&f<h.Start+h.Length).Start)){
    var copy=PcSession.Restore(content,before);Check(copy.Save()==before,"Saved dragon frame is canonical.");Check(PcEarlyStoryRenderer.Render(copy).SequenceEqual(actual),"Saved dragon reproduces the original raster.");
    game.TickStory();copy.TickStory();Check(game.Save()==copy.Save(),"Saved dragon next tick matches.");game=host.session=PcSession.Restore(content,before);futureChecks++;
    var name=$"dragon-{f:D4}.pcsave.json";File.WriteAllText(Path.Combine(output,name),before);saved.Add(name);
    if(game.EarthDragonWaiting){
     var h=movie.Holds.Single(h=>f>=h.Start&&f<h.Start+h.Length);for(var t=0;t<128;t++)host.UpdateEarthDragonInput(false,1.0/60);Check(game.EarthDragonWaiting&&game.State.Story!.Scene!.DragonFrame==f,"Input pause animates two exact64-frame loops without continuing.");
    }
   }
   var confirm=movie.Holds.Any(h=>f==h.Start+h.Length-1);host.UpdateEarthDragonInput(confirm,1.0/60);
  }
  Check(!game.EarthDragonActive&&seen.Count==750&&holds.Count==2,"All750 frames and both original confirmation pauses completed through actual host input.");
  Check(game.State.Dialogue?.Script==content.Data.EarthReturn.FollowingCaption&&Resources(game)==resources,"Caption9 receives control with unchanged resources.");
  var legacy=Fixture(old);var legacyCases=new List<object>();
  for(var phase=0;phase<4;phase++){
   var before=legacy.Save();var copy=PcSession.LoadSave(content,before);Check(copy.EarthDragonActive&&copy.State.Dialogue is null,"Legacy dragon scene migrates into its named native movie owner.");Check(Resources(copy)==Resources(legacy),"Legacy migration preserves fighters,stock,hand,money,RNG and training counter.");Check(PcSession.Restore(content,copy.Save()).Save()==copy.Save(),"Migrated dragon future is canonical.");
   var name=$"legacy-dragon-step{phase}.pcsave.json";File.WriteAllText(Path.Combine(output,name),before);File.WriteAllText(Path.Combine(output,$"migrated-dragon-step{phase}.pcsave.json"),copy.Save());legacyCases.Add(new{Step=phase,Frame=copy.State.Story!.Scene!.DragonFrame});migrated++;
   if(phase==0)while(legacy.State.Dialogue is not null)legacy.AdvanceDialogue();else if(phase==1)for(var t=0;t<96;t++)legacy.TickStory();else if(phase==2)while(legacy.State.Dialogue is not null)legacy.AdvanceDialogue();
  }
  foreach(var g in new[]{game,legacy})for(var n=0;g.State.Story?.Stage==PcStoryStage.EarthReturn&&n<1500;n++){if(g.State.Dialogue is not null)g.AdvanceDialogue();else if(g.SaiyanArrivalWaiting)g.ConfirmSaiyanArrival();else g.TickStory();}
  Check(game.State.Map==5&&game.State.Story is null&&legacy.State.Map==5,"Corrected dragon still reaches the ordinary Saiyan Earth field.");
  Check(Resources(game)==Resources(legacy),"Earth arrival roster,levels,healing,stock and RNG equal the unchanged original typed progression.");
  File.WriteAllText(Path.Combine(output,"after-Earth-field.pcsave.json"),game.Save());
  var bad=JsonSerializer.Deserialize<PcSave>(File.ReadAllText(Path.Combine(output,saved[0])))!;bad.Story!.Scene!.DragonFrame=750;var rejected=false;try{PcSession.Restore(content,JsonSerializer.Serialize(bad));}catch(InvalidDataException){rejected=true;}Check(rejected,"Out-of-range dragon movie save rejected.");
  return new{Passed=true,Checks=checks,SourceFrames=seen.Count,ExactSourcePixels=pixelsCompared,SavedNextTickChecks=futureChecks,LegacyScenesMigrated=migrated,LegacyCases=legacyCases,ConnectedEarthFieldReached=true,AssistedComponentPreparation=true,NoEarnedCampaignClaim=true,RuntimeRomRequired=false,PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false};
 }
}
