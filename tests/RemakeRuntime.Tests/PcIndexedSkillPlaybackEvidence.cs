using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal sealed class PcIndexedSkillPlaybackEvidence
{
    private readonly JsonElement[] cases;
    private readonly Action<bool, string> check;
    internal string ContentPath { get; }

    internal PcIndexedSkillPlaybackEvidence(PcContent content, JsonElement configuration, Action<bool, string> check)
    {
        this.check = check;
        var indexed = configuration.GetProperty("IndexedPalette");
        var contentPin = indexed.GetProperty("Content");
        ContentPath = contentPin.GetProperty("Path").GetString()!;
        string contentSha;
        using (var stream = File.OpenRead(ContentPath)) contentSha = Convert.ToHexString(SHA256.HashData(stream));
        check(contentSha.Equals(contentPin.GetProperty("Sha256").GetString(), StringComparison.OrdinalIgnoreCase),
            "The indexed content archive retains its exact SHA256.");
        using (var archive = System.IO.Compression.ZipFile.OpenRead(ContentPath))
        using (var game = archive.GetEntry("game.json")!.Open())
            check(Convert.ToHexString(SHA256.HashData(game)) == content.Identity, "The loaded indexed content is exactly pinned.");
        using var manifest = JsonDocument.Parse(Pin(indexed.GetProperty("PaletteManifest")));
        check(manifest.RootElement.GetProperty("Passed").GetBoolean(), "The indexed palette publication is qualified.");
        var publishedSha = manifest.RootElement.GetProperty("ContentSha256").GetString()!;
        if (!publishedSha.Equals(contentSha, StringComparison.OrdinalIgnoreCase))
        {
            using var storageDocument = JsonDocument.Parse(Pin(indexed.GetProperty("StorageManifest")));
            var storage = storageDocument.RootElement;
            check(storage.GetProperty("Passed").GetBoolean() && storage.GetProperty("DecodedMetadataExact").GetBoolean() &&
                  storage.GetProperty("ParentSha256").GetString()!.Equals(publishedSha, StringComparison.OrdinalIgnoreCase) &&
                  storage.GetProperty("ContentSha256").GetString()!.Equals(contentSha, StringComparison.OrdinalIgnoreCase),
                "The pinned storage-only pack retains the exact qualified palette metadata and loaded archive.");
        }
        cases = indexed.GetProperty("Cases").EnumerateArray().Select(item => item.Clone()).ToArray();
        check(cases.Length != 0, "Corrected effect-entry source cases are explicitly pinned.");
    }

    internal JsonElement SourceCase(int actor, int action, int hits, int rank, int modifier,
        int phase4F, int phase51, string packetSha)
    {
        var selected = cases.Single(item => item.GetProperty("Actor").GetInt32() == actor &&
            item.GetProperty("Action").GetInt32() == action && item.GetProperty("Phase4F").GetInt32() == phase4F &&
            item.GetProperty("Phase51").GetInt32() == phase51);
        var sourceBytes = Pin(selected.GetProperty("SourceProof"));
        using var sourceDocument = JsonDocument.Parse(sourceBytes);
        var source = sourceDocument.RootElement;
        using var nativeDocument = JsonDocument.Parse(Pin(selected.GetProperty("NativeProof")));
        var native = nativeDocument.RootElement;
        check(source.GetProperty("Passed").GetBoolean() && source.GetProperty("EffectEntryAfterHeader").GetBoolean() &&
              source.GetProperty("SourceRecipe").GetString() == "ordinary-selected-phase2-after-header-1" &&
              source.GetProperty("NativeContextSha256").GetString()!.Equals(packetSha, StringComparison.OrdinalIgnoreCase) &&
              !source.GetProperty("OriginalCpuExecuted").GetBoolean() && source.GetProperty("NativeLibraryCalls").GetInt32() == 0,
            "The corrected source proof retains the exact public cast and effect-entry recipe.");
        check(native.GetProperty("Passed").GetBoolean() &&
              native.GetProperty("NativeContextSha256").GetString()!.Equals(packetSha, StringComparison.OrdinalIgnoreCase) &&
              native.GetProperty("SourceProofSha256").GetString()!.Equals(Hash(sourceBytes), StringComparison.OrdinalIgnoreCase),
            "The native binding proof belongs to the exact corrected source report.");
        var row = source.GetProperty("Cases")[selected.GetProperty("SourceCaseIndex").GetInt32()];
        var actualHits = row.TryGetProperty("RawHits", out var rawHits) ? rawHits.GetInt32() : row.GetProperty("Hits").GetInt32();
        var frames = row.GetProperty("FrameHashes").GetArrayLength();
        check(row.GetProperty("Actor").GetInt32() == actor && row.GetProperty("Action").GetInt32() == action &&
              actualHits == hits && row.GetProperty("Rank").GetInt32() == rank && row.GetProperty("Modifier").GetInt32() == modifier &&
              (row.GetProperty("SourceClock4F").GetInt32() & 7) == phase4F &&
              (row.GetProperty("SourceClock51").GetInt32() & 255) == phase51 &&
              row.GetProperty("Frames").GetInt32() == frames &&
              native.GetProperty("StrictNativeSourceFrames").GetInt32() >= frames,
            "The pinned corrected case covers this actual result and both captured entry phases.");
        return row.Clone();
    }

    internal static void VerifyPicture(PcSession session, JsonElement sourceCase, int frame, Action<bool, string> check)
    {
        var save = session.Save();
        var presentation = session.State.Battle!.Presentation!;
        var clipIndex = presentation.SkillClip!.Value;
        var bank = session.Data.BattleArtwork!.Skills!;
        var view = bank.PaletteAnimations!.Frame(clipIndex, presentation.EffectPalettePhase!.Value,
            frame, presentation.PalettePhase!.Value);
        var expected = Direct(session, frame, view);
        var pixels = PcBattleRenderer.Render(session);
        var loaded = PcSession.Restore(session.Content, save);
        check(Hash(pixels) == sourceCase.GetProperty("FrameHashes")[frame].GetString() &&
              pixels.AsSpan().SequenceEqual(expected) && loaded.Save() == save &&
              PcBattleRenderer.Render(loaded).AsSpan().SequenceEqual(expected) && session.Save() == save,
            "The public and restored picture equal corrected source and the exact indexed motion, body and palette view.");
    }

    internal static byte[] Direct(PcSession session, int frame, PcSkillPaletteView? view)
    {
        var movie = session.State.Battle!.Presentation!;
        var visual = session.State.Battle.SkillVisuals![movie.Event];
        var terrain = session.Data.Map(session.State.Map).TerrainAt(session.State.X, session.State.Y);
        var arena = session.ScriptedBattleBackground ?? session.Data.BattleArtwork!.BackgroundIndex(session.State.Map, terrain);
        return PcResolvedSkillRenderer.Render(session.Content, session.Data.BattleArtwork!.Skills!.Clips[movie.SkillClip!.Value],
            frame, visual.PlayerIdentity, visual.EnemyIdentity, arena, true,
            visual.PlayerPalettePulse, visual.EnemyPalettePulse, movie.PalettePhase ?? 0, view);
    }

    internal static void VerifyLegacy(PcSession session, int frame, Action<bool, string> check)
    {
        var original = session.Save();
        var state = JsonSerializer.Deserialize<PcSave>(original)!;
        var visual = state.Battle!.SkillVisuals![state.Battle.Presentation!.Event];
        state.Battle.Presentation.EffectPalettePhase = null;
        if ((visual.PlayerPalettePulse | visual.EnemyPalettePulse) == 0) state.Battle.Presentation.PalettePhase = null;
        var legacy = PcSession.Restore(session.Content, JsonSerializer.Serialize(state));
        var saved = legacy.Save();
        var movie = legacy.State.Battle!.Presentation!;
        var terrain = legacy.Data.Map(legacy.State.Map).TerrainAt(legacy.State.X, legacy.State.Y);
        var arena = legacy.ScriptedBattleBackground ?? legacy.Data.BattleArtwork!.BackgroundIndex(legacy.State.Map, terrain);
        var expected = PcResolvedSkillRenderer.Render(legacy.Content, legacy.Data.BattleArtwork!.Skills!.Clips[movie.SkillClip!.Value],
            frame, visual.PlayerIdentity, visual.EnemyIdentity, arena, true,
            visual.PlayerPalettePulse, visual.EnemyPalettePulse, movie.PalettePhase ?? 0);
        check(movie.EffectPalettePhase is null && PcSession.Restore(legacy.Content, saved).Save() == saved &&
              PcBattleRenderer.Render(legacy).AsSpan().SequenceEqual(expected) && session.Save() == original,
            "An older null effect-phase save retains the original ten-argument renderer and canonical body-pulse policy.");
    }

    internal static void VerifyCapturedPhases(PcSession session, Action<bool, string> check)
    {
        var movie = session.State.Battle!.Presentation!;
        var phase4F = movie.PalettePhase;
        var phase51 = movie.EffectPalettePhase;
        check(phase4F == (int)(session.State.Ticks & 7) && phase51 == (session.FrameCounter & 255),
            "Native Begin captures independent source004F geometry/body and source0051 effect-palette phases.");
        var before = session.Save();
        var shifted = PcSession.Restore(session.Content, before);
        var pixels = PcBattleRenderer.Render(shifted);
        shifted.TickBattleClock();
        var after = shifted.Save();
        check(shifted.State.Battle!.Presentation!.PalettePhase == phase4F &&
              shifted.State.Battle.Presentation.EffectPalettePhase == phase51 &&
              PcBattleRenderer.Render(shifted).AsSpan().SequenceEqual(pixels) &&
              PcSession.Restore(shifted.Content, after).Save() == after && session.Save() == before,
            "Later live clock changes preserve both active phases and the saved picture.");
    }

    private byte[] Pin(JsonElement pin)
    {
        var bytes = File.ReadAllBytes(pin.GetProperty("Path").GetString()!);
        check(Hash(bytes).Equals(pin.GetProperty("Sha256").GetString(), StringComparison.OrdinalIgnoreCase),
            "The corrected indexed evidence input retains its exact SHA256.");
        return bytes;
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
}
