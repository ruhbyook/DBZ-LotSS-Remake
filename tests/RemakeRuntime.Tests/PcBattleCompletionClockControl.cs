using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

internal static class PcBattleCompletionClockControl
{
    // A declared clock-only expectation for controls that skip the movie.
    // The real presentation branch independently exercises the runtime hook.
    internal static void Apply(PcSession control)
    {
        var before = WithoutResetClock(control.Save());
        var expected = (control.FrameCounter & 0xFFF9) | 2;
        control.State.FrameCounterOffset = unchecked((ushort)(expected - control.State.Ticks));
        if (control.State.Map == 24 && control.State.ChaseField is { } field) field.Counter = (ushort)expected;
        var save = control.Save();
        if (control.FrameCounter != expected || WithoutResetClock(save) != before ||
            PcSession.Restore(control.Content, save).Save() != save)
            throw new InvalidDataException("The skipped-movie control changed beyond the declared completion clock reset.");
    }

    private static string WithoutResetClock(string save)
    {
        var value = JsonNode.Parse(save)!.AsObject();
        value.Remove("FrameCounterOffset");
        if (value["Map"]!.GetValue<int>() == 24 && value["ChaseField"] is JsonObject field) field.Remove("Counter");
        return value.ToJsonString();
    }
}
