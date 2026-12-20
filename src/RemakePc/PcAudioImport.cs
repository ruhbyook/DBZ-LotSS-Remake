using System.Security.Cryptography;
using DbzLotss.RemakeRuntime;
using Raylib_cs;

namespace DbzLotss.RemakePc;

internal sealed record PcAudioImport(PcModSample Sample, byte[] WaveBytes)
{
    internal static unsafe PcAudioImport Decode(string path, bool music)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        if (ext is not (".mp3" or ".ogg" or ".wav"))
            throw new InvalidDataException("Choose WAV, MP3 or Ogg Vorbis audio.");
        using var source = File.OpenRead(path);
        if (source.Length is < 16 or > 64 * 1024 * 1024)
            throw new InvalidDataException("Choose an audio file up to 64 MB.");
        byte[] bytes = new byte[source.Length];
        source.ReadExactly(bytes);
        var type = System.Text.Encoding.ASCII.GetBytes(ext + "\0");
        fixed (byte* suffix = type, data = bytes)
        {
            // Decode in memory so non-ASCII Windows paths also work. Neither
            // conversion nor game verification requires a playback device.
            var wave = Raylib.LoadWaveFromMemory((sbyte*)suffix, data, bytes.Length);
            try
            {
                if (!Raylib.IsWaveValid(wave) || wave.Channels is < 1 or > 2 || wave.SampleRate is < 8000 or > 192000)
                    throw new InvalidDataException("Couldn't read this sound. Try a mono or stereo WAV file.");
                int limit = PcModSample.Seconds(music);
                if (wave.FrameCount > limit * wave.SampleRate)
                    throw new InvalidDataException($"Choose a clip up to {limit} seconds long.");
                Raylib.WaveFormat(&wave, PcAudioBank.SampleRate, 16, 2);
                if (!Raylib.IsWaveValid(wave) || wave.Channels != 2 || wave.SampleRate != PcAudioBank.SampleRate ||
                    wave.SampleSize != 16 || wave.FrameCount > limit * PcAudioBank.SampleRate)
                    throw new InvalidDataException("Audio conversion failed. Try a 32 kHz stereo WAV.");
                var pcm = new ReadOnlySpan<byte>(wave.Data, checked((int)wave.FrameCount * 4));
                if (!pcm.ContainsAnyExcept((byte)0)) throw new InvalidDataException("This clip contains only silence.");
                var name = Path.GetFileNameWithoutExtension(path).Trim();
                if (name.Length == 0) name = "Imported audio";
                var sample = new PcModSample(name[..Math.Min(80, name.Length)], music, Convert.ToHexString(SHA256.HashData(pcm)));
                var output = new byte[pcm.Length + PcModSample.HeaderSize];
                PcModSample.Header(pcm.Length).CopyTo(output, 0);
                pcm.CopyTo(output.AsSpan(PcModSample.HeaderSize));
                return new(sample, output);
            }
            finally { if (wave.Data != null) Raylib.UnloadWave(wave); }
        }
    }

    internal void Store(string root)
    {
        Directory.CreateDirectory(Path.Combine(root, "audio"));
        PcModFiles.FileIn(root, "audio");
        var path = Path.Combine(root, Sample.File);
        if (File.Exists(path))
        {
            using var existing = File.OpenRead(PcModFiles.FileIn(root, Sample.File));
            if (existing.Length != WaveBytes.Length ||
                !SHA256.HashData(existing).AsSpan().SequenceEqual(SHA256.HashData(WaveBytes)))
                throw new InvalidDataException("Another file already occupies " + Sample.File);
            return;
        }
        var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllBytes(temp, WaveBytes);
            File.Move(temp, path);
        }
        finally { File.Delete(temp); }
    }
}
