using DbzLotss.RemakeCore.Battle.Actions;

namespace DbzLotss.RemakeRuntime;

public enum PcKingKaiMenu { Commands, Cards, StopConfirmation, GeneralMenu }

public sealed partial class PcSession
{
    public bool InKingKaiTraining => State.Story?.Stage == PcStoryStage.KingKaiTraining;
    public int KingKaiCardLimit => Data.KingKaiCardLimits[State.KingKaiStage];
    public static bool KingKaiHealthAllows(int hp, int maxHp) => hp > ((maxHp / 10) & 255) * 3;

    private void StartKingKai()
    {
        if (State.Map != 7 || State.RoomDoor is not null || State.Party.Count != 1 || State.Party[0].Curve != 0)
            throw new InvalidOperationException("King Kai requires Goku on his planet.");
        State.PendingFieldScript = null;
        if (!QuestFlag(0))
        {
            State.Story = new() { Stage = PcStoryStage.KingKaiIntroduction };
            StartMessage(QuestFlag(1) ? 0x11F : 0x11E);
        }
        else if (QuestFlag(3))
        { State.Story = new() { Stage = PcStoryStage.KingKaiDeparture }; StartMessage(0x122); }
        else
        {
            State.Story = new() { Stage = PcStoryStage.KingKaiDuelOffer };
            if (!KingKaiGate()) return;
            StartMessage(QuestFlag(2) ? 0x121 : 0x120);
        }
    }
    private bool KingKaiGate()
    {
        var player = State.Party.Single(); var ready = KingKaiHealthAllows(player.Hp, player.MaxHp); QuestFlag(8, ready);
        if (ready) return true;
        State.Story!.Stage = PcStoryStage.KingKaiRefusal; StartMessage(0x153); return false;
    }
    private void ContinueKingKaiDialogue()
    {
        switch (State.Story!.Stage)
        {
            case PcStoryStage.KingKaiIntroduction:
                QuestFlag(1, true); if (!KingKaiGate()) break;
                State.Story!.Stage = PcStoryStage.KingKaiInstructions;
                State.Dialogue = new() { Script = 0x12D, Money = KingKaiCardLimit }; PumpDialogue(); break;
            case PcStoryStage.KingKaiRefusal: State.Story = null; break;
            case PcStoryStage.KingKaiInstructions:
                State.Story.Stage = PcStoryStage.KingKaiTraining; State.KingKaiMenu = PcKingKaiMenu.Commands; BeginBattleCore(26); break;
            case PcStoryStage.KingKaiDuelOffer:
                QuestFlag(2, true); State.Story.Stage = PcStoryStage.KingKaiDuel; BeginBattleCore(27); break;
            case PcStoryStage.KingKaiDeparture: BeginEarthReturn(); break;
        }
    }
    public void ChooseKingKaiCommand(int command)
    {
        if (!InKingKaiTraining || State.Phase != PcPhase.Battle || State.Battle!.EventCursor != State.Battle.Events.Count || State.KingKaiMenu != PcKingKaiMenu.Commands || command is < 0 or > 2)
            throw new InvalidOperationException("Choose a current King Kai command.");
        if (State.Battle.UsedCards.Count == 5) RefillKingKaiCards();
        State.KingKaiMenu = command switch { 0 => PcKingKaiMenu.Cards, 1 => PcKingKaiMenu.StopConfirmation, _ => PcKingKaiMenu.GeneralMenu };
    }
    public void BackFromKingKaiMenu()
    {
        if (!InKingKaiTraining || State.Phase != PcPhase.Battle || State.Battle!.EventCursor != State.Battle.Events.Count || State.KingKaiMenu == PcKingKaiMenu.Commands)
            throw new InvalidOperationException("No training panel is open.");
        State.KingKaiMenu = PcKingKaiMenu.Commands;
    }
    public void ConfirmKingKaiStop(bool stop)
    {
        if (!InKingKaiTraining || State.Phase != PcPhase.Battle || State.KingKaiMenu != PcKingKaiMenu.StopConfirmation || State.Battle!.EventCursor != State.Battle.Events.Count)
            throw new InvalidOperationException("Training is not awaiting Stop confirmation.");
        if (!stop) { State.KingKaiMenu = PcKingKaiMenu.Commands; return; }
        ReturnFromKingKaiAttempt();
    }
    public void CommitKingKaiCard(int card)
    {
        if (!InKingKaiTraining || State.KingKaiMenu != PcKingKaiMenu.Cards) throw new InvalidOperationException("Choose Jump first.");
        CommitRound([new(0, card, 0, 0)]);
        State.KingKaiMenu = PcKingKaiMenu.Commands;
    }
    private void RefillExhaustedTrainingHand()
    {
        if(State.Phase!=PcPhase.Battle||State.Battle is not{} battle||battle.Presentation is not null||
            battle.EventCursor!=battle.Events.Count||battle.UsedCards.Count!=5)return;
        var commands=InKingKaiTraining?State.KingKaiMenu==PcKingKaiMenu.Commands:
            InGravityTraining?State.Story!.Gravity!.Menu==PcKingKaiMenu.Commands:
            InPiccoloTraining&&State.Story!.Piccolo!.Menu==PcKingKaiMenu.Commands;
        if(commands)RefillKingKaiCards();
    }
    private void RefillKingKaiCards()
    {
        var random = Random();
        var used = State.Battle!.UsedCards;
        // Source 01:C2AE refills the trailing consumed records after compaction.
        // Stable IDs remain private to the current training hand/save only.
        var hand = State.Hand.Where((_, index) => !used.Contains(index)).ToList();
        foreach (var slot in used.Order())
        { var card = random.GenerateCompactCard(Data.HandProfile,CardStyleSeed); hand.Add(new(card.Attack, card.Defense, card.Mode)); }
        State.Hand = hand;
        Keep(random); used.Clear();
    }
    public bool CanCompleteKingKaiAttempt => InKingKaiTraining && State.Phase is PcPhase.Victory or PcPhase.Defeat or PcPhase.TrainingTimeout &&
        State.Battle!.EventCursor == State.Battle.Events.Count;
    public void CompleteKingKaiAttempt()
    {
        if (!CanCompleteKingKaiAttempt) throw new InvalidOperationException("No completed King Kai training result.");
        var won = State.Phase == PcPhase.Victory;
        if (State.Phase == PcPhase.Defeat) State.Party.Single().Hp = 6;
        RestoreBattlePower();
        AwardExperience(won ? Data.Actor(85).Experience : 32);
        if (won) { State.KingKaiStage++; if (State.KingKaiStage >= 3) QuestFlag(0, true); }
        ReturnFromKingKaiAttempt();
    }
    private void ReturnFromKingKaiAttempt()
    {
        RefillKingKaiCards();
        foreach (var actor in State.Party)
        {
            actor.Status = 0; actor.ActionCursor = 0;
            State.StoredParty.RemoveAll(p => p.Curve == actor.Curve); State.StoredParty.Add(CloneFighter(actor));
        }
        State.Battle = null; State.Phase = PcPhase.Field; State.Story = null; State.EncounterDelay = 59; State.KingKaiMenu = PcKingKaiMenu.Commands;
    }
    private void ReturnFromKingKaiDuelVictory()
    {
        QuestFlag(3, true);
        // The shared native pre-XP receipt owner has already delivered drops.
        State.Story = null;
        State.Party[0].Status = 0; State.Party[0].ActionCursor = 0;
        State.StoredParty.RemoveAll(p => p.Curve == 0); State.StoredParty.Add(CloneFighter(State.Party[0]));
    }
    private static void ValidateKingKaiState(PcSave state)
    {
        if (state.KingKaiStage > 3 || !Enum.IsDefined(state.KingKaiMenu) ||
            state.KingKaiMenu != PcKingKaiMenu.Commands && state.Story?.Stage != PcStoryStage.KingKaiTraining ||
            state.Phase == PcPhase.TrainingTimeout && state.Story?.Stage != PcStoryStage.KingKaiTraining && state.Story?.Piccolo?.Phase!=PcNamekPiccoloPhase.Training)
            throw new InvalidDataException("Invalid King Kai state.");
        if (state.Battle is {} battle && (battle.UsedCards.Any(i => i is < 0 or > 4) || battle.UsedCards.Count != 0 && state.Story?.Stage != PcStoryStage.KingKaiTraining && state.Story?.Gravity?.Phase!=PcGravityPhase.Training && state.Story?.Piccolo?.Phase!=PcNamekPiccoloPhase.Training))
            throw new InvalidDataException("Invalid training card mask.");
    }
    private static void ValidateKingKaiStorySave(PcSave state)
    {
        var story = state.Story!; var training = story.Stage == PcStoryStage.KingKaiTraining; var duel = story.Stage == PcStoryStage.KingKaiDuel;
        if (state.Map != 7 || state.RoomDoor is not null || state.Party.Count != 1 || state.Party[0].Curve != 0 || story.Scene is not null || story.RemainingTicks != 0 ||
            (training || duel) != (state.Battle is not null) || !training && !duel && state.Phase != PcPhase.Field)
            throw new InvalidDataException("Invalid King Kai story owner.");
        if (training && (state.KingKaiStage >= 3 || state.Battle!.Encounter != 26 || state.Battle.Enemies.Count != 1 || state.Battle.Enemies[0].Id != 85 || state.Battle.Round < 1 || state.Battle.Round > (state.KingKaiStage switch { 0 => 10, 1 => 6, _ => 3 })) || duel && state.Battle!.Encounter != 27)
            throw new InvalidDataException("Invalid King Kai battle context.");
        var script = story.Stage switch
        {
            PcStoryStage.KingKaiIntroduction => state.StoryFlags.Contains("quest:1") ? 0x11F : 0x11E,
            PcStoryStage.KingKaiRefusal => 0x153, PcStoryStage.KingKaiInstructions => 0x12D,
            PcStoryStage.KingKaiDuelOffer => state.StoryFlags.Contains("quest:2") ? 0x121 : 0x120,
            PcStoryStage.KingKaiDeparture => 0x122, _ => -1
        };
        if (script >= 0 ? state.Dialogue?.Script != script : state.Dialogue is not null) throw new InvalidDataException("Invalid King Kai dialogue.");
        if (story.Stage == PcStoryStage.KingKaiDepartureBoundary && state.Party[0].Id != 0x39) throw new InvalidDataException("Missing Kaio-Ken grant.");
    }
}
