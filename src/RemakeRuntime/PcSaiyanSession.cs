namespace DbzLotss.RemakeRuntime;

public enum PcSaiyanPhase { ContactBattle, ContactReturn, Introduction, FirstSaibaman, SaibamanGroup, GroupReturn, ArrivalBoundary, NappaBoundary, ArrivalPreparation, GokuArrival, NappaBattle, NappaReturn, NappaAftermath, NappaAftermathBoundary, NappaFlight, NappaRoundArrival, VegetaNegotiation, VegetaRelocationBoundary, VegetaLateBoundary, VegetaRelocation, VegetaChallenge, VegetaSoloBattle, VegetaSoloReturnBoundary, VegetaVictoryBoundary, VegetaReturnMessage, VegetaRejoinField, VegetaRejoinedBattle, VegetaLateBattle, VegetaLateArrival, VegetaLateReturn, VegetaDeparture, VegetaDepartureCaption, NamekDepartureBoundary }
public sealed class PcSaiyanState
{
    public PcSaiyanPhase Phase { get; set; }
    public int[] OriginalOrder { get; set; } = [];
    public PcBattleState? SuspendedBattle { get; set; }
    public PcVegetaState? Vegeta { get; set; }
    public bool FlightSeen { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcSaiyanContactAmbush? Contact {get;set;}
    public int SourceStage { get; set; }
}

public sealed partial class PcSession
{
    private bool SaiyanNeedsTicks=>State.Story?.Stage==PcStoryStage.SaiyanCampaign&&State.Dialogue is null&&State.Story.Saiyan?.Phase is PcSaiyanPhase.ContactReturn or PcSaiyanPhase.GroupReturn or PcSaiyanPhase.ArrivalBoundary or PcSaiyanPhase.NappaBoundary or PcSaiyanPhase.ArrivalPreparation or PcSaiyanPhase.GokuArrival or PcSaiyanPhase.NappaReturn or PcSaiyanPhase.NappaFlight or PcSaiyanPhase.NappaRoundArrival or PcSaiyanPhase.NappaAftermathBoundary or PcSaiyanPhase.VegetaRelocationBoundary or PcSaiyanPhase.VegetaRelocation or PcSaiyanPhase.VegetaSoloReturnBoundary or PcSaiyanPhase.VegetaLateBoundary or PcSaiyanPhase.VegetaLateArrival or PcSaiyanPhase.VegetaLateReturn or PcSaiyanPhase.VegetaVictoryBoundary or PcSaiyanPhase.VegetaDeparture or PcSaiyanPhase.NamekDepartureBoundary;
    private void StoreActiveParty()
    {
        foreach(var actor in State.Party)
        {State.StoredParty.RemoveAll(p=>p.Curve==actor.Curve);State.StoredParty.Add(CloneFighter(actor));}
    }
    private void StartSaiyanContact()
    {
        if(State.Map!=5||State.RoomDoor is not null||State.Party.Any(p=>p.Curve is null))
            throw new InvalidOperationException("Saiyan contact requires the Earth party.");
        // 03:CB81 checks flag29, not flag35. Native45 independently chooses
        // flag35's alternate roster bank, in Krillin/Yamcha/Tien/Chiaotzu order.
        var ready=QuestFlag(24)||(QuestFlag(29)?new[]{25,26,27,28}:new[]{16,17,18,19}).All(QuestFlag);
        var flags=QuestFlag(35)?new[]{25,26,27,28}:new[]{16,17,18,19};var curves=new[]{3,5,4,6};
        var selected=curves.Where((_,i)=>!QuestFlag(flags[i])).ToArray();
        if(!ready&&(selected.Length==0||selected.Any(c=>State.Party.Any(p=>p.Curve==c)||!State.StoredParty.Any(p=>p.Curve==c))))
            throw new InvalidOperationException("Saiyan contact is missing its reserve roster.");
        State.PendingFieldScript=null;State.Flying=false;QuestFlag(30,true);
        if(ready){QuestFlag(24,true);StartSaiyanIntroduction();return;}
        var order=State.Party.Select(p=>p.Curve!.Value).ToArray();StoreActiveParty();
        State.Party=selected.Select(c=>CloneFighter(State.StoredParty.Single(p=>p.Curve==c))).ToList();
        foreach(var id in new[]{25,26,27,28})QuestFlag(id,true);
        State.Story=new(){Stage=PcStoryStage.SaiyanCampaign,Saiyan=new(){Phase=PcSaiyanPhase.ContactBattle,OriginalOrder=order}};
        BeginBattleCore(20);BeginSaiyanAmbush();
    }
    private void StartSaiyanIntroduction()
    {
        if(State.Map!=5||State.RoomDoor is not null)throw new InvalidOperationException("Saiyan story requires outdoor Earth.");
        State.PendingFieldScript=null;State.Flying=false;
        State.Story=new(){Stage=PcStoryStage.SaiyanCampaign,Saiyan=new(){Phase=PcSaiyanPhase.Introduction}};
        StartMessage(QuestFlag(24)?0x92:0x159);
    }
    private void ContinueSaiyanDialogue()
    {
        var owner=State.Story!.Saiyan!;
        if(owner.Phase is PcSaiyanPhase.VegetaDeparture or PcSaiyanPhase.VegetaDepartureCaption){ContinueVegetaDepartureDialogue();return;}
        if(owner.Phase is PcSaiyanPhase.GokuArrival or PcSaiyanPhase.NappaRoundArrival or PcSaiyanPhase.VegetaLateArrival){ContinueSaiyanArrivalDialogue();return;}
        if(owner.Phase==PcSaiyanPhase.NappaAftermath){owner.Phase=PcSaiyanPhase.NappaAftermathBoundary;return;}
        if(owner.Phase==PcSaiyanPhase.VegetaReturnMessage){ReleaseVegetaSurvivorField();return;}
        if(owner.Phase==PcSaiyanPhase.VegetaChallenge){BeginVegetaSoloBattle();return;}
        if(owner.Phase==PcSaiyanPhase.VegetaNegotiation){owner.Phase=PcSaiyanPhase.VegetaRelocationBoundary;return;}
        if(owner.Phase!=PcSaiyanPhase.Introduction)throw new InvalidOperationException("Unexpected Saiyan dialogue.");
        foreach(var id in new[]{16,17,18,19})QuestFlag(id,true);QuestFlag(35,false);
        owner.Phase=PcSaiyanPhase.FirstSaibaman;owner.SourceStage=1;BeginBattleCore(18);
    }
    public bool CanReturnFromSaiyanContactLoss=>!SaiyanAmbushActive&&State.Phase==PcPhase.Defeat&&State.Story?.Stage==PcStoryStage.SaiyanCampaign&&
        State.Story.Saiyan?.Phase==PcSaiyanPhase.ContactBattle&&State.Battle is {Encounter:20} b&&b.EventCursor==b.Events.Count;
    public void CompleteSaiyanContactLoss()
    {
        if(!CanReturnFromSaiyanContactLoss)throw new InvalidOperationException("No completed Saiyan contact loss.");
        State.Battle=null;State.Phase=PcPhase.Field;ReturnFromSaiyanVictory();
    }
    private void ReturnFromSaiyanVictory()
    {
        var owner=State.Story!.Saiyan!;
        if(owner.Phase==PcSaiyanPhase.ContactBattle)
        {
            // Field re-entry stores/compacts KOs before the script waits16.
            // The source restores the original party only AFTER that wait.
            ClearFieldBattleState();owner.Phase=PcSaiyanPhase.ContactReturn;State.Story.RemainingTicks=16;
        }
        else if(owner.Phase==PcSaiyanPhase.FirstSaibaman)
        {
            ClearFieldBattleState();owner.SourceStage=2;
            if(QuestFlag(0)){owner.Phase=PcSaiyanPhase.ArrivalBoundary;return;}
            ContinueAfterFirstSaibaman();
        }
        else if(owner.Phase==PcSaiyanPhase.SaibamanGroup)
        {ClearFieldBattleState();owner.Phase=PcSaiyanPhase.GroupReturn;State.Story.RemainingTicks=16;}
        else if(owner.Phase==PcSaiyanPhase.NappaBattle)
        {ClearFieldBattleState();QuestFlag(7,true);owner.Phase=PcSaiyanPhase.NappaReturn;State.Story.RemainingTicks=16;}
        else if(owner.Phase==PcSaiyanPhase.VegetaLateBattle){ClearFieldBattleState();BeginVegetaNegotiation();}
        else if(owner.Phase is PcSaiyanPhase.VegetaSoloBattle or PcSaiyanPhase.VegetaRejoinedBattle){ClearFieldBattleState();owner.Phase=PcSaiyanPhase.VegetaVictoryBoundary;}
        else throw new InvalidOperationException("Unexpected Saiyan victory.");
    }
    private void TickSaiyanStory()
    {
        State.Ticks++;var owner=State.Story!.Saiyan!;
        if(owner.Phase==PcSaiyanPhase.NamekDepartureBoundary){BeginNamekJourney();return;}
        if(owner.Phase==PcSaiyanPhase.VegetaVictoryBoundary){BeginVegetaDeparture();return;}
        if(owner.Phase==PcSaiyanPhase.VegetaDeparture){TickVegetaDeparture();return;}
        if(owner.Phase==PcSaiyanPhase.VegetaLateBoundary){BeginLateVegetaBattle();return;}
        if(owner.Phase==PcSaiyanPhase.VegetaLateReturn){CompleteLateVegetaArrival();return;}
        if(owner.Phase==PcSaiyanPhase.VegetaSoloReturnBoundary){ReturnToVegetaSurvivors();return;}
        if(owner.Phase==PcSaiyanPhase.VegetaRelocationBoundary){BeginVegetaRelocation();return;}
        if(owner.Phase==PcSaiyanPhase.VegetaRelocation){TickVegetaRelocation();return;}
        if(owner.Phase==PcSaiyanPhase.NappaAftermathBoundary){ContinueNappaAftermath();return;}
        if(owner.Phase==PcSaiyanPhase.NappaFlight){TickNappaFlight();return;}
        if(owner.Phase==PcSaiyanPhase.ArrivalBoundary){BeginSaiyanArrival();return;}
        if(owner.Phase==PcSaiyanPhase.NappaBoundary){BeginNappaBattle();return;}
        if(owner.Phase is PcSaiyanPhase.GokuArrival or PcSaiyanPhase.NappaRoundArrival or PcSaiyanPhase.VegetaLateArrival)
        {var scene=State.Story.Scene!;scene.Timer++;TickGokuApproach(scene);return;}
        if(--State.Story.RemainingTicks>0)return;
        if(owner.Phase==PcSaiyanPhase.ContactReturn)
        {
            // 03:CB59 removes every remaining reserve, even positive-HP survivors.
            foreach(var actor in State.Party)actor.Unavailable=true;
            StoreActiveParty();State.Party=owner.OriginalOrder.Select(c=>CloneFighter(State.StoredParty.Single(p=>p.Curve==c))).ToList();
            StartSaiyanIntroduction();
        }
        else if(owner.Phase==PcSaiyanPhase.GroupReturn)
        {owner.SourceStage=4;owner.Phase=QuestFlag(1)||QuestFlag(2)?PcSaiyanPhase.ArrivalBoundary:PcSaiyanPhase.NappaBoundary;}
        else if(owner.Phase==PcSaiyanPhase.ArrivalPreparation)StartSaiyanArrivalScene();
        else if(owner.Phase==PcSaiyanPhase.NappaReturn){owner.Phase=PcSaiyanPhase.NappaAftermath;StartMessage(0x9C);}
        else throw new InvalidOperationException("Unexpected Saiyan story tick.");
    }
    private static void ValidateSaiyanStorySave(PcGameData data,PcSave state)
    {
        var story=state.Story!;var owner=story.Saiyan;
        if(owner is null||!Enum.IsDefined(owner.Phase)||state.Map!=5||state.RoomDoor is not null||owner.Phase is not(PcSaiyanPhase.GokuArrival or PcSaiyanPhase.NappaRoundArrival or PcSaiyanPhase.NappaFlight or PcSaiyanPhase.VegetaLateArrival or PcSaiyanPhase.VegetaRelocation or PcSaiyanPhase.VegetaChallenge or PcSaiyanPhase.VegetaDeparture or PcSaiyanPhase.VegetaDepartureCaption)&&story.Scene is not null||story.Recruitment is not null||
            owner.OriginalOrder.Length>9||owner.OriginalOrder.Distinct().Count()!=owner.OriginalOrder.Length||
            owner.OriginalOrder.Any(c=>!state.StoredParty.Any(p=>p.Curve==c))||owner.SourceStage is <0 or >11)
            throw new InvalidDataException("Invalid Saiyan story context.");
        var encounter=owner.Phase switch{PcSaiyanPhase.ContactBattle or PcSaiyanPhase.NappaBattle=>20,PcSaiyanPhase.FirstSaibaman=>18,PcSaiyanPhase.SaibamanGroup=>19,PcSaiyanPhase.VegetaSoloBattle or PcSaiyanPhase.VegetaRejoinedBattle or PcSaiyanPhase.VegetaLateBattle=>21,_=>-1};
        if(encounter<0?state.Phase!=PcPhase.Field||state.Battle is not null:state.Battle?.Encounter!=encounter||state.Phase==PcPhase.Field)
            throw new InvalidDataException("Invalid Saiyan battle continuation.");
        var timed=owner.Phase is PcSaiyanPhase.ContactReturn or PcSaiyanPhase.GroupReturn or PcSaiyanPhase.NappaReturn or PcSaiyanPhase.ArrivalPreparation;
        if(timed?story.RemainingTicks<1||story.RemainingTicks>(owner.Phase==PcSaiyanPhase.ArrivalPreparation?8:16):story.RemainingTicks!=0)
            throw new InvalidDataException("Invalid Saiyan countdown.");
        ValidateSuspendedSaiyan(state);ValidateVegeta(data,state);ValidateLateVegeta(state);ValidateVegetaDeparture(data,state);
        if(owner.Phase is PcSaiyanPhase.GokuArrival or PcSaiyanPhase.NappaRoundArrival or PcSaiyanPhase.VegetaLateArrival)ValidateSaiyanArrival(data,state);
        else if(owner.Phase==PcSaiyanPhase.NappaFlight)
        {
            if(story.Scene is not{Kind:PcEarlySceneKind.GokuFlight} f||f.Step!=0||f.Timer!=f.Frames||f.Frames<0||f.Frames>=PcSaiyanFlight.Frames.Count||f.Actors.Count!=0||state.Dialogue is not null)
                throw new InvalidDataException("Invalid Goku flight clock.");
        }
        else if(owner.Phase is PcSaiyanPhase.VegetaRelocation or PcSaiyanPhase.VegetaChallenge or PcSaiyanPhase.VegetaDeparture or PcSaiyanPhase.VegetaDepartureCaption){}
        else if(owner.Phase==PcSaiyanPhase.Introduction?state.Dialogue?.Script!=(state.StoryFlags.Contains("quest:24")?0x92:0x159):
            owner.Phase==PcSaiyanPhase.NappaAftermath?state.Dialogue?.Script!=0x9C:owner.Phase==PcSaiyanPhase.VegetaNegotiation?state.Dialogue?.Script!=0x9E:owner.Phase==PcSaiyanPhase.VegetaReturnMessage?state.Dialogue?.Script!=0xA2:state.Dialogue is not null)
            throw new InvalidDataException("Invalid Saiyan dialogue.");
        var stage=owner.Phase switch{PcSaiyanPhase.ContactBattle or PcSaiyanPhase.ContactReturn or PcSaiyanPhase.Introduction=>0,PcSaiyanPhase.FirstSaibaman=>1,PcSaiyanPhase.SaibamanGroup=>3,PcSaiyanPhase.NappaBoundary=>4,_=>-1};
        if(stage>=0&&owner.SourceStage!=stage||owner.Phase is PcSaiyanPhase.ArrivalBoundary or PcSaiyanPhase.ArrivalPreparation or PcSaiyanPhase.GokuArrival&&owner.SourceStage is not(2 or 4 or 7)||
            owner.Phase is PcSaiyanPhase.ContactBattle or PcSaiyanPhase.ContactReturn&&owner.OriginalOrder.Length==0)
            throw new InvalidDataException("Invalid Saiyan source stage.");
        if(owner.Phase==PcSaiyanPhase.ArrivalPreparation&&owner.SourceStage!=4)throw new InvalidDataException("Invalid secondary arrival preparation.");
        if(owner.Phase is PcSaiyanPhase.VegetaSoloBattle or PcSaiyanPhase.VegetaSoloReturnBoundary or PcSaiyanPhase.VegetaReturnMessage&&owner.SourceStage!=10)
            throw new InvalidDataException("Invalid Vegeta duel stage.");
        if(owner.Phase==PcSaiyanPhase.VegetaVictoryBoundary&&owner.SourceStage is not(10 or 11))throw new InvalidDataException("Invalid Vegeta victory stage.");
        if(owner.Phase is PcSaiyanPhase.VegetaRelocation or PcSaiyanPhase.VegetaChallenge&&owner.SourceStage is not(5 or 7 or 8 or 9))throw new InvalidDataException("Invalid Vegeta departure stage.");
        bool Flag(int id)=>state.StoryFlags.Contains($"quest:{id}");
        if(owner.Phase is PcSaiyanPhase.NappaBattle or PcSaiyanPhase.NappaReturn or PcSaiyanPhase.NappaAftermath or PcSaiyanPhase.NappaAftermathBoundary&&owner.SourceStage is not(5 or 6 or 7)||owner.Phase==PcSaiyanPhase.VegetaLateBoundary&&(owner.SourceStage!=8||!Flag(5))||
            owner.Phase is PcSaiyanPhase.VegetaNegotiation or PcSaiyanPhase.VegetaRelocationBoundary&&owner.SourceStage is not(5 or 7 or 8 or 9))
            throw new InvalidDataException("Invalid late Saiyan source stage.");
        if(owner.Phase==PcSaiyanPhase.GroupReturn&&owner.SourceStage is not(2 or 3)||
            owner.Phase is PcSaiyanPhase.ArrivalBoundary or PcSaiyanPhase.ArrivalPreparation or PcSaiyanPhase.GokuArrival&&(owner.SourceStage==2?!Flag(0):owner.SourceStage==4?!Flag(1)&&!Flag(2):!Flag(3)&&!Flag(4))||
            owner.Phase==PcSaiyanPhase.NappaBoundary&&(Flag(1)||Flag(2)))
            throw new InvalidDataException("Saiyan continuation disagrees with arrival flags.");
    }
}
