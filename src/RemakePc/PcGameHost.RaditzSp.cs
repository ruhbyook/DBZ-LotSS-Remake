using DbzLotss.RemakeRuntime;
using Raylib_cs;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    private readonly List<PcRaditzSpReservation> raditzSpReservations=[];
    private PcRaditzSpCaption? raditzSpCaption;
    private double raditzSpDebt;
    private int OriginalRunCursor => RaditzSpRootAvailable ? 3 : 2;
    private bool RaditzSpRootAvailable=>session.RaditzSupportArtworkAvailable&&session.RaditzSpPlayers.Count>0&&
        !orders.Any(order=>order.Skill==PcSession.GrabSkill);
    private void ClearOrdersPreservingSpBindings()
    {
        foreach(var order in orders.Where(order=>order.Skill==PcSession.GrabSkill&&order.Card>=0))
            if(!raditzSpReservations.Any(row=>row.Card==order.Card))
                raditzSpReservations.Add(new(session.State.Battle!.Round,order.Player,order.Card,session.State.Hand[order.Card],order.Target));
        orders.Clear();
    }
    private void ResetOrdersPreservingSpReservations()
    {
        ClearOrdersPreservingSpBindings();
        var retained=raditzSpReservations.ToArray();ResetOrders();
        var goku=session.State.Party.FindIndex(player=>(player.RosterIdentity??player.Curve)==0);
        if(retained.Length!=0&&goku<0)throw new InvalidDataException("SP card binding lost its reordered Goku.");
        raditzSpReservations.AddRange(retained.Select(row=>row with{Player=goku}));
        session.ValidateRaditzSpReservations(raditzSpReservations);
    }
    // This modal dispatcher precedes all fight/item/run shortcuts. Tab advances
    // source text clocks but cannot accept the special action or confirmation.
    private bool UpdateRaditzSpPlanning(OriginalBattleInput? injected)
    {
        if(originalBattleMode is not (PcBattleUiMode.RaditzSpRoster or PcBattleUiMode.RaditzSpConfirm))return false;
        if(!session.RaditzSupportArtworkAvailable||session.RaditzSpPlayers.Count==0)
        {raditzSpCaption=null;SelectBattleMode(PcBattleUiMode.Commands);return true;}
        var confirm=injected?.Confirm??(Key(KeyboardKey.H));
        var cancel=injected?.Cancel??Key(KeyboardKey.G);
        var direction=injected?.Direction??(Key(KeyboardKey.Down)||Key(KeyboardKey.Right)||Key(KeyboardKey.S)||Key(KeyboardKey.D)?1:
            Key(KeyboardKey.Up)||Key(KeyboardKey.Left)||Key(KeyboardKey.W)||Key(KeyboardKey.A)?-1:0);
        if(direction!=0)AudioBattleMenu(1);if(confirm||cancel)AudioBattleMenu(2);
        if(originalBattleMode==PcBattleUiMode.RaditzSpRoster)
        {
            var players=session.PlanningPlayers.ToArray();
            if(!players.Contains(activePlayer))activePlayer=players[0];
            if(direction!=0)activePlayer=players[(Array.IndexOf(players,activePlayer)+direction+players.Length)%players.Length];
            if(cancel){SelectBattleMode(PcBattleUiMode.Commands);return true;}
            if(confirm&&session.RaditzSpPlayers.Contains(activePlayer))
            {
                raditzSpCaption=new(0,session.State.TextSpeed??2,[]);raditzSpDebt=0;
                SelectBattleMode(PcBattleUiMode.RaditzSpConfirm);
            }
            return true;
        }
        var artwork=session.Data.BattleUi!.RaditzSupport!;
        var caption=raditzSpCaption??throw new InvalidOperationException("Missing SP confirmation owner.");
        if(caption.Complete(artwork))
        {
            if(cancel)
            {
                var old=orders.FirstOrDefault(order=>order.Player==activePlayer);
                if(old is {Card:>=0})
                {
                    orders.RemoveAll(order=>order.Player==activePlayer);
                    raditzSpReservations.Add(new(session.State.Battle!.Round,activePlayer,old.Card,session.State.Hand[old.Card],old.Target));
                }
                raditzSpCaption=null;SelectBattleMode(PcBattleUiMode.RaditzSpRoster);
            }
            else if(confirm)
            {
                // A previously assigned ordinary card remains bound. The usual
                // source SP path has no card and must retain all five slots.
                var old=orders.FirstOrDefault(order=>order.Player==activePlayer);
                var last=raditzSpReservations.LastOrDefault(row=>row.Player==activePlayer);
                orders.RemoveAll(order=>order.Player==activePlayer);
                if(old is null&&last is not null)raditzSpReservations.Remove(last);
                orders.Add(new(activePlayer,old?.Card??last?.Card??-1,PcSession.GrabSkill,old?.Target??last?.Target??0));
                raditzSpCaption=null;SelectBattleMode(PcBattleUiMode.Commands);
            }
            return true;
        }
        raditzSpDebt=Math.Min(raditzSpDebt+(injected is null?Math.Min(Raylib.GetFrameTime(),.1)*(Held(KeyboardKey.Tab)?tabSpeed:1):1.0/60),.15);
        var edge=true;
        for(var tick=0;raditzSpDebt>=1.0/60&&tick<9;tick++)
        {
            raditzSpDebt-=1.0/60; // The common background-clock owner already ticks the session.
            raditzSpCaption=raditzSpCaption!.Advance(artwork,(byte)(edge&&confirm?128:0),(byte)(edge&&cancel?128:0));
            edge=false;if(raditzSpCaption.Complete(artwork))break;
        }
        return true;
    }
}
