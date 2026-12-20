namespace DbzLotss.RemakeRuntime;

// Finite source29/class2 pictures. All original resource/camera work is offline.
public sealed class PcTimedFriezaCinematicData
{
    public string[] Frames { get; set; }=[];
    // Optional corrected display pixels; the old image catalogue remains stable
    // for the independently qualified animation/palette banks and older packs.
    public byte[][]? CompleteFrames { get; set; }
    public static void Validate(PcGameData data)
    {
        if(data.TimedFriezaCinematic is not{} movie)return;
        var images=data.Images.ToDictionary(i=>i.Id);
        if(movie.Frames is null||movie.Frames.Length!=PcTimedFriezaCinematic.FrameCount||
            movie.Frames.Any(id=>id is null||!images.TryGetValue(id,out var image)||image.Width!=256||image.Height!=224))
            throw new InvalidDataException("Invalid timed Frieza introduction media.");
        if(movie.CompleteFrames is{} full&&(full.Length!=PcTimedFriezaCinematic.FrameCount||
            full.Any(p=>p is not{Length:256*239*4}||Enumerable.Range(0,256*239).Any(i=>p[i*4+3]!=255))))
            throw new InvalidDataException("Invalid complete timed Frieza pictures.");
    }
}

public static class PcTimedFriezaCinematic
{
    public const int FrameCount=86;
    public static byte[] Render(PcContent content,int frame)
    {
        var movie=content.Data.TimedFriezaCinematic??throw new InvalidOperationException("Timed Frieza introduction media is unavailable.");
        if((uint)frame>=movie.Frames.Length)throw new ArgumentOutOfRangeException(nameof(frame));
        return (movie.CompleteFrames?[frame]??content.Pixels(movie.Frames[frame])).ToArray();
    }
}
