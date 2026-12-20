using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace DbzLotss.RemakeRuntime;

public sealed record PcAudioClip
{
    private readonly SampleBuffer buffer;

    public PcAudioClip(string Id, short[] Samples, int? LoopStart = null, int? LoopEnd = null)
    {
        this.Id = Id;
        this.LoopStart = LoopStart;
        this.LoopEnd = LoopEnd;
        buffer = new(Samples);
    }

    internal PcAudioClip(string id, int frames, int? loopStart, int? loopEnd, Func<short[]> load)
    {
        Id = id;
        LoopStart = loopStart;
        LoopEnd = loopEnd;
        buffer = new(frames, load);
    }

    public string Id { get; init; }
    public short[] Samples { get => buffer.Get(); init => buffer = new(value); }
    public int? LoopStart { get; init; }
    public int? LoopEnd { get; init; }
    public int Frames => buffer.Frames;
    internal short[]? RequestPlaybackSamples() => buffer.Request();
    internal void PrefetchSamples() => buffer.Prefetch();

    public void Deconstruct(out string Id, out short[] Samples, out int? LoopStart, out int? LoopEnd)
    {
        Id = this.Id;
        Samples = this.Samples;
        LoopStart = this.LoopStart;
        LoopEnd = this.LoopEnd;
    }

    public bool Equals(PcAudioClip? other)
        => other is not null && Id == other.Id && ReferenceEquals(Samples, other.Samples) &&
           LoopStart == other.LoopStart && LoopEnd == other.LoopEnd;

    public override int GetHashCode() => HashCode.Combine(Id, Samples, LoopStart, LoopEnd);

    internal void ValidateReleaseBoundary(int expected, bool validateSamples)
    {
        buffer.ExpectNonzeroEnd(expected);
        if (validateSamples) _ = Samples;
    }

    private sealed class SampleBuffer
    {
        private readonly object gate = new();
        private readonly int frames;
        private Func<short[]>? load;
        private short[]? samples;
        private int? nonzeroEnd;
        private Task<short[]>? pending;

        public SampleBuffer(short[] samples)
        {
            this.samples = samples;
            frames = samples.Length / 2;
        }

        public SampleBuffer(int frames, Func<short[]> load)
        {
            this.frames = frames;
            this.load = load;
        }

        public int Frames => frames;

        public short[] Get()
        {
            var ready = Volatile.Read(ref samples);
            if (ready is not null) return ready;
            lock (gate)
            {
                if (samples is not null) return samples;
                var candidate = load!();
                if (candidate.Length != checked(frames * 2))
                    throw new InvalidDataException("Invalid PCM asset length.");
                CheckRelease(candidate);
                Volatile.Write(ref samples, candidate);
                load = null;
                return candidate;
            }
        }

        public short[]? Request()
        {
            var ready = Volatile.Read(ref samples);
            if (ready is not null) return ready;
            var request = Volatile.Read(ref pending);
            if (request is not null)
                return request.IsCompleted ? request.GetAwaiter().GetResult() : null;

            Prefetch();
            return null;
        }

        public void Prefetch()
        {
            if (Volatile.Read(ref samples) is not null || Volatile.Read(ref pending) is not null) return;

            // File I/O and the sample-buffer lock both belong to the worker.
            var loader = new Task<short[]>(Get);
            if (Interlocked.CompareExchange(ref pending, loader, null) is null)
                loader.Start(TaskScheduler.Default);
        }

        public void ExpectNonzeroEnd(int expected)
        {
            lock (gate)
            {
                if (expected < 0 || expected > frames || nonzeroEnd is { } earlier && earlier != expected)
                    throw new InvalidDataException("Conflicting native finite audio release boundary.");
                nonzeroEnd = expected;
                if (samples is not null) CheckRelease(samples);
            }
        }

        private void CheckRelease(short[] candidate)
        {
            if (nonzeroEnd is not { } expected) return;
            var end = frames;
            while (end > 0 && candidate[(end - 1) * 2] == 0 && candidate[(end - 1) * 2 + 1] == 0)
                end--;
            if (end != expected)
                throw new InvalidDataException("Native finite audio release boundary differs from its PCM.");
        }
    }
}

