namespace DbzLotss.RemakeRuntime;

public enum PcNamekPiccoloPhase { Entry, Introduction, Refusal, TrainingEntry, TrainingIntroduction, Training, TrainingReturn, StoryOffer, StoryRepeat, StoryBattle, StoryReturn, Farewell, PartyPreparationRequest }
public sealed class PcNamekPiccoloState
{
    public PcNamekPiccoloPhase Phase { get; set; }
    public int Timer { get; set; }
    public bool Won { get; set; }
    public PcKingKaiMenu Menu { get; set; }
}
public sealed class PcNamekPiccoloField
{
    public PcGokuShipFieldState Ship { get; set; }=new();
    public int TrainingStage { get; set; }
}

public sealed partial class PcSession
{
    public bool InPiccoloTraining=>State.Story?.Piccolo?.Phase==PcNamekPiccoloPhase.Training;
    public bool PiccoloTrainingIntroductionActive => State.Story?.Piccolo?.Phase == PcNamekPiccoloPhase.TrainingIntroduction && State.Battle is not null;
    internal bool PiccoloTrainingVisualsActive => InPiccoloTraining || PiccoloTrainingIntroductionActive;
    public int PiccoloCardLimit=>Data.KingKaiCardLimits[State.PiccoloField!.TrainingStage];
    private static void ResetPiccoloInterludePresence(PcFighter fighter)
    {
        fighter.Unavailable=false;fighter.PowerCard=null;
        // Null is the native implicit C0 form; retain its canonical encoding.
        if(fighter.BodyFlags is not null)fighter.BodyFlags=0xC0;
    }
    private static void RepairPiccoloInterludePresence(PcSave state)
    {
        if(state.PiccoloField is null||state.Map!=1||state.WorldPlayerGroup!=2||state.Party.Count!=1||state.Party[0] is not{Id:1,Curve:2,Hp:>0,Unavailable:false,BodyFlags:0x80} actor||state.Story is not null&&state.Story.Stage!=PcStoryStage.NamekPiccoloInterlude)return;
        // Older native saves could stop after HP revival with the KO bit
        // still retained. Repair this chapter's live actor, not dead records.
        ResetPiccoloInterludePresence(actor);
        foreach(var stored in state.StoredParty.Where(p=>p.Curve is 0 or 2))ResetPiccoloInterludePresence(stored);
    }
    private bool NamekPiccoloNeedsTicks=>State.Story?.Piccolo?.Phase is PcNamekPiccoloPhase.Entry or PcNamekPiccoloPhase.TrainingEntry or PcNamekPiccoloPhase.TrainingReturn or PcNamekPiccoloPhase.StoryReturn or PcNamekPiccoloPhase.PartyPreparationRequest;
    private void BeginNamekPiccolo()
    {
        if(State.Story?.Gravity?.Phase!=PcGravityPhase.PiccoloMapRequest||State.GokuShipField is null||!State.StoredParty.Any(p=>p.Curve==2))
            throw new InvalidOperationException("Piccolo's interlude needs his stored record and the fifth-day return.");
        State.Story=new(){Stage=PcStoryStage.NamekPiccoloInterlude,Piccolo=new()};
    }
    private void TickNamekPiccolo()
    {
        if(State.Story!.Piccolo!.Phase==PcNamekPiccoloPhase.PartyPreparationRequest){BeginNamekCutaway();TickNamekCutaway();return;}
        var n=State.Story.Piccolo;State.Ticks++;n.Timer++;
        if(n.Phase==PcNamekPiccoloPhase.Entry)
        {
            if(n.Timer==49)
            {
                StoreActiveParty();
                // 03:EAC4 explicitly resets stored Goku/Piccolo to C0 before
                // copying Piccolo. Healing HP alone retains a KO's absent bit.
                foreach(var revived in State.StoredParty.Where(p=>p.Curve is 0 or 2))ResetPiccoloInterludePresence(revived);
                var stored=State.StoredParty.Single(p=>p.Curve==2);
                var p=CloneFighter(stored);p.Hp=p.MaxHp;p.Ki=p.MaxKi;
                GrantScriptedLevels(p,(13-p.Level)&255);
                State.StoryFlags.RemoveWhere(f=>f.StartsWith("quest:",StringComparison.Ordinal)&&int.TryParse(f.AsSpan(6),out var flag)&&flag<128);
                foreach(var identity in Enumerable.Range(3,4))if(!State.StoredParty.Any(p=>p.Curve==identity&&!p.Unavailable&&p.Hp>0))QuestFlag(identity,true);
                State.PiccoloField=new(){Ship=State.GokuShipField!};State.GokuShipField=null;State.Party=[p];State.Map=1;SeedFieldTravel(1);State.RoomDoor=null;
                State.X=Data.Map(1).SpawnX;State.Y=Data.Map(1).SpawnY;State.Facing=0;State.WorldPlayerGroup=2;State.Flying=false;State.Region=0; State.FieldEncounterInitialized=false;State.EncounterRate=0;State.EncounterDelay=59;State.LastMovedTick=-1;
            }
            if(n.Timer==81)State.Story=null;return;
        }
        if(n.Phase==PcNamekPiccoloPhase.TrainingEntry)
        {
            if(n.Timer==66){n.Phase=PcNamekPiccoloPhase.TrainingIntroduction;n.Timer=0;BeginBattleCore(26);State.Dialogue=new(){Script=301,Money=PiccoloCardLimit};PumpDialogue();}return;
        }
        if(n.Timer<(n.Phase==PcNamekPiccoloPhase.TrainingReturn?42:39))return;
        if(n.Phase==PcNamekPiccoloPhase.TrainingReturn&&n.Won){State.PiccoloField!.TrainingStage++;if(State.PiccoloField.TrainingStage>=3)QuestFlag(0,true);}
        if(n.Phase==PcNamekPiccoloPhase.StoryReturn)QuestFlag(1,true);
        State.Party[0].Status=0;State.Party[0].ActionCursor=0;State.Party[0].BattleDefense=null;StoreActiveParty();State.EncounterDelay=59;State.Story=null;
    }
    private void StartPiccoloInterludeTalk()
    {
        if(State.PiccoloField is null||State.Map!=1||State.RoomDoor is not null||State.Party.Count!=1||State.Party[0].Curve!=2)
            throw new InvalidOperationException("Piccolo must talk to King Kai in the interlude.");
        State.PendingFieldScript=null;var phase=!QuestFlag(0)?PcNamekPiccoloPhase.Introduction:QuestFlag(1)?PcNamekPiccoloPhase.Farewell:QuestFlag(2)?PcNamekPiccoloPhase.StoryRepeat:PcNamekPiccoloPhase.StoryOffer;
        State.Story=new(){Stage=PcStoryStage.NamekPiccoloInterlude,Piccolo=new(){Phase=phase}};
        if(phase==PcNamekPiccoloPhase.Introduction)StartMessage(335);
        else if(phase==PcNamekPiccoloPhase.Farewell)StartMessage(338);
        else if(PiccoloHealthGate())StartMessage(phase==PcNamekPiccoloPhase.StoryOffer?336:337);
    }
    private bool PiccoloHealthGate()
    {
        var p=State.Party.Single();var ready=KingKaiHealthAllows(p.Hp,p.MaxHp);QuestFlag(8,ready);
        if(ready)return true;State.Story!.Piccolo!.Phase=PcNamekPiccoloPhase.Refusal;StartMessage(339);return false;
    }
    private void ContinueNamekPiccoloDialogue()
    {
        var n=State.Story!.Piccolo!;
        switch(n.Phase)
        {
            case PcNamekPiccoloPhase.Introduction:if(PiccoloHealthGate()){n.Phase=PcNamekPiccoloPhase.TrainingEntry;n.Timer=0;}break;
            case PcNamekPiccoloPhase.Refusal:State.Story=null;break;
            case PcNamekPiccoloPhase.TrainingIntroduction:n.Phase=PcNamekPiccoloPhase.Training;break;
            case PcNamekPiccoloPhase.StoryOffer:QuestFlag(2,true);goto case PcNamekPiccoloPhase.StoryRepeat;
            case PcNamekPiccoloPhase.StoryRepeat:n.Phase=PcNamekPiccoloPhase.StoryBattle;BeginBattleCore(82);break;
            case PcNamekPiccoloPhase.Farewell:GrantScriptedLevels(State.Party.Single(),20);n.Phase=PcNamekPiccoloPhase.PartyPreparationRequest;break;
            default:throw new InvalidOperationException("Unexpected Piccolo interlude dialogue.");
        }
    }
    public void ChoosePiccoloTrainingCommand(int command)
    {
        if(!InPiccoloTraining||State.Phase!=PcPhase.Battle||State.Battle!.EventCursor!=State.Battle.Events.Count||State.Story!.Piccolo!.Menu!=PcKingKaiMenu.Commands||command is <0 or >2)
            throw new InvalidOperationException("Choose a current Piccolo training command.");
        if(State.Battle.UsedCards.Count==5)RefillKingKaiCards();
        State.Story.Piccolo.Menu=command switch{0=>PcKingKaiMenu.Cards,1=>PcKingKaiMenu.StopConfirmation,_=>PcKingKaiMenu.GeneralMenu};
    }
    public void BackFromPiccoloTrainingMenu()
    {
        if(!InPiccoloTraining||State.Phase!=PcPhase.Battle||State.Battle!.EventCursor!=State.Battle.Events.Count||State.Story!.Piccolo!.Menu==PcKingKaiMenu.Commands)
            throw new InvalidOperationException("No Piccolo training panel is open.");
        State.Story.Piccolo.Menu=PcKingKaiMenu.Commands;
    }
    public void ConfirmPiccoloTrainingStop(bool stop)
    {
        if(!InPiccoloTraining||State.Phase!=PcPhase.Battle||State.Battle!.EventCursor!=State.Battle.Events.Count||State.Story!.Piccolo!.Menu!=PcKingKaiMenu.StopConfirmation)
            throw new InvalidOperationException("No Piccolo stop confirmation.");
        if(!stop){State.Story.Piccolo.Menu=PcKingKaiMenu.Commands;return;}ReturnFromPiccoloTraining(false);
    }
    public void CommitPiccoloTrainingCard(int card)
    {
        if(!InPiccoloTraining||State.Story!.Piccolo!.Menu!=PcKingKaiMenu.Cards)throw new InvalidOperationException("Choose Jump first.");
        CommitRound([new(0,card,0,0)]);State.Story.Piccolo.Menu=PcKingKaiMenu.Commands;
    }
    public bool CanCompletePiccoloTraining=>InPiccoloTraining&&State.Phase is PcPhase.Victory or PcPhase.Defeat or PcPhase.TrainingTimeout&&State.Battle!.EventCursor==State.Battle.Events.Count;
    public void CompletePiccoloTraining()
    {
        if(!CanCompletePiccoloTraining)throw new InvalidOperationException("No completed Piccolo training result.");
        var won=State.Phase==PcPhase.Victory;if(State.Phase==PcPhase.Defeat)State.Party.Single().Hp=6;
        RestoreBattlePower();AwardExperience(won?Data.Actor(85).Experience:32);ReturnFromPiccoloTraining(won);
    }
    private void ReturnFromPiccoloTraining(bool won)
    {
        RestoreBattlePower();RefillKingKaiCards();State.Battle=null;State.Phase=PcPhase.Field;var n=State.Story!.Piccolo!;n.Phase=PcNamekPiccoloPhase.TrainingReturn;n.Timer=0;n.Won=won;n.Menu=PcKingKaiMenu.Commands;
    }
    private void ReturnFromPiccoloStoryVictory()
    {var n=State.Story!.Piccolo!;n.Phase=PcNamekPiccoloPhase.StoryReturn;n.Timer=0;n.Won=true;}
    private static void ValidatePiccoloField(PcSave s,PcGameData data)
    {
        if(s.PiccoloField is not{} f)return;
        var exterior=s.RoomDoor is{} door?data.Rooms.SingleOrDefault(r=>r.Door==door)?.ExteriorMap:s.Map;
        if(s.Party[0].Id!=1||exterior!=1||s.WorldPlayerGroup!=2||s.GokuShipField is not null||s.Party.Count!=1||s.Party[0].Curve!=2||f.TrainingStage is <0 or >3||(f.TrainingStage==3)!=s.StoryFlags.Contains("quest:0")||f.Ship.GravityWins.Length!=10||f.Ship.NamekOrder.Length is <1 or >9||f.Ship.NamekOrder.Distinct().Count()!=f.Ship.NamekOrder.Length||f.Ship.NamekOrder.Any(c=>c==0||!s.StoredParty.Any(p=>p.Curve==c))||!s.StoredParty.Any(p=>p.Curve==0)||!data.Map(1).Npcs.Select(n=>n.TriggerScript).Append(76).Append(null).Contains(s.PendingFieldScript))
            throw new InvalidDataException("Invalid Piccolo interlude field.");
    }
    private static void ValidateNamekPiccolo(PcSave s,PcGameData data)
    {
        var story=s.Story!;var n=story.Piccolo;
        if(s.Flying||n is null||!Enum.IsDefined(n.Phase)||!Enum.IsDefined(n.Menu)||story.Scene is not null||story.Gravity is not null||story.GokuShip is not null||story.Dodoria is not null||story.Cui is not null||story.Child is not null||story.Namek is not null||story.Village is not null||story.Survivors is not null||story.Saiyan is not null||story.Recruitment is not null||story.RemainingTicks!=0||s.PendingFieldScript is not null||n.Timer<0)
            throw new InvalidDataException("Invalid Piccolo interlude owner.");
        if(n.Phase==PcNamekPiccoloPhase.Entry)
        {
            if(Enumerable.Range(0,8).Sum(bit=>s.StoryFlags.Contains($"quest:{128+bit}")?1<<bit:0)!=5||n.Timer>=81||(n.Timer<49?(s.GokuShipField is null||s.PiccoloField is not null||s.Map!=61||s.RoomDoor!=158):(s.PiccoloField is null||s.GokuShipField is not null||s.Map!=1))||s.Phase!=PcPhase.Field||s.Dialogue is not null||n.Menu!=PcKingKaiMenu.Commands||n.Won)
                throw new InvalidDataException("Invalid Piccolo entry.");return;
        }
        if(s.PiccoloField is null)throw new InvalidDataException("Missing Piccolo field.");
        var battle=n.Phase is PcNamekPiccoloPhase.TrainingIntroduction or PcNamekPiccoloPhase.Training or PcNamekPiccoloPhase.StoryBattle;
        if(battle!=(s.Battle is not null)||!battle&&s.Phase!=PcPhase.Field||battle&&s.Battle!.Encounter!=(n.Phase==PcNamekPiccoloPhase.StoryBattle?82:26)||n.Phase is PcNamekPiccoloPhase.TrainingIntroduction or PcNamekPiccoloPhase.Training&&s.PiccoloField.TrainingStage>=3)
            throw new InvalidDataException("Invalid Piccolo battle.");
        if(battle)
        {
            var expected=n.Phase==PcNamekPiccoloPhase.StoryBattle?new[]{14,2}:new[]{85};
            if(!s.Battle!.Enemies.Select(p=>p.Id).SequenceEqual(expected)||s.Phase==PcPhase.Victory!=s.Battle.Enemies.All(p=>p.Hp==0)||s.Phase==PcPhase.Defeat!=(s.Party[0].Hp==0))
                throw new InvalidDataException("Invalid Piccolo battle result/actors.");
        }
        if(n.Won&&n.Phase is not(PcNamekPiccoloPhase.TrainingReturn or PcNamekPiccoloPhase.StoryReturn)||n.Phase==PcNamekPiccoloPhase.StoryReturn&&!n.Won)
            throw new InvalidDataException("Invalid Piccolo result continuation.");
        if(n.Phase is PcNamekPiccoloPhase.StoryOffer or PcNamekPiccoloPhase.StoryRepeat or PcNamekPiccoloPhase.StoryBattle or PcNamekPiccoloPhase.StoryReturn or PcNamekPiccoloPhase.Farewell or PcNamekPiccoloPhase.PartyPreparationRequest)
        {
            if(s.PiccoloField.TrainingStage!=3||n.Phase is PcNamekPiccoloPhase.Farewell or PcNamekPiccoloPhase.PartyPreparationRequest&&!s.StoryFlags.Contains("quest:1"))
                throw new InvalidDataException("Missing Piccolo story progression.");
        }
        var timed=n.Phase is PcNamekPiccoloPhase.TrainingEntry or PcNamekPiccoloPhase.TrainingReturn or PcNamekPiccoloPhase.StoryReturn;
        var limit=n.Phase==PcNamekPiccoloPhase.TrainingEntry?66:n.Phase==PcNamekPiccoloPhase.TrainingReturn?42:39;
        if(timed?n.Timer>=limit:n.Timer!=0)throw new InvalidDataException("Invalid Piccolo timer.");
        var message=n.Phase switch{PcNamekPiccoloPhase.Introduction=>335,PcNamekPiccoloPhase.Refusal=>339,PcNamekPiccoloPhase.TrainingIntroduction=>301,PcNamekPiccoloPhase.StoryOffer=>336,PcNamekPiccoloPhase.StoryRepeat=>337,PcNamekPiccoloPhase.Farewell=>338,_=>-1};
        if(message<0?s.Dialogue is not null:s.Dialogue?.Script!=message)throw new InvalidDataException("Invalid Piccolo dialogue.");
        if(n.Phase!=PcNamekPiccoloPhase.Training&&n.Menu!=PcKingKaiMenu.Commands||n.Phase==PcNamekPiccoloPhase.TrainingIntroduction&&s.Dialogue!.Money!=data.KingKaiCardLimits[s.PiccoloField.TrainingStage])
            throw new InvalidDataException("Invalid Piccolo training menu.");
    }
}
