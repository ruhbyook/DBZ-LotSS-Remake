namespace DbzLotss.RemakeRuntime;

public enum PcFieldCommand { None, Status, Order, Fly, Land, Items, Search, Talk, Menu }

public sealed class PcFieldFlight
{
    public int Map { get; set; }
    public int X { get; set; }
    public int Y { get; set; }
    public int Facing { get; set; }
    public long StartTick { get; set; }
    public int Frames { get; set; }
    public bool Landing { get; set; }
    public PcFlightTransition Transition { get; set; } = new();
}

public sealed partial class PcSession
{
    // The command chooser follows the existing unsaved field-menu draft
    // convention. A committed flight transition belongs in the save itself.
    private bool fieldCommandsOpen;
    private int fieldCommandCursor;
    private static readonly PcFieldCommand[] groundCommands =
        [PcFieldCommand.Talk, PcFieldCommand.Search, PcFieldCommand.Fly, PcFieldCommand.Items, PcFieldCommand.Menu];
    private static readonly PcFieldCommand[] noFlightCommands =
        [PcFieldCommand.Talk, PcFieldCommand.Search, PcFieldCommand.Items, PcFieldCommand.Menu];
    private static readonly PcFieldCommand[] airCommands =
        [PcFieldCommand.Land, PcFieldCommand.Items, PcFieldCommand.Menu];

    public bool FieldCommandMenuActive => fieldCommandsOpen;
    public int FieldCommandCursor => fieldCommandCursor;
    internal bool FieldOffersFlight => !Data.Map(State.Map).Interior && (PcFieldMusicRules.Flags(State.Map) & 0x82) == 0 &&
        (State.ModLocation == null || ModMap.Fly || ModMap.FlightOrigin != null && ModMap.Source == State.Map);
    public IReadOnlyList<PcFieldCommand> FieldCommands => State.Flying ? airCommands :
        FieldOffersFlight ? groundCommands : noFlightCommands;
    public bool FieldFlightActive => State.FieldFlight is not null;

    public void OpenFieldCommands()
    {
        if (!CanOpenFieldItems || fieldCommandsOpen)
            throw new InvalidOperationException("No field command menu is available.");
        BeginFieldMenuClock();
        fieldCommandCursor = 0;
        fieldCommandsOpen = true;
    }

    public void MoveFieldCommandCursor(int direction)
    {
        if (!fieldCommandsOpen || direction is not (-1 or 1))
            throw new InvalidOperationException("No field command selector is active.");
        fieldCommandCursor = (fieldCommandCursor + direction + FieldCommands.Count) % FieldCommands.Count;
    }

    public void CloseFieldCommands()
    {
        fieldCommandsOpen = false;
        fieldCommandCursor = 0;
    }

    public PcFieldCommand ConfirmFieldCommand()
    {
        if (!fieldCommandsOpen) throw new InvalidOperationException("No field command menu is active.");
        var command = FieldCommands[fieldCommandCursor];
        if (command is PcFieldCommand.Fly or PcFieldCommand.Land)
        {
            if (!BeginFieldFlight()) return PcFieldCommand.None;
        }
        else if (command == PcFieldCommand.Items && State.Inventory.Count == 0)
            return PcFieldCommand.None;
        CloseFieldCommands();
        return command;
    }

    public bool BeginFieldFlight()
    {
        if (!TryPrepareFlight()) return false;
        if (State.ModLocation == null) InitializeFieldEncounterRegion();
        State.FieldFlight = new()
        {
            Map = State.Map, X = State.X, Y = State.Y, Facing = State.Facing,
            StartTick = State.Ticks, Landing = State.Flying,
            Transition = InitialFieldFlight(Data, State.Flying, State.Facing)
        };
        RequestFieldFlightAudio(128);
        State.LastMovedTick = -1;
        return true;
    }

