namespace DbzLotss.RemakeRuntime;

public static partial class PcBattleRenderer
{
    [ThreadStatic] private static VisualSurface? fixedUpperSurface;

    internal static byte[]? RenderFixedSceneUpper(PcSession game, bool includeTerrain = true)
    {
        var battle = game.State.Battle;
        var holding=HeldRaditzFrame(game);
        if (battle?.Presentation is not{} presentation ||
            game.Data.BattleArtwork?.Skills is not { FixedSceneUpper: { } upper } skills)return null;
        var super=skills.FixedSceneUpper.SuperSaiyan?game.ActiveSuperSaiyan:null;
        var index=super?.Clip ?? holding?.Clip ?? presentation.SkillClip ?? -1;
        var frameIndex=holding?.Frame ?? presentation.Frame;
        if (index<0 || super is null && holding is null &&
            battle.SkillVisuals?.GetValueOrDefault(presentation.Event)?.Scene is not (>= 1 and <= 4 or 6) ||
            !upper.Clips.TryGetValue(index,out var upperFrames))return null;
        var clip = skills.Clips[index];
        var frame = clip.Motion.Frames[frameIndex];
        var visual = clip.Visuals.Frames[frameIndex];
        var effects = clip.Effects[frameIndex];
        var surface = fixedUpperSurface ??= new(FirstRow);
        Array.Clear(surface.Sprites);
        Array.Clear(surface.SpriteDepth);
        var pixels = new byte[Width * FirstRow * 4];
        if (includeTerrain)
        {
            var terrain = game.BattleTerrain;
            var arena = game.CombatBackgroundIndex(terrain);
            RenderBackdropRows(game.Content, arena, frame with { Layers = visual.TerrainMask },
                pixels, 0, surface.TerrainDepth, visual.Fills[0]);
        }
        else Array.Clear(surface.TerrainDepth);
        if (visual.Fills[0] is { } fill)
        {
            for (var at = 0; at < pixels.Length; at += 4)
            {
                pixels[at] = fill.R;
                pixels[at + 1] = fill.G;
                pixels[at + 2] = fill.B;
                pixels[at + 3] = 255;
            }
        }
        RenderEffectsRows(game.Content, effects.Back, surface.Sprites, surface.SpriteDepth, null, 0);
        RenderEffectsRows(game.Content, effects.Front, surface.Sprites, surface.SpriteDepth, null, 0);
        for (var pixel = 0; pixel < Width * FirstRow; pixel++)
        {
            if (surface.Sprites[pixel * 4 + 3] == 0 ||
                surface.SpriteDepth[pixel] <= surface.TerrainDepth[pixel]) continue;
            surface.Sprites.AsSpan(pixel * 4, 4).CopyTo(pixels.AsSpan(pixel * 4, 4));
            surface.TerrainDepth[pixel] = surface.SpriteDepth[pixel];
        }
        if (upperFrames[frameIndex] is { } key)
        {
            var layer = upper.Layers[key];
            for (var pixel = 0; pixel < Width * FirstRow; pixel++)
            {
                if (layer.Pixels[pixel * 4 + 3] == 0 || layer.Depth[pixel] <= surface.TerrainDepth[pixel]) continue;
                layer.Pixels.AsSpan(pixel * 4, 4).CopyTo(pixels.AsSpan(pixel * 4, 4));
            }
        }
        return pixels;
    }
}
