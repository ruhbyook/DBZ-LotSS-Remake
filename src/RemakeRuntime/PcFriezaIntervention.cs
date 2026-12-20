namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private void SuspendFriezaBattle(PcFriezaCombatPhase phase,int message)
    {
        var n=State.Story!.Frieza!.Combat!;
        n.SuspendedBattle=State.Battle??throw new InvalidOperationException("No Frieza battle to retain.");
        State.Battle=null;State.Phase=PcPhase.Field;n.Phase=phase;StartMessage(message);
    }
    private void ResumeFriezaBattle()
    {
        var n=State.Story!.Frieza!.Combat!;
        State.Battle=n.SuspendedBattle??throw new InvalidOperationException("Missing retained Frieza fight.");
        n.SuspendedBattle=null;State.Phase=PcPhase.Battle;n.Phase=PcFriezaCombatPhase.SecondBattle;
    }
    private void TryFriezaIntervention()
    {
        if(State.Phase!=PcPhase.Battle||State.Story?.Frieza?.Combat is not{Phase:PcFriezaCombatPhase.SecondBattle,InterventionComplete:false} n||State.Battle is not{Encounter:84,Round:>=2} b||b.EventCursor!=b.Events.Count)return;
        // 03:D97F follows the first completed round of form2. Occupied
        // Piccolo (quest1), including a KO record, skips the bench arrival.
        if(State.Party.Any(p=>p.ToRecord(Data).SlotFlags>=128&&(p.RosterIdentity??p.Curve)==2)){n.InterventionComplete=true;return;}
        SuspendFriezaBattle(PcFriezaCombatPhase.CallPiccolo,273);
    }
    private void JoinFriezaReinforcements()
    {
        var n=State.Story!.Frieza!.Combat!;
        // 03:E0BB appends the retained ready order, without constructing,
        // reviving or healing any record. Native3A retained Piccolo first.
        var order=new[]{2}.Concat(State.FirstFriezaField!.ReviveOrder).ToArray();
        if(State.Party.Count+order.Length>9||order.Any(c=>State.Party.Any(p=>(p.RosterIdentity??p.Curve)==c)||!State.StoredParty.Any(p=>(p.RosterIdentity??p.Curve)==c)))throw new InvalidOperationException("Invalid original Frieza reinforcement roster.");
        foreach(var c in order)
        {
            var p=CloneFighter(State.StoredParty.Single(p=>(p.RosterIdentity??p.Curve)==c));p.BattlePowerBackup=p.Bp;
            State.Party.Add(p);
        }
        n.ReinforcementOrder=order;State.WorldPlayerGroup=2;
        // Source03:E0EF requests auxiliary2/class4 after this exact party join.
        // The finite movie ends before the original following message272.
        if(!BeginFriezaReinforcementCinematic())FinishFriezaReinforcementCinematic();
    }
}
