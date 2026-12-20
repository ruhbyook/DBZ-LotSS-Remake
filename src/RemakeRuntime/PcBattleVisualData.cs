namespace DbzLotss.RemakeRuntime;
// Resolved PC overlay textures, palette choices and column visibility. No
// source graphics registers, tile memory or instruction stream in the player.
public sealed class PcBattleVisualData
{
    public byte[] PaletteStyles {get;set;}=[];
    public int StyleCount {get;set;}
    public PcVisualClip[] Clips {get;set;}=[];
    internal static void Validate(PcGameData d)
    {
        var m=d.BattleArtwork?.Motion;if(m is null)return;
        if(m.Visuals is not{} v){if(m.Tracks.Any(t=>t.Visuals is not null))throw new InvalidDataException("Missing native battle visuals.");return;}
        if(v.PaletteStyles is null||v.PaletteStyles.Length!=106||v.StyleCount is <1 or >16||v.PaletteStyles.Any(s=>s>=v.StyleCount)||v.Clips is null||v.Clips.Length==0||m.Effects is null||m.Tracks.Any(t=>t.Visuals is null||t.Visuals<0||t.Visuals>=v.Clips.Length))throw new InvalidDataException("Invalid native battle visual catalogue.");
        var images=d.Images.ToDictionary(i=>i.Id);var checkedOverlays=new HashSet<string>(StringComparer.Ordinal);
        foreach(var c in v.Clips)
        {
            if(c is null||c.Frames is null||c.Frames.Length is <1 or >1800)throw new InvalidDataException("Invalid native battle visual clock.");
            foreach(var f in c.Frames)
            {
                if(f is null||f.Overlays is null||f.Overlays.Length!=v.StyleCount||f.Fills is null||f.Fills.Length!=v.StyleCount)throw new InvalidDataException("Invalid native battle visual frame.");
                foreach(var id in f.Overlays)if(id is not null&&checkedOverlays.Add(id)&&(!images.TryGetValue(id,out var im)||im.Width!=256||im.Height!=128||im.Priority is null||im.Priority.Any(p=>p is not(0 or 7 or 10))))throw new InvalidDataException("Invalid native battle impact texture.");
            }
        }
        if(m.Effects.Any(c=>c.Frames.Any(f=>f.Front.Concat(f.Back).Any(p=>p.Depth is null||p.Depth is not(3 or 6 or 9 or 12)))))throw new InvalidDataException("Invalid native effect depth.");
        if (m.Tracks.Any(track => v.Clips[track.Visuals!.Value].Frames.Length != m.Clips[track.Clip].Frames.Length))
            throw new InvalidDataException("Incomplete fighter visual metadata.");
        var checkedFighterPriorities = new HashSet<byte[]>(ReferenceEqualityComparer.Instance);
        foreach (var image in d.Images)
        {
            if (!image.Id.StartsWith("actors/", StringComparison.Ordinal)) continue;
            if (image.Columns is null || image.Priority is null ||
                checkedFighterPriorities.Add(image.Priority) &&
                    image.Priority.Any(depth => depth is not (0 or 3 or 6 or 9 or 12)))
                throw new InvalidDataException("Incomplete fighter visual metadata.");
        }
    }
}
public sealed class PcVisualClip{public PcVisualFrame[] Frames {get;set;}=[];}
public sealed record PcVisualFrame(string?[] Overlays,PcBattleBackdrop?[] Fills,byte LeftColumns,byte RightColumns,bool LeftGuarded,bool RightGuarded,int TerrainMask=-1);
