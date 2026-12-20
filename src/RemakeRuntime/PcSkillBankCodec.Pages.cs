using System.IO.Compression;
using System.Security.Cryptography;

namespace DbzLotss.RemakeRuntime;

public static partial class PcSkillBankCodec
{
    internal sealed record Page(int[] Lengths, string Checksum, int CommandBytes = 0);
    internal static string PageName(int page) => $"battle/skills/{page}.bin";

    internal static Page[] PackPages(byte[] bytes, PcSkillBankAsset asset, List<PcImage> images, ZipArchive output)
    {
        var sizes = new List<int>();
        // Reuse the same structural parser as the legacy startup path.
        ReadDeferred(bytes, asset, images, sizes);
        var pages = new List<Page>();
        var position = magic.Length + 8;
        int next = 0;
        while (next < sizes.Count)
        {
            int start = next, length = 0;
            while (next < sizes.Count && length < 1024 * 1024) length += sizes[next++];
            var payload = bytes.AsSpan(position, length);
            var lengths = sizes.GetRange(start, next - start).ToArray();
            var instructions = PcSkillCommands.Encode(bytes, position, lengths);
            using var stream = output.CreateEntry(PageName(pages.Count), CompressionLevel.NoCompression).Open();
            stream.Write(instructions);
            pages.Add(new(lengths, Convert.ToHexString(SHA256.HashData(payload)), instructions.Length));
            position += length;
        }
        return pages.ToArray();
    }

    internal static PcSkillClip[] ReadPages(Page[] pages, PcSkillBankAsset asset, List<PcImage> images,
        Func<string, byte[]> read, bool defer)
    {
        if (asset.ClipCount is < 1 or > 100000 || asset.Audio.Length != asset.ClipCount ||
            pages.Sum(p => (long)p.Lengths.Length) != asset.ClipCount)
            throw new InvalidDataException("Invalid skill page directory.");
        var catalogue = images.ToArray();
        var clips = new PcSkillClip[asset.ClipCount];
        int next = 0;
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] Header(int count)
        {
            using var buffer = new MemoryStream();
            using var writer = new BinaryWriter(buffer);
            writer.Write(magic);
            writer.Write(count);
            writer.Write(catalogue.Length);
            return buffer.ToArray();
        }
        hash.AppendData(Header(clips.Length));
        var one = Header(1);
        // Keep only the most recent page for related attacks. Individual
        // decoded clips never retain a reference to their source page.
        var gate = new object();
        string? lastName = null;
        byte[]? lastBytes = null;
        for (int p = 0; p < pages.Length; p++)
        {
            var page = pages[p];
            string name = PageName(p);
            if (page.Lengths.Length == 0 || page.Lengths.Any(length => length < 89) ||
                page.Lengths.Sum(n => (long)n) > 16000000)
                throw new InvalidDataException("Invalid skill page dimensions.");
            byte[] Load()
            {
                lock (gate)
                {
                    if (defer && name == lastName) return lastBytes!;
                    var bytes = read(name);
                    if (page.CommandBytes > 0) bytes = PcSkillCommands.Decode(bytes, page.Lengths);
                    if (bytes.Length != page.Lengths.Sum() || Convert.ToHexString(SHA256.HashData(bytes)) != page.Checksum)
                        throw new InvalidDataException("Invalid skill page: " + name);
                    if (defer) { lastName = name; lastBytes = bytes; }
                    return bytes;
                }
            }
            if (!defer)
            {
                var payload = Load();
                hash.AppendData(payload);
                var packed = new byte[one.Length + payload.Length];
                Header(page.Lengths.Length).CopyTo(packed, 0);
                payload.CopyTo(packed, one.Length);
                var desc = new PcSkillBankAsset(Entry, Convert.ToHexString(SHA256.HashData(packed)),
                    page.Lengths.Length, asset.Audio[next..(next + page.Lengths.Length)]);
                var decoded = Read(packed, desc, catalogue);
                decoded.CopyTo(clips, next);
                next += decoded.Length;
                continue;
            }
            int position = 0;
            foreach (int length in page.Lengths)
            {
                int offset = position;
                position += length;
                var clock = asset.Audio[next];
                if (clock.Frames is < 1 or > 1800) throw new InvalidDataException("Invalid clip frame count.");
                clips[next++] = new PcSkillClip(clock.Frames, () =>
                {
                    var bytes = new byte[one.Length + length];
                    one.CopyTo(bytes, 0);
                    Load().AsSpan(offset, length).CopyTo(bytes.AsSpan(one.Length));
                    var descriptor = new PcSkillBankAsset(Entry, Convert.ToHexString(SHA256.HashData(bytes)), 1, [clock]);
                    return Read(bytes, descriptor, catalogue)[0];
                });
            }
        }
        if (!defer && !Convert.ToHexString(hash.GetHashAndReset()).Equals(asset.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Reconstructed skill bank differs.");
        return clips;
    }
}
