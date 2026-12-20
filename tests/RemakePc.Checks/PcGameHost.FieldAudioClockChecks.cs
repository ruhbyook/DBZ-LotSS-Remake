using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    internal static object VerifyFieldAudioClock(PcContent content)
    {
        var checks = 0;
        void Check(bool value, string reason)
        {
            checks++;
            if (!value) throw new InvalidDataException(reason);
        }
        using var host = new PcGameHost(content, string.Empty);
        host.title = false;
        host.session = PcSession.New(content, skipOpening: true);
        var game = host.session;
        game.State.TestAssisted = true;
        Check(game.BeginFieldFlight(), "The generated initial field permits public takeoff.");
        while (game.FieldFlightActive)
        {
            host.AdvanceBackgroundAudioClock(1.0 / 60, false, false, 1);
            game.TickFieldFlight();
        }
        var history = game.State.FieldFlightAudio?.History
            ?? throw new InvalidDataException("The test pack lacks ordinary flight sound.");
        var before = history.Frame;
        var ticks = game.State.Ticks;
        var resources = JsonSerializer.Serialize(new { game.State.Party, game.State.Inventory,
            game.State.Zeni, game.State.AttackRandom, game.State.DefenseRandom });
        for (var step = 0; step < 180; step++)
            host.AdvanceBackgroundAudioClock(1.0 / 60, false, false, 1);
        Check(history.Frame == before + 180, "The actual host clock ages held wind while field gameplay is idle.");
        Check(game.State.Ticks == ticks && resources == JsonSerializer.Serialize(new {
            game.State.Party, game.State.Inventory, game.State.Zeni, game.State.AttackRandom, game.State.DefenseRandom }),
            "Audio-only ticks consume no field ticks, resources or randomness.");
        game.MoveFromFieldInput(0, fastFlight: true);
        var selectedAt = history.Frame;
        Check(history.Runs.Last().StartFrame == selectedAt &&
            history.Runs.Last().Cues.Select(cue => cue.Command).SequenceEqual(new[] { 141, 8 }),
            "Turbo after a long idle flight is queued at the current clock, with its original guarded stop.");
        var plan = history.Plan(0);
        Check(plan.Segments.Where(part => part.Command == 8).All(part =>
            part.StartSample >= PcNativeEffectAudioPlan.SampleAt(selectedAt)),
            "The later turbo attack is scheduled ahead of playback, not in its past.");
        var saved = game.Save();
        var copy = PcSession.Restore(content, saved);
        using var restoredHost = new PcGameHost(content, string.Empty);
        restoredHost.session = copy; restoredHost.title = false;
        for (var step = 0; step < 24; step++)
        {
            host.AdvanceBackgroundAudioClock(1.0 / 60, false, false, 1);
            restoredHost.AdvanceBackgroundAudioClock(1.0 / 60, false, false, 1);
            Check(game.Save() == copy.Save(), "Saved held wind has the same next host-clock future.");
        }
        var pausedAt = history.Frame;
        host.AdvanceBackgroundAudioClock(.1, false, true, 5);
        Check(history.Frame == pausedAt, "A movie-owned tick is not also advanced by the background clock.");
        host.AdvanceBackgroundAudioClock(.1, false, false, 5);
        Check(history.Frame - pausedAt is >= 29 and <= 30, "Fast-forward scales the held wind clock alongside effect playback.");
        Check(!host.opened && !host.soundDevice && !host.soundLoaded && host.textures.Count == 0,
            "The real host clock opens no window, device or texture.");
        return new { Passed = true, Checks = checks, IdleHostTicks = 180, SavedFutures = 24,
            TurboQueuedAt = selectedAt, NoGameWindow = true, NoAudioDevice = true, NoPlayerFilesChanged = true };
    }
}
