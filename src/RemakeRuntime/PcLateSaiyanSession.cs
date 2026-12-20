namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private bool SuspendedNappa=>State.Story?.Saiyan?.SuspendedBattle is not null;
    private void TryBeginNappaRoundStory()
    {
        if(State.Phase!=PcPhase.Battle||State.Story?.Stage!=PcStoryStage.SaiyanCampaign||
            State.Story.Saiyan?.Phase!=PcSaiyanPhase.NappaBattle||State.Battle is not {} battle||
            battle.EventCursor!=battle.Events.Count||!QuestFlag(3)||State.Party.Any(p=>p.Curve==0))return;
        var owner=State.Story.Saiyan;
        // PC round1 is source C40=0. These are three/seven completed rounds.
        if(!owner.FlightSeen&&battle.Round>=4)
        {
            owner.FlightSeen=true;owner.SourceStage=6;owner.Phase=PcSaiyanPhase.NappaFlight;
            owner.SuspendedBattle=battle;State.Battle=null;State.Phase=PcPhase.Field;
            State.Story.Scene=new(){Kind=PcEarlySceneKind.GokuFlight};
        }
        else if(owner.FlightSeen&&battle.Round>=8)
        {
            owner.SuspendedBattle=battle;State.Battle=null;State.Phase=PcPhase.Field;
            owner.Phase=PcSaiyanPhase.NappaRoundArrival;
            State.Story.Scene=new(){Kind=PcEarlySceneKind.GokuArrival,Step=1};
        }
    }
    private void ResumeNappaBattle(bool arrived)
    {
        var owner=State.Story!.Saiyan!;var battle=owner.SuspendedBattle??throw new InvalidOperationException("No retained Nappa fight.");
        State.Story.Scene=null;owner.SuspendedBattle=null;State.Battle=battle;State.Phase=PcPhase.Battle;owner.Phase=PcSaiyanPhase.NappaBattle;
        if(arrived){owner.SourceStage=7;QuestFlag(1,false);QuestFlag(3,false);}
    }
    private void TickNappaFlight()
    {
        var scene=State.Story!.Scene!;scene.Timer++;scene.Frames++;
        if(scene.Frames>=PcSaiyanFlight.Frames.Count)ResumeNappaBattle(false);
    }
    private void ContinueNappaAftermath()
    {
        var owner=State.Story!.Saiyan!;
        if(QuestFlag(3)||QuestFlag(4))
        {
            owner.SourceStage=7;BeginSaiyanArrival();
        }
        else if(QuestFlag(5))
        {owner.SourceStage=8;owner.Phase=PcSaiyanPhase.VegetaLateBoundary;}
        else BeginVegetaNegotiation();
    }
    private void BeginVegetaNegotiation()
    {
        State.Story!.Saiyan!.Phase=PcSaiyanPhase.VegetaNegotiation;StartMessage(0x9E);
    }
    private static void ValidateSuspendedSaiyan(PcSave state)
    {
        var owner=state.Story?.Saiyan;var suspended=owner?.SuspendedBattle;
        var needs=owner?.Phase is PcSaiyanPhase.NappaFlight or PcSaiyanPhase.NappaRoundArrival or PcSaiyanPhase.VegetaLateArrival or PcSaiyanPhase.VegetaLateReturn;
        if(needs!=(suspended is not null))throw new InvalidDataException("Orphaned suspended Nappa fight.");
        if(suspended is null||owner!.Phase is PcSaiyanPhase.VegetaLateArrival or PcSaiyanPhase.VegetaLateReturn)return;
        if(state.Phase!=PcPhase.Field||state.Battle is not null||suspended.Encounter!=20||suspended.RewardsGranted||
            suspended.Enemies.Count!=1||suspended.Enemies[0].Id!=14||suspended.Enemies[0].Hp<=0||
            suspended.EventCursor!=suspended.Events.Count||suspended.EventCursor<0||suspended.Round<4||owner!.SourceStage!=6||!owner.FlightSeen||
            !state.StoryFlags.Contains("quest:3")||(owner.Phase==PcSaiyanPhase.NappaRoundArrival?suspended.Round!=8:suspended.Round!=4))
            throw new InvalidDataException("Invalid retained Nappa state.");
    }
}
