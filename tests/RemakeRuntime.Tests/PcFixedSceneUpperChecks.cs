using System.Reflection;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcFixedSceneUpperChecks
{
    private static readonly MethodInfo render = typeof(PcBattleRenderer).GetMethod(
        "RenderFixedSceneUpper", BindingFlags.Static | BindingFlags.NonPublic)!;

    internal static bool MatchesSource(PcSession game, EffectVmMemory memory,
        OriginalVideoMemory video, PcSkillLayerReference layers)
    {
        if (game.Data.BattleArtwork?.Skills?.FixedSceneUpper is null) return true;
        var actual = (byte[])render.Invoke(null, [game, false])!;
        var fill = game.Data.BattleArtwork.Skills.Clips[game.State.Battle!.Presentation!.SkillClip!.Value]
            .Visuals.Frames[game.State.Battle.Presentation.Frame].Fills[0] is not null;
        return actual.SequenceEqual(layers.ReferenceUpper(memory, video, fill));
    }
}
