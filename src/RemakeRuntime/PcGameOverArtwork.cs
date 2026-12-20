using System.Security.Cryptography;
using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeRuntime;

public sealed record PcGameOverFrame(string Entry,string Sha256);
public sealed record PcGameOverArtwork(PcGameOverFrame[][] LetterFrames,EffectGraphicsResource[] WarningResources)
{
    // Optional successor assets own the source entrance; old packages and old
    // terminal saves retain the preceding settled/warning owner.
    public bool PreludeQualified { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcGameOverPreludeReference? Prelude { get; init; }
    internal static void Validate(PcGameOverArtwork? art)
    {
        if(art is null)return;
        if(art.PreludeQualified!=(art.Prelude is not null)||art.LetterFrames is not{Length:6}||art.LetterFrames.Any(row=>row is not{Length:44}||row.Any(f=>f is null||string.IsNullOrEmpty(f.Entry)||!f.Entry.StartsWith("gameover/v1/",StringComparison.Ordinal)||f.Sha256 is not{Length:64}||f.Sha256.Any(c=>!Uri.IsHexDigit(c))))||art.WarningResources is not{Length:>0}||art.LetterFrames.SelectMany(r=>r).Select(f=>f.Entry).Distinct(StringComparer.OrdinalIgnoreCase).Count()!=264)
            throw new InvalidDataException("Invalid original GameOver artwork.");
        for(var selector=0;selector<6;selector++)for(var frame=0;frame<44;frame++)
            if(art.LetterFrames[selector][frame].Entry!=$"gameover/v1/{selector}/{frame:D2}.rgba")
                throw new InvalidDataException("Invalid original GameOver frame identity.");
        if(art.Prelude is{} p&&(p.Entry!="gameover/entrance/v1/artwork.json"||p.Length is<1 or>4000000||p.Sha256 is not{Length:64}||p.Sha256.Any(c=>!Uri.IsHexDigit(c))))
            throw new InvalidDataException("Invalid native GameOver entrance manifest.");
        _=new EffectGraphicsData(art.WarningResources);
    }
}
public sealed partial class PcContent
{
    private PcGameOverFrame? gameOverFrame;
    private byte[]? gameOverPixels;
    public byte[] GameOverPixels(int selector,int frame)
    {
        var art=Data.GameOver??throw new InvalidOperationException("Original GameOver artwork is unavailable.");
        if((uint)selector>=6||(uint)frame>=44)throw new ArgumentOutOfRangeException(nameof(frame));
        var entry=art.LetterFrames[selector][frame];
        if(entry==gameOverFrame)return gameOverPixels!;
        var pixels=Read(entry.Entry);
        if(pixels.Length!=256*224*4||Convert.ToHexString(SHA256.HashData(pixels))!=entry.Sha256)
            throw new InvalidDataException("Original GameOver artwork payload differs from its manifest.");
        gameOverFrame=entry;return gameOverPixels=pixels;
    }
}