public sealed partial class PcAudioBank
{
    public const int SampleRate = 32000;
    private readonly Dictionary<string, PcAudioClip> clips = [];
    private readonly Dictionary<string, string> checksums = [];
    private int warmupStarted;

    // A title-screen bank may already be playing while the mod is loading.
    // Publish the completed project separately from the stock warmup dictionary.
    private volatile Dictionary<string, PcAudioClip>? project;
    public void UseProjectAudio(PcModStoryBook? story) => project = story?.Imported;

    public string Checksum(string id) => project?.ContainsKey(id) == true ? id[(id.IndexOf('-')+1)..] :
        checksums.TryGetValue(id, out var value)
        ? value : throw new ArgumentException("Unknown audio cue.", nameof(id));
    public IReadOnlyCollection<string> Ids => clips.Keys;
    public IReadOnlyList<PcMusicChannelData> MusicChannels { get; }
    public bool Contains(string id) => clips.ContainsKey(id) || project?.ContainsKey(id) == true;
    public PcAudioClip Clip(string id) => clips.TryGetValue(id, out var clip) || project?.TryGetValue(id, out clip) == true
        ? clip : throw new ArgumentException("Unknown audio cue.", nameof(id));

    // Silent complete songs/effects are errors. An isolated shared voice may be
    // silent when the score never keys it on; the validated routing metadata
    // distinguishes that case without trusting a cue name or skipping PCM checks.
    /// <returns>True for an unused silent channel; false for audible PCM.</returns>
    public bool ValidateCueAudibility(string id)
    {
        if (Clip(id).Samples.Any(sample => sample != 0)) return false;
        var uses = MusicChannels.Where(channel => channel.Cue == id).ToArray();
        if (uses.Length > 0 && uses.All(channel => channel.Voice is 6 or 7 &&
                channel.Command == 0 && channel.KeyOnSamples.Length == 0) &&
            !MusicChannels.Any(channel => channel.Music == id)) return true;
        throw new InvalidDataException("Audio cue '" + id + "' is unexpectedly silent; it is not an unused shared music channel.");
    }

    public PcAudioBank(string path) : this(path, deferSamples: false) { }

