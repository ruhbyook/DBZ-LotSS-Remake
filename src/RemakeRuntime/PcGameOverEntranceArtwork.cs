using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
namespace DbzLotss.RemakeRuntime;
public sealed record PcGameOverPreludeReference(string Entry,string Sha256,int Length);
public sealed record PcGameOverPiece(int X,int Y,int Size,byte[] Rgba);
public sealed record PcGameOverSprite(PcGameOverPiece[] Pieces);
public sealed record PcGameOverActorArtwork(int Identity,PcGameOverSprite Pose2,PcGameOverSprite Pose9);
public sealed record PcGameOverPortraitArtwork(byte[] Texture,byte[] Palette,byte[] Objects);
public sealed record PcGameOverEntranceArtwork(PcGameOverActorArtwork[] Actors,PcGameOverSprite[] Early,
    PcGameOverSprite[] Radial,byte[] Sine,PcGameOverPortraitArtwork[] Portraits,byte[][] LetterTextures)
{
    public void Validate()
    {
        int[] ids=[15,75,53,54,55,56];
        if(Actors is not{Length:6}||Portraits is not{Length:6}||Early is not{Length:16}||Radial is not{Length:12}||Sine is not{Length:128}||LetterTextures is not{Length:6}||LetterTextures.Any(t=>t is not{Length:65536})||
            Actors.Where((a,i)=>a is null||a.Identity!=ids[i]).Any()||Portraits.Any(p=>p is null||p.Texture is not{Length:65536}||p.Palette is not{Length:512}||p.Objects is not{Length:229376}||p.Objects.Where((v,i)=>i%4==3&&v is not(0 or 255)).Any()))
            throw new InvalidDataException("Invalid native GameOver entrance artwork.");
        foreach(var sprite in Early.Concat(Radial).Concat(Actors.SelectMany(a=>new[]{a.Pose2,a.Pose9})))
            if(sprite?.Pieces is not{Length:>0 and <=128}||sprite.Pieces.Any(p=>p is null||p.X is <-128 or >127||p.Y is <-128 or >127||p.Size is not(8 or 16)||p.Rgba is null||p.Rgba.Length!=p.Size*p.Size*4||p.Rgba.Where((v,i)=>i%4==3&&v is not(0 or 255)).Any()))
                throw new InvalidDataException("Invalid native GameOver sprite pieces.");
    }
}
public sealed partial class PcContent
{
    private PcGameOverEntranceArtwork? gameOverEntrance;
    public PcGameOverEntranceArtwork GameOverEntranceArtwork()
    {
        if(gameOverEntrance is not null)return gameOverEntrance;
        var entry=Data.GameOver?.Prelude??throw new InvalidOperationException("Native GameOver entrance assets are unavailable.");
        var bytes=Read(entry.Entry);
        if(bytes.Length!=entry.Length||Convert.ToHexString(SHA256.HashData(bytes))!=entry.Sha256)
            throw new InvalidDataException("Native GameOver entrance payload differs from its manifest.");
        var data=JsonSerializer.Deserialize<PcGameOverEntranceArtwork>(bytes)??throw new InvalidDataException("Missing native GameOver entrance data.");
        data.Validate();return gameOverEntrance=data;
    }
}
