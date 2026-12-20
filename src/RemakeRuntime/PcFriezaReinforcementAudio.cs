namespace DbzLotss.RemakeRuntime;

public static class PcFriezaReinforcementAudio
{
    public const string Cue="story-frieza-piccolo-reinforcement";
    public const int MovieSamples=97*PcAudioBank.SampleRate/60;
    public const int ReturnSamples=130*PcAudioBank.SampleRate/60;
    public static void ValidateBank(PcGameData data,PcAudioBank bank)
    {
        if(data.FriezaReinforcementCinematic is null)return;
        if(!bank.Contains(Cue))throw new InvalidDataException("This PC build needs its matching Piccolo reinforcement PCM phrase.");
        var clip=bank.Clip(Cue);
        if(clip.LoopStart is not null||clip.Frames<ReturnSamples||!clip.Samples.Any(s=>s!=0)||clip.Samples.Skip(ReturnSamples*2).Any(s=>s!=0))
            throw new InvalidDataException("Invalid finite Piccolo reinforcement PCM release.");
    }
}

public sealed partial class PcSession
{
    public int? FriezaReinforcementAudioFrame=>State.Story?.Frieza?.Combat is{} combat?combat.ReinforcementFrame is{} full?full is>=26 and<156?full-26:null:combat.Phase switch
    {
        PcFriezaCombatPhase.ReinforcementPlayback=>combat.Timer,
        PcFriezaCombatPhase.ReinforcementReturn=>Data.FriezaReinforcementCinematic!.Frames.Length+combat.Timer,
        _=>null
    }:null;
}
