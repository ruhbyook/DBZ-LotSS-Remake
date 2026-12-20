namespace DbzLotss.RemakeRuntime;

// Resolved PC pictures and acknowledgement gates, not a machine-state movie.
public sealed class PcNamekGuardCinematicData
{
    public string[] Frames {get;set;}=[];
    public PcNamekReturnPause[] Pauses {get;set;}=[];
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNamekGuardReturnData? Return {get;set;}

    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNamekGuardFilmData? FullFilm {get;set;}

    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNamekGuardEscapeData? Escape {get;set;}

    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNamekRepeatEscapeData? RepeatEscape {get;set;}

    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNamekIslandData? Island {get;set;}

    internal static void Validate(PcGameData data)
    {
        if(data.NamekGuardCinematic is not{} clip)return;
        clip.Island?.Validate();clip.RepeatEscape?.Validate();clip.Escape?.Validate();clip.Return?.Validate();clip.FullFilm?.Validate();
        var images=data.Images.Where(i=>i.Width==256&&i.Height==224).Select(i=>i.Id).ToHashSet();
        if(clip.Frames is not{Length:425}||clip.Frames.Any(id=>id is null||!images.Contains(id))||
            clip.Pauses is null||clip.Pauses.Length==0||clip.Pauses.Any(p=>p is null||p.Frame<0||p.ResumeFrame<=p.Frame||p.ResumeFrame>=clip.Frames.Length)||
            !clip.Pauses.Select(p=>p.Frame).SequenceEqual(clip.Pauses.Select(p=>p.Frame).Distinct().Order())||
            clip.Pauses.Zip(clip.Pauses.Skip(1)).Any(pair=>pair.First.ResumeFrame>pair.Second.Frame))
            throw new InvalidDataException("PC Namek guard cinematic is incomplete.");
    }
}
