using System.Text.Json.Serialization;
namespace DbzLotss.RemakeRuntime;
public sealed class PcSaiyanArrivalMovie
{
 public string[] Frames {get;set;}=[];
 public PcSaiyanArrivalHold[] Holds {get;set;}=[];
 public int[] Phases {get;set;}=[];
 internal static void Validate(PcGameData game)
 {
  if(game.EarthReturn.ArrivalMovie is not{} m)return;var images=game.Images.ToDictionary(i=>i.Id);
  if(m.Frames.Length is <1 or >10000||m.Phases.Length!=m.Frames.Length||m.Phases.Any(p=>p is <0 or >3)||m.Holds.Length!=7||
   m.Frames.Any(id=>!images.TryGetValue(id,out var i)||i.Width!=256||i.Height!=239)||
   m.Holds.Where((h,i)=>h.Start<0||h.Length!=(i<5?64:1024)||h.LoopStart!=h.Start+h.Length||h.LoopStart+h.Length>=m.Frames.Length||h.Message!=(i<5?68:122)||i>0&&m.Holds[i-1].LoopStart+m.Holds[i-1].Length>=h.Start).Any())throw new InvalidDataException("Invalid native Saiyan arrival movie.");
 }
}
public sealed record PcSaiyanArrivalHold(int Start,int LoopStart,int Length,int Message);
public sealed partial class PcSession
{
 public bool SaiyanArrivalActive=>State.Story is{Stage:PcStoryStage.EarthReturn,Scene:{Kind:PcEarlySceneKind.SaiyanArrival,SaiyanArrivalFrame:not null}};
 public bool SaiyanArrivalWaiting=>SaiyanArrivalActive&&Data.EarthReturn.ArrivalMovie!.Holds.Any(h=>State.Story!.Scene!.SaiyanArrivalFrame>=h.Start&&State.Story.Scene.SaiyanArrivalFrame<h.LoopStart+h.Length);
 public byte[] RenderSaiyanArrival()=>SaiyanArrivalActive?Content.Pixels(Data.EarthReturn.ArrivalMovie!.Frames[State.Story!.Scene!.SaiyanArrivalFrame!.Value]).ToArray():throw new InvalidOperationException("No native Saiyan arrival.");
 private void InitializeSaiyanArrival()
 {State.Story!.Scene=Data.EarthReturn.ArrivalMovie is not null?new(){Kind=PcEarlySceneKind.SaiyanArrival,SaiyanArrivalFrame=0}:new(){Kind=PcEarlySceneKind.SaiyanArrival,Actors=Data.EarthReturn.ArrivalActors.ToList()};}
 public void ConfirmSaiyanArrival()
 {
  if(!SaiyanArrivalWaiting)throw new InvalidOperationException("Arrival is not awaiting confirmation.");var s=State.Story!.Scene!;var h=Data.EarthReturn.ArrivalMovie!.Holds.Single(h=>s.SaiyanArrivalFrame>=h.Start&&s.SaiyanArrivalFrame<h.LoopStart+h.Length);s.SaiyanArrivalFrame=h.LoopStart+h.Length;State.Ticks++;s.Frames++;
 }
 private void TickSaiyanArrival()
 {
  var s=State.Story!.Scene!;var m=Data.EarthReturn.ArrivalMovie!;var f=s.SaiyanArrivalFrame!.Value;var h=m.Holds.SingleOrDefault(h=>f>=h.Start&&f<h.LoopStart+h.Length);
  if(h is not null&&f==h.LoopStart+h.Length-1)s.SaiyanArrivalFrame=h.LoopStart;else if(f+1<m.Frames.Length)s.SaiyanArrivalFrame=f+1;else EnterSaiyanEarth();
 }
 private void RepairSaiyanArrival()
 {
  if(Data.EarthReturn.ArrivalMovie is not{} movie||State.Story is not{Stage:PcStoryStage.EarthReturn,Scene:{Kind:PcEarlySceneKind.SaiyanArrival,SaiyanArrivalFrame:null} scene})return;
  var firstFlight=Array.FindIndex(movie.Phases,p=>p==2);var last=movie.Holds[^1];
  scene.SaiyanArrivalFrame=State.Dialogue?.Script switch{
   68=>movie.Holds[Math.Clamp((State.Dialogue.Operation==1?2:0)+State.Dialogue.Page,0,4)].Start,
   122=>movie.Holds[5+Math.Clamp(State.Dialogue.Page,0,1)].Start,
   _=>scene.Step==0?scene.Timer*movie.Holds[0].Start/128:scene.Step==1?firstFlight+scene.Timer*(movie.Holds[5].Start-firstFlight)/64:Math.Min(movie.Frames.Length-1,last.LoopStart+last.Length+scene.Timer*(movie.Frames.Length-last.LoopStart-last.Length-1)/64)};
  scene.Step=0;scene.Timer=0;scene.Actors.Clear();State.Dialogue=null;
 }
}
