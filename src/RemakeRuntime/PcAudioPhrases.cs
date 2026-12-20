using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace DbzLotss.RemakeRuntime;

// Compact audio keeps the original cue metadata and loop points. Each cue
// is a sequence of shared 2048-frame phrases, including exact silent gaps.
public sealed partial class PcAudioBank
{
    private sealed class Phrases
    {
        private const int Frames = 2048;
        private const int Bytes = Frames * 4;
        private const int Magic = 0x32414350; // PCA2
        private readonly Dictionary<string,int[]> tracks = new();
        private readonly long[] offsets;
        private readonly string path;
        public readonly byte[] Manifest;

        public static Phrases? Open(string path)
        {
            using var input = new BinaryReader(File.OpenRead(path));
            return input.ReadInt32() == Magic ? new(path, input) : null;
        }

        private Phrases(string path, BinaryReader reader)
        {
            this.path = path;
            var stream = reader.BaseStream;
            var index = reader.ReadInt64();
            if (index < 12 || index >= stream.Length || stream.Length-index > 32*1024*1024)
                throw new InvalidDataException("Invalid audio phrase directory.");
            stream.Position = index;
            int Count(int max)
            {
                var value = reader.ReadInt32();
                return value > 0 && value <= max ? value : throw new InvalidDataException("Invalid audio count.");
            }
            Manifest = reader.ReadBytes(Count(16*1024*1024));
            offsets = new long[Count(400000) + 1];
            for (int i = 0; i < offsets.Length - 1; i++) offsets[i] = reader.ReadInt64();
            offsets[^1] = index;
            if (offsets[0] != 12) throw new InvalidDataException("Invalid first phrase.");
            for (int i = 1; i < offsets.Length; i++)
                if (offsets[i]-offsets[i-1] is < 1 or > Bytes+256)
                    throw new InvalidDataException("Bad audio phrase offset.");
            var clips = Count(65536);
            for (int i = 0; i < clips; i++)
            {
                var id = reader.ReadString();
                var order = new int[Count((SampleRate*600+Frames-1)/Frames)];
                for (int j = 0; j < order.Length; j++)
                {
                    order[j] = reader.ReadInt32();
                    if ((uint)order[j] >= offsets.Length-1) throw new InvalidDataException("Missing audio phrase.");
                }
                if (!tracks.TryAdd(id, order)) throw new InvalidDataException("Duplicate audio track.");
            }
            if (stream.Position != stream.Length) throw new InvalidDataException("Trailing audio directory bytes.");
        }

        public int Count => tracks.Count;
        public bool Matches(string id,int frames) => tracks.TryGetValue(id,out var order) &&
            order.Length == (frames+Frames-1)/Frames;

        public short[] Decode(string id, int frames, string checksum)
        {
            var samples = new short[frames*2];
            using var file = File.OpenRead(path);
            Span<byte> packed = stackalloc byte[Bytes+256];
            Span<byte> planar = stackalloc byte[Bytes];
            var at = 0;
            foreach (var block in tracks[id])
            {
                var data = packed[..checked((int)(offsets[block+1]-offsets[block]))];
                if (file.Position != offsets[block]) file.Position = offsets[block];
                file.ReadExactly(data);
                if (!BrotliDecoder.TryDecompress(data,planar,out var n) || n != Bytes)
                    throw new InvalidDataException("Corrupt audio phrase.");
                int left = 0, side = 0;
                for (int i=0; i<Frames && at<samples.Length; i++)
                {
                    left += planar[i] | (planar[i+Frames]<<8);
                    side += planar[i+Frames*2] | (planar[i+Frames*3]<<8);
                    samples[at++] = unchecked((short)left);
                    samples[at++] = unchecked((short)(left+side));
                }
            }
            if (!Convert.ToHexString(SHA256.HashData(MemoryMarshal.AsBytes(samples.AsSpan()))).Equals(checksum,StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("PCM asset checksum failed: " + id);
            return samples;
        }

        private static byte[] Encode(byte[] raw)
        {
            var delta = new byte[Bytes];
            var stereo = MemoryMarshal.Cast<byte,short>(raw);
            int left = 0, side = 0;
            for (int i = 0; i < Frames; i++)
            {
                var next = stereo[2*i];
                var difference = stereo[2*i+1]-next;
                delta[i]=(byte)(next-left);
                delta[i+Frames]=(byte)((next-left)>>8);
                delta[i+Frames*2]=(byte)(difference-side);
                delta[i+Frames*3]=(byte)((difference-side)>>8);
                left = next;
                side = difference;
            }
            var packed = new byte[Bytes+256];
            if (!BrotliEncoder.TryCompress(delta,packed,out int length,quality:4,window:14))
                throw new InvalidDataException("Could not encode audio phrase.");
            return packed[..length];
        }

        public static void Pack(string source, string destination)
        {
            using var zip = ZipFile.OpenRead(source);
            using var metadata = zip.GetEntry("audio.json")!.Open();
            using var buffer = new MemoryStream();
            metadata.CopyTo(buffer);
            var manifest = buffer.ToArray();
            var catalog = JsonSerializer.Deserialize<Catalog>(manifest)!;
            var seen = new Dictionary<string,int>();
            var offsets = new List<long>();
            var tracks = new List<int[]>();
            using var output = new BinaryWriter(new FileStream(destination,FileMode.CreateNew),Encoding.UTF8);
            output.Write(Magic);
            output.Write(0L);
            foreach (var item in catalog.Clips)
            {
                using var input = zip.GetEntry(item.Entry)!.Open();
                var order = new int[(item.Frames+Frames-1)/Frames];
                var blocks = new List<byte[]>();
                for (int i = 0; i < order.Length; i++)
                {
                    var block = new byte[Bytes];
                    input.ReadExactly(block.AsSpan(0, Math.Min(Bytes, item.Frames*4 - i*Bytes)));
                    var key = Convert.ToHexString(SHA256.HashData(block));
                    if (!seen.TryGetValue(key,out var index))
                    {
                        index = seen.Count;
                        seen.Add(key,index);
                        blocks.Add(block);
                    }
                    order[i] = index;
                }
                if (input.ReadByte()!=-1) throw new InvalidDataException("Unexpected track length.");
                tracks.Add(order);
                var encoded = blocks.ToArray();
                Parallel.For(0,encoded.Length,new ParallelOptions { MaxDegreeOfParallelism = 8 }, i => encoded[i] = Encode(encoded[i]));
                foreach (var block in encoded)
                {
                    offsets.Add(output.BaseStream.Position);
                    output.Write(block);
                }
            }
            var indexStart = output.BaseStream.Position;
            output.Write(manifest.Length);
            output.Write(manifest);
            output.Write(offsets.Count);
            foreach (var offset in offsets) output.Write(offset);
            output.Write(tracks.Count);
            for (int i=0; i<tracks.Count; i++)
            {
                output.Write(catalog.Clips[i].Id);
                output.Write(tracks[i].Length);
                foreach (var block in tracks[i]) output.Write(block);
            }
            output.BaseStream.Position=4;
            output.Write(indexStart);
        }
    }

    public static void PackPhrases(string source, string destination)
    {
        Phrases.Pack(source,destination);
        // Full lossless acceptance belongs at publish time, never in the mixer.
        var bank = new PcAudioBank(destination, deferSamples:true);
        foreach (var id in bank.Ids) bank.ValidateCueAudibility(id);
    }
}
