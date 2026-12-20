namespace DbzLotss.RemakeRuntime;

public sealed record PcTransformationTrack(int From,int To,int Player,int Clip);
public sealed class PcTransformationData
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcFinalFormFilmData? FinalFormFilm
    {
        get => deferredFinalFormFilm?.Value ?? storedFinalFormFilm;
        set { deferredFinalFormFilm = null; storedFinalFormFilm = value; }
    }
    private PcFinalFormFilmData? storedFinalFormFilm;
    internal Lazy<PcFinalFormFilmData>? deferredFinalFormFilm;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcDendeBlastFilmData? DendeBlast
    {
        get => deferredDendeBlast?.Value ?? storedDendeBlast;
        set { deferredDendeBlast = null; storedDendeBlast = value; }
    }
    private PcDendeBlastFilmData? storedDendeBlast;
    internal Lazy<PcDendeBlastFilmData>? deferredDendeBlast;
    public int[] Players {get;set;}=[];
    public PcTransformationTrack[] Tracks {get;set;}=[];
    public static void Validate(PcGameData data, bool lazyFilms = false)
    {
        if(data.Transformations is not{} scenes){if(data.Format is "lotss-pc-content-56" or "lotss-pc-content-57" or "lotss-pc-content-58")throw new InvalidDataException("Missing native transformation scenes.");return;}
        if (!lazyFilms) { scenes.FinalFormFilm?.Validate();scenes.DendeBlast?.Validate(); }
        var forms=scenes.Tracks?.Any(t=>t is not null&&t.From==30)==true?new[]{30,53,55}:new[]{53,55};
        if(data.BattleArtwork?.Skills is not{} bank||scenes.Tracks is null||scenes.Tracks.Any(t=>t is null)||scenes.Players is null||scenes.Players.Length is <1 or >105||scenes.Players.Distinct().Count()!=scenes.Players.Length||scenes.Players.Any(p=>p is <0 or >104)||scenes.Tracks.Length!=forms.Length*scenes.Players.Length||!scenes.Tracks.Select(t=>(t.From,t.To,t.Player)).Order().SequenceEqual((from form in forms from player in scenes.Players select(form,form==30?31:form==53?54:56,player)).Order())||scenes.Tracks.Any(t=>t.Clip<0||t.Clip>=bank.Clips.Length))throw new InvalidDataException("Invalid native transformation tracks.");
        foreach (var index in scenes.Tracks.Select(track => track.Clip).Distinct())
        {
            var clip = bank.Clips[index];
            if (clip.FrameCount is < 1 or > 1800)
                throw new InvalidDataException("Invalid resolved transformation layers.");
            if (bank.DeferredClipValidation) clip.ValidateOnMaterialization(ValidateClip);
            else ValidateClip(clip);
        }
    }

    private static void ValidateClip(PcSkillClip clip)
    {
        var frames = clip.Motion.Frames.Length;
        if (frames is < 1 or > 1800 || clip.Effects.Length != frames || clip.Visuals.Frames.Length != frames ||
            clip.Visuals.Frames.Any(frame => frame.LeftColumns != 0 || frame.RightColumns != 0 ||
                frame.Overlays.Length != 1 || frame.Fills.Length != 1))
            throw new InvalidDataException("Invalid resolved transformation layers.");
    }
}
