using System.Text.Json.Serialization;

namespace DbzLotss.RemakeRuntime;

// Presentation only: TryRun has already applied the escape roll and card costs.
// The pre-run background is necessary even after success retires the battle.
public sealed record PcRunResultDisplay(byte[] Background, int Script);

public sealed partial class PcSave
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcRunResultDisplay? RunResult { get; set; }
}

public sealed partial class PcSession
{
    public void TickRunResultClock()
    {
        if (State.RunResult is null) throw new InvalidOperationException("No Run result is waiting.");
        // The source NMI clocks keep ticking while the completed message waits.
        // Do not reroll escape, alter cards, move the party or check encounters.
        State.Ticks = checked(State.Ticks + 1);
        if (State.Map == 24 && State.ChaseField is { } field) field.Counter = FrameCounter;
    }

    private static void ValidateRunResult(PcSave state)
    {
        if (state.RunResult is not { } result) return;
        if (result.Background is not { Length: PcBattleUiRenderer.Width * PcBattleUiRenderer.Height * 4 } ||
            result.Script is not (13 or 14) || state.Dialogue is not null ||
            result.Script == 13 && (state.Phase != PcPhase.Field || state.Battle is not null) ||
            result.Script == 14 && (state.Phase != PcPhase.Battle || state.Battle is not { RunFailureLatched: true, Presentation: null } battle ||
                battle.EventCursor != battle.Events.Count))
            throw new InvalidDataException("Invalid pending Run result display.");
    }
}
