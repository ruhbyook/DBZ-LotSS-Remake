using System.Security.Cryptography;
using System.Text;
namespace DbzLotss.RemakeRuntime;
public static class PcImageMaskCodec
{
    public const string Entry="images/masks.pcmasks";
    private static readonly byte[] magic="LOTSSPCIM1"u8.ToArray();
    public static byte[] Write(IReadOnlyList<PcImage> images)
    {
        var blobs=new List<byte[]>();var keys=new Dictionary<string,int>(StringComparer.Ordinal);
        int Index(byte[]? bytes)
        {
            if(bytes is null)return -1;var key=Convert.ToHexString(SHA256.HashData(bytes));
            if(keys.TryGetValue(key,out var found)){if(!bytes.SequenceEqual(blobs[found]))throw new InvalidDataException("Native mask hash collision.");return found;}
            var index=blobs.Count;blobs.Add(bytes);keys.Add(key,index);return index;
        }
        var refs=images.Select(i=>(Priority:Index(i.Priority),Columns:Index(i.Columns))).ToArray();
        using var stream=new MemoryStream();using var w=new BinaryWriter(stream,Encoding.UTF8,true);w.Write(magic);w.Write(images.Count);w.Write(blobs.Count);
        foreach(var b in blobs){w.Write(b.Length);w.Write(b);}foreach(var pair in refs){w.Write(pair.Priority);w.Write(pair.Columns);}w.Flush();return stream.ToArray();
    }
    public static List<PcImage> Read(byte[] bytes,PcImageMaskBankAsset asset,IReadOnlyList<PcImage> images)
    {
        if(asset.Entry!=Entry||asset.Images!=images.Count||!string.Equals(asset.Sha256,Convert.ToHexString(SHA256.HashData(bytes)),StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Invalid native mask bank asset.");
        using var stream=new MemoryStream(bytes,false);using var r=new BinaryReader(stream,Encoding.UTF8,true);
        try
        {
            if(!r.ReadBytes(magic.Length).SequenceEqual(magic)||r.ReadInt32()!=images.Count)throw new InvalidDataException("Unknown native image mask bank.");
            int Count(){var n=r.ReadInt32();if(n<0||n>stream.Length-stream.Position)throw new InvalidDataException("Invalid native image mask count.");return n;}
            var blobs=new byte[Count()][];for(var i=0;i<blobs.Length;i++){var n=Count();blobs[i]=r.ReadBytes(n);if(blobs[i].Length!=n)throw new InvalidDataException("Truncated native mask.");}
            var result=new List<PcImage>(images.Count);
            var validatedRanges = new HashSet<(int Index, int Maximum)>();
            foreach(var image in images)
            {
                if(image.Priority is not null||image.Columns is not null||image.Width is <1 or >8192||image.Height is <1 or >8192)throw new InvalidDataException("Native mask image owner differs.");
                byte[]? Mask(int maximum)
                {
                    var index = r.ReadInt32();
                    if (index == -1) return null;
                    if (index < 0 || index >= blobs.Length)
                        throw new InvalidDataException("Invalid native mask reference.");
                    var mask = blobs[index];
                    // Every reference keeps its own shape check. Shared blob
                    // values need one check for each allowed role/range.
                    if (mask.Length != checked(image.Width * image.Height) ||
                        validatedRanges.Add((index, maximum)) &&
                            mask.AsSpan().ContainsAnyExceptInRange((byte)0, (byte)maximum))
                        throw new InvalidDataException("Invalid native image mask shape or values.");
                    return mask;
                }
                result.Add(image with {Priority=Mask(12),Columns=Mask(7)});
            }
            if(stream.Position!=stream.Length)throw new InvalidDataException("Trailing native mask data.");return result;
        }
        catch(EndOfStreamException ex){throw new InvalidDataException("Truncated native image mask bank.",ex);}
    }
}
public sealed record PcImageMaskBankAsset(string Entry,string Sha256,int Images);
