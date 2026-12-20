using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using DbzLotss.RemakeRuntime;

// Retention checks need the previous skills and artwork, not another running
// game's complete world model and permanent cache of every decoded texture.
internal sealed class PcRetainedContent : IDisposable
{
    private readonly ZipArchive archive;
    private readonly Dictionary<string,PcImage> images;
    internal RetainedDocument Data {get;}
    internal string Identity {get;}
    internal int PixelReads {get;private set;}
    internal int LargestPixelRead {get;private set;}
    internal PcRetainedContent(string path)
    {
        archive=ZipFile.OpenRead(path);
        try
        {
            var entry=archive.GetEntry("game.json")??throw new InvalidDataException("Missing retained data document.");
            using(var input=entry.Open())Identity=Convert.ToHexString(SHA256.HashData(input));
            var options=new JsonSerializerOptions();options.Converters.Add(new UniformSkillFrameReader());
            // Stream the old JSON, including pre-binary-bank files. Unknown
            // world/physical fields are skipped without constructing them.
            using(var input=entry.Open())Data=JsonSerializer.Deserialize<RetainedDocument>(input,options)??throw new InvalidDataException("Missing retained metadata.");
            if(Data.Images.Count==0||Data.BattleArtwork.Skills is null)throw new InvalidDataException("Missing retained artwork/skills.");
            if(Data.ImageMasks is{} masks)Data.Images=PcImageMaskCodec.Read(Read(masks.Entry),masks,Data.Images);
            var skills=Data.BattleArtwork.Skills;
            if(skills.BinaryBank is{} bank)
            {
                if(skills.Clips.Length!=0)throw new InvalidDataException("Duplicate retained skill owners.");
                skills.Clips=PcSkillBankCodec.Read(Read(bank.Entry),bank,Data.Images);
            }
            images=Data.Images.ToDictionary(i=>i.Id,StringComparer.Ordinal);
        }
        catch{archive.Dispose();throw;}
    }
    private byte[] Read(string entry)
    {
        var item=archive.GetEntry(entry)??throw new InvalidDataException("Missing retained asset.");
        var bytes=new byte[checked((int)item.Length)];using var input=item.Open();input.ReadExactly(bytes);return bytes;
    }
    internal byte[] Pixels(string id)
    {
        var image=images[id];var bytes=Read(image.Entry);
        if(bytes.LongLength!=(long)image.Width*image.Height*4||!Convert.ToHexString(SHA256.HashData(bytes)).Equals(image.Sha256,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Retained pixel bytes differ.");
        PixelReads++;LargestPixelRead=Math.Max(LargestPixelRead,bytes.Length);return bytes;
    }
    public void Dispose()=>archive.Dispose();

    internal sealed class RetainedDocument
    {
        public RetainedDocument(){}
        public List<PcImage> Images {get;set;}=[];
        public PcImageMaskBankAsset? ImageMasks {get;set;}
        public RetainedArtwork BattleArtwork {get;set;}=new();
    }
    internal sealed class RetainedArtwork
    {
        public RetainedArtwork(){}
        public PcSkillAnimationData? Skills {get;set;}
    }
    private sealed class UniformSkillFrameReader : JsonConverter<PcVisualFrame>
    {
        private readonly Dictionary<string,string> ids=new(StringComparer.Ordinal);
        public override PcVisualFrame Read(ref Utf8JsonReader reader,Type type,JsonSerializerOptions options)
        {
            using var document=JsonDocument.ParseValue(ref reader);var row=document.RootElement;
            var overlays=row.GetProperty("Overlays").Deserialize<string?[]>()!;var fills=row.GetProperty("Fills").Deserialize<PcBattleBackdrop?[]>()!;
            if(overlays.Length==0||fills.Length==0||overlays.Any(id=>id!=overlays[0])||fills.Any(fill=>fill!=fills[0]))throw new InvalidDataException("Retained skill has distinct palette styles; do not collapse them.");
            var overlay=overlays[0];if(overlay is not null){if(ids.TryGetValue(overlay,out var existing))overlay=existing;else ids.Add(overlay,overlay);}
            return new([overlay],[fills[0]],row.GetProperty("LeftColumns").GetByte(),row.GetProperty("RightColumns").GetByte(),row.GetProperty("LeftGuarded").GetBoolean(),row.GetProperty("RightGuarded").GetBoolean(),row.TryGetProperty("TerrainMask",out var terrain)?terrain.GetInt32():-1);
        }
        public override void Write(Utf8JsonWriter writer,PcVisualFrame value,JsonSerializerOptions options)=>throw new NotSupportedException("Retention reader is read-only.");
    }
}
