namespace DbzLotss.RemakeRuntime;

// Source scene1A owns program0. Its fixed motion phrase and real page inputs
// become ordinary PCM; the saved movie frame supplies the playback cursor.
public static class PcNamekGuardAudio
{
    public const string MusicCue="music-0-0B";
    public const string TransformationCue="story-namek-guard-transform";
    public const string ConfirmationCue="menu-open";
    public static void ValidateBank(PcGameData data,PcAudioBank bank)
    {
        if(data.NamekGuardCinematic is null)return;
        if(!bank.Contains(MusicCue)||bank.Clip(MusicCue).LoopStart is null||
            !bank.Contains(TransformationCue)||bank.Clip(TransformationCue).LoopStart is not null||
            !bank.Contains(ConfirmationCue))throw new InvalidDataException("This PC build needs its matching Namek guard PCM assets.");
    }
    internal static int Clock(PcNamekGuardCinematicData data,int frame)=>frame-data.Pauses.Where(p=>p.ResumeFrame<=frame).Sum(p=>p.ResumeFrame-p.Frame-1);
}
public sealed record PcNamekGuardAudioPlayback(int Clock,int? TransformationFrame,int Confirmations,int? LastConfirmationAge,bool MusicStopped);

public sealed partial class PcSession
{
    public PcNamekGuardAudioPlayback? GuardCinematicAudio
    {
        get
        {
            if(!GuardCinematicActive)return null;
            var data=Data.NamekGuardCinematic!;var frame=State.Story!.Guards!.CinematicFrame!.Value;
            if(State.Story!.Guards!.FullMovie)
            {
                var full=data.FullFilm!;var accepted=full.Pauses.Where(p=>p.ResumeFrame<=frame).ToArray();
                var elapsed=accepted.Length==0?(int?)null:frame-full.Pauses[0].ResumeFrame;
                var since=accepted.Length==0?(int?)null:frame-accepted[^1].ResumeFrame;
                return new(frame,elapsed,accepted.Length,since,frame==full.Frames.Length-1);
            }
            var clock=PcNamekGuardAudio.Clock(data,frame);var confirmed=data.Pauses.Where(p=>p.ResumeFrame<=frame).ToArray();
            var transform=confirmed.Length==0?(int?)null:clock-PcNamekGuardAudio.Clock(data,data.Pauses[0].ResumeFrame);
            var age=confirmed.Length==0?(int?)null:clock-PcNamekGuardAudio.Clock(data,confirmed[^1].ResumeFrame);
            // Source04:997C writes music command83 on the final owner frame.
            // The next fresh battle uploads program2 and selects its own score.
            return new(clock,transform,confirmed.Length,age,frame==data.Frames.Length-1);
        }
    }
}
