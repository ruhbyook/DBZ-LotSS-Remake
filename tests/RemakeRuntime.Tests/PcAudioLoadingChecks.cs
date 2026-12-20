using System.Buffers.Binary;
using System.IO.Compression;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeRuntime.Tests;

public static class PcAudioLoadingChecks
{
    private sealed record FixtureClip(string Id, short[] Samples, int NonzeroEnd,
        int? LoopStart = null, int? LoopEnd = null);

    public static object Run(string outputDirectory)
    {
        if (Directory.Exists(outputDirectory) || File.Exists(outputDirectory))
            throw new IOException("Choose a fresh developer audio-check directory.");
        Directory.CreateDirectory(outputDirectory);
        var checks = 0;
        void Check(bool value, string why)
        {
            checks++;
            if (!value) throw new InvalidOperationException(why);
        }
        void Invalid(Action action, string why)
        {
            try { action(); }
            catch (InvalidDataException) { checks++; return; }
            throw new InvalidOperationException(why);
        }

        const int movieFrames = 1;
        PcMotionCue[] cues = [new(0, 2)];
        var finiteId = PcBattleAudioPlayback.Key(movieFrames, cues);
        FixtureClip[] fixtures =
        [
            new(finiteId, Pcm(4096, 4050), 4050),
            new("loop", Pcm(4096, 4096), 4096, 128, 4096),
            new("warm", Pcm(8192, 8192), 8192)
        ];
        var pack = Path.Combine(outputDirectory, "valid.pcaudio");
        WritePack(pack, fixtures);
        var originalPackHash = FileHash(pack);
        var eager = new PcAudioBank(pack);
        var deferred = new PcAudioBank(pack, deferSamples: true);
        Check(eager.Ids.SequenceEqual(deferred.Ids), "Eager/deferred cue order is unchanged");
        Check(deferred.Ids.All(id => !Materialized(deferred.Clip(id))), "Deferred constructor materializes no samples");
        foreach (var fixture in fixtures)
        {
            var metadata = deferred.Clip(fixture.Id);
            Check(deferred.Contains(fixture.Id) && metadata.Id == fixture.Id &&
                  metadata.Frames == fixture.Samples.Length / 2 && metadata.LoopStart == fixture.LoopStart &&
                  metadata.LoopEnd == fixture.LoopEnd && deferred.Checksum(fixture.Id) == PcmHash(fixture.Samples),
                "Cue metadata and checksum remain available without PCM");
        }
        var data = FiniteData(fixtures[0], movieFrames, cues);
        PcNativeFiniteAudioData.ValidateBank(data, deferred, validateSamples: false);
        Check(deferred.Ids.All(id => !Materialized(deferred.Clip(id))),
            "Finite startup metadata validation registers release bounds without PCM");
        foreach (var fixture in fixtures)
        {
            var first = deferred.Clip(fixture.Id).Samples;
            Check(first.SequenceEqual(eager.Clip(fixture.Id).Samples) && first.SequenceEqual(fixture.Samples),
                "First deferred PCM is exactly the eager/source sample array");
            Check(ReferenceEquals(first, deferred.Clip(fixture.Id).Samples), "Repeated access retains the same mutable sample array");
            Check(deferred.Checksum(fixture.Id) == eager.Checksum(fixture.Id), "Deferred/eager checksums agree");
        }
        PcNativeFiniteAudioData.ValidateBank(data, deferred);
        var retained = deferred.Clip("loop").Samples;
        var before = retained[3];
        retained[3] = 4321;
        Check(deferred.Clip("loop").Samples[3] == 4321, "Existing mutable sample cache semantics remain available");
        retained[3] = before;
        var record = deferred.Clip("loop");
        var clone = record with { Id = "copy" };
        var (_, deconstructed, _, _) = record;
        Check(ReferenceEquals(clone.Samples, retained) && ReferenceEquals(deconstructed, retained),
            "Record clone and positional deconstruction retain the existing sample array");

        var damagedPath = Path.Combine(outputDirectory, "retry.pcaudio");
        WritePack(damagedPath, fixtures, damageFirst: true);
        Invalid(() => _ = new PcAudioBank(damagedPath), "Eager default must reject damaged PCM during construction");
        var retry = new PcAudioBank(damagedPath, deferSamples: true);
        var retryClip = retry.Clip(finiteId);
        Invalid(() => _ = retryClip.Samples, "Deferred PCM checksum must fail at first materialization");
        Check(!Materialized(retryClip), "A failed checksum publishes no sample buffer");
        WritePack(damagedPath, fixtures);
        Check(retryClip.Samples.SequenceEqual(fixtures[0].Samples), "Repairing the isolated input allows retry after failed first load");

