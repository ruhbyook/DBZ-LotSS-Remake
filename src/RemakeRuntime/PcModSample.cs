using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json.Serialization;

namespace DbzLotss.RemakeRuntime;

// Only Studio decodes user-selected source formats. Shared projects contain
// one fixed PCM layout, with paths derived from a validated sample digest.
public sealed record PcModSample(string Name, bool Music, string Hash)
{
    [JsonIgnore] public string Id => (Music ? "song-" : "sfx-") + Hash;
    [JsonIgnore] public string File => "audio/" + Hash + ".wav";
    public const int Budget = 120 * 1024 * 1024;
    public const int HeaderSize = 44;
    public static int Seconds(bool music) => music ? 480 : 30;

    public static byte[] Header(int size)
    {
        using var buffer = new MemoryStream(HeaderSize);
        using var writer = new BinaryWriter(buffer);
        writer.Write("RIFF"u8);
        writer.Write(size + 36);
        writer.Write("WAVEfmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)2);
        writer.Write(PcAudioBank.SampleRate);
        writer.Write(PcAudioBank.SampleRate * 4);
        writer.Write((short)4);
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(size);
        return buffer.ToArray();
    }
}

public sealed partial class PcModStoryBook
{
    internal readonly Dictionary<string, PcAudioClip> Imported = [];

    internal void ReadSamples(string root, PcModSample[]? samples, bool load)
    {
        if (samples == null) return;
        long remaining = PcModSample.Budget;
        Span<byte> header = stackalloc byte[PcModSample.HeaderSize];
        foreach (var sample in samples)
        {
            using var input = File.OpenRead(PcModFiles.FileIn(root, sample.File));
            long length = input.Length - header.Length;
            if (length <= 0 || length % 4 != 0 ||
                length > PcModSample.Seconds(sample.Music) * PcAudioBank.SampleRate * 4)
                throw new InvalidDataException("Invalid audio length for " + sample.Name);
            if ((remaining -= input.Length) < 0)
                throw new InvalidDataException("Imported sounds exceed 120 MB. Shorten or remove a track.");
            input.ReadExactly(header);
            if (!header.SequenceEqual(PcModSample.Header((int)length)))
                throw new InvalidDataException("Reimport the WAV for " + sample.Name);
            // Studio can check a project without keeping the soundtrack in memory.
            short[]? pcm = load ? new short[length / 2] : null;
            if (pcm != null) input.ReadExactly(MemoryMarshal.AsBytes(pcm.AsSpan()));
            var digest = pcm == null ? SHA256.HashData(input) : SHA256.HashData(MemoryMarshal.AsBytes(pcm.AsSpan()));
            if (Convert.ToHexString(digest) != sample.Hash)
                throw new InvalidDataException("Audio data changed. Reimport " + sample.Name);
            if (pcm != null)
                Imported.Add(sample.Id, sample.Music ? new(sample.Id, pcm, 0, pcm.Length / 2) : new(sample.Id, pcm));
        }
    }
}
