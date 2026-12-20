namespace DbzLotss.RemakeRuntime;

public static partial class PcBattleRenderer
{
    [ThreadStatic] private static VisualSurface? trainingUpperSurface;

    internal static byte[]? RenderTrainingUpper(PcSession game, bool includeTerrain = true)
    {
        var battle = game.State.Battle;
        if (battle?.Presentation is not { SkillClip: { } index } presentation ||
            battle.SkillVisuals?.GetValueOrDefault(presentation.Event)?.Scene != PcJumpTrainingContext.Scene)
            return null;
        var clip = game.Data.BattleArtwork!.Skills!.Clips[index];
        var frame = clip.Motion.Frames[presentation.Frame];
        var visual = clip.Visuals.Frames[presentation.Frame];
        var effects = clip.Effects[presentation.Frame];
        var result = new byte[Width * FirstRow * 4];
        var surface = trainingUpperSurface ??= new(FirstRow);
        Array.Clear(surface.Sprites);
        Array.Clear(surface.SpriteDepth);
        if (includeTerrain)
        {
            var terrain = game.BattleTerrain;
            var arena = game.CombatBackgroundIndex(terrain,training:true);
            RenderBackdropRows(game.Content, arena, frame with { Layers = visual.TerrainMask },
                result, 0, surface.TerrainDepth, null);
        }
        else Array.Clear(surface.TerrainDepth);

        // Scene14 retains the complete original object list, including sprites
        // above the old40-row crop. Its static background planes use the same
        // camera as the actor viewport. Source1D:8045 keeps the first167 rows
        // under one screen mask, so the objects continue through this band.
        RenderEffectsRows(game.Content, effects.Back, surface.Sprites, surface.SpriteDepth, null, 0);
        RenderEffectsRows(game.Content, effects.Front, surface.Sprites, surface.SpriteDepth, null, 0);
        for (var pixel = 0; pixel < Width * FirstRow; pixel++)
        {
            if (surface.Sprites[pixel * 4 + 3] == 0 ||
                surface.SpriteDepth[pixel] <= surface.TerrainDepth[pixel]) continue;
            surface.Sprites.AsSpan(pixel * 4, 4).CopyTo(result.AsSpan(pixel * 4, 4));
        }
        return result;
    }
}
