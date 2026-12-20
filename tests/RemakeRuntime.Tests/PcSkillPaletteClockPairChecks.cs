using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

internal static class PcSkillPaletteClockPairChecks
{
    // pendingSave is canonical JSON. All altered clocks and presentation seeks
    // belong to disposable component clones, never the caller's live session.
    internal static object Run(PcContent content, string pendingSave, int eventIndex, int clipIndex, byte playerPulse)
    {
        var checks = 0;
        var pairs = 0;
        var representativeCases = 0;
        var savedFrames = 0;
        var renderComparisons = 0;
        var componentSeeks = 0;
        var samples = new List<object>();
        void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidDataException(message);
        }

        var originalHash = Hash(pendingSave);
        var original = PcSession.Restore(content, pendingSave);
        Check(original.Save() == pendingSave && original.State.Battle is { Presentation: null } battle &&
              battle.EventCursor == eventIndex && (uint)eventIndex < battle.Events.Count &&
              battle.Events[eventIndex] is { Kind: PcBattleEventKind.Damage, EnemyActor: false, Action: 1 or 3 or 7 },
            "The clock matrix starts at the exact canonical chosen indexed event.");
        var selected = original.State.Battle!.SkillVisuals?.GetValueOrDefault(eventIndex);
        Check(selected is not null && PcSkillPaletteData.SupportsOwner(selected.Scene, selected.Action) &&
              selected.PlayerPalettePulse == playerPulse, "The retained visual supplies the actual body pulse and identities.");
        var visual = selected!;
        var art = content.Data.BattleArtwork!;
        var bank = art.Skills!;
        var palettes = bank.PaletteAnimations ?? throw new InvalidDataException("Missing indexed palette data.");
        Check((uint)clipIndex < bank.Clips.Length && palettes.HasClip(clipIndex) &&
              bank.Find(visual.PlayerIdentity, visual.Action, false, visual.Air, visual.Flags,
                  visual.Result, visual.Context, visual.Scene, visual.EnemyIdentity) == clipIndex,
            "The pending event selects the exact marked component clip.");
        var clip = bank.Clips[clipIndex];
        var sourceCounter = original.FrameCounter;
        var unchanged = FixedState(pendingSave, eventIndex);
        var representativePhases = new HashSet<int> { 0, 1, 3, 4, 237, 238, 239, 255 };
        var laterFrame = playerPulse != 0 && clip.Motion.Frames.Length > 589
            ? 589 : Math.Min(43, clip.Motion.Frames.Length - 1);

