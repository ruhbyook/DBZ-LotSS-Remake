namespace DbzLotss.RemakeRuntime;

public sealed partial class PcAudioMixer
{
    private int fusionGain = 200;
    internal void SetFusionGain(int gain) => fusionGain = gain;
}

public sealed partial class PcBattleAudioPlayback
{
    private string? fusionBurst;

    private void SynchronizeFusion(PcSession game)
    {
        // Use the film clock so a paused or restored movie keeps its timing.
        var fusion = game.State.Story?.NamekFusion;
        int frame = fusion is { Cadence: 1, Phase: PcNamekFusionPhase.SpecialFusionMovie }
            ? fusion.Timer : -1;
        if (frame < 0 && fusionBurst is null) return;
        mixer.SetFusionGain(frame is >= 302 and < 462 && mixer.Music == "music-2-01"
            ? (462 - frame) * 200 / 160 : 200);

        if (frame is >= 180 and < 286)
        {
            if (fusionBurst is not null) return;
            fusionBurst = bank.Ids.FirstOrDefault(id => id.StartsWith("sfx2-18-v7-", StringComparison.Ordinal));
            if (fusionBurst is not null && mixer.EffectPosition(fusionBurst) is null)
                mixer.PlayEffect(fusionBurst, (frame - 180) * 32000 / 60);
        }
        else if (fusionBurst is not null)
        {
            mixer.StopEffect(fusionBurst);
            fusionBurst = null;
        }
    }
}