        var missingPath = Path.Combine(outputDirectory, "missing.pcaudio");
        WritePack(missingPath, fixtures, omitFirst: true);
        Invalid(() => _ = new PcAudioBank(missingPath, deferSamples: true), "Deferred construction must still reject a missing entry");
        var shortPath = Path.Combine(outputDirectory, "short.pcaudio");
        WritePack(shortPath, fixtures, shortenFirst: true);
        Invalid(() => _ = new PcAudioBank(shortPath, deferSamples: true), "Deferred construction must still reject an entry length mismatch");

        var badRelease = new PcAudioBank(pack, deferSamples: true);
        var badData = FiniteData(fixtures[0], movieFrames, cues, nonzeroEnd: 4051);
        PcNativeFiniteAudioData.ValidateBank(badData, badRelease, validateSamples: false);
        Check(!Materialized(badRelease.Clip(finiteId)), "Release metadata registration does not prepublish PCM");
        Invalid(() => _ = badRelease.Clip(finiteId).Samples, "Wrong finite NonzeroEnd must reject before publishing samples");
        Check(!Materialized(badRelease.Clip(finiteId)), "Release-boundary failure leaves no playable cached buffer");
        Invalid(() => _ = badRelease.Clip(finiteId).Samples, "Repeated access preserves the release-boundary rejection");

        // The private loader wrapper makes overlap deterministic. It changes no
        // production data and executes the original ZIP/SHA loader unchanged.
        var concurrent = new PcAudioBank(pack, deferSamples: true);
        var concurrentClip = concurrent.Clip("warm");
        using var entered = new ManualResetEventSlim();
        using var release = new ManualResetEventSlim();
        using var start = new ManualResetEventSlim();
        var loads = 0;
        GateLoader(concurrentClip, () =>
        {
            Interlocked.Increment(ref loads);
            entered.Set();
            if (!release.Wait(TimeSpan.FromSeconds(30))) throw new TimeoutException("Concurrent sample test did not release its loader.");
        });
        var readers = Enumerable.Range(0, 8).Select(_ => Task.Run(() =>
        {
            start.Wait();
            return concurrentClip.Samples;
        })).ToArray();
        try
        {
            start.Set();
            Check(entered.Wait(TimeSpan.FromSeconds(30)), "Concurrent first access reaches its one real loader");
        }
        finally { release.Set(); }
        Check(Task.WaitAll(readers, TimeSpan.FromSeconds(30)), "Concurrent first sample readers finish");
        Check(loads == 1 && readers.All(task => ReferenceEquals(task.Result, readers[0].Result)),
            "Concurrent first access publishes exactly one retained sample buffer");
        Check(readers[0].Result.SequenceEqual(fixtures[2].Samples), "Concurrent first access retains exact PCM");

        var warming = new PcAudioBank(pack, deferSamples: true);
        _ = warming.Clip("loop").Samples;
        _ = warming.Clip(finiteId).Samples;
        using var warmEntered = new ManualResetEventSlim();
        using var warmRelease = new ManualResetEventSlim();
        var warmLoads = 0;
        GateLoader(warming.Clip("warm"), () =>
        {
            Interlocked.Increment(ref warmLoads);
            warmEntered.Set();
            if (!warmRelease.Wait(TimeSpan.FromSeconds(30))) throw new TimeoutException("Warm overlap test did not release its loader.");
        });
        var mixer = new PcAudioMixer(warming) { Volume = 1 };
        var control = new PcAudioMixer(new PcAudioBank(pack)) { Volume = 1 };
        mixer.SetMusic("loop");
        control.SetMusic("loop");
        Check(mixer.PlayEffect(finiteId) && control.PlayEffect(finiteId), "Both mixers begin the same finite effect");
        var mixedFrames = 0;
        try
        {
            warming.WarmRemainingInBackground();
            warming.WarmRemainingInBackground();
            Check(warmEntered.Wait(TimeSpan.FromSeconds(30)), "Background warm overlaps foreground mixer use");
            for (var chunk = 0; chunk < 8; chunk++)
            {
                var actual = new short[1024];
                var expected = new short[1024];
                mixer.Mix(actual);
                control.Mix(expected);
                Check(actual.SequenceEqual(expected), "Unrelated background loading leaves mixed PCM exact");
                mixedFrames += actual.Length / 2;
            }
            Check(mixer.MusicPosition == control.MusicPosition && mixer.EffectVoices == control.EffectVoices,
                "Warm overlap preserves live loop/effect cursor semantics");
        }
        finally { warmRelease.Set(); }
        Check(SpinWait.SpinUntil(() => Materialized(warming.Clip("warm")), TimeSpan.FromSeconds(30)),
            "Background warm finishes its delayed cue");
        Check(warmLoads == 1 && warming.Clip("warm").Samples.SequenceEqual(fixtures[2].Samples),
            "Background warm starts once and publishes exact PCM");

