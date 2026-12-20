using System.Text.Json;

namespace DbzLotss.RemakePc;

// Preferences are independent of the game snapshot and executable directory.
// An explicit save profile also isolates its preferences for headless checks.
internal static class PcFastForwardPreferences
{
    private sealed record Preferences(int Speed = 5);
    internal static bool Supported(int speed) => speed is 3 or 5 or 8;
    internal static string PathFor(string? profile) => Path.Combine(
        profile ?? Path.GetDirectoryName(PcPlayerSaveStore.DefaultDirectory)!, "fast-forward.json");

    internal static int Read(string? profile)
    {
        try
        {
            using var file = File.OpenRead(PathFor(profile));
            if (file.Length > 1024) return 5;
            var preferences = JsonSerializer.Deserialize<Preferences>(file);
            return preferences is { } value && Supported(value.Speed) ? value.Speed : 5;
        }
        catch (Exception error) when (PcPlayerSaveStore.Recoverable(error)) { return 5; }
    }

    internal static void Write(string? profile, int speed)
    {
        if (!Supported(speed)) throw new ArgumentOutOfRangeException(nameof(speed));
        var path = PathFor(profile);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                JsonSerializer.Serialize(file, new Preferences(speed));
                file.Flush(flushToDisk: true);
            }
            File.Move(temporary, path, overwrite: true);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }
}

internal sealed partial class PcGameHost
{
    private void SetFastForwardSpeed(int speed)
    {
        if (!PcFastForwardPreferences.Supported(speed)) throw new ArgumentOutOfRangeException(nameof(speed));
        tabSpeed = speed;
        try { PcFastForwardPreferences.Write(saveDirectory, speed); }
        catch (Exception error) when (PcPlayerSaveStore.Recoverable(error))
        { notice = "Speed changed for this session, but the preference could not be saved."; }
    }
}
