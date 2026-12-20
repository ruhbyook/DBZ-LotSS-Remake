using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

internal static class PcNativeFiniteAudioChecks
{
    public static object Run(PcContent content, PcAudioBank bank, string? sourceBasis = null)
    {
        var catalogue = content.Data.NativeFiniteAudio
            ?? throw new InvalidDataException("Missing native finite audio catalogue.");
        catalogue.Validate();
        PcNativeFiniteAudioData.ValidateBank(content.Data, bank);
        var checks = 0;
        var futures = 0;
        var samples = 0;
        void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidDataException(message);
        }
        foreach (var entry in catalogue.Entries)
        {
            Check(catalogue.Find(entry.SourceFrames, entry.Cues)?.Cue == entry.Cue,
                "Exact registered finite phrase remains preferred.");
            if (entry.CueOnlyReuse)
            {
                var match = catalogue.Find(entry.SourceFrames + 1, entry.Cues);
                Check(match is not null && match.Cues.SequenceEqual(entry.Cues),
                    "Identical cue schedule can outlive its original movie by one frame.");
            }
        }
        var entryWithTail = catalogue.Entries.Where(entry => entry.CueOnlyReuse &&
                entry.Cues.Max(cue => cue.Frame) + 1 <= 1800 &&
                entry.NonzeroEnd > (long)(entry.Cues.Max(cue => cue.Frame) + 1) * PcAudioBank.SampleRate / 60 &&
                entry.PcmFrames > (long)(entry.Cues.Max(cue => cue.Frame) + 1) * PcAudioBank.SampleRate / 60 + 2048)
            .OrderBy(entry => entry.PcmFrames).First();
        var selection = PcNativeFiniteAudioData.Select(entryWithTail);
        var movieFrames = entryWithTail.Cues.Max(cue => cue.Frame) + 1;
        var game = PcSession.New(content, skipOpening: true);
        var domain = Domain(game);
        game.State.NativeFiniteAudioReleases = [new() { Audio = selection, MovieFrames = movieFrames, Frame = movieFrames }];
        var save = game.Save();
        var copy = PcSession.Restore(content, save);
        Check(copy.Save() == save, "Finite release save is canonical.");
        var pcm = bank.Clip(selection.Cue);
        var position = checked((int)((long)movieFrames * PcAudioBank.SampleRate / 60));
        foreach (var current in new[] { game, copy })
        {
            var mixer = new PcAudioMixer(bank) { Volume = 1 };
            var playback = new PcBattleAudioPlayback(bank, mixer);
            playback.Synchronize(current);
            var output = new short[128];
            mixer.Mix(output);
            Check(output.AsSpan().SequenceEqual(pcm.Samples.AsSpan(position * 2, output.Length)),
                "Restored finite release seeks to its exact original samples.");
            samples += output.Length / 2;
            var pausedPosition = mixer.EffectPosition(selection.Cue);
            mixer.Paused = true;
            mixer.Mix(output);
            Check(output.All(sample => sample == 0) && mixer.EffectPosition(selection.Cue) == pausedPosition,
                "Pause retains the finite voice position.");
            mixer.Paused = false;
            mixer.EffectSpeed = 4;
            var start = mixer.EffectPosition(selection.Cue)!.Value;
            mixer.Mix(output);
            Check(Enumerable.Range(0, output.Length / 2).All(index =>
                    output[index * 2] == pcm.Samples[(start + index * 4) * 2] &&
                    output[index * 2 + 1] == pcm.Samples[(start + index * 4) * 2 + 1]),
                "TAB uses the existing mixer sample-speed progression.");
            samples += output.Length / 2;
        }
        game.TickMotionAudioRelease();
        copy.TickMotionAudioRelease();
        Check(game.Save() == copy.Save(), "Finite release has an identical public sound-clock future.");
        futures++;
        Check(Domain(game) == domain, "Finite sound clocks preserve all gameplay and resource state.");
        var first = game.State.NativeFiniteAudioReleases![0];
        game.State.NativeFiniteAudioReleases.Add(new()
            { Audio = first.Audio, MovieFrames = first.MovieFrames, Frame = first.Frame + 1 });
        var overlapSave = game.Save();
        copy = PcSession.Restore(content, overlapSave);
        Check(copy.Save() == overlapSave, "Two independent finite tails survive restore.");
        var overlapMixer = new PcAudioMixer(bank) { Volume = 1 };
        new PcBattleAudioPlayback(bank, overlapMixer).Synchronize(copy);
        var combined = new short[64];
        overlapMixer.Mix(combined);
        var starts = copy.State.NativeFiniteAudioReleases!.Select(release =>
            checked((int)((long)release.Frame * PcAudioBank.SampleRate / 60))).ToArray();
        Check(Enumerable.Range(0, combined.Length).All(index => combined[index] ==
                (short)Math.Clamp(pcm.Samples[starts[0] * 2 + index] + pcm.Samples[starts[1] * 2 + index],
                    short.MinValue, short.MaxValue)),
            "Overlapping saved tails mix at their independent source offsets.");
        samples += combined.Length / 2;
        foreach (var mutate in new Action<PcNativeFiniteAudioRelease>[]
        {
            release => release.Frame = release.MovieFrames - 1,
            release => release.Frame = PcNativeFiniteAudioData.EndFrame(release.Audio),
            release => release.Audio = release.Audio with { NonzeroEnd = 0 },
            release => release.Audio = release.Audio with { PcmSha256 = new string('0', 64) }
        })
        {
            var malformed = PcSession.Restore(content, overlapSave);
            mutate(malformed.State.NativeFiniteAudioReleases![0]);
            try { _ = PcSession.Restore(content, malformed.Save()); }
            catch (InvalidDataException) { checks++; continue; }
            throw new InvalidDataException("Malformed finite audio release was accepted.");
        }
        while (game.State.NativeFiniteAudioReleases is not null)
        {
            game.TickMotionAudioRelease();
            copy.TickMotionAudioRelease();
        }
        Check(copy.State.NativeFiniteAudioReleases is null &&
            PcSession.Restore(content, game.Save()).Save() == game.Save(),
            "All finite release owners expire naturally and remain canonical.");
        Check(Domain(game) == domain, "Natural PCM completion leaves gameplay resources unchanged.");
        object[] basis = [];
        if (sourceBasis is not null)
        {
            using var source = JsonDocument.Parse(File.ReadAllBytes(sourceBasis));
            basis = source.RootElement.GetProperty("Cases").EnumerateArray().Select(row =>
            {
                var cues = row.GetProperty("Sounds").Deserialize<PcMotionCue[]>()
                    ?? throw new InvalidDataException("Missing outcome source cues.");
                var frames = row.GetProperty("Frames").GetInt32();
                var match = catalogue.Find(frames, cues);
                return (object)new { Frames = frames, Cues = cues.Length,
                    Exact = bank.Contains(PcBattleAudioPlayback.Key(frames, cues)), Reused = match?.Cue };
            }).ToArray();
        }
        return new
        {
            Passed = true, Checks = checks, SavedFutures = futures, ComparedPcmFrames = samples,
            CataloguePhrases = catalogue.Entries.Length,
            CueOnlyReusable = catalogue.Entries.Count(entry => entry.CueOnlyReuse),
            DurationOnlyProjection = true, NewPcmFrames = 0, SourceOutcomeAvailability = basis,
            ActualGameplayCommands = 0, SourceMoviesRerun = 0, RuntimeSpcCalls = 0
        };
    }

    private static string Domain(PcSession game)
    {
        var node = JsonNode.Parse(game.Save())!.AsObject();
        node.Remove("NativeFiniteAudioReleases");
        return node.ToJsonString();
    }
}