    public PcAudioBank(string path, bool deferSamples)
    {
        var fullPath = Path.GetFullPath(path);
        var phrases = Phrases.Open(fullPath);
        using var zip = phrases is null ? ZipFile.OpenRead(fullPath) : null;
        if (zip is not null && zip.Entries.Select(entry => entry.FullName).Distinct(StringComparer.OrdinalIgnoreCase).Count() != zip.Entries.Count)
            throw new InvalidDataException("Duplicate audio assets.");
        var manifest = zip?.GetEntry("audio.json");
        if (phrases is null && manifest is null) throw new InvalidDataException("Missing audio catalog.");
        if (manifest?.Length > 16L * 1024 * 1024)
            throw new InvalidDataException("Audio catalog is too large.");
        using Stream input = phrases is null ? manifest!.Open() : new MemoryStream(phrases.Manifest, false);
        var data = JsonSerializer.Deserialize<Catalog>(input) ?? throw new InvalidDataException("Missing audio catalog.");
        if (data.Format != "lotss-pc-audio-1" || data.SampleRate != SampleRate || data.Channels != 2 ||
            data.Bits != 16 || data.Clips is null || data.Clips.Length is < 1 or > 65536 ||
            (zip is null ? phrases!.Count != data.Clips.Length : zip.Entries.Count != data.Clips.Length + 1))
            throw new InvalidDataException("Invalid PCM audio catalog.");
        long total = 0;
        var entries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in data.Clips)
        {
            if (item is null || string.IsNullOrEmpty(item.Entry) || string.IsNullOrWhiteSpace(item.Id) ||
                item.Id.Length > 80 || !entries.Add(item.Entry) ||
                !item.Entry.StartsWith("pcm/", StringComparison.Ordinal) || item.Entry.Contains("..") ||
                item.Entry.Contains('\\') || !item.Entry.EndsWith(".pcm", StringComparison.Ordinal) ||
                item.Frames is < 1 or > SampleRate * 600 ||
                (item.LoopStart is null) != (item.LoopEnd is null) ||
                item.LoopStart is { } start && (start < 0 || item.LoopEnd <= start || item.LoopEnd > item.Frames) ||
                item.Sha256 is not { Length: 64 } || !item.Sha256.All(Uri.IsHexDigit))
                throw new InvalidDataException("Invalid PCM clip descriptor.");
            var entry = zip?.GetEntry(item.Entry);
            if ((phrases != null ? !phrases.Matches(item.Id, item.Frames) : entry?.Length != item.Frames * 4L) ||
                (total += item.Frames * 4L) > 2L * 1024 * 1024 * 1024)
                throw new InvalidDataException("Invalid PCM asset length.");
            short[] Load() => phrases == null ? ReadSamples(fullPath, item)
                : phrases.Decode(item.Id, item.Frames, item.Sha256);
            var clip = deferSamples
                ? new PcAudioClip(item.Id, item.Frames, item.LoopStart, item.LoopEnd, Load)
                : new PcAudioClip(item.Id, phrases == null ? ReadSamples(entry!, item) : Load(), item.LoopStart, item.LoopEnd);
            if (!clips.TryAdd(item.Id, clip)) throw new InvalidDataException("Duplicate PCM cue.");
            checksums.Add(item.Id, item.Sha256);
        }
        if (data.MusicChannels is null || data.MusicChannels.Length > 32 ||
            data.MusicChannels.Any(channel => channel is null) ||
            data.MusicChannels.Select(channel => (channel.Music, channel.Voice)).Distinct().Count() != data.MusicChannels.Length)
            throw new InvalidDataException("Invalid shared music channel catalogue.");
        foreach (var channel in data.MusicChannels) channel.Validate(this);
        MusicChannels = Array.AsReadOnly(data.MusicChannels);
    }

    public void WarmRemainingInBackground()
    {
        if (Interlocked.Exchange(ref warmupStarted, 1) != 0) return;
        _ = Task.Run(() =>
        {
            foreach (var clip in clips.Values.OrderBy(clip => clip.Frames))
            {
                try
                {
                    _ = clip.Samples;
                }
                catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
                {
                    // Failed loads remain uncached and retryable. An explicit
                    // Samples request reports its validation/I/O failure to
                    // the normal caller. Background work owns no UI or mixer.
                }
            }
        });
    }

    internal void ValidateReleaseBoundary(string id, int expected, bool validateSamples)
        => Clip(id).ValidateReleaseBoundary(expected, validateSamples);

    private static short[] ReadSamples(string path, Descriptor item)
    {
        // Each materialization owns its archive. Background warming and a
        // requested foreground cue never share ZipArchive's seek position.
        using var zip = ZipFile.OpenRead(path);
        var entry = zip.GetEntry(item.Entry) ?? throw new InvalidDataException("Missing PCM clip.");
        return ReadSamples(entry, item);
    }

    private static short[] ReadSamples(ZipArchiveEntry entry, Descriptor item)
    {
        if (entry.Length != (long)item.Frames * 4)
            throw new InvalidDataException("Invalid PCM asset length.");
        var pcm = new short[item.Frames * 2];
        var raw = MemoryMarshal.AsBytes(pcm.AsSpan());
        using (var stream = entry.Open())
        {
            stream.ReadExactly(raw);
            if (stream.ReadByte() != -1) throw new InvalidDataException("Invalid PCM asset length.");
        }
        if (!Convert.ToHexString(SHA256.HashData(raw)).Equals(item.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("PCM asset checksum failed.");
        if (!BitConverter.IsLittleEndian)
            for (var i = 0; i < pcm.Length; i++) pcm[i] = BinaryPrimitives.ReverseEndianness(pcm[i]);
        return pcm;
    }

    private sealed class Catalog
    {
        public string Format { get; set; } = "";
        public int SampleRate { get; set; }
        public int Channels { get; set; }
        public int Bits { get; set; }
        public Descriptor[] Clips { get; set; } = [];
        public PcMusicChannelData[] MusicChannels { get; set; } = [];
    }

    private sealed class Descriptor
    {
        public string Id { get; set; } = "";
        public string Entry { get; set; } = "";
        public int Frames { get; set; }
        public int? LoopStart { get; set; }
        public int? LoopEnd { get; set; }
        public string Sha256 { get; set; } = "";
    }
}

// Presentation samples have no access to the gameplay RNG, party or campaign save.
public sealed partial class PcAudioMixer(PcAudioBank bank)
{
    private sealed class Voice(PcAudioClip clip)
    {
        public readonly PcAudioClip Clip = clip;
        public short[]? ReadySamples;
        public int Position;
        public double Fraction;
        public int? HoldAt;
        public int? EndAt;
        public object? Owner;
        public bool BattleEcho => Clip.Id.StartsWith("battle-motion-", StringComparison.Ordinal);

        public void PrepareBuffer()
        {
            if (Position < Clip.Frames || Clip.LoopEnd is not null)
                ReadySamples ??= Clip.RequestPlaybackSamples();
        }
    }

    public bool Realtime { get; init; }
    private Voice? music;private readonly List<Voice> effects=[];
    private readonly PcBattleEcho battleEcho = new();
    private float volume=.5f;private double effectSpeed=1;
    public double EffectSpeed {get=>effectSpeed;set{if(!double.IsFinite(value)||value is <.125 or >16)throw new ArgumentOutOfRangeException(nameof(value));effectSpeed=value;}}
    public string? Music=>music?.Clip.Id;
    public int MusicPosition=>music?.Position??0;
    public bool Paused{get;set;}
    public bool Muted{get;set;}
    public float Volume{get=>volume;set{if(!float.IsFinite(value)||value<0||value>1)throw new ArgumentOutOfRangeException(nameof(value));volume=value;}}
    public int EffectVoices=>effects.Count;
    public void SetMusic(string? id,bool restart=false)
    {
        if(!restart&&Music==id)return;
        fusionGain=200;music=id is null?null:new(bank.Clip(id));ClearFriezaMusicGain();
        battleEcho.SetMusic(id);
        if (restart) battleEcho.Clear();
        SetMusicChannel(id);
    }
    public bool PlayEffect(string id)=>PlayEffect(id,0);
    public bool PlayEffect(string id,int position)
    {
        if(position<0)throw new ArgumentOutOfRangeException(nameof(position));
        var clip=bank.Clip(id);if(position>=clip.Frames||effects.Count==8)return false;
        effects.Add(new(clip){Position=position});return true;
    }
    public void StopEffect(string id)=>effects.RemoveAll(v=>v.Clip.Id==id);
    public void StopEffects(){effects.Clear();nativeEffectPlayer=null;}
    public void StopEffectAfter(string id,int frames)
    {
        if(frames<0)throw new ArgumentOutOfRangeException(nameof(frames));
        foreach(var voice in effects.Where(v=>v.Clip.Id==id))voice.EndAt=Math.Min(voice.Clip.Frames,voice.Position+frames);
    }
    public int? EffectPosition(string id)=>effects.LastOrDefault(v=>v.Clip.Id==id)?.Position;
    public void HoldEffectAt(string id,int? position)
    {
        if(position is <0)throw new ArgumentOutOfRangeException(nameof(position));
        foreach(var voice in effects.Where(v=>v.Clip.Id==id))voice.HoldAt=position;
    }
    public void Stop(){fusionGain=200;music=null;effects.Clear();nativeEffectPlayer=null;ClearFriezaMusicGain();battleEcho.SetMusic(null);SetMusicChannel(null);}
    public void Mix(Span<short> output)
    {
        if(output.Length%2!=0)throw new ArgumentException("Complete stereo frames are required.",nameof(output));
        output.Clear();if(Paused || output.IsEmpty)return;
        if (Realtime)
        {
            // Observe newly loaded PCM only at a buffer boundary. A waiting
            // voice keeps its position and the other voices continue playing.
            music?.PrepareBuffer();
            musicChannelSamples ??= musicChannelClip?.RequestPlaybackSamples();
            foreach (var effect in effects) effect.PrepareBuffer();
            nativeEffectPlayer?.PrepareBuffer((long)Math.Ceiling(output.Length / 2 * EffectSpeed));
            PrepareControlledEffects();
            music6Samples ??= music6Clip?.RequestPlaybackSamples();
            music7Samples ??= music7Clip?.RequestPlaybackSamples();
        }
        for(var frame=0;frame<output.Length/2;frame++)
        {
            int left=0,right=0;
            int echoLeft=0,echoRight=0;
            void Read(Voice voice,double speed=1,int gain=200)
            {
                var clip=voice.Clip;
                if(clip.LoopEnd is{} end&&voice.Position>=end)voice.Position=clip.LoopStart!.Value+(voice.Position-end)%(end-clip.LoopStart.Value);
                if(voice.Position>=clip.Frames||voice.EndAt is{} endAt&&voice.Position>=endAt||voice.HoldAt is{} stop&&voice.Position>=stop)return;
                var samples = Realtime ? voice.ReadySamples : clip.Samples;
                if (samples is null) return;
                var sampleLeft = samples[voice.Position * 2] * gain / 200;
                var sampleRight = samples[voice.Position * 2 + 1] * gain / 200;
                left += sampleLeft;
                right += sampleRight;
                if (voice.BattleEcho)
                {
                    echoLeft += sampleLeft;
                    echoRight += sampleRight;
                }

                voice.Fraction += speed;
                var advance = (int)voice.Fraction;
                voice.Fraction -= advance;
                voice.Position += advance;
                if (voice.HoldAt is { } limit && voice.Position > limit)
                {
                    voice.Position = limit;
                    voice.Fraction = 0;
                }
            }
            var music6Position = MusicSamplePosition();
            var musicGain = 200;
            if (music is not null)
            {
                var musicPosition = music6Position;
                musicGain = fusionGain == 200 ? FriezaMusicGain() : fusionGain;
                Read(music, gain: musicGain);
                RemoveClaimedMusic(musicPosition, musicGain, ref left, ref right);
            }
            foreach(var effect in effects)Read(effect,EffectSpeed);
            int componentLeft=0,componentRight=0;
            var ownsMusic6 = nativeEffectPlayer?.OwnsMusic6 == true;
            var hasMusic6Control = nativeEffectPlayer?.ControlsMusic6 == true;
            var ownsMusic7 = nativeEffectPlayer?.OwnsMusic7 == true;
            var hasMusic7Control = nativeEffectPlayer?.ControlsMusic7 == true;
            var componentReady = MixNativeEffects(ref componentLeft,ref componentRight,
                Music6ReturnedAt(music6Position, ownsMusic6, hasMusic6Control),
                Music7ReturnedAt(music6Position, ownsMusic7, hasMusic7Control));
            if (music is not null) RemoveMusic6(music6Position, ownsMusic6 && componentReady,
                hasMusic6Control && componentReady, musicGain, ref left, ref right);
            if (music is not null) RemoveMusic7(music6Position, ownsMusic7 && componentReady,
                hasMusic7Control && componentReady, musicGain, ref left, ref right);
            left += componentLeft;
            right += componentRight;
            battleEcho.Process(echoLeft + componentLeft, echoRight + componentRight, ref left, ref right);
            effects.RemoveAll(v=>v.Clip.LoopEnd is null&&v.Position>=v.Clip.Frames||v.EndAt is{} endAt&&v.Position>=endAt);
            if(!Muted){output[frame*2]=(short)Math.Clamp((int)(left*volume),short.MinValue,short.MaxValue);output[frame*2+1]=(short)Math.Clamp((int)(right*volume),short.MinValue,short.MaxValue);}
        }
    }
}

public static partial class PcAudioCues
{
    public static string? ForPhase(PcPhase phase)=>phase switch
    {PcPhase.Battle=>"music-2-01",PcPhase.Victory=>"music-2-02",PcPhase.Defeat=>"defeat",_=>null};
}
