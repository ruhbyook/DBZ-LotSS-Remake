namespace DbzLotss.RemakeRuntime;

public static class PcSolarFlareAudio
{
    public static void ValidateBank(PcGameData data,PcAudioBank audio)
    {
        if(data.BattleArtwork?.Skills is not{} bank)return;
        foreach(var index in bank.Tracks.Where(t=>t.Action==4).Select(t=>t.Clip).Distinct())
        {
            var motion=bank.Clips[index].Motion;
            if(motion.Cues.Length!=1||motion.Cues[0].Command!=0x18)throw new InvalidDataException("Solar Flare requires its source sound interval.");
            var key=PcBattleAudioPlayback.Key(motion);if(!audio.Contains(key))throw new InvalidDataException("Solar Flare content requires its matching finite sound cue.");
            var clip=audio.Clip(key);
            if(clip.LoopStart is not null||clip.Frames<(long)motion.Frames.Length*PcAudioBank.SampleRate/60||!clip.Samples.Any(s=>s!=0))throw new InvalidDataException("Invalid finite Solar Flare audio or truncated animation interval.");
        }
    }
}
