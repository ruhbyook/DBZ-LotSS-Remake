using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Threading;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    private readonly object soundGate = new();
    private static PcGameHost? audioCallbackHost;
    private Exception? audioCallbackError;

    private void SynchronizeBattleAudio()
    {
        lock (soundGate) battleSound?.Synchronize(session);
    }

    // This static unmanaged entry remains alive until the native stream has
    // been stopped and detached. The audio thread reads only mixer-owned data.
    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvCdecl)])]
    private static unsafe void AudioStreamCallback(void* buffer, uint frames)
    {
        var output = new Span<short>(buffer, checked((int)frames * 2));
        var host = Volatile.Read(ref audioCallbackHost);
        if (host is null) output.Clear();
        else host.FillAudioOutput(output);
    }

    private void FillAudioOutput(Span<short> output)
    {
        lock (soundGate)
        {
            if (sound is null || Volatile.Read(ref audioCallbackError) is not null)
            {
                output.Clear();
                return;
            }
            try { sound.Mix(output); }
            catch (Exception error) when (error is IOException or InvalidDataException or
                UnauthorizedAccessException or InvalidOperationException or ArgumentException or OverflowException)
            {
                // Unavailable deferred samples are reported on the main thread.
                // No managed I/O/validation failure crosses the native callback.
                Interlocked.CompareExchange(ref audioCallbackError, error, null);
                output.Clear();
            }
        }
    }
}