        for (var phase4F = 0; phase4F < 8; phase4F++)
        for (var phase51 = 0; phase51 < 256; phase51++)
        {
            var expectedContext = visual.Scene == PcSyougekihaContext.Scene
                ? PcSyougekihaContext.WithEntryParity(visual.Context, phase4F & 1) : visual.Context;
            var expectedClip = bank.Find(visual.PlayerIdentity, visual.Action, false, visual.Air, visual.Flags,
                visual.Result, expectedContext, visual.Scene, visual.EnemyIdentity)
                ?? throw new InvalidDataException("The indexed entry phase has no registered cue clip.");
            Check(palettes.HasClip(expectedClip), "Each real entry parity selects a marked indexed clip.");
            var selectedClip = bank.Clips[expectedClip];
            var sampleFrame = Math.Min(laterFrame, selectedClip.Motion.Frames.Length - 1);
            var clone = JsonSerializer.Deserialize<PcSave>(pendingSave)!;
            clone.Ticks = (clone.Ticks & ~7L) | phase4F;
            var counter = (sourceCounter & 0xFF00) | phase51;
            clone.FrameCounterOffset = unchecked((ushort)(counter - clone.Ticks));
            var cloneJson = JsonSerializer.Serialize(clone);
            Check(FixedState(cloneJson, eventIndex) == unchanged, "Only declared elapsed/counter clocks differ in the pending clone.");
            var game = PcSession.Restore(content, cloneJson);
            Check(game.Save() == cloneJson && (game.State.Ticks & 7) == phase4F && game.FrameCounter == counter,
                "The canonical clone preserves source0051's upper byte and both chosen low phases.");
            var beforeBegin = game.Save();
            game.BeginBattlePresentation();
            var movie = game.State.Battle!.Presentation!;
            Check(movie.Event == eventIndex && movie.Frame == 0 && movie.SkillClip == expectedClip &&
                  movie.PalettePhase == phase4F && movie.EffectPalettePhase == phase51 &&
                  game.State.Ticks == clone.Ticks && game.State.FrameCounterOffset == clone.FrameCounterOffset &&
                  FixedState(game.Save(), eventIndex) == unchanged &&
                  game.State.Battle.SkillVisuals![eventIndex].Context == expectedContext,
                "Native Begin captures both entry clocks without changing results, records, cards, resources or RNG.");
            pairs++;

            if (!representativePhases.Contains(phase51)) continue;
            representativeCases++;
            var begun = game.Save();
            foreach (var frame in new[] { 0, sampleFrame }.Distinct())
            {
                var seek = JsonSerializer.Deserialize<PcSave>(begun)!;
                // This is a declared component seek, with no simulated combat
                // inputs or elapsed ticks between the two sampled pictures.
                seek.Battle!.Presentation!.Frame = frame;
                if (frame != 0) componentSeeks++;
                var sample = PcSession.Restore(content, JsonSerializer.Serialize(seek));
                var save = sample.Save();
                var loaded = PcSession.Restore(content, save);
                Check(loaded.Save() == save && loaded.State.Battle!.Presentation is { } saved &&
                      saved.Frame == frame && saved.SkillClip == expectedClip &&
                      saved.PalettePhase == phase4F && saved.EffectPalettePhase == phase51 &&
                      FixedState(save, eventIndex) == unchanged,
                    "Representative saved component pictures retain both captured phases and the fixed resolved battle.");
                savedFrames++;
                var terrain = content.Data.Map(sample.State.Map).TerrainAt(sample.State.X, sample.State.Y);
                var arena = sample.ScriptedBattleBackground ?? art.BackgroundIndex(sample.State.Map, terrain);
                var view = palettes.Frame(expectedClip, phase51, frame, phase4F);
                var expected = PcResolvedSkillRenderer.Render(content, selectedClip, frame,
                    visual.PlayerIdentity, visual.EnemyIdentity, arena, true,
                    playerPulse, visual.EnemyPalettePulse, phase4F, view);
                var pixels = PcBattleRenderer.Render(sample);
                Check(pixels.AsSpan().SequenceEqual(expected) &&
                      PcBattleRenderer.Render(loaded).AsSpan().SequenceEqual(expected) && sample.Save() == save,
                    "Session routing and saved routing equal the directly selected phase-specific native renderer.");
                renderComparisons += 2;
                samples.Add(new { Phase4F = phase4F, Phase51 = phase51, Frame = frame, NativeClip = expectedClip, Context = expectedContext,
                    RgbaSha256 = Convert.ToHexString(SHA256.HashData(pixels)), ComponentSeek = frame != 0 });
            }
            Check(game.Save() == begun && FixedState(beforeBegin, eventIndex) == unchanged,
                "Representative seeks leave the begun clone and pending input intact.");
        }

        Check(pairs == 2048 && representativeCases == 64 && savedFrames == 128 && componentSeeks == 64 &&
              Hash(pendingSave) == originalHash && original.Save() == pendingSave,
            "All distinct clock pairs and representative saves complete while the original pending session remains unchanged.");
        return new { Passed = true, Checks = checks, ClockPairs = pairs, RepresentativeCases = representativeCases,
            SavedComponentFrames = savedFrames, NativeRenderComparisons = renderComparisons,
            DeclaredPresentationSeeks = componentSeeks, LaterSampleFrame = laterFrame,
            PreservedCounterHighByte = sourceCounter & 0xFF00, PendingSaveSha256 = originalHash,
            Samples = samples, DeclaredClockOnlyClones = true, NonclockStateUnchanged = true,
            NewGameplayOutcomes = 0, IndependentSourceFilmsRendered = 0, PcmRenders = 0,
            OriginalCpuExecuted = false, CampaignComplete = false, OwnerScene = visual.Scene, OwnerAction = visual.Action,
            DerivedScene22ParityOnlyNormalized = true };
    }

    private static string FixedState(string save, int eventIndex)
    {
        var root = JsonNode.Parse(save)!.AsObject();
        root.Remove("Ticks");
        root.Remove("FrameCounterOffset");
        if (root["Battle"] is JsonObject battle)
        {
            battle.Remove("Presentation");
            if (battle["SkillVisuals"]?[eventIndex.ToString()] is JsonObject visual &&
                visual["Scene"]?.GetValue<int>() == PcSyougekihaContext.Scene)
                visual["Context"] = PcSyougekihaContext.WithEntryParity(visual["Context"]!.GetValue<int>(), 0);
        }
        return root.ToJsonString();
    }

    private static string Hash(string text) => Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text)));
}
