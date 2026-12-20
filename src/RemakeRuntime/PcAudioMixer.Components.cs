namespace DbzLotss.RemakeRuntime;

public sealed partial class PcAudioMixer
{
    private PcNativeEffectAudioPlayer? nativeEffectPlayer;
    private double nativeEffectFraction;
    public long? NativeEffectPosition => nativeEffectPlayer?.Position;

    internal void SetNativeEffectPlan(PcNativeEffectAudioPlan? plan, long initialPosition = 0,
        bool preservePosition = false)
        => SetNativeEffectPlanWithField(plan, initialPosition, preservePosition, false);

    internal void SetNativeEffectPlanWithField(PcNativeEffectAudioPlan? plan, long initialPosition,
        bool preservePosition, bool fieldSound)
    {
        if (plan is not null) SetFieldSound(fieldSound);
        var position = preservePosition && nativeEffectPlayer is { } previous ? previous.Position : initialPosition;
        nativeEffectPlayer = plan is null ? null : new(bank, plan, position, includeMusicRouting: bank.MusicChannels.Count != 0);
        if (Realtime) nativeEffectPlayer?.PrepareBuffer(0, prefetchOnly: true);
        nativeEffectFraction = preservePosition ? nativeEffectFraction : 0;
        SetMusicDispatches(plan, preservePosition);
    }

    private bool MixNativeEffects(ref int left, ref int right, bool music6Returned = false, bool music7Returned = false)
    {
        if (nativeEffectPlayer is not { } player) return false;
        if (player.EndSample is { } end && player.Position >= end)
        {
            nativeEffectPlayer = null;
            return false;
        }
        if (Realtime && player.OwnsMusic6 && music6Channel is not null && music6Samples is null) return false;
        if (Realtime && player.OwnsMusic7 && music7Channel is not null && music7Samples is null) return false;
        if (!player.TryRead(Realtime, out var sampleLeft, out var sampleRight, ControlsEffectRetriggers, music6Returned, music7Returned)) return false;
        if (!TryReadControlledEffects(player.Position, ref sampleLeft, ref sampleRight)) return false;
        left += sampleLeft;
        right += sampleRight;
        nativeEffectFraction += EffectSpeed;
        var advance = (int)nativeEffectFraction;
        nativeEffectFraction -= advance;
        player.Advance(advance);
        return true;
    }
}

public sealed partial class PcBattleAudioPlayback
{
    private PcNativeEffectAudioHistory? nativeEffectHistory;
    private int nativeEffectRunCount;
    private long? nativeEffectActiveStart;

    private void SynchronizeNativeEffectAudio(PcSession game)
    {
        var history = game.ActiveNativeAudioHistory;
        if (ReferenceEquals(history, nativeEffectHistory) && (history?.Runs.Count ?? 0) == nativeEffectRunCount) return;
        var preserve = ReferenceEquals(history, nativeEffectHistory);
        nativeEffectHistory = history;
        nativeEffectRunCount = history?.Runs.Count ?? 0;
        var plan = game.NativeEffectAudioPlan();
        if (history is null || plan is null)
        {
            mixer.SetNativeEffectPlan(null);
            return;
        }
        var available = plan.Segments.All(segment => bank.Contains(segment.Part.Cue) &&
            bank.Checksum(segment.Part.Cue).Equals(segment.Part.PcmSha256, StringComparison.OrdinalIgnoreCase));
        if (!available)
        {
            mixer.SetNativeEffectPlan(null);
            return;
        }
        mixer.SetNativeEffectPlanWithField(plan, PcNativeEffectAudioPlan.SampleAt(history.Frame), preserve, game.FieldAudioActive);
    }

    private void ResetNativeEffectAudio()
    {
        nativeEffectHistory = null;
        nativeEffectRunCount = 0;
        nativeEffectActiveStart = null;
        mixer.SetNativeEffectPlan(null);
    }
}