        var warmRetryPath = Path.Combine(outputDirectory, "warm-retry.pcaudio");
        WritePack(warmRetryPath, fixtures, damageFirst: true);
        var warmRetry = new PcAudioBank(warmRetryPath, deferSamples: true);
        warmRetry.WarmRemainingInBackground();
        Check(SpinWait.SpinUntil(() => Materialized(warmRetry.Clip("warm")), TimeSpan.FromSeconds(30)),
            "An I/O/validation failure does not abort unrelated background warming");
        Check(!Materialized(warmRetry.Clip(finiteId)), "Background checksum failure leaves its cue unpublished");
        Invalid(() => _ = warmRetry.Clip(finiteId).Samples, "Explicit use reports a failed background cue");
        WritePack(warmRetryPath, fixtures);
        Check(warmRetry.Clip(finiteId).Samples.SequenceEqual(fixtures[0].Samples),
            "Explicit use can retry repaired input after failed background warming");
        Check(FileHash(pack) == originalPackHash, "Valid source fixture bytes remain unchanged");

        return new
        {
            Passed = true, Checks = checks, SyntheticClips = fixtures.Length,
            MetadataOnlyMaterializedBuffers = 0, ConcurrentReaders = readers.Length,
            ConcurrentLoads = loads, WarmLoads = warmLoads, MixedStereoFrames = mixedFrames,
            EagerDefaultsChecked = true, RawShaBeforePublishChecked = true,
            FiniteReleaseBeforePublishChecked = true, FailedLoadRetryChecked = true,
            GameWindowOpened = false, AudioDeviceOpened = false,
            ExistingAssetsEdited = false, PlayerFilesChanged = false
        };
    }

    private static PcGameData FiniteData(FixtureClip clip, int movieFrames, PcMotionCue[] cues, int? nonzeroEnd = null)
        => new()
        {
            NativeFiniteAudio = new()
            {
                Entries = [new(clip.Id, movieFrames, cues, clip.Samples.Length / 2,
                    nonzeroEnd ?? clip.NonzeroEnd, PcmHash(clip.Samples), false)]
            }
        };

    private static short[] Pcm(int frames, int nonzeroEnd)
    {
        var samples = new short[frames * 2];
        for (var frame = 0; frame < nonzeroEnd; frame++)
        {
            samples[frame * 2] = (short)(frame * 97 % 30001 - 15000);
            samples[frame * 2 + 1] = (short)-samples[frame * 2];
        }
        samples[(nonzeroEnd - 1) * 2] = 1234;
        return samples;
    }

    private static byte[] Bytes(short[] samples)
    {
        var bytes = new byte[samples.Length * 2];
        for (var i = 0; i < samples.Length; i++)
            BinaryPrimitives.WriteInt16LittleEndian(bytes.AsSpan(i * 2), samples[i]);
        return bytes;
    }

    private static string PcmHash(short[] samples) => Convert.ToHexString(SHA256.HashData(Bytes(samples)));
    private static string FileHash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));

    private static void WritePack(string path, FixtureClip[] clips, bool damageFirst = false,
        bool omitFirst = false, bool shortenFirst = false)
    {
        using var file = new FileStream(path, FileMode.Create, FileAccess.ReadWrite, FileShare.None);
        using var archive = new ZipArchive(file, ZipArchiveMode.Create);
        using (var stream = archive.CreateEntry("audio.json").Open())
            JsonSerializer.Serialize(stream, new
            {
                Format = "lotss-pc-audio-1", SampleRate = 32000, Channels = 2, Bits = 16,
                Clips = clips.Select((clip, index) => new
                {
                    clip.Id, Entry = $"pcm/{index}.pcm", Frames = clip.Samples.Length / 2,
                    clip.LoopStart, clip.LoopEnd, Sha256 = PcmHash(clip.Samples)
                }).ToArray()
            });
        for (var i = 0; i < clips.Length; i++)
        {
            if (i == 0 && omitFirst) continue;
            var bytes = Bytes(clips[i].Samples);
            if (i == 0 && damageFirst) bytes[0] ^= 1;
            if (i == 0 && shortenFirst) Array.Resize(ref bytes, bytes.Length - 2);
            using var stream = archive.CreateEntry($"pcm/{i}.pcm", CompressionLevel.Fastest).Open();
            stream.Write(bytes);
        }
    }

    private static object Buffer(PcAudioClip clip)
        => typeof(PcAudioClip).GetField("buffer", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(clip)!;

    private static bool Materialized(PcAudioClip clip)
    {
        var buffer = Buffer(clip);
        return buffer.GetType().GetField("samples", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(buffer) is short[];
    }

    private static void GateLoader(PcAudioClip clip, Action beforeLoad)
    {
        var buffer = Buffer(clip);
        var field = buffer.GetType().GetField("load", BindingFlags.NonPublic | BindingFlags.Instance)!;
        var original = (Func<short[]>)field.GetValue(buffer)!;
        field.SetValue(buffer, (Func<short[]>)(() =>
        {
            beforeLoad();
            return original();
        }));
    }
}
