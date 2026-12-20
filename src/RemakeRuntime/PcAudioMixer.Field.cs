namespace DbzLotss.RemakeRuntime;

public sealed partial class PcAudioMixer
{
    private void SetFieldSound(bool active)
    {
        var cue = Music;
        active &= cue is "music-0-03" or "music-0-07" or "music-0-09" or "music-0-0C";
        battleEcho.SetMusic(cue, active);
        removedMusic6Echo.SetMusic(cue, active);
        removedMusic7Echo.SetMusic(cue, active);
    }
}
