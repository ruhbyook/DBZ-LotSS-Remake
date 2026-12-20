using System.Threading;
using System.Threading.Tasks;
using DbzLotss.RemakeDesktop;
using DbzLotss.RemakeRuntime;
using Raylib_cs;

namespace DbzLotss.RemakePc;

internal static class PcStartupScreen
{
    // Only the final cue checks need campaign data. PCM has its own archive
    // and can be warmed while the main document and animations are loading.
    internal static (PcContent Content, PcAudioBank? Audio) LoadAssets(
        string contentPath, string? selectedMod, bool noMods, Action contentReady)
    {
        var audioPath = Path.Combine(Path.GetDirectoryName(contentPath)!, "audio.pcaudio");
        var sound = Task.Run(() =>
        {
            if (!File.Exists(audioPath)) return null;
            var bank = PcGameHost.ReadAudioBank(audioPath, deferSamples: true);
            if (bank.Contains("victory")) _ = bank.Clip("victory").Samples;
            return bank;
        });
        PcContent? content = null;
        try
        {
            content = PcModTools.LoadPlayable(contentPath, selectedMod, noMods);
            contentReady();
            try
            {
                var bank = sound.GetAwaiter().GetResult();
                if (bank != null) PcGameHost.ValidateAudioBank(content, bank, deferSamples: true);
                return (content, bank);
            }
            catch (Exception error) when (error is IOException or InvalidDataException or
                InvalidOperationException or System.Text.Json.JsonException or UnauthorizedAccessException)
            {
                return (content, null);
            }
        }
        catch
        {
            content?.Dispose();
            _ = sound.ContinueWith(t => { _ = t.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
            throw;
        }
    }

    internal static (PcContent Content, PcAudioBank? Audio)? Load(string contentPath, string? selectedMod = null, bool noMods = false)
    {
        PcGameHost.OpenWindow();
        using var ui = new DesktopUiRenderer();
        var stage = "Loading game data";
        var loading = Task.Run(() => LoadAssets(contentPath, selectedMod, noMods,
            () => Volatile.Write(ref stage, "Loading sound")));
        try
        {
            while (!loading.IsCompleted)
            {
                if (Raylib.WindowShouldClose())
                {
                    _ = loading.ContinueWith(completed =>
                    {
                        if (completed.IsCompletedSuccessfully) completed.Result.Content.Dispose();
                        _ = completed.Exception;
                    }, TaskScheduler.Default);
                    ui.Dispose();
                    Raylib.CloseWindow();
                    return null;
                }
                PcDisplay.HandleShortcut();
                Raylib.BeginDrawing();
                Raylib.ClearBackground(new(19, 29, 28, 255));
                ui.Begin(Raylib.GetScreenWidth(), Raylib.GetScreenHeight(),
                    Raylib.GetRenderWidth() / (float)Math.Max(1, Raylib.GetScreenWidth()));
                ui.Text("DRAGON BALL Z", 430, 330, 32, new(232, 240, 236, 255), 600);
                ui.Text(Volatile.Read(ref stage), 430, 390, 21, new(232, 240, 236, 255), 600);
                ui.End();
                Raylib.EndDrawing();
            }
            return loading.GetAwaiter().GetResult();
        }
        catch
        {
            ui.Dispose();
            Raylib.CloseWindow();
            throw;
        }
    }
}
