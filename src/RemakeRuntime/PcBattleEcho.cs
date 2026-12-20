namespace DbzLotss.RemakeRuntime;

// A stereo delay/filter for converted battle PCM. The score profiles and
// eight filter coefficients were observed in the bank-2 reference audio.
// This processes samples only and owns no instruments or sound program.
internal sealed class PcBattleEcho
{
    private static readonly double[] taps = [12, 12, 7, -2, -16, -37, -65, 88];
    private readonly double[] delayLeft = new double[1024];
    private readonly double[] delayRight = new double[1024];
    private readonly double[] historyLeft = new double[8];
    private readonly double[] historyRight = new double[8];
    private int delay, cursor, historyCursor;
    private double leftGain, rightGain, feedback;
    private string? cue;
    private bool fieldSound;

    internal PcAudioEchoState Capture() => new(cue, delayLeft.ToArray(), delayRight.ToArray(),
        historyLeft.ToArray(), historyRight.ToArray(), cursor, historyCursor) { FieldSound = fieldSound };

    internal static PcAudioEchoState Validate(PcAudioEchoState state)
    {
        if (state is null || state.Left is not { Length: 1024 } || state.Right is not { Length: 1024 } ||
            state.HistoryLeft is not { Length: 8 } || state.HistoryRight is not { Length: 8 } ||
            state.HistoryCursor is < 0 or > 7 || state.Cursor is < 0 or > 1023 ||
            state.Left.Concat(state.Right).Concat(state.HistoryLeft).Concat(state.HistoryRight)
                .Any(value => !double.IsFinite(value) || Math.Abs(value) > 24576))
            throw new InvalidDataException("Invalid saved PCM delay buffer.");
        var profile = new PcBattleEcho(); profile.SetMusic(state.Cue, state.FieldSound);
        if (profile.delay == 0 && state.Cursor != 0 || profile.delay != 0 && state.Cursor >= profile.delay)
            throw new InvalidDataException("Invalid saved PCM delay position.");
        return state;
    }

    internal void Restore(PcAudioEchoState state)
    {
        SetMusic(state.Cue, state.FieldSound);
        state.Left.CopyTo(delayLeft, 0); state.Right.CopyTo(delayRight, 0);
        state.HistoryLeft.CopyTo(historyLeft, 0); state.HistoryRight.CopyTo(historyRight, 0);
        cursor = state.Cursor; historyCursor = state.HistoryCursor;
    }

    public void SetMusic(string? cue, bool fieldSound = false)
    {
        this.cue = cue;
        this.fieldSound = fieldSound;
        if (fieldSound && cue is not ("music-0-03" or "music-0-07" or "music-0-09" or "music-0-0C"))
            throw new InvalidDataException("Field sound requires its matching score.");
        (int Delay, int LeftVolume, int RightVolume, int Feedback) profile = cue switch
        {
            "music-2-01" => (1024, 60, 70, 30),
            "music-2-02" => (1024, 70, 80, 35),
            "music-2-04" or "music-2-05" => (1024, 70, 80, 30),
            "music-2-06" => (1024, 40, 50, 30),
            "music-2-07" => (512, 40, 50, 40),
            "music-2-08" => (1024, 60, 65, 30),
            "music-0-03" when fieldSound => (1024, 50, 60, 50),
            "music-0-07" when fieldSound => (1024, -126, -116, 50),
            "music-0-09" when fieldSound => (1024, 65, 75, 35),
            "music-0-0C" when fieldSound => (1024, 80, 90, 40),
            _ => (0, 0, 0, 0)
        };
        if (delay != profile.Delay) Clear();
        delay = profile.Delay;
        // Converted dry clips already include the source master gain of96/128.
        leftGain = profile.LeftVolume / 96.0;
        rightGain = profile.RightVolume / 96.0;
        feedback = profile.Feedback / 128.0;
    }

    public void Clear()
    {
        Array.Clear(delayLeft);
        Array.Clear(delayRight);
        Array.Clear(historyLeft);
        Array.Clear(historyRight);
        cursor = historyCursor = 0;
    }

    public void Process(int dryLeft, int dryRight, ref int left, ref int right)
    {
        if (delay == 0) return;
        historyLeft[historyCursor] = delayLeft[cursor];
        historyRight[historyCursor] = delayRight[cursor];
        double filteredLeft = 0, filteredRight = 0;
        for (var tap = 0; tap < taps.Length; tap++)
        {
            var at = (historyCursor - tap + 8) & 7;
            filteredLeft += historyLeft[at] * taps[tap];
            filteredRight += historyRight[at] * taps[tap];
        }
        filteredLeft /= 128;
        filteredRight /= 128;
        // Limit feedback in the same master-scaled units as the dry PCM.
        delayLeft[cursor] = Math.Clamp(dryLeft + filteredLeft * feedback, -24576, 24575);
        delayRight[cursor] = Math.Clamp(dryRight + filteredRight * feedback, -24576, 24575);
        left += (int)(filteredLeft * leftGain);
        right += (int)(filteredRight * rightGain);
        cursor = (cursor + 1) % delay;
        historyCursor = (historyCursor + 1) & 7;
    }
}
