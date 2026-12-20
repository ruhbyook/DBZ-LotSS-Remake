using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

// Development conversion recovery only; never included in the PC player.
public sealed class PcProjectileEntryJournal
{
    public sealed record Texture(PcImage Image,string File);
    public sealed record NewClip(int Index,string Hash,string File,Dictionary<int,string> Samples);
    public sealed record Row(PcSkillTrack Track,JsonElement Context,Texture[] Textures,NewClip? Clip);
    private readonly string directory,ledger;
    private readonly int minimumScene,maximumScene;
    private readonly List<Texture> pending=[];
    public int Recovered {get;private set;}
    public PcProjectileEntryJournal(string destination,string parent,string reference,string purpose="initial-projectiles-1",int expectedContexts=94080,int minimumScene=9,int maximumScene=9)
    {
        this.minimumScene=minimumScene;this.maximumScene=maximumScene;
        directory=Path.GetFullPath(destination+".resume");ledger=Path.Combine(directory,"rows.jsonl");Directory.CreateDirectory(directory);
        var manifest=Path.Combine(directory,"manifest.json");
        var identity=JsonSerializer.Serialize(new{Version=purpose,Parent=parent,Reference=reference,ExpectedContexts=expectedContexts});
        if(File.Exists(manifest)){if(File.ReadAllText(manifest)!=identity)throw new InvalidDataException("Conversion recovery belongs to different inputs/producer.");}
        else File.WriteAllText(manifest,identity);
    }
    public void Recover(PcGameData data,List<PcSkillClip> clips,List<PcSkillTrack> tracks,List<object> contexts,
        Dictionary<int,Dictionary<int,string>> samples,Dictionary<string,int> keys,HashSet<string> known,Dictionary<string,byte[]> added)
    {
        if(!File.Exists(ledger))return;
        // A newline seals a row only after its clip/textures were flushed. An
        // interrupted final line is discarded; all sealed rows remain intact.
        var bytes=File.ReadAllBytes(ledger);var sealedEnd=Array.LastIndexOf(bytes,(byte)10)+1;
        if(sealedEnd!=bytes.Length){using var f=new FileStream(ledger,FileMode.Open,FileAccess.Write);f.SetLength(sealedEnd);f.Flush(true);}
        foreach(var line in System.Text.Encoding.UTF8.GetString(bytes,0,sealedEnd).Split('\n',StringSplitOptions.RemoveEmptyEntries))
        {
            var row=JsonSerializer.Deserialize<Row>(line)??throw new InvalidDataException("Missing conversion recovery row.");
            foreach(var texture in row.Textures)
            {
                var path=Safe(texture.File);var pixels=File.ReadAllBytes(path);var image=texture.Image;
                if(Convert.ToHexString(SHA256.HashData(pixels))!=image.Sha256||!known.Add(image.Id))throw new InvalidDataException("Recovery texture differs or repeats.");
                data.Images.Add(image);added.Add(image.Id,pixels);
            }
            if(row.Clip is{} clip)
            {
                if(clip.Index!=clips.Count)throw new InvalidDataException("Recovery clip index differs.");
                var raw=File.ReadAllBytes(Safe(clip.File));if(Convert.ToHexString(SHA256.HashData(raw))!=clip.Hash)throw new InvalidDataException("Recovery clip differs.");
                clips.Add(JsonSerializer.Deserialize<PcSkillClip>(raw)??throw new InvalidDataException("Missing recovery clip."));keys.Add(clip.Hash,clip.Index);samples.Add(clip.Index,clip.Samples);
            }
            if(row.Track.Clip<0||row.Track.Clip>=clips.Count||(row.Track.Scene<minimumScene||row.Track.Scene>maximumScene))throw new InvalidDataException("Recovery track differs.");
            tracks.Add(row.Track);contexts.Add(row.Context.Clone());Recovered++;
        }
        Console.WriteLine($"Recovered {Recovered} sealed initial-projectile contexts; no source replay.");
    }
    public void AddTexture(PcImage image,byte[] pixels)
    {
        var file="image-"+image.Id.Split('/')[^1]+".rgba";var path=Safe(file);
        if(File.Exists(path)){if(!File.ReadAllBytes(path).AsSpan().SequenceEqual(pixels))throw new InvalidDataException("Orphan recovery image differs.");}
        else Flush(path,pixels);
        pending.Add(new(image,file));
    }
    public void Commit(PcSkillTrack track,object context,int? clipIndex,PcSkillClip? clip,Dictionary<int,string>? samples)
    {
        NewClip? created=null;
        if(clip is not null)
        {
            var raw=JsonSerializer.SerializeToUtf8Bytes(clip);var hash=Convert.ToHexString(SHA256.HashData(raw));var file="clip-"+hash+".json";var path=Safe(file);
            if(File.Exists(path)){if(!File.ReadAllBytes(path).AsSpan().SequenceEqual(raw))throw new InvalidDataException("Orphan recovery clip differs.");}else Flush(path,raw);
            created=new(clipIndex!.Value,hash,file,samples!);
        }
        var row=new Row(track,JsonSerializer.SerializeToElement(context),pending.ToArray(),created);
        var bytes=System.Text.Encoding.UTF8.GetBytes(JsonSerializer.Serialize(row)+"\n");
        using(var f=new FileStream(ledger,FileMode.Append,FileAccess.Write,FileShare.Read)){f.Write(bytes);f.Flush(true);}pending.Clear();
    }
    private string Safe(string file)
    {
        if(Path.GetFileName(file)!=file)throw new InvalidDataException("Invalid recovery filename.");var path=Path.GetFullPath(Path.Combine(directory,file));
        if(!path.StartsWith(directory+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Recovery path escaped its work directory.");return path;
    }
    private static void Flush(string path,byte[] bytes){using var f=new FileStream(path,FileMode.CreateNew,FileAccess.Write,FileShare.Read);f.Write(bytes);f.Flush(true);}
}
