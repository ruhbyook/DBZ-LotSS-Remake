using System.Text.Json.Serialization;
namespace DbzLotss.RemakeRuntime;
public sealed class PcEarthDragonMovie
{
 public string[] Frames {get;set;}=[];
 public PcEarthDragonHold[] Holds {get;set;}=[];
 public int[] Phases {get;set;}=[];
 public int MusicStopFrame {get;set;}=-1;
 internal static void Validate(PcGameData game)
 {
  if(game.EarthReturn.DragonMovie is not{} movie)return;
  var images=game.Images.ToDictionary(i=>i.Id);
  if(movie.Frames.Length is <1 or >4000||movie.Phases.Length!=movie.Frames.Length||movie.Phases.Any(p=>p is <0 or >5)||movie.Holds.Length!=2||movie.MusicStopFrame is < -1||movie.MusicStopFrame>=movie.Frames.Length||
   movie.Frames.Any(id=>!images.TryGetValue(id,out var i)||i.Width!=256||i.Height!=239)||movie.Holds.Any(h=>h.Start<0||h.Length!=64||h.Start+h.Length>=movie.Frames.Length)||movie.Holds[0].Start+64>=movie.Holds[1].Start)
   throw new InvalidDataException("Invalid original Earth dragon movie.");
 }
}
public sealed record PcEarthDragonHold(int Start,int Length);
public sealed partial class PcSession
{
 public bool EarthDragonActive=>State.Story is{Stage:PcStoryStage.EarthReturn,Scene:{Kind:PcEarlySceneKind.Revival,DragonFrame:not null}};
 public bool EarthDragonWaiting=>EarthDragonActive&&Data.EarthReturn.DragonMovie!.Holds.Any(h=>State.Story!.Scene!.DragonFrame>=h.Start&&State.Story.Scene.DragonFrame<h.Start+h.Length);
 public byte[] RenderEarthDragon()=>EarthDragonActive?Content.Pixels(Data.EarthReturn.DragonMovie!.Frames[State.Story!.Scene!.DragonFrame!.Value]).ToArray():throw new InvalidOperationException("No Earth dragon movie.");
 public void ConfirmEarthDragon()
 {
  if(!EarthDragonWaiting)throw new InvalidOperationException("The dragon scene is not waiting for input.");
  var s=State.Story!.Scene!;var h=Data.EarthReturn.DragonMovie!.Holds.Single(h=>s.DragonFrame>=h.Start&&s.DragonFrame<h.Start+h.Length);s.DragonFrame=h.Start+h.Length;State.Ticks++;s.Frames++;
 }
 private void TickEarthDragon()
 {
  var s=State.Story!.Scene!;var movie=Data.EarthReturn.DragonMovie!;var f=s.DragonFrame!.Value;
  var hold=movie.Holds.SingleOrDefault(h=>f>=h.Start&&f<h.Start+h.Length);
  if(hold is not null&&f==hold.Start+hold.Length-1)s.DragonFrame=hold.Start;
  else if(f+1<movie.Frames.Length)s.DragonFrame=f+1;
  else {State.Story.Scene=new(){Kind=PcEarlySceneKind.Caption,Step=9};StartMessage(Data.EarthReturn.FollowingCaption);}
 }
 private void RepairEarthDragon()
 {
  if(Data.EarthReturn.DragonMovie is not{} movie||State.Story is not{Stage:PcStoryStage.EarthReturn,Scene:{Kind:PcEarlySceneKind.Revival,DragonFrame:null} scene})return;
  // Named legacy scene migration only: retain the player's story position,
  // supplies and roster; replace its incomplete drawing/dialogue owner.
  scene.DragonFrame=scene.Step switch{0=>0,1=>Math.Min(movie.Holds[1].Start-1,movie.Holds[0].Start+64+scene.Timer*4),2=>movie.Holds[1].Start,_=>movie.Holds[1].Start+64};scene.Step=0;scene.Timer=0;State.Dialogue=null;
 }
}
