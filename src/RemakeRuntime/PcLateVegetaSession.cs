namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private void BeginLateVegetaBattle()
    {
        var owner=State.Story!.Saiyan!;
        if(owner.SourceStage!=8||!QuestFlag(5)||State.Party.Any(p=>p.Curve==0)||!State.StoredParty.Any(p=>p.Curve==0))
            throw new InvalidOperationException("Late Vegeta requires the waiting Earth party and stored Goku.");
        // Script11 at06:D396 starts encounter15 before the solo relocation.
        owner.Phase=PcSaiyanPhase.VegetaLateBattle;BeginBattleCore(21);
    }
    private void TryBeginLateVegetaStory()
    {
        if(State.Phase!=PcPhase.Battle||State.Story?.Stage!=PcStoryStage.SaiyanCampaign||
            State.Story.Saiyan?.Phase!=PcSaiyanPhase.VegetaLateBattle||State.Battle is not {} b||
            b.EventCursor!=b.Events.Count||b.Round<4)return;
        // 03:E00A compares C40 with3: three completed rounds, after messages.
        var owner=State.Story.Saiyan;owner.SuspendedBattle=b;State.Battle=null;
        State.Phase=PcPhase.Field;owner.Phase=PcSaiyanPhase.VegetaLateArrival;
        State.Story.Scene=new(){Kind=PcEarlySceneKind.GokuArrival};StartMessage(0x93);
    }
    private void CompleteLateVegetaArrival()
    {
        var owner=State.Story!.Saiyan!;
        // 03:E06B calls DF6C, then forces the field result to80 at stage9.
        // This is a scripted exit from a living opponent, without XP rewards.
        owner.SuspendedBattle=null;QuestFlag(1,false);owner.SourceStage=9;
        ClearFieldBattleState();State.EncounterDelay=59;BeginVegetaNegotiation();
    }
    private static void ValidateLateVegeta(PcSave state)
    {
        var owner=state.Story!.Saiyan!;
        if(owner.Phase is not(PcSaiyanPhase.VegetaLateBoundary or PcSaiyanPhase.VegetaLateBattle or PcSaiyanPhase.VegetaLateArrival or PcSaiyanPhase.VegetaLateReturn))return;
        var exiting=owner.Phase==PcSaiyanPhase.VegetaLateReturn;
        if(owner.SourceStage!=8||!state.StoryFlags.Contains("quest:5")||owner.Vegeta is not null||owner.FlightSeen||
            !state.StoredParty.Any(p=>p.Curve==0)||exiting!=state.StoryFlags.Contains("goku:earth-arrival")||
            state.Party.Count(p=>p.Curve==0)!=(exiting?1:0))
            throw new InvalidDataException("Invalid late Vegeta party or stage.");
        if(owner.Phase==PcSaiyanPhase.VegetaLateArrival&&state.Story.Scene is not {Kind:PcEarlySceneKind.GokuArrival,Step:>=0 and <=5})
            throw new InvalidDataException("Late Vegeta has no post-arrival greeting.");
        var b=state.Battle??owner.SuspendedBattle;
        if(b is null)return;
        if(b.Encounter!=21||b.Enemies.Count!=1||b.Enemies[0].Id is not(15 or 17)||b.RewardsGranted||b.Round<1||b.Round>4||
            owner.SuspendedBattle is not null&&(state.Phase!=PcPhase.Field||b.Round!=4||b.Enemies[0].Hp<=0||b.EventCursor<0||b.EventCursor!=b.Events.Count))
            throw new InvalidDataException("Invalid late Vegeta encounter.");
    }
}
