using System.Collections.Concurrent;
using System.Security.Cryptography;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

// Bounded offline work in one converter process. All actor/PPU state is private
// to each Resolve invocation; only immutable ROM resources and keyed pixels are
// shared. The caller seals results in source order, keeping clip indices stable.
public sealed class PcProjectileEntryProjection(OriginalEffectData source,OriginalBattleGraphics graphics):IDisposable
{
    public sealed record Request(int Actor,int Action,bool Enemy,bool Air,int Flags,int Result,int Rank,int Count,int Favorite,int Player,int Opponent,int Context);
    public sealed record Pixel(string Id,byte[] Rgba,int Size,byte[]? Depth);
    public sealed record Projection(Request Request,PcSkillClip Clip);
    private readonly ThreadLocal<Dictionary<string,string?>> layers=new(()=>[]);
    private readonly ConcurrentDictionary<string,Pixel> pixels=new(StringComparer.Ordinal);
    public IEnumerable<Pixel> Pixels=>pixels.Values;
    public Projection[] Resolve(Request[] batch,int workers)
    {
        var results=new Projection[batch.Length];
        Parallel.For(0,batch.Length,new ParallelOptions{MaxDegreeOfParallelism=workers},i=>
        {
            string Texture(byte[] rgba,int size,byte[]? depth)
            {
                using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);hash.AppendData(rgba);if(depth is not null)hash.AppendData(depth);
                var id="battle/projectiles/"+Convert.ToHexString(hash.GetHashAndReset());pixels.TryAdd(id,new(id,rgba,size,depth));return id;
            }
            var q=batch[i];var clip=PcProjectileAnimationReference.Resolve(source,graphics,q.Player,q.Opponent,q.Enemy,q.Air,q.Flags,q.Result,q.Action,q.Count,0,q.Favorite,Texture,sharedLayers:layers.Value!,firstShot:true,firstRank:q.Rank);
            results[i]=new(q,clip);
        });
        return results;
    }
    public void Dispose()=>layers.Dispose();
}
