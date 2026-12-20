using System.Security.Cryptography;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcFollowupFramingChecks
{
    public static object Run(PcContent content, byte[] rom, string output)
    {
        if (Directory.Exists(output)) throw new IOException("Choose fresh framing evidence.");
        Directory.CreateDirectory(output);
        var source = new OriginalEffectData(rom);
        var graphics = new OriginalBattleGraphics(rom);
        var art = content.Data.BattleArtwork!;
        var bank = art.Skills!;
        var rows = new List<object>();
        foreach (var air in new[] { false, true })
        foreach (var actor in new[] { 0, 1 })
        {
            var context = PcContinuationVisualContext.Create(art, 3, 1);
            var track = bank.Tracks.First(t => t.Scene == 7 && !t.Enemy && t.Air == air && t.Result == 3 && t.Context == context);
            var clip = bank.Clips[track.Clip];
            var game = PcSession.New(content, skipOpening: true);
            game.BeginBattle(0);
            var battle = game.State.Battle!;
            battle.Events = [new(0, false, 0, 0, 10, false, false, PcBattleEventKind.FollowUp)];
            battle.SkillVisuals = new() { [0] = new(0, track.Result, track.Flags, air, actor, 3) { Scene = 7, Context = context } };
            battle.Presentation = new() { Event = 0, SkillClip = track.Clip, Frames = clip.Motion.Frames.Length,
                PlayerIdentity = actor, EnemyIdentity = 3 };
            var compared = 0;
            var upperCompared = 0;
            var mismatch = -1;
            var mismatchFrame = -1;
            var references = new List<byte[]>();
            var upper = new List<byte[]>();
            _ = PcContinuationConverter.Resolve(source, graphics, actor, 3, false, air, track.Flags,
                track.Result, PcContinuationVisualContext.Kind(context), (pixels, size, depth) => "probe",
                (frame, pixels) => references.Add(pixels), (frame, pixels) => upper.Add(pixels));
            for (var frame = 0; frame < clip.Motion.Frames.Length; frame++)
            {
                battle.Presentation.Frame = frame;
                if (clip.Visuals.Frames[frame].TerrainMask != 0) continue;
                var native = PcBattleRenderer.Render(game);
                compared++;
                if (PcBattleRenderer.RenderContinuationUpper(game) is { } nativeUpper)
                {
                    var expected = upper[frame].ToArray();
                    var color = bank.ContinuationPalettes!.Frame(track.Clip, actor, frame).Fill!;
                    for (var at = 0; at < expected.Length; at += 4)
                        if (expected[at + 3] == 0)
                        {
                            expected[at] = color.R; expected[at + 1] = color.G;
                            expected[at + 2] = color.B; expected[at + 3] = 255;
                        }
                    if (!expected.AsSpan().SequenceEqual(nativeUpper))
                        throw new InvalidDataException("Continuation upper band differs from original background pixels.");
                    if (frame % 30 == 0)
                        File.WriteAllBytes(Path.Combine(output, $"actor-{actor}-air-{air}-frame-{frame}.native-upper40"), nativeUpper);
                    upperCompared++;
                }
                for (var at = 0; at < 127 * 256 * 4 && mismatch < 0; at++)
                    if (native[at] != references[frame][at]) { mismatch = at / 4; mismatchFrame = frame; }
                if (frame % 30 == 0)
                {
                    File.WriteAllBytes(Path.Combine(output, $"actor-{actor}-air-{air}-frame-{frame}.rgba128"), native);
                    File.WriteAllBytes(Path.Combine(output, $"actor-{actor}-air-{air}-frame-{frame}.source128"), references[frame]);
                    File.WriteAllBytes(Path.Combine(output, $"actor-{actor}-air-{air}-frame-{frame}.upper40"), upper[frame]);
                }
            }
            if (mismatch >= 0) throw new InvalidDataException($"Actor{actor} differs at{mismatch % 256},{mismatch / 256} on frame{mismatchFrame}.");
            rows.Add(new { Actor = actor, Air = air, Compared = compared, UpperCompared = upperCompared, MismatchX = mismatch % 256,
                MismatchY = mismatch / 256, MismatchFrame = mismatchFrame });
        }
        return new { Passed = true, OriginalCpuExecuted = false, Cases = rows };
    }
}
