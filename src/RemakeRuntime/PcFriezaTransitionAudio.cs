namespace DbzLotss.RemakeRuntime;

public sealed partial class PcAudioMixer
{
    // Canonical source41 profile: bank2, score1 for64000 samples, then41.
    // Offline probe13960 repeated all32 steps at64-sample observation bounds.
    // Receipt480F4DB2C94FB93D059B7B7C2C1503161049AA3B9ADECBABF936BF998CF13177.
    // This fixes one native presentation cadence; it does not reproduce
    // arbitrary previous DSP history, queue latency or background save position.
    private static readonly int[] friezaGainTimes=[3648,6080,9152,11712,14656,17152,19712,22656,25088,28416,30464,33920,36096,39872,41856,45312,47808,50816,53248,55936,59264,61824,64832,67648,70656,72832,76608,78592,82048,84032,87168,89664];
    private int friezaGainSample,friezaGainStep;
    private bool friezaGainActive;
    internal void RestartFriezaMusic()
    {
        SetMusic("music-2-01",restart:true);friezaGainActive=true;
    }
    private void ClearFriezaMusicGain(){friezaGainSample=0;friezaGainStep=0;friezaGainActive=false;}
    private int FriezaMusicGain()
    {
        if(!friezaGainActive)return 200;
        while(friezaGainStep<friezaGainTimes.Length&&friezaGainSample>=friezaGainTimes[friezaGainStep])friezaGainStep++;
        // Source17A0 adds0640 into68/69: retain its integer high-byte steps.
        var level=200*friezaGainStep/32;friezaGainSample++;
        if(friezaGainStep==32)friezaGainActive=false;
        return level;
    }
}

public static partial class PcAudioCues
{
    internal static object? FriezaTransitionMusicOwner(PcSave state)=>RestoredFriezaScore(state)?(object?)state.Story!.Frieza!.Combat??state.Story.Frieza:null;
}

public sealed partial class PcBattleAudioPlayback
{
    private object? friezaMusicOwner;
    private void SynchronizeFriezaMusic(PcSession game)
    {
        // The host selects music first. Never start a track while the title,
        // a different cue or a bank-upload scene owns music playback.
        var next=mixer.Music=="music-2-01"?PcAudioCues.FriezaTransitionMusicOwner(game.State):null;
        if(ReferenceEquals(next,friezaMusicOwner))return;
        friezaMusicOwner=next;
        if(next is not null)mixer.RestartFriezaMusic();
    }
}
