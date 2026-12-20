namespace DbzLotss.RemakeRuntime;

public sealed record PcWorldFlightContext(int Family, int Group);
public sealed record PcWorldFlightShadow(int Columns, int Rows, byte[] Heights);
public sealed record PcWorldFlightSprite(string Image, int X, int Y, bool Flip);

public sealed class PcWorldFlightData
{
    public byte[] StoppedPoses { get; set; } = [];
    public PcWorldFlightContext[] Contexts { get; set; } = [];
    public Dictionary<int, PcWorldFlightShadow> Shadows { get; set; } = [];

    public static string Streak(int family, int group, int facing, bool stopped) =>
        $"field/player/{family}/{group}/flight-streak/{facing}/{(stopped ? 1 : 0)}";

    public PcWorldFlightSprite[] Sprites(PcGameData data, PcSave state, int family, int group, long? displayClock=null,bool? stoppedOverride=null,bool? turboOverride=null)
    {
        var clock=displayClock??state.Ticks;
        var phase = (clock & 8) != 0 ? 1 : 0;
        var stopped = stoppedOverride??(state.FlightMotion?.Stopped ?? state.LastMovedTick != state.Ticks);
        var facing = state.Facing;
        var flip = facing == 3;
        var pose = (stopped ? StoppedPoses[facing] : data.FlyingPoses[facing]) + phase;
        var result = new List<PcWorldFlightSprite>
        {
            new($"field/player/{family}/{group}/{pose}", state.X, state.Y - 36 + phase, flip)
        };
        var turbo = turboOverride??(state.FlightMotion?.Turbo ?? state.FastFlightTick == state.Ticks);
        if (turbo && (clock & 1) != 0)
            result.Add(new(Streak(family, group, facing, stopped), state.X, state.Y - 36 + phase, false));
        if (stopped || (clock & 1) != 0)
        {
            var shadow = Shadows[state.Map];
            var height = state.ModLocation == null ? shadow.Heights[state.Y / 32 * shadow.Columns + state.X / 32] : 1;
            var displacement = height == 1 ? 0 : (height * 4) & 255;
            var offset = displacement - 8 - (height == 0 ? 2 : 0);
            result.Add(new($"field/player/{family}/{group}/0", state.X, state.Y - offset, flip));
        }
        return result.ToArray();
    }

    internal static void Validate(PcGameData data)
    {
        PcFieldFlightArtwork.ValidateEscapePieces(data);
        if (data.WorldFlight is not { } flight) return;
        if (flight.StoppedPoses is not { Length: 4 } || flight.Contexts is null || flight.Contexts.Length == 0 ||
            flight.Contexts.Any(context => context is null) ||
            flight.Contexts.Distinct().Count() != flight.Contexts.Length || flight.Shadows is null)
            throw new InvalidDataException("Invalid world flight animation metadata.");
        var images = data.Images.Select(image => image.Id).ToHashSet(StringComparer.Ordinal);
        if (data.FieldFlightArtwork is { } artwork) images.UnionWith(artwork.Images.Keys);
        if (data.LateGoku?.FieldArtwork is { } lateGoku) images.UnionWith(lateGoku.Images.Keys);
        foreach (var context in flight.Contexts)
        {
            if (context.Family is < 0 or >= 24 || context.Group is < 0 or >= 24)
                throw new InvalidDataException("Invalid world flight graphics context.");
            var poses = flight.StoppedPoses.Concat(data.FlyingPoses)
                .SelectMany(pose => new[] { (int)pose, pose + 1 }).Append(0).Distinct();
            if (poses.Any(pose => !images.Contains($"field/player/{context.Family}/{context.Group}/{pose}")) ||
                Enumerable.Range(0, 4).Any(facing => new[] { false, true }.Any(stopped =>
                    !images.Contains(Streak(context.Family, context.Group, facing, stopped)))))
                throw new InvalidDataException("Missing world flight body, streak or shadow artwork.");
        }
        foreach (var map in data.Maps.Where(map => !map.Interior))
        {
            if (!flight.Contexts.Contains(new(map.PlayerGroup, map.ObjectGroup)) ||
                !flight.Shadows.TryGetValue(map.Id, out var shadow) || shadow is null ||
                shadow.Columns != map.Width / 32 || shadow.Rows != map.Height / 32 ||
                shadow.Heights is null || shadow.Heights.Length != shadow.Columns * shadow.Rows)
                throw new InvalidDataException("Missing world flight terrain shadow heights.");
        }
    }
}

public static partial class PcFieldRenderer
{
    private static bool AppendWorldFlight(PcSession session,
        List<(string Id, int X, int Y, bool Flip)> sprites, int family, int group)
    {
        if (!session.State.Flying || session.FieldFlightActive || session.State.Story is not null&&!session.RepeatEscapeMosaicActive&&!session.IslandOriginView ||
            session.Data.Map(session.State.Map).Interior ||
            session.Data.WorldFlight is not { } flight) return false;
        sprites.InsertRange(0, flight.Sprites(session.Data, session.State, family, group,session.RepeatEscapeMosaicActive||session.IslandOriginView?session.FieldDrawClock:null,session.IslandStopped,session.IslandTurbo)
            .Select(sprite => (sprite.Image, sprite.X, sprite.Y, sprite.Flip)));
        return true;
    }
}
