namespace DbzLotss.RemakeRuntime;
public sealed record PcContinuationColor(string? Image,PcBattleBackdrop? Fill)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? UpperBackground { get; init; }
}
public sealed record PcContinuationPaletteTrack(int Clip,int Style,int Colors);
public sealed class PcContinuationPaletteData
{
    public byte[] Styles {get;set;}=[];
    public PcContinuationPaletteTrack[] Tracks {get;set;}=[];
    public PcContinuationColor[][] Clips {get;set;}=[];
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, byte[]>? UpperBackgrounds { get; set; }
    private Dictionary<(int,int),int>? lookup;
    public PcContinuationColor Frame(int clip,int actor,int frame)
    {
        lookup??=Tracks.ToDictionary(t=>(t.Clip,t.Style),t=>t.Colors);
        return Clips[lookup[(clip,Styles[actor])]][frame];
    }
    internal static void Validate(PcGameData d)
    {
        if(d.BattleArtwork?.Skills is not{} bank||bank.ContinuationPalettes is not{} p)return;
        var styles=d.BattleArtwork.Motion!.Visuals!;var images=d.Images.ToDictionary(i=>i.Id);
        var owned=bank.Tracks.Where(t=>t.Scene==7).Select(t=>t.Clip).Distinct().ToArray();
        if(p.Styles is null||!p.Styles.SequenceEqual(styles.PaletteStyles)||p.Tracks is null||p.Clips is null||p.Clips.Any(c=>c is null)||p.Tracks.Length!=owned.Length*styles.StyleCount||
            p.Tracks.Any(t=>t is null)||p.Tracks.Select(t=>(t.Clip,t.Style)).Distinct().Count()!=p.Tracks.Length||p.Tracks.Any(t=>t is null||!owned.Contains(t.Clip)||t.Style<0||t.Style>=styles.StyleCount||t.Colors<0||t.Colors>=p.Clips.Length||p.Clips[t.Colors] is null||p.Clips[t.Colors].Length!=bank.Clips[t.Clip].Motion.Frames.Length))throw new InvalidDataException("Invalid native continuation palettes.");
        if (p.UpperBackgrounds is not null && p.UpperBackgrounds.Any(pair =>
            pair.Value is not { Length: 40960 } || pair.Key != Convert.ToHexString(
                System.Security.Cryptography.SHA256.HashData(pair.Value))))
            throw new InvalidDataException("Invalid continuation upper background.");
        if (p.Clips.SelectMany(clip => clip).Any(frame => frame is not null && frame.UpperBackground is { } key &&
            (p.UpperBackgrounds is null || !p.UpperBackgrounds.ContainsKey(key))))
            throw new InvalidDataException("Missing continuation upper background.");
        foreach(var frame in p.Clips.SelectMany(c=>c))if(frame is null||frame.Image is{} id&&(!images.TryGetValue(id,out var image)||image.Width!=256||image.Height!=128||image.Priority is null||image.Priority.Any(v=>v is not(0 or 1 or 2 or 4 or 5 or 7 or 10))))throw new InvalidDataException("Invalid native continuation color frame.");
    }
}
