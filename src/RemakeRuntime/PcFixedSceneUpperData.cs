using System.Security.Cryptography;

namespace DbzLotss.RemakeRuntime;

public sealed record PcFixedSceneUpperLayer(byte[] Pixels, byte[] Depth)
{
    public string Identity()
    {
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(Pixels);
        hash.AppendData(Depth);
        return Convert.ToHexString(hash.GetHashAndReset());
    }
}

public sealed class PcFixedSceneUpperData
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool SuperSaiyan { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int[]? AdditionalScenes { get; set; }

    public Dictionary<int, string?[]> Clips { get; set; } = [];
    public Dictionary<string, PcFixedSceneUpperLayer> Layers { get; set; } = [];

    internal static void Validate(PcGameData data)
    {
        if (data.BattleArtwork?.Skills is not { FixedSceneUpper: { } upper } bank) return;
        if (upper.AdditionalScenes is { } scenes &&
            (scenes.Any(scene => scene != 6) || scenes.Distinct().Count() != scenes.Length))
            throw new InvalidDataException("Invalid additional fixed-scene family.");
        var owned = bank.Tracks.Where(track => track.Scene is >= 1 and <= 4 ||
            upper.AdditionalScenes?.Contains(track.Scene) == true).Select(track => track.Clip).ToHashSet();
        if(upper.SuperSaiyan)
        {
            if(data.SuperSaiyan is null)throw new InvalidDataException("Missing Super Saiyan upper owner.");
            owned.UnionWith(data.SuperSaiyan.Tracks.Select(t=>t.Clip));
        }
        if (upper.Clips is null || upper.Layers is null ||
            !owned.SetEquals(upper.Clips.Keys) || upper.Clips.Any(pair =>
                pair.Value is null || pair.Value.Length != bank.Clips[pair.Key].FrameCount ||
                pair.Value.Any(key => key is not null && !upper.Layers.ContainsKey(key))))
            throw new InvalidDataException("Invalid fixed-scene upper frame bindings.");
        foreach (var (key, layer) in upper.Layers)
        {
            if (layer is null || layer.Pixels is not { Length: 40960 } ||
                layer.Depth is not { Length: 10240 } ||
                layer.Depth.Any(value => value is not (0 or 1 or 2 or 4 or 5 or 7 or 10)) ||
                layer.Identity() != key)
                throw new InvalidDataException("Invalid fixed-scene upper background.");
        }
    }
}
