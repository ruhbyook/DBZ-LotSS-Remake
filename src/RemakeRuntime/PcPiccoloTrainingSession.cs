using System.Text.Json;

namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private static PcFighter CloneFighter(PcFighter fighter) => JsonSerializer.Deserialize<PcFighter>(JsonSerializer.Serialize(fighter))!;

    private void StartPiccoloTraining()
    {
        if (State.Map != 3 || State.RoomDoor is not null || State.Party.Count != 1 || State.Party[0].Curve != 1 || State.Party[0].Hp < 14)
            throw new InvalidOperationException("Piccolo training needs healthy Gohan on his training field.");
        if (!QuestFlag(0))
        {
            State.TrainingOpponent = CloneFighter(State.StoredParty.Single(p => p.Curve == 2));
            State.TrainingOpponent.RosterIdentity = 1;
            QuestFlag(0, true);
        }
        if (State.TrainingOpponent is not { Hp: > 0 }) throw new InvalidOperationException("Missing retained Piccolo training opponent.");
        State.PendingFieldScript = null;
        State.Story = new() { Stage = PcStoryStage.PiccoloPreparation, RemainingTicks = 16 };
    }

    private void TickPiccoloPreparation()
    {
        State.Ticks++;
        if (--State.Story!.RemainingTicks != 0) return;
        State.Story.Stage = PcStoryStage.PiccoloBattle;
        BeginBattleCore(29);
    }

    public bool CanReturnFromTrainingLoss => State.Phase == PcPhase.Defeat && State.Story?.Stage == PcStoryStage.PiccoloBattle &&
        State.Battle is { Encounter: 29 } battle && battle.EventCursor == battle.Events.Count;

    public void CompleteTrainingLoss()
    {
        if (!CanReturnFromTrainingLoss) throw new InvalidOperationException("No completed Piccolo training loss is ready.");
        State.TrainingOpponent = CloneFighter(State.Battle!.Enemies.Single());
        // 03:BA59 clears command control, not the separate status counter.
        var gohan = State.Party.Single(); if (gohan.Hp == 0) gohan.Hp = 6;
        State.TrainingLosses = unchecked((byte)(State.TrainingLosses + 1));
        State.Battle = null; State.Phase = PcPhase.Field; State.Story = null; State.EncounterDelay = 59;
    }

    private void ReturnFromPiccoloVictory()
    {
        State.Story!.Stage = PcStoryStage.PiccoloReward;
        State.Dialogue = new() { Script = 0xAA, SourceValue = 0x1D, SourceKind = "item" };
        PumpDialogue();
    }

    private void ContinuePiccoloDialogue()
    {
        var story = State.Story!;
        if (story.Stage == PcStoryStage.PiccoloReward)
        { story.Stage = PcStoryStage.PiccoloFarewell; StartMessage(0xAB); }
        else if (story.Stage == PcStoryStage.PiccoloFarewell)
        {
            GrantScriptedLevels(State.Party.Single(), QuestFlag(2) ? 2 : 3);
            story.Stage = PcStoryStage.PiccoloVictoryCaption; story.Scene = new() { Kind = PcEarlySceneKind.Caption, Step = 5 }; StartMessage(Data.EarlyStory.Captions[5]);
        }
        else if (story.Stage == PcStoryStage.PiccoloVictoryCaption)
            BeginTrainingJourney();
    }

    private void GrantScriptedLevels(PcFighter fighter, int parameter)
    {
        var identity = fighter.Curve!.Value; var cap = Data.Combat.LevelCaps[identity];
        if (cap == 0 || fighter.Level >= cap) return;
        // 03:851B: the below-cap branch skips DEC, granting parameter+1.
        var end = Math.Min(cap, (fighter.Level + parameter + 1) & 255);
        var curve = Data.Curves.Single(c => c.Id == identity);
        do
        {
            fighter.Level++;
            var row = curve.Levels.Single(l => l.Level == fighter.Level);
            fighter.Bp = (fighter.Bp + row.Bp) & 0xFFFFFF;
            fighter.MaxKi = (fighter.MaxKi + row.Ki) & 65535; fighter.Ki = fighter.MaxKi;
        } while (fighter.Level < end);
        var final = curve.Levels.Single(l => l.Level == fighter.Level);
        fighter.Experience = final.Experience; fighter.MaxHp = final.Hp; fighter.Hp = fighter.MaxHp;
        fighter.BattleRage = checked((byte)final.Rage);
    }

    // Search is a separate original command. The ordinary outdoor spring is
    // selected by the facing collision probes (03:A020), not proximity to an NPC.
    public void Search()
    {
        SearchCore();RetainFieldDialogueContext();
    }
    private void SearchCore()
    {
        if(FieldFlightActive||RadarActive||CardUtilityActive)throw new InvalidOperationException("An item owns field control.");
        if (State.Phase != PcPhase.Field || State.Flying || State.Dialogue is not null || State.Story is not null || State.PendingFieldScript is not null)
            throw new InvalidOperationException("Search needs walking field control.");
        if (State.ModLocation != null) { TalkOnModMap(); return; }
        if(TrySearchObject())return;
        var map = Data.Map(State.Map);
        var points = State.Facing switch
        {
            0 => new[] { (State.X + 4, State.Y + 4), (State.X - 4, State.Y + 4) },
            1 => new[] { (State.X + 4, State.Y - 4), (State.X - 4, State.Y - 4) },
            2 => new[] { (State.X - 8, State.Y) },
            _ => new[] { (State.X + 8, State.Y) }
        };
        var spring = State.RoomDoor==59?PcInteriorSearchRules.Terrain(map,State.X,State.Y,State.Facing)==0x40:points.Any(p => p.Item1 >= 0 && p.Item2 >= 0 && p.Item1 < map.Width && p.Item2 < map.Height && map.TerrainAt(p.Item1, p.Item2) == 0x40);
        if(spring){if(!TryRequestNamekFairy())StartMessage(0x5F);return;}
        if(State.RoomDoor==40){if(HiddenChildSearchTarget)BeginNamekChild();else StartMessage(6);return;}
        // Door3B has its own one-time hidden currency pickup.
        if(State.RoomDoor==59&&TryInteriorTreasure())return;
        StartMessage(6);
    }

    private static void ValidateTrainingState(PcSave state)
    {
        if (state.TrainingOpponent is {} enemy && (enemy.Id != 1 || enemy.Curve != 2 || enemy.RosterIdentity != 1 || !state.StoryFlags.Contains("quest:0")))
            throw new InvalidDataException("Invalid retained Piccolo opponent.");
    }

    private static void ValidatePiccoloStorySave(PcSave state)
    {
        var story = state.Story!;
        if (state.Map != 3 || state.RoomDoor is not null || state.Party.Count != 1 || state.Party[0].Curve != 1 || story.Stage != PcStoryStage.PiccoloVictoryCaption && story.Scene is not null)
            throw new InvalidDataException("Invalid Piccolo training owner.");
        if (story.Stage == PcStoryStage.PiccoloVictoryCaption && (story.Scene is not { Kind: PcEarlySceneKind.Caption, Step: 5, Frames: 0, Timer: 0 } scene || scene.Actors.Count != 0))
            throw new InvalidDataException("Invalid training victory caption.");
        var combat = story.Stage == PcStoryStage.PiccoloBattle;
        if (combat != (state.Battle is not null) || combat && (state.Battle!.Encounter != 29 || state.Battle.Enemies.Count != 1 || state.Battle.Enemies[0].Curve != 2 || state.Battle.Enemies[0].RosterIdentity != 1))
            throw new InvalidDataException("Invalid Piccolo training battle.");
        if (!combat && state.Phase != PcPhase.Field || state.TrainingOpponent is null || !state.StoryFlags.Contains("quest:0"))
            throw new InvalidDataException("Missing retained training state.");
        if (story.Stage == PcStoryStage.PiccoloPreparation ? story.RemainingTicks is < 1 or > 16 : story.RemainingTicks != 0)
            throw new InvalidDataException("Invalid training countdown.");
        var script = story.Stage switch { PcStoryStage.PiccoloReward => 0xAA, PcStoryStage.PiccoloFarewell => 0xAB, PcStoryStage.PiccoloVictoryCaption => 0x75, _ => -1 };
        if (script < 0 ? state.Dialogue is not null : state.Dialogue?.Script != script)
            throw new InvalidDataException("Invalid training story dialogue.");
        if (story.Stage == PcStoryStage.PiccoloReward && (state.Dialogue!.SourceValue != 0x1D || state.Dialogue.SourceKind != "item"))
            throw new InvalidDataException("Invalid Piccolo training reward.");
    }
}
