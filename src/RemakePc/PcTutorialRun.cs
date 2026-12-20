using System.Diagnostics;
using System.Threading;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

// Each full tutorial playtest gets a fresh signal. Closing Studio or editing the
// lesson discards the receiver, so older game windows cannot finish a newer run.
internal sealed class PcTutorialRun(string token)
{
    private const string Key = "LOTSS_TUTORIAL_RUN";
    private const string Prefix = "LotssLesson-";
    internal static EventWaitHandle Prepare(ProcessStartInfo start, string goal)
    {
        var name = Prefix + goal + "-" + Guid.NewGuid().ToString("N");
        start.Environment[Key] = name;
        return new EventWaitHandle(false, EventResetMode.AutoReset, name);
    }

    internal static PcTutorialRun? Read(string? name) =>
        name?.StartsWith(Prefix, StringComparison.Ordinal) == true ? new(name) : null;

    internal static PcTutorialRun? FromLaunch() => Read(Environment.GetEnvironmentVariable(Key));
    internal static PcTutorialRun ForCheck(ProcessStartInfo start) =>
        Read(start.Environment[Key]) ?? throw new InvalidOperationException("No tutorial goal");

    private bool visited, won, paid, returning, finished;
    internal void Observe(PcSession session)
    {
        if (finished) return;
        var state = session.State;
        if (state.ModLocation?.Id == "first-map")
        {
            visited = true;
            if (state.ModEvent is { Id: "sentry", Step: 1 } && token.StartsWith(Prefix+"storm-"))
                won = true;
            if (state.ModEvent is { Id: "keeper", Step: 1 } && session.HasModFlag("safe"))
                won = true;
            if (won && state.ModEvent is { Id: "exit", Step: 0 } && !session.HasModFlag("safe"))
                paid = true;
            return;
        }
        if (state.ModEvent?.Id == "exit" && state.ModLocation == null) returning = true;
        if (!visited || !returning || state.ModLocation != null || state.ModEvent != null ||
            !state.StoryFlags.Contains("mod-event:exit")) return;
        if (token.StartsWith(Prefix+"rescue-") && !(paid && state.StoryFlags.Contains("mod-event:keeper"))) return;
        if (token.StartsWith(Prefix+"storm-") && !(won && state.StoryFlags.Contains("mod-event:sentry"))) return;
        finished = true;
        if (EventWaitHandle.TryOpenExisting(token, out var signal))
            using (signal) signal.Set();
    }
}
