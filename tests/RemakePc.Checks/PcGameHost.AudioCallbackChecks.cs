using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    internal static object VerifyAudioCallback(PcContent content, string audioPath)
    {
        var checks = 0;
        void Check(bool value, string reason)
        {
            checks++;
            if (!value) throw new InvalidDataException(reason);
        }
        var bank = LoadAudioBank(content, audioPath, deferSamples: true);
        using var host = new PcGameHost(content, string.Empty);
        host.sound = new(bank) { Volume = 1, Realtime = true };
        var control = new PcAudioMixer(bank) { Volume = 1 };
        lock (host.soundGate)
        {
            host.sound.SetMusic("battle");
            host.sound.PlayEffect("menu-open-2");
        }
        control.SetMusic("battle"); control.PlayEffect("menu-open-2");
        Check(Interlocked.CompareExchange(ref audioCallbackHost, host, null) is null,
            "The headless fixture owns its isolated callback target.");
        try
        {
            const int buffers = 20;
            const int framesPerBuffer = 1024;
            var actual = new short[buffers * framesPerBuffer * 2];
            var expected = new short[actual.Length];
            // The main thread performs no Update/Draw/manual stream refill
            // while the callback worker supplies over half a second of PCM.
            var worker = Task.Run(() =>
            {
                for (var i = 0; i < buffers; i++)
                    InvokeCallback(actual.AsSpan(i * framesPerBuffer * 2, framesPerBuffer * 2));
            });
            Check(worker.Wait(TimeSpan.FromSeconds(15)), "Audio filling progresses while the main thread is unavailable.");
            worker.GetAwaiter().GetResult();
            control.Mix(expected);
            Check(actual.AsSpan().SequenceEqual(expected), "Callback chunks are exactly the uninterrupted mixer samples.");
            Check(actual.Any(sample => sample != 0), "The callback produced actual audible music/effect samples.");
            Check(host.sound.MusicPosition == control.MusicPosition && host.sound.EffectVoices == control.EffectVoices,
                "Chunk boundaries preserve music and finite-effect playback positions.");
            Check(Volatile.Read(ref host.audioCallbackError) is null, "Valid PCM produced no callback failure.");

            var buffer = new short[2048];
            var position = host.sound.MusicPosition;
            lock (host.soundGate) host.sound.Paused = true;
            Array.Fill(buffer, (short)123);
            InvokeCallback(buffer);
            Check(buffer.All(sample => sample == 0) && host.sound.MusicPosition == position,
                "Pause fills the entire callback buffer with silence and preserves its position.");
            lock (host.soundGate)
            {
                host.sound.Paused = false;
                host.sound.EffectSpeed = 5;
                host.sound.PlayEffect("menu-open-2");
            }
            control.EffectSpeed = 5; control.PlayEffect("menu-open-2");
            InvokeCallback(buffer);
            var next = new short[buffer.Length];
            control.Mix(next);
            Check(buffer.AsSpan().SequenceEqual(next), "Resume and source effect speed use the same locked mixer state.");

            host.ResetAudio();
            Array.Fill(buffer, (short)123);
            InvokeCallback(buffer);
            Check(buffer.All(sample => sample == 0) && host.sound.Music is null && host.sound.EffectVoices == 0,
                "The existing headless ResetAudio path leaves no stale voices.");
            lock (host.soundGate) host.sound = null;
            Array.Fill(buffer, (short)123);
            InvokeCallback(buffer);
            Check(buffer.All(sample => sample == 0), "A detached mixer clears every output sample.");
            Check(!host.opened && !host.soundDevice && !host.soundLoaded,
                "No window, native audio device or OS input was opened.");
            return new { Passed = true, Checks = checks, Buffers = buffers,
                FramesPerBuffer = framesPerBuffer, ContinuityFrames = buffers * framesPerBuffer,
                MainThreadRefills = 0, MainThreadDraws = 0,
                PcmSha256 = Convert.ToHexString(SHA256.HashData(System.Runtime.InteropServices.MemoryMarshal.AsBytes(actual.AsSpan()))),
                NativeDeviceOpened = false, PhysicalSoundAcceptance = false };
        }
        finally
        {
            Interlocked.CompareExchange(ref audioCallbackHost, null, host);
        }

        static unsafe void InvokeCallback(Span<short> samples)
        {
            fixed (short* pointer = samples)
            {
                delegate* unmanaged[Cdecl]<void*, uint, void> callback = &AudioStreamCallback;
                callback(pointer, (uint)(samples.Length / 2));
            }
        }
    }
}
