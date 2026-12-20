using DbzLotss.RemakeRuntime;
using System.Text.Json;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
 internal static object VerifySaiyanArrival(PcContent content,string previous,string fixture,string source,string output)
 {
  if(Directory.Exists(output))throw new IOException("Choose fresh arrival evidence.");Directory.CreateDirectory(output);
  using var old=new PcContent(previous,validateImagePixels:false,deferAnimations:true);var checks=0;var futures=0;var migrations=0;var pixels=0L;
  void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
  string Resources(PcSession g)=>JsonSerializer.Serialize(new{g.State.Party,g.State.StoredParty,g.State.Inventory,g.State.Hand,g.State.Zeni,g.State.KingKaiCardsUsed,g.State.AttackRandom,g.State.DefenseRandom});
  PcSession Begin(PcContent c){var g=PcSession.LoadSave(c,File.ReadAllText(fixture));for(var n=0;g.State.Story?.Scene?.Kind!=PcEarlySceneKind.SaiyanArrival&&n<2000;n++){if(g.EarthDragonWaiting)g.ConfirmEarthDragon();else if(g.State.Dialogue is not null)g.AdvanceDialogue();else g.TickStory();}return g;}
  using var host=new PcGameHost(content,string.Empty);host.title=false;host.session=Begin(content);var game=host.session;var beforeResources=Resources(game);var movie=content.Data.EarthReturn.ArrivalMovie!;var seen=new HashSet<int>();var holds=new HashSet<int>();
  Check(game.SaiyanArrivalActive&&game.State.Story!.Scene!.SaiyanArrivalFrame==0,"Dragon/caption9 enters the actual new arrival owner.");
  for(var n=0;game.SaiyanArrivalActive&&n<10000;n++){
   var f=game.State.Story!.Scene!.SaiyanArrivalFrame!.Value;seen.Add(f);var save=game.Save();var actual=PcEarlyStoryRenderer.Render(game);var expected=File.ReadAllBytes(Path.Combine(source,$"frame-{f:D4}.rgba"));Check(actual.SequenceEqual(expected),$"Arrival frame{f} matches original source graphics exactly.");pixels+=256*239;
   Check(PcDialogueRenderer.Compose(game,actual).SequenceEqual(actual),"The ordinary dialogue overlay never covers native arrival windows or portraits.");Check(game.Save()==save,"Arrival drawing is read-only.");
   var firstHold=movie.Holds.FirstOrDefault(h=>h.Start==f);
   if(f%256==0||firstHold is not null){
    var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Arrival save is canonical.");game.TickStory();copy.TickStory();Check(game.Save()==copy.Save(),"Saved next arrival tick is exact.");game=host.session=PcSession.Restore(content,save);futures++;
    File.WriteAllText(Path.Combine(output,$"arrival-{f:D4}.pcsave.json"),save);
    if(firstHold is not null){holds.Add(firstHold.Start);File.WriteAllBytes(Path.Combine(output,$"arrival-page-{holds.Count}.rgba"),actual);}
   }
   var loop=movie.Holds.FirstOrDefault(h=>f==h.LoopStart);
   if(loop is not null){for(var i=0;i<loop.Length*2;i++)host.UpdateSaiyanArrivalInput(false,1.0/60);Check(game.SaiyanArrivalWaiting&&game.State.Story!.Scene!.SaiyanArrivalFrame==f,"Unconfirmed native idle/scrolling repeats without leaving the page or jumping its background.");}
   host.UpdateSaiyanArrivalInput(movie.Holds.Any(h=>f==h.LoopStart+h.Length-1),1.0/60);
  }
  Check(seen.Count==movie.Frames.Length&&holds.Count==7&&!game.SaiyanArrivalActive,"Entire landing,all seven scouter/flight pages and field request complete through actual host input.");
  Check(game.State.Story?.Scene?.Kind==PcEarlySceneKind.EarthFieldEntry&&game.State.Map==5,"Native arrival reaches the actual Earth field preparation.");
  var legacy=Begin(old);var legacyCases=new List<object>();var positions=new HashSet<string>();
  for(var n=0;legacy.State.Story?.Scene?.Kind==PcEarlySceneKind.SaiyanArrival&&n<500;n++){
   var scene=legacy.State.Story!.Scene!;var d=legacy.State.Dialogue;var key=$"{scene.Step}-{d?.Script}-{d?.Operation}-{d?.Page}";
   if(positions.Add(key)){
    var saved=legacy.Save();_=PcSession.Restore(old,saved);var migrated=PcSession.LoadSave(content,saved);Check(migrated.SaiyanArrivalActive&&migrated.State.Dialogue is null,"Older arrival save resumes in the correct named native owner.");Check(Resources(migrated)==Resources(legacy),"Arrival migration preserves roster/XP/HP/Ki/cards/money/RNG/training counter.");Check(PcSession.Restore(content,migrated.Save()).Save()==migrated.Save(),"Migrated arrival save remains canonical.");
    File.WriteAllText(Path.Combine(output,$"legacy-arrival-{migrations}.pcsave.json"),saved);File.WriteAllText(Path.Combine(output,$"migrated-arrival-{migrations}.pcsave.json"),migrated.Save());legacyCases.Add(new{Position=key,Frame=migrated.State.Story!.Scene!.SaiyanArrivalFrame});migrations++;
   }
   if(d is not null)legacy.AdvanceDialogue();else legacy.TickStory();
  }
  foreach(var g in new[]{game,legacy})for(var n=0;g.State.Story?.Stage==PcStoryStage.EarthReturn&&n<200;n++){if(g.State.Dialogue is not null)g.AdvanceDialogue();else g.TickStory();}
  Check(game.State.Story is null&&game.State.Map==5&&legacy.State.Map==5,"Earth field dialogue finishes and normal control returns.");Check(Resources(game)==Resources(legacy),"Arrival field roster/healing/levels/flags decision resources match unchanged typed progression.");
  File.WriteAllText(Path.Combine(output,"after-arrival-field.pcsave.json"),game.Save());
  var bad=JsonSerializer.Deserialize<PcSave>(File.ReadAllText(Path.Combine(output,"arrival-0000.pcsave.json")))!;bad.Story!.Scene!.SaiyanArrivalFrame=movie.Frames.Length;var rejected=false;try{PcSession.Restore(content,JsonSerializer.Serialize(bad));}catch(InvalidDataException){rejected=true;}Check(rejected,"Out-of-range arrival frame rejected.");
  return new{Passed=true,Checks=checks,SourceFrames=seen.Count,ExactSourcePixels=pixels,SavedNextTicks=futures,LegacyMigrations=migrations,LegacyCases=legacyCases,OriginalConfirmationPages=7,NativeFieldAndTypedProgressionRetained=true,InheritedAssistedFixture=game.State.TestAssisted,NewEarnedCampaignClaim=false,PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false,RuntimeRomRequired=false};
 }
}
