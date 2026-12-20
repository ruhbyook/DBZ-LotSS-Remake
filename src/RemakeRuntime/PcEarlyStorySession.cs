namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private void BeginEarlyScene(PcEarlySceneKind kind, int caption = 0)
    {
        var scene = new PcEarlySceneState { Kind = kind, Step = caption };
        State.Story!.Scene = scene;
        if(kind==PcEarlySceneKind.HumanTraining)InitializeHumanTraining();
        if (kind is PcEarlySceneKind.Aftermath or PcEarlySceneKind.Survival)
        {
            var setting = Data.EarlyStory.Settings.Single(s => s.Id == (kind == PcEarlySceneKind.Aftermath ? 1 : 3));
            scene.PlayerX = setting.PlayerX - setting.CameraX; scene.PlayerY = setting.PlayerY - setting.CameraY;
            scene.Actors = Data.EarlyStory.Actors.ToList();
            if (kind == PcEarlySceneKind.Survival)
                for (var i = 1; i < scene.Actors.Count; i++) scene.Actors[i] = scene.Actors[i] with { Type = -1 };
        }
        else if (kind == PcEarlySceneKind.SaiyanPods) scene.Actors = Data.EarlyStory.Pods.ToList();
        else if (kind == PcEarlySceneKind.Caption) StartMessage(Data.EarlyStory.Captions[caption]);
    }
    private void ContinueEarlySceneDialogue()
    {
        var scene = State.Story!.Scene!;
        switch (scene.Kind)
        {
            case PcEarlySceneKind.Aftermath:
                scene.Step++; scene.Timer = 0; break;
            case PcEarlySceneKind.SaiyanPods:
                scene.Step = 3; scene.Timer = 0; break;
            case PcEarlySceneKind.Survival:
                scene.Step++; scene.Timer = 0; break;
            case PcEarlySceneKind.Caption:
                switch (scene.Step)
                {
                    case 1: BeginEarlyScene(PcEarlySceneKind.SaiyanPods); break;
                    case 2: BeginEarlyScene(PcEarlySceneKind.Survival); break;
                    case 3: BeginEarlyScene(PcEarlySceneKind.HumanTraining); break;
                    case 4: EnterGohanTrainingField(); break;
                    default: throw new InvalidDataException("Invalid early caption handoff.");
                }
                break;
        }
    }
    private void TickEarlyScene()
    {
        if (State.Phase != PcPhase.Field || State.Dialogue is not null || State.Story?.Scene is not {} scene)
            throw new InvalidOperationException("No early cinematic tick is ready.");
        State.Ticks++; scene.Frames++;
        switch (scene.Kind)
        {
            case PcEarlySceneKind.Aftermath:
                switch (scene.Step)
                {
                    case 0: if (++scene.Timer >= 128) StartMessage(0x47); break;
                    case 1:
                        scene.PlayerX++;
                        if (scene.PlayerX >= 120)
                        {
                            scene.Actors[0] = scene.Actors[0] with { X = scene.Actors[0].X - 8 };
                            scene.Actors[1] = scene.Actors[1] with { Pose = 0x84 };
                            scene.Actors[3] = scene.Actors[3] with { Type = -1 };
                            StartMessage(0x48);
                        }
                        break;
                    case 2:
                        if (scene.Takeoff < 26) { scene.Takeoff++; scene.PlayerY--; scene.Actors[0] = scene.Actors[0] with { Y = scene.Actors[0].Y - 1 }; }
                        else if (++scene.Timer >= 33)
                        { scene.Step = 3; scene.Timer = 0; scene.Actors[0] = scene.Actors[0] with { X = 120, Y = 108 }; }
                        break;
                    case 3:
                        scene.PlayerX += 4; scene.Actors[0] = scene.Actors[0] with { X = scene.Actors[0].X + 4 };
                        if (scene.PlayerX >= 480) StartMessage(0x49);
                        break;
                    case 4: if (++scene.Timer >= 64) BeginEarlyScene(PcEarlySceneKind.Caption, 1); break;
                }
                break;
            case PcEarlySceneKind.SaiyanPods:
                switch (scene.Step)
                {
                    case 0:
                        ShiftPods(scene, -2);
                        if (scene.Actors[0].X < 128) { scene.Step = 1; scene.Timer = 0; }
                        break;
                    case 1: if (++scene.Timer >= 65) { scene.Step = 2; StartMessage(0x57); } break;
                    case 3: if (++scene.Timer >= 65) { scene.Step = 4; scene.Timer = 0; } break;
                    case 4:
                        ShiftPods(scene, -8);
                        if (scene.Actors[0].X < -64) { scene.Step = 5; scene.Timer = 0; }
                        break;
                    case 5: if (++scene.Timer >= 64) BeginEarlyScene(PcEarlySceneKind.Caption, 2); break;
                }
                break;
            case PcEarlySceneKind.Survival:
                switch (scene.Step)
                {
                    case 0: if (++scene.Timer >= 97) StartMessage(0x4A); break;
                    case 1:
                        if (scene.Takeoff < 26) { scene.Takeoff++; scene.PlayerY--; }
                        else if (++scene.Timer >= 33) { scene.Step = 2; scene.Timer = 0; }
                        break;
                    case 2:
                        scene.PlayerX += 4;
                        if (scene.PlayerX >= 480) StartMessage(0x4B);
                        break;
                    case 3: if (++scene.Timer >= 64) BeginEarlyScene(PcEarlySceneKind.Caption, 3); break;
                }
                break;
            case PcEarlySceneKind.HumanTraining:
                if(HumanTrainingActive){TickHumanTraining();break;}
                // Older content bundles retain their former display. Updated
                // bundles use the independent scene owner above.
                if (++scene.Timer >= 64) BeginEarlyScene(PcEarlySceneKind.Caption, 4);
                break;
            default: throw new InvalidOperationException("A caption is waiting for dialogue input.");
        }
    }
    private static void ShiftPods(PcEarlySceneState scene, int dx)
    { for (var i = 0; i < scene.Actors.Count; i++) scene.Actors[i] = scene.Actors[i] with { X = scene.Actors[i].X + dx }; }

    private void EnterGohanTrainingField()
    {
        // Scene6/03:EB23 stores earned records before constructing identity1 at
        // level5, then fills the retained Piccolo record's HP/Ki for sparring.
        State.TrainingOpponent = null; State.TrainingLosses = 0;
        State.StoredParty = State.Party;
        var piccolo = State.StoredParty.Single(p => p.Curve == 2);
        piccolo.Hp = piccolo.MaxHp; piccolo.Ki = piccolo.MaxKi;
        State.Party = [PcFighter.Create(Data, 9, 1, 5)];
        State.Map = 3; SeedFieldTravel(3); var map = Data.Map(3); State.X = map.SpawnX; State.Y = map.SpawnY;
        State.RoomDoor = null; State.Facing = 1; State.Flying = false; State.LastMovedTick = -1;
        State.Region = 0; State.FieldEncounterInitialized=false; State.EncounterRate = 0; State.EncounterDelay = 59;
        State.StoryFlags.RemoveWhere(flag => flag.StartsWith("quest:", StringComparison.Ordinal) && int.TryParse(flag.AsSpan(6), out var id) && id < 128);
        State.StoryFlags.Add("chapter:gohan-training"); State.Story = null;
    }
    private static void ValidateEarlyStorySave(PcGameData data, PcSave state)
    {
        var scene = state.Story!.Scene;
        if (state.Story.RemainingTicks != 0 || state.Party.Count != 2 || state.Party.Count(p => p.Curve == 2) != 1 || state.Party.Count(p => p.Curve == 0 && p.Hp == 0) != 1 || state.Phase != PcPhase.Field || state.Map != 0 || state.Battle is not null || state.RoomDoor is not null ||
            scene is null || !Enum.IsDefined(scene.Kind) || scene.Frames is < 0 or > 10000000 || scene.Timer is < 0 or > 128 || scene.Takeoff is < 0 or > 26)
            throw new InvalidDataException("Invalid early story scene.");
        if(scene.Kind==PcEarlySceneKind.HumanTraining&&data.HumanTraining is not null){ValidateHumanTraining(data,state);return;}
        var expected = scene.Kind switch { PcEarlySceneKind.Aftermath => 4, PcEarlySceneKind.SaiyanPods => 2, PcEarlySceneKind.Survival => 4, _ => 0 };
        if (scene.Actors.Count != expected || scene.Actors.Any(a => a.Type is < -1 or > 63 || a.Pose is < 0 or > 255) ||
            scene.PlayerX is < -2048 or > 2048 || scene.PlayerY is < -256 or > 512)
            throw new InvalidDataException("Invalid saved cinematic actors.");
        foreach (var actor in scene.Actors.Where(a => a.Type >= 0))
        {
            var pose = (actor.Pose & 63) + (actor.Pose < 128 && (scene.Frames & 8) != 0 ? 1 : 0);
            var image = scene.Kind == PcEarlySceneKind.SaiyanPods ? $"story/pod/{actor.Type}" : $"story/actor/{actor.Type}/{pose}";
            if (!data.Images.Any(i => i.Id == image)) throw new InvalidDataException("Unknown saved cinematic actor pose.");
        }
        var message = scene.Kind switch
        {
            PcEarlySceneKind.Caption => scene.Step is >= 1 and <= 4 ? data.EarlyStory.Captions[scene.Step] : -2,
            PcEarlySceneKind.Aftermath => scene.Step switch { 0 => 0x47, 1 => 0x48, 3 => 0x49, _ => -1 },
            PcEarlySceneKind.SaiyanPods => scene.Step == 2 ? 0x57 : -1,
            PcEarlySceneKind.Survival => scene.Step switch { 0 => 0x4A, 2 => 0x4B, _ => -1 },
            _ => -1
        };
        if (scene.Step < 0 || scene.Step > (scene.Kind == PcEarlySceneKind.SaiyanPods ? 5 : scene.Kind == PcEarlySceneKind.Survival ? 3 : 4) ||
            state.Dialogue is {} dialogue && dialogue.Script != message || scene.Kind == PcEarlySceneKind.Caption && state.Dialogue is null)
            throw new InvalidDataException("Invalid saved cinematic dialogue/step.");
    }
}