    public void TickFieldFlight()
    {
        var flight = State.FieldFlight ?? throw new InvalidOperationException("No field flight transition is active.");
        var stage = flight.Transition.Stage;
        // Original01:89E0 raises the encounter rate once on takeoff.
        // Original01:8F95 reduces it during each landing-delay frame.
        if (!flight.Landing && stage == 0)
            State.EncounterRate = (byte)Math.Min((State.EncounterRate + 1) & 255, 15);
        if (flight.Landing && stage == 1)
        {
            State.EncounterRate = unchecked((byte)(State.EncounterRate - 1));
            if (State.EncounterRate == 0) State.EncounterRate = 1;
        }
        var complete = flight.Transition.Advance(Data, flight.Facing, unchecked((int)State.Ticks));
        State.Ticks = checked(State.Ticks + 1);
        AdvanceNamekFieldCounter();
        flight.Frames++;
        if (!complete) return;
        State.Flying = !flight.Landing;
        State.FlightMotion = flight.Landing ? null : new() { Direction = flight.Facing, Stopped = true, Turbo = false };
        if (!flight.Landing) RequestFieldFlightAudio(13);
        State.FieldFlight = null;
        State.LastMovedTick = -1;
    }

    private bool TryPrepareFlight()
    {
        if (ItemActivationActive || RadarActive || CardUtilityActive || FieldFlightActive ||
            State.Phase != PcPhase.Field || State.Dialogue != null || State.PendingFieldScript != null ||
            State.Story != null || Data.Map(State.Map).Interior) return false;
        if (State.ModLocation == null)
            return PrepareWorldFlight();

        if (ModMap.Fly)
            return FieldOffersFlight && State.ModEvent == null && CanWalkMod(State.X, State.Y);
        if (!FieldOffersFlight || State.Flying || State.ModEvent != null ||
            ModMap.FlightOrigin is not {} origin || !FieldFlightClear(State.X, State.Y)) return false;
        // Project the current position, not the original entrance. Check both
        // sets of objects before committing the change to the world map.
        var room = State.ModLocation;
        State.ModLocation = null;
        State.X += origin.X;
        State.Y += origin.Y;
        if (!FieldFlightClear(State.X, State.Y))
        {
            State.X -= origin.X;
            State.Y -= origin.Y;
            State.ModLocation = room;
            return false;
        }
        State.ModStepContact = null;
        State.LastMovedTick = -1;
        return true;
    }

    private static PcFlightTransition InitialFieldFlight(PcGameData data, bool landing, int facing) => new()
    {
        Landing = landing,
        Offset = landing ? 24 : 0,
        Pose = landing ? data.Zarbon.Return.TransitionPoses[facing] + 2 : data.StandingPoses[facing]
    };

    private static void ValidateFieldFlight(PcGameData data, PcSave state)
    {
        if (state.FlightMotion is { Direction: < 0 or > 3 })
            throw new InvalidDataException("Invalid saved field flight direction.");
        if (state.FastFlightTick is { } fast && (fast < 0 || fast > state.Ticks))
            throw new InvalidDataException("Invalid saved fast-flight clock.");
        if (state.FieldFlight is not { } flight) return;
        if (state.Phase != PcPhase.Field || state.Battle is not null || state.Dialogue is not null ||
            state.Story is not null || state.PendingFieldScript is not null || data.Map(state.Map).Interior ||
            state.Radar is not null || state.CardUtility is not null || flight.Map != state.Map ||
            flight.X != state.X || flight.Y != state.Y || flight.Facing != state.Facing ||
            flight.Landing != state.Flying || flight.Frames is < 0 or > 128 || (uint)flight.Facing > 3 || flight.StartTick < 0 ||
            state.Ticks - flight.StartTick != flight.Frames || flight.Transition is null)
            throw new InvalidDataException("Invalid ordinary field flight owner.");
        var expected = InitialFieldFlight(data, flight.Landing, flight.Facing);
        for (var frame = 0; frame < flight.Frames; frame++)
            if (expected.Advance(data, flight.Facing, unchecked((int)(flight.StartTick + frame))))
                throw new InvalidDataException("A completed ordinary flight transition remains active.");
        var actual = flight.Transition;
        if (actual.Landing != expected.Landing || actual.Stage != expected.Stage || actual.Wait != expected.Wait ||
            actual.Offset != expected.Offset || actual.Pose != expected.Pose)
            throw new InvalidDataException("Ordinary flight poses/timing differ from their saved source transition.");
    }
}
