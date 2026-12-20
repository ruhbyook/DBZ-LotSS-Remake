namespace DbzLotss.RemakeRuntime;

public sealed record PcNamekCutawayAudioCursor(string Cue,int Frame);

public static class PcNamekCutawayAudio
{
    // Match the fixed, already-qualified movie's presentation clock. Attack
    // source625 begins at2061; five of its28/29 choices use that clock's
    // parity. Global State.Ticks is not rerun by the image-backed visual owner.
    public const string Prefix="story-namek-cutaway-prefix",Middle="story-namek-cutaway-middle",Final="menu-open-2";
    public const int PrefixTicks=991,MiddleTicks=403,FinalTicks=41;
    public static PcNamekCutawayAudioCursor? Cursor(PcSession game)
    {
        if(!game.Data.NamekCutawayAudio)return null;
        if(game.State.Story?.Cutaway is{} n)return n.Phase switch
        {
            PcNamekCutawayPhase.Attack or PcNamekCutawayPhase.ImpactRequest=>new(Prefix,n.AttackFrame),
            PcNamekCutawayPhase.Impact or PcNamekCutawayPhase.ReturnActionRequest=>new(Prefix,746+n.ImpactFrame),
            PcNamekCutawayPhase.ReturnedAction when n.ReturnFrame<=148=>new(Prefix,843+n.ReturnFrame),
            PcNamekCutawayPhase.ReturnedAction when n.ReturnFrame<=552=>new(Middle,n.ReturnFrame-149),
            PcNamekCutawayPhase.ReturnedAction or PcNamekCutawayPhase.NextCaptionRequest=>new(Final,n.ReturnFrame-553),
            _=>null
        };
        // The final source acknowledgement precedes the actual next-caption
        // request by8 ticks. Preserve its tail through the existing33-tick fade.
        return game.State.Story?.FieldReturn is{Phase:PcNamekFieldReturnPhase.FadeOut} returned?new(Final,8+returned.Timer):null;
    }
    public static bool MusicActive(PcSession game)=>game.Data.NamekCutawayAudio&&game.State.Story?.Cutaway is{Phase:
        PcNamekCutawayPhase.Attack or PcNamekCutawayPhase.ImpactRequest or PcNamekCutawayPhase.Impact or PcNamekCutawayPhase.ReturnActionRequest or PcNamekCutawayPhase.ReturnedAction};
    public static bool MusicOwned(PcSession game)=>game.Data.NamekCutawayAudio&&(
        game.State.Story?.Cutaway is{Phase:PcNamekCutawayPhase.Attack or PcNamekCutawayPhase.ImpactRequest or PcNamekCutawayPhase.Impact or PcNamekCutawayPhase.ReturnActionRequest or PcNamekCutawayPhase.ReturnedAction or PcNamekCutawayPhase.NextCaptionRequest}||
        game.State.Story?.FieldReturn is{Phase:PcNamekFieldReturnPhase.FadeOut or PcNamekFieldReturnPhase.Caption});
    public static void ValidateBank(PcGameData data,PcAudioBank bank)
    {
        if(!data.NamekCutawayAudio)return;
        foreach(var (cue,ticks) in new[]{(Prefix,PrefixTicks),(Middle,MiddleTicks)})
        {
            if(!bank.Contains(cue))throw new InvalidDataException("This PC build needs its matching Vegeta cutaway PCM phrases.");
            var clip=bank.Clip(cue);
            if(clip.LoopStart is not null||clip.Frames!=(long)ticks*PcAudioBank.SampleRate/60||!clip.Samples.Any(s=>s!=0))throw new InvalidDataException("Invalid finite Vegeta cutaway PCM phrase.");
        }
        if(!bank.Contains(Final)||!bank.Contains("music-2-01")||bank.Clip(Final).LoopStart is not null||
            bank.Clip(Final).Samples.Skip(FinalTicks*PcAudioBank.SampleRate/60*2).Any(s=>s!=0))
            throw new InvalidDataException("Incomplete Vegeta cutaway music/final acknowledgement release.");
    }
}

public sealed partial class PcSession
{
    public PcNamekCutawayAudioCursor? CutawayAudio=>PcNamekCutawayAudio.Cursor(this);
}
