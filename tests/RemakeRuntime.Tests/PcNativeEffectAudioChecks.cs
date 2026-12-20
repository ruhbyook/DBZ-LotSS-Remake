using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

internal static class PcNativeEffectAudioChecks
{
    public static object Run(PcContent content, PcAudioBank bank, string exportReceipt)
    {
        var data = content.Data.NativeEffectAudio ?? throw new InvalidDataException("Missing component catalogue.");
        data.ValidateBank(bank);
        var checks = 0;
        var queuePhrases = 0;
        var comparedFrames = 0;
        var savedFutures = 0;
        void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidDataException(message);
        }
        using (var document = JsonDocument.Parse(File.ReadAllBytes(exportReceipt)))
        {
            foreach (var phrase in document.RootElement.GetProperty("SourceMotionAudio").EnumerateArray())
            {
                var cues = phrase.GetProperty("Cues").Deserialize<PcMotionCue[]>()!;
                var requests = cues.Select(cue => new PcNativeEffectAudioRequest(cue.Frame, cue.Command, 0)).ToArray();
                var plan = PcNativeEffectAudioPlan.Build(data, requests);
                var expected = phrase.GetProperty("PortWrites").EnumerateArray()
                    .Select(write => (Frame: write.GetProperty("Frame").GetInt64(), Command: write.GetProperty("Command").GetInt32())).ToArray();
                Check(plan.Dispatches.Select(write => (write.Frame, write.Command)).SequenceEqual(expected),
                    "Software source queue reproduces retained unmuted port writes.");
                Check(plan.DroppedRequests == phrase.GetProperty("DroppedRequests").GetInt32(),
                    "Software source queue preserves source overflow behavior.");
                queuePhrases++;
            }
        }
        Check(PcNativeEffectAudioPlan.SampleAt(-1) == -534 && PcNativeEffectAudioPlan.SampleAt(1) == 533,
            "Saved schedule offsets share the same floor-based PCM sample grid.");
        var command = data.Commands.First(value => value.Parts.Length != 0 && value.Parts.All(part => part.LoopStart is null));
        var history = new PcNativeEffectAudioHistory
        {
            Runs = [new(0, 1, [new(0, command.Command)], [command], true)]
        };
        history.Validate(data);
        var game = PcSession.New(content, skipOpening: true);
        var domain = Domain(game);
        game.State.NativeEffectAudioHistory = history;
        var saved = game.Save();
        var copy = PcSession.Restore(content, saved);
        Check(copy.Save() == saved, "Component history has a canonical saved round trip.");
        var planForHistory = history.Plan();
        foreach (var position in new[] { 0L, command.Parts.Min(part => (long)part.DelaySamples),
                     Math.Max(0, planForHistory.EndSample!.Value / 2) }.Distinct())
        {
            history.Frame = position * 60 / PcAudioBank.SampleRate;
            copy = PcSession.Restore(content, game.Save());
            var mixer = new PcAudioMixer(bank) { Volume = 1 };
            var playback = new PcBattleAudioPlayback(bank, mixer);
            playback.Synchronize(copy);
            var seek = PcNativeEffectAudioPlan.SampleAt(history.Frame);
            var expected = new PcNativeEffectAudioPlayer(bank, planForHistory, seek);
            var output = new short[64];
            mixer.Mix(output);
            Check(Matches(output, expected, 1), "Restored component player seeks to the saved source sample grid.");
            comparedFrames += output.Length / 2;
            var paused = mixer.NativeEffectPosition;
            mixer.Paused = true;
            mixer.Mix(output);
            Check(output.All(sample => sample == 0) && mixer.NativeEffectPosition == paused,
                "Pause retains the component sample cursor.");
            mixer.Paused = false;
            mixer.EffectSpeed = 4;
            mixer.Mix(output);
            Check(Matches(output, expected, 4), "TAB advances the component cursor through the existing mixer speed.");
            comparedFrames += output.Length / 2;
            copy.TickMotionAudioRelease();
            var future = PcSession.Restore(content, copy.Save());
            Check(future.Save() == copy.Save(), "Aged component history remains canonical.");
            savedFutures++;
        }
        // Source-shaped audio-only fixture. A later exact phrase keeps its own
        // PCM, while its voice reservation cuts the older component stream.
        var routing = new PcNativeEffectAudioHistory
        {
            Frame = 1,
            Runs = [new(0, 1, [new(0, command.Command)], [command], true),
                    new(1, 1, [new(0, command.Command)], [command], false)]
        };
        routing.Validate(data);
        var routed = routing.Plan();
        Check(routed.Segments.All(segment => segment.Owner == 0) && routed.Dispatches.Any(write => !write.EmitParts && write.Command == command.Command),
            "Routing-only exact owners produce no duplicate component PCM.");
        var duplicated = new PcNativeEffectAudioHistory
        {
            Frame = 1,
            Runs = [routing.Runs[0], routing.Runs[1] with { EmitParts = true }]
        }.Plan();
        Check(duplicated.Segments.Any(segment => segment.Owner == 1) &&
            duplicated.Segments.Where(segment => segment.Owner == 0).All(segment => segment.EndSample is not null),
            "A later component schedule interrupts and reuses its declared source voices.");
        foreach (var change in new Action<PcNativeEffectAudioHistory>[]
        {
            value => value.Frame = -1,
            value => value.Runs[0] = value.Runs[0] with { StartFrame = value.Frame + 1 },
            value => value.Runs[0] = value.Runs[0] with { Definitions = [] },
            value => value.Runs[0] = value.Runs[0] with { Definitions = [command with { AcknowledgeFrames = 3 - command.AcknowledgeFrames }] }
        })
        {
            game.State.NativeEffectAudioHistory = JsonSerializer.Deserialize<PcNativeEffectAudioHistory>(JsonSerializer.Serialize(history));
            change(game.State.NativeEffectAudioHistory!);
            try { _ = PcSession.Restore(content, game.Save()); }
            catch (InvalidDataException) { checks++; continue; }
            throw new InvalidDataException("Malformed component history was accepted.");
        }
        game.State.NativeEffectAudioHistory = history;
        while (game.State.NativeEffectAudioHistory is not null) game.TickMotionAudioRelease();
        Check(Domain(game) == domain && PcSession.Restore(content, game.Save()).Save() == game.Save(),
            "Natural component expiry preserves gameplay resources and canonical saves.");
        return new
        {
            Passed = true, Checks = checks, SourceQueuePhrases = queuePhrases,
            PcmSampleFrames = comparedFrames, SavedFutures = savedFutures,
            ConvertedCommands = data.Commands.Length, ConvertedParts = data.Commands.Sum(value => value.Parts.Length),
            AudioOnlyTechnicalFixtures = true, ActualGameplayCommands = 0, SourceMoviesRerun = 0,
            RuntimeSpcCalls = 0, ContinuousDspHistoryIdentityClaimed = false
        };
    }

    private static bool Matches(short[] output, PcNativeEffectAudioPlayer expected, int speed)
    {
        for (var frame = 0; frame < output.Length / 2; frame++)
        {
            expected.Read(out var left, out var right);
            if (output[frame * 2] != (short)Math.Clamp(left, short.MinValue, short.MaxValue) ||
                output[frame * 2 + 1] != (short)Math.Clamp(right, short.MinValue, short.MaxValue)) return false;
            expected.Advance(speed);
        }
        return true;
    }

    private static string Domain(PcSession game)
    {
        var root = JsonNode.Parse(game.Save())!.AsObject();
        root.Remove("NativeEffectAudioHistory");
        return root.ToJsonString();
    }
}
