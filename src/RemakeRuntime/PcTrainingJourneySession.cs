namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private bool TrainingJourneyNeedsTicks => State.Story?.Stage == PcStoryStage.TrainingJourney && State.Story.Scene is {} scene &&
        (scene.Kind is PcEarlySceneKind.PlanetArrival or PcEarlySceneKind.KingKaiFieldEntry || scene.Kind == PcEarlySceneKind.SnakeWay);

    private void BeginTrainingJourney()
    {
        State.Story!.Stage = PcStoryStage.TrainingJourney;
        State.Story.Scene = new() { Kind = PcEarlySceneKind.SnakeWay, Actors = Data.TrainingJourney.Actors.ToList() };
    }
    private void ContinueTrainingJourneyDialogue()
    {
        var scene = State.Story!.Scene!;
        if (scene.Kind == PcEarlySceneKind.SnakeWay && scene.Step == 1) { scene.Step = 2; scene.Timer = 0; }
        else if (scene.Kind == PcEarlySceneKind.Caption && scene.Step == 6)
            State.Story.Scene = new() { Kind = PcEarlySceneKind.PlanetArrival };
        else throw new InvalidOperationException("Unexpected training journey dialogue handoff.");
    }
    private void TickTrainingJourney()
    {
        State.Ticks++; var scene = State.Story!.Scene!; scene.Frames++;
        if (scene.Kind == PcEarlySceneKind.KingKaiFieldEntry)
        { if (++scene.Timer >= Data.TrainingJourney.FieldEntryBrightness.Length) State.Story = null; return; }
        if (scene.Kind == PcEarlySceneKind.PlanetArrival)
        { if (scene.Frames >= Data.TrainingJourney.ArrivalTransforms.Length) EnterKingKaiField(); return; }
        if (scene.Kind != PcEarlySceneKind.SnakeWay) throw new InvalidOperationException("A caption owns dialogue input.");
        var actor = scene.Actors[0];
        void Bob()
        {
            if ((scene.Frames & 7) != 0) return;
            var delta = (scene.Frames & 32) == 0 ? 1 : -1;
            // The original bob changes only the low coordinate byte.
            scene.Actors[0] = actor with { X = (actor.X & ~255) | ((actor.X + delta) & 255) };
        }
        switch (scene.Step)
        {
            case 0:
                if (actor.X >= 112) scene.Actors[0] = actor with { X = actor.X - 3 };
                else { scene.Step = 1; StartMessage(0x58); }
                break;
            case 1:
                scene.Timer = (scene.Timer + 1) & 255; if (scene.Timer >= 32) Bob(); break;
            case 2:
                scene.Timer++; Bob(); if (scene.Timer >= 32) scene.Step = 3; break;
            case 3:
                scene.Actors[0] = actor with { X = actor.X - 4 };
                if (actor.X - 4 < 0) scene.Step = 4;
                break;
            case 4:
                scene.Actors[0] = actor with { X = actor.X - 4 };
                if (scene.Timer < 64) { scene.Timer++; break; }
                if (++scene.ExitFadeTicks >= Data.TrainingJourney.ExitBrightness.Length)
                { State.Story.Scene = new() { Kind = PcEarlySceneKind.Caption, Step = 6 }; StartMessage(Data.EarlyStory.Captions[6]); }
                break;
        }
    }
    private void EnterKingKaiField()
    {
        // 03:EA1E stores the active trained Gohan before map7 restores Goku.
        foreach (var fighter in State.Party)
        { State.StoredParty.RemoveAll(p => p.Curve == fighter.Curve); State.StoredParty.Add(CloneFighter(fighter)); }
        var goku = CloneFighter(State.StoredParty.Single(p => p.Curve == 0));
        goku.Hp = goku.MaxHp; goku.Ki = goku.MaxKi;
        GrantScriptedLevels(goku, ((goku.Level < 4 ? 7 : 8) - goku.Level) & 255);
        State.Party = [goku]; State.KingKaiStage = 0; State.KingKaiCardsUsed = 0; State.KingKaiMenu = PcKingKaiMenu.Commands; State.TrainingLosses = 0; State.TrainingOpponent = null;
        State.StoryFlags.RemoveWhere(flag => flag.StartsWith("quest:", StringComparison.Ordinal) && int.TryParse(flag.AsSpan(6), out var id) && id < 128);
        State.StoryFlags.Remove("chapter:gohan-training"); State.StoryFlags.Add("chapter:king-kai");
        State.Map = 7; SeedFieldTravel(7); var map = Data.Map(7); State.X = map.SpawnX; State.Y = map.SpawnY; State.Facing = 0;
        State.Flying = false; State.RoomDoor = null; State.Region = 0; State.FieldEncounterInitialized=false; State.EncounterRate = 0; State.EncounterDelay = 59; State.LastMovedTick = -1;
        ClearFieldBattleState();
        State.Story!.Scene = new() { Kind = PcEarlySceneKind.KingKaiFieldEntry };
    }
    private static void ValidateTrainingJourneySave(PcGameData data, PcSave state)
    {
        var scene = state.Story!.Scene;
        if (scene is null || scene.Kind is not (PcEarlySceneKind.SnakeWay or PcEarlySceneKind.Caption or PcEarlySceneKind.PlanetArrival or PcEarlySceneKind.KingKaiFieldEntry) ||
            state.Story.RemainingTicks != 0 || state.Phase != PcPhase.Field || state.Battle is not null || state.RoomDoor is not null ||
            state.Party.Count != 1 || scene.Frames is < 0 or > 10000000 || scene.Timer is < 0 or > 255 || scene.ExitFadeTicks is < 0 or > 48)
            throw new InvalidDataException("Invalid training journey owner.");
        var field = scene.Kind == PcEarlySceneKind.KingKaiFieldEntry;
        if (state.Map != (field ? 7 : 3) || state.Party[0].Curve != (field ? 0 : 1) || !state.StoredParty.Any(p => p.Curve == 0) || !state.StoredParty.Any(p => p.Curve == 2))
            throw new InvalidDataException("Invalid training journey roster/location.");
        if (field && (scene.Timer >= data.TrainingJourney.FieldEntryBrightness.Length || state.TrainingOpponent is not null || !state.StoredParty.Any(p => p.Curve == 1)) ||
            scene.Kind == PcEarlySceneKind.PlanetArrival && scene.Frames >= data.TrainingJourney.ArrivalTransforms.Length)
            throw new InvalidDataException("Invalid training arrival clock.");
        if (scene.Kind == PcEarlySceneKind.SnakeWay)
        {
            if (scene.Step is < 0 or > 4 || scene.Actors.Count != 1 || scene.Actors[0].Type != data.TrainingJourney.Actors[0].Type ||
                scene.Actors[0].Pose != data.TrainingJourney.Actors[0].Pose || scene.Actors[0].X is < -2048 or > 512 || scene.Actors[0].Y != data.TrainingJourney.Actors[0].Y ||
                (scene.Step == 1 ? state.Dialogue?.Script != 0x58 : state.Dialogue is not null))
                throw new InvalidDataException("Invalid Snake Way scene cursor.");
        }
        else if (scene.Actors.Count != 0 || (scene.Kind == PcEarlySceneKind.Caption ? scene.Step != 6 || state.Dialogue?.Script != data.EarlyStory.Captions[6] : scene.Step != 0 || state.Dialogue is not null))
            throw new InvalidDataException("Invalid training journey caption/animation.");
    }
}
