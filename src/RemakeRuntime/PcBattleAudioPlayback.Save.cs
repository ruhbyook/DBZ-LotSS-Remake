namespace DbzLotss.RemakeRuntime;

public sealed partial class PcBattleAudioPlayback
{
    public PcAudioPlaybackState CapturePlayback(PcSession game)
    {
        Synchronize(game);
        return mixer.CapturePlayback(value =>
        {
            if (ReferenceEquals(value, owner)) return "active";
            var index = game.State.NativeFiniteAudioReleases?.FindIndex(release => ReferenceEquals(release, value)) ?? -1;
            if (index >= 0) return "release-" + index;
            throw new InvalidDataException("PCM voice has no saved presentation owner.");
        });
    }

    public void RestorePlayback(PcSession game, PcAudioPlaybackState state)
    {
        Synchronize(game);
        mixer.RestorePlayback(state, key =>
        {
            if (key == "active") return owner;
            if (key.StartsWith("release-", StringComparison.Ordinal) &&
                int.TryParse(key.AsSpan(8), out var index) &&
                game.State.NativeFiniteAudioReleases is { } releases && (uint)index < releases.Count)
                return releases[index];
            return null;
        });
    }
}
