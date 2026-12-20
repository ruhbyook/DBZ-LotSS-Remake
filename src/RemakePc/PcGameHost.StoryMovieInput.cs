using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
 private void UpdateEarthDragonInput(bool confirm,double elapsed)
 {
  if(confirm&&session.EarthDragonWaiting){session.ConfirmEarthDragon();debt=0;notice="";return;}
  debt=Math.Min(debt+elapsed,.15);
  for(var i=0;debt>=1.0/60&&i<9&&session.EarthDragonActive;i++){debt-=1.0/60;session.TickStory();}
  notice="";
 }
 private void UpdateSaiyanArrivalInput(bool confirm,double elapsed)
 {
  if(confirm&&session.SaiyanArrivalWaiting){session.ConfirmSaiyanArrival();debt=0;notice="";return;}
  debt=Math.Min(debt+elapsed,.15);
  for(var i=0;debt>=1.0/60&&i<9&&session.SaiyanArrivalActive;i++){debt-=1.0/60;session.TickStory();}
  notice="";
 }
}
