namespace DbzLotss.RemakeRuntime;

public sealed class PcLateGokuData
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcGokuReturnData? Return
    {
        get => deferredReturn?.Value ?? storedReturn;
        set { deferredReturn = null; storedReturn = value; }
    }
    private PcGokuReturnData? storedReturn;
    internal Lazy<PcGokuReturnData>? deferredReturn;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcLateGokuFieldArtwork? FieldArtwork {get;set;}
    public string[] Frames { get; set; }=[];
    public string AudioCue { get; set; }="";
    public static void Validate(PcGameData data, bool lazyFilms = false)
    {
        if(data.LateGoku is not{} movie){if(data.Format is "lotss-pc-content-57" or "lotss-pc-content-58")throw new InvalidDataException("Missing late Goku movie.");return;}
        if (!lazyFilms) { movie.Return?.Validate(); }movie.FieldArtwork?.Validate(data);
        var images=data.Images.ToDictionary(i=>i.Id,StringComparer.Ordinal);
        if(movie.Frames is not{Length:915}||movie.AudioCue!="story-late-goku-arrival"||movie.Frames.Any(id=>id is null||!images.TryGetValue(id,out var image)||image.Width!=256||image.Height!=239))throw new InvalidDataException("Invalid finite late Goku movie.");
    }
}
public sealed partial class PcSession
{
    public bool LateGokuMovieActive=>State.Story?.ThirdFrieza is{Phase:PcThirdFriezaPhase.ArrivalPlayback};
    private void TickLateGokuMovie()
    {
        if(NativeGokuReturnActive){TickGokuReturn();return;}
        var n=State.Story!.ThirdFrieza!;
        if(!LateGokuMovieActive||n.ArrivalFrame is null)throw new InvalidOperationException("No late Goku movie is playing.");
        State.Ticks=checked(State.Ticks+1);
        if(n.ArrivalFrame+1==Data.LateGoku!.Frames.Length)FinishThirdFriezaArrival();else n.ArrivalFrame++;
    }
}
public static class PcLateGokuRenderer
{
    public static byte[] Render(PcSession session)
    {
        if(!session.LateGokuMovieActive)throw new InvalidOperationException("No late Goku movie to render.");
        if(session.NativeGokuReturnActive)return session.RenderGokuReturn();
        return session.Content.Pixels(session.Data.LateGoku!.Frames[session.State.Story!.ThirdFrieza!.ArrivalFrame!.Value]).ToArray();
    }
    public static byte[] Caption(){var result=new byte[256*239*4];for(var i=3;i<result.Length;i+=4)result[i]=255;return result;}
}
