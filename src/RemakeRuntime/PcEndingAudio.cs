namespace DbzLotss.RemakeRuntime;

public sealed record PcEndingAudioCursor(string Cue,int Frame);

// Source-counter-owned finite PCM includes the actual83 release. No original
// sound program, music command interpreter or extra player-save state is used.
public static class PcEndingAudio
{
    public const string First="story-ending-first-normal",Optional="story-ending-first-optional",Second="story-ending-second";
    public const int SecondEntry=128,SecondDuration=PcSecondEndingRules.End-SecondEntry;
    public static PcEndingAudioCursor? Cursor(PcEndingState ending)=>ending.Phase switch
    {
        PcEndingPhase.FirstCredits=>new((ending.Mask&128)!=0?Optional:First,ending.Counter),
        PcEndingPhase.SecondCredits=>new(Second,ending.Second!.Counter-SecondEntry),
        PcEndingPhase.EndReveal=>ending.Second is null?new(First,PcEndingRules.NormalEnd+ending.Counter):new(Second,SecondDuration+ending.Counter),
        _=>null
    };
    public static void ValidateBank(PcGameData data,PcAudioBank bank)
    {
        if(!data.EndingAudio)return;
        foreach(var (cue,frames) in new[]{(First,PcEndingRules.NormalEnd+PcEndingRules.RevealTicks),(Optional,PcEndingRules.OptionalEnd),(Second,SecondDuration+PcEndingRules.RevealTicks)})
        {
            if(!bank.Contains(cue))throw new InvalidDataException("This PC build needs its matching ending PCM phrases.");
            var clip=bank.Clip(cue);
            if(clip.LoopStart is not null||clip.Frames!=(long)frames*PcAudioBank.SampleRate/60||!clip.Samples.Any(s=>s!=0))
                throw new InvalidDataException("Invalid finite ending PCM phrase.");
        }
    }
}

public sealed partial class PcSession
{
    public PcEndingAudioCursor? EndingAudio=>Data.EndingAudio&&ActiveEnding is{} ending?PcEndingAudio.Cursor(ending):null;
}
