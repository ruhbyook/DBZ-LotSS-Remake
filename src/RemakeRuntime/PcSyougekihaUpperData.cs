using System.Security.Cryptography;
namespace DbzLotss.RemakeRuntime;

// Offline source BG indices for the missing upper40 rows. Bodies and nonbody
// effects remain the same live components as the retained128-row viewport.
public sealed record PcSyougekihaUpperLayer(byte[] Indices, byte[] Depth)
{
    public string Identity()
    {
        using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        hash.AppendData(Indices);hash.AppendData(Depth);return Convert.ToHexString(hash.GetHashAndReset());
    }
}
public sealed class PcSyougekihaUpperData
{
    public Dictionary<int,Dictionary<int,string[]>> Clips {get;set;}=[];
    public Dictionary<string,PcSyougekihaUpperLayer> Layers {get;set;}=[];
    internal static void Validate(PcGameData data)
    {
        if(data.BattleArtwork?.Skills is not{SyougekihaUpper:{} upper} bank)return;
        var owned=bank.Tracks.Where(t=>t.Scene==PcSyougekihaContext.Scene).Select(t=>t.Clip).ToHashSet();
        if(upper.Clips is null||upper.Layers is null||!owned.SetEquals(upper.Clips.Keys))throw new InvalidDataException("Invalid shockwave upper clip owners.");
        foreach(var (clip,phases) in upper.Clips)
        {
            if(bank.PaletteAnimations?.HasClip(clip)!=true||phases is null||!PcSkillPaletteData.RequiredPhases(bank,clip).ToHashSet().SetEquals(phases.Keys)||
                phases.Any(p=>p.Value is null||p.Value.Length!=bank.Clips[clip].FrameCount||p.Value.Any(key=>key is null||!upper.Layers.ContainsKey(key))))
                throw new InvalidDataException("Invalid shockwave upper frame bindings.");
        }
        foreach(var (key,layer) in upper.Layers)
            if(layer is null||layer.Indices is not{Length:10240}||layer.Depth is not{Length:10240}||layer.Depth.Any(d=>d is not(0 or 1 or 2 or 4 or 5 or 7 or 10))||layer.Identity()!=key)
                throw new InvalidDataException("Invalid shockwave upper source layer.");
    }
}
public static partial class PcBattleRenderer
{
    private static byte[]? RenderSyougekihaUpper(PcSession game)
    {
        if(game.State.Battle is not{Presentation:{SkillClip:{} clip,EffectPalettePhase:{} effectPhase} p} battle||
            battle.SkillVisuals?.GetValueOrDefault(p.Event) is not{Scene:PcSyougekihaContext.Scene} visual||
            game.Data.BattleArtwork?.Skills is not{SyougekihaUpper:{} upper,PaletteAnimations:{} palettes} bank)return null;
        var phase=p.PalettePhase??0;
        var key=upper.Clips[clip][phase][p.Frame];
        var palette=palettes.Frame(clip,effectPhase,p.Frame,phase);
        var arena=game.CombatBackgroundIndex(game.BattleTerrain);
        return PcResolvedSkillRenderer.RenderUpper(game.Content,bank.Clips[clip],p.Frame,p.PlayerIdentity,p.EnemyIdentity,arena,
            visual.PlayerPalettePulse,visual.EnemyPalettePulse,phase,palette,upper.Layers[key]);
    }
}
