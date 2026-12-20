using System;
using System.IO;
using System.Security;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

// Stable per-user location, independent of the executable/build directory.
// Tests supply an isolated directory; constructing a store never writes files.
internal sealed class PcPlayerSaveStore
{
    internal const int SlotCount = 5;

    // Keep the original paths for slot 1, including its recovery file.
    internal PcPlayerSaveStore Slot(int number) => number switch
    {
        1 => this,
        >= 2 and <= SlotCount => new(Path.Combine(DirectoryPath, $"slot-{number}")),
        _ => throw new ArgumentOutOfRangeException(nameof(number))
    };

#if LOTSS_MCP
    internal static string DefaultDirectory => Path.Combine(Environment.CurrentDirectory, "saves");
#else
    internal static string DefaultDirectory => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DBZ-LotSS-Remake", "saves");
#endif
    internal string DirectoryPath { get; }
    internal string LatestPath => Path.Combine(DirectoryPath, "latest.pcsave.json");
    internal string PreviousPath => Path.Combine(DirectoryPath, "previous.pcsave.json");
    internal bool HasSave => File.Exists(LatestPath) || File.Exists(PreviousPath);
    internal PcPlayerSaveStore(string directory) => DirectoryPath = Path.GetFullPath(directory);

    // A mod profile lives below the same user's campaign profile. Resolve
    // this from the active store so isolated playtests stay isolated too.
    internal PcPlayerSaveStore? CampaignFor(string modId)
    {
        var folder = new DirectoryInfo(DirectoryPath);
        if (!string.Equals(folder.Name, modId, StringComparison.OrdinalIgnoreCase) ||
            folder.Parent is not { Name: "mods", Parent: { } campaign }) return null;
        return new PcPlayerSaveStore(campaign.FullName);
    }

    internal static bool Recoverable(Exception error) => error is IOException or InvalidDataException or UnauthorizedAccessException or
        JsonException or ArgumentException or InvalidOperationException or NotSupportedException or SecurityException;

    internal void Write(PcSession game, PcAudioPlaybackState? playback, PcBattlePlanningDraft? planning = null)
    {
        Directory.CreateDirectory(DirectoryPath);
        // Only rotate a valid previous save. After corrupt-file recovery, keep
        // the good backup instead of replacing it with the damaged current file.
        var rotate = false;
        if (File.Exists(LatestPath))
        {
            try { _ = PcSaveFiles.Read(game.Content, LatestPath); rotate = true; }
            catch (Exception error) when (Recoverable(error)) { }
        }
        PcSaveFiles.Write(game, LatestPath, playback, rotate ? PreviousPath : null, planning);
    }

    internal PcSession Read(PcContent content, out bool usedPrevious)
    {
        usedPrevious = false;
        try { return PcSaveFiles.Read(content, LatestPath); }
        catch (Exception error) when (Recoverable(error) && File.Exists(PreviousPath))
        {
            var recovered = PcSaveFiles.Read(content, PreviousPath);
            usedPrevious = true;
            return recovered;
        }
    }
}
