namespace DbzLotss.RemakeRuntime;

// Source01:82E3 retains D5E and1BC.20 across released direction buttons.
// Absence preserves older saves until the normal input owner next runs.
public sealed class PcFieldFlightMotion
{
    public int Direction { get; set; }
    public bool Stopped { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public bool? Turbo { get; set; }
}

public sealed partial class PcSession
{
    public bool MoveFromFieldInput(byte directions, bool fastFlight = false, bool stopFlight = false, bool slowFlight = false)
    {
        if (directions > 15) throw new ArgumentOutOfRangeException(nameof(directions));
        var direction = (directions & 1) != 0 ? 3 : (directions & 2) != 0 ? 2 :
            (directions & 4) != 0 ? 0 : (directions & 8) != 0 ? 1 : -1;
        if (!State.Flying) return Move(DirectionX(direction), DirectionY(direction), fastFlight);
        var previous = State.FlightMotion;
        var motion = new PcFieldFlightMotion
        {
            Direction = previous?.Direction ?? State.Facing,
            Stopped = previous?.Stopped ?? State.LastMovedTick != State.Ticks,
            Turbo = previous?.Turbo ?? State.FastFlightTick == State.Ticks
        };
        if (direction >= 0) { motion.Direction = direction; motion.Stopped = false; }
        var movingDirection = motion.Stopped ? -1 : motion.Direction;
        var before = State.Ticks;
        var terrainStops = movingDirection >= 0 && FlightTerrainStops(movingDirection);
        var controlsApplied = false;
        var moved = MoveStep(DirectionX(movingDirection), DirectionY(movingDirection),
            motion.Turbo == true, ApplyFlightControls);
        if (State.Ticks != before && !controlsApplied) ApplyFlightControls();
        return moved;

        void ApplyFlightControls()
        {
            controlsApplied = true;
            // Source01:80A2 consumes these controls after movement and before
            // the field encounter service. Stop has priority over slow.
            if (stopFlight || terrainStops) motion.Stopped = true;
            if (!stopFlight && slowFlight)
            {
                State.EncounterRate = unchecked((byte)(State.EncounterRate - 1));
                RequestFieldFlightAudio(136, 13);
                motion.Turbo = false;
                motion.Direction = State.Facing;
            }
            if (fastFlight)
            {
                if (motion.Turbo != true)
                {
                    RequestFieldFlightAudio(141, 8);
                    State.EncounterRate = (byte)Math.Min((State.EncounterRate + 1) & 255, 15);
                }
                motion.Turbo = true;
                motion.Direction = State.Facing;
            }
            State.FastFlightTick = motion.Turbo == true ? State.Ticks : null;
            State.FlightMotion = State.Flying ? motion : null;
        }
    }

    private bool FlightTerrainStops(int direction)
    {
        var map = Data.Map(State.Map);
        bool Stops(int x, int y) => (uint)x < map.Width && (uint)y < map.Height && map.TerrainAt(x, y) == 2;
        return direction is 2 or 3 ? Stops(State.X + (direction == 2 ? -8 : 8), State.Y) :
            Stops(State.X + 4, State.Y + (direction == 0 ? 4 : -4)) ||
            Stops(State.X - 4, State.Y + (direction == 0 ? 4 : -4));
    }

    private static int DirectionX(int direction) => direction == 3 ? 1 : direction == 2 ? -1 : 0;
    private static int DirectionY(int direction) => direction == 0 ? 1 : direction == 1 ? -1 : 0;
}
