namespace DbzLotss.RemakeRuntime;

// Map0B normally loads object group10hex from02:849A. The arrival/return
// script temporarily overrides it to0Bhex; that visit is already saved by
// NamekField, which ordinary room/cave reconstruction clears.
public static class PcNormalNamekFieldArtwork
{
    public static bool Active(PcSession game) => game.Data.NormalNamekFieldGroup == 16 &&
        game.State.Map == 11 && game.State.RoomDoor is null && game.State.NamekField is null &&
        (game.State.WorldPlayerGroup ?? game.Data.Map(11).PlayerGroup) is >= 0 and <= 2;

    public static int[] PlayerPoses(PcGameData data, int family)
    {
        var prefix = $"field/player/{family}/";
        var ids = data.Images.Select(image => image.Id).Concat(data.FieldFlightArtwork?.Images.Keys.AsEnumerable() ?? []);
        return data.StandingPoses.Concat(data.WalkingPoses).Concat(data.FlyingPoses)
            .Concat(data.WalkingPoses.Concat(data.FlyingPoses).Select(pose => (byte)(pose + 1)))
            .Select(pose => (int)pose).Append(0)
            .Concat(ids.Where(id => id.StartsWith(prefix, StringComparison.Ordinal) && id.Split('/').Length == 5)
                .Select(id => int.Parse(id.AsSpan(id.LastIndexOf('/') + 1), System.Globalization.CultureInfo.InvariantCulture)))
            .Distinct().Order().ToArray();
    }

    internal static void Validate(PcGameData data)
    {
        if (data.NormalNamekFieldGroup is null) return;
        if (data.NormalNamekFieldGroup != 16) throw new InvalidDataException("Invalid normal Namek field group.");
        var images = data.Images.Select(image => image.Id).Concat(data.FieldFlightArtwork?.Images.Keys.AsEnumerable() ?? []).ToHashSet(StringComparer.Ordinal);
        var map = data.Map(11);
        for (var family = 0; family <= 2; family++)
        {
            var required = map.Objects.Select(obj => $"field/object/{family}/16/{obj.Type}")
                .Concat(map.Npcs.SelectMany(npc => new[] { $"field/npc/{family}/16/{npc.Type}/0", $"field/npc/{family}/16/{npc.Type}/1" }))
                .Concat(PlayerPoses(data, family).Select(pose => $"field/player/{family}/16/{pose}"));
            if (required.Any(id => !images.Contains(id)))
                throw new InvalidDataException("Incomplete qualified normal Namek field artwork.");
        }
    }
}
