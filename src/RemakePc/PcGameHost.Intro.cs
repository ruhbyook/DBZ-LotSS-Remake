using System.Threading.Tasks;
using System.IO.Compression;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
using Raylib_cs;
using Color = Raylib_cs.Color;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    // This small independent part of the archive can play immediately. Keep
    // the same presentation, input latch, mixer and window at the handoff.
    private sealed record Intro(PcTitleArtwork Artwork, PcTitleSequence Player, PcAudioBank? Audio);

    private static Intro? ReadIntro(string path)
    {
        using var pack = ZipFile.OpenRead(path);
        if (pack.GetEntry("title/boot.json") is not { } entry) return null;
        if (entry.Length > 1024 * 1024) throw new InvalidDataException("Invalid title artwork.");
        using var input = entry.Open();
        var art = JsonSerializer.Deserialize<PcTitleArtwork>(input);
        if (art?.Sequence is not { } descriptor) return null;
        PcTitleArtwork.Validate(art);
        descriptor.Validate();
        var frames = pack.GetEntry(descriptor.Entry);
        if (frames?.Length != descriptor.Bytes) throw new InvalidDataException("Invalid title animation.");
        using var source = frames.Open();
        var bytes = new byte[descriptor.Bytes];
        source.ReadExactly(bytes);
        var player = new PcTitleSequence(PcTitleSequenceCodec.Read(bytes, descriptor));
        PcAudioBank? audio = null;
        var soundPath = Path.Combine(Path.GetDirectoryName(path)!, "audio.pcaudio");
        if (File.Exists(soundPath))
        {
            try
            {
                var bank = new PcAudioBank(soundPath, deferSamples: true);
                PcAudioCues.ValidateGameBank(bank);
                _ = bank.Clip("battle").Samples;
                audio = bank;
            }
            catch (Exception e) when (e is IOException or InvalidDataException or InvalidOperationException or
                JsonException or UnauthorizedAccessException) { /* allow silent play */ }
        }
        return new(art, player, audio);
    }

    internal static object CheckIntro(string path)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var intro = ReadIntro(path) ?? throw new InvalidDataException("No independent title.");
        var pixels = intro.Player.RenderForDisplay(intro.Artwork);
        var milliseconds = clock.Elapsed.TotalMilliseconds;
        if (intro.Audio == null) throw new InvalidDataException("No intro music.");
        using var startup = new PcLauncherStartup(path);
        startup.Start();
        using var original = startup.Take()!.GetAwaiter().GetResult();
        if (startup.Take() != null || startup.Stage != PcContentStage.Validation)
            throw new InvalidDataException("Launcher preload handoff failed.");
        var reference = new PcTitleSequence(original.TitleSequence());
        for (int i = 0; i <= 180; i++)
        {
            if (i % 15 == 0 && !pixels.AsSpan().SequenceEqual(reference.Render(original.Data.Title!)))
                throw new InvalidDataException("Title pixels changed.");
            if (intro.Player.MusicCue != reference.MusicCue) throw new InvalidDataException("Title audio changed.");
            intro.Player.Tick();
            reference.Tick();
            if ((i + 1) % 15 == 0) pixels = intro.Player.RenderForDisplay(intro.Artwork);
        }
        // Check the transition to the logo and the copyright scroll too.
        // Leave the actual handoff below at its original early-start point.
        var display = new PcTitleSequence(original.TitleSequence());
        var owned = new PcTitleSequence(original.TitleSequence());
        int compared = 13;
        for (int i=0; i<1600 && display.Phase != PcTitleSequencePhase.Attract; i++)
        {
            if (i>180 && (i%15==0 || display.Phase==PcTitleSequencePhase.Flat))
            {
                if (!display.RenderForDisplay(intro.Artwork).AsSpan().SequenceEqual(owned.Render(original.Data.Title!)))
                    throw new InvalidDataException($"Title pixels changed at frame {i}.");
                compared++;
            }
            display.Tick();
            owned.Tick();
        }
        if (display.Phase != PcTitleSequencePhase.Attract) throw new InvalidDataException("Title did not finish.");
        using var host = new PcGameHost(null, path, intro.Audio)
        {
            titleSequencePresentation = intro.Player,
            sound = new PcAudioMixer(intro.Audio)
        };
        host.SynchronizeAudioPlayback(false, 1);
        if (host.sound.Music != intro.Player.MusicCue || host.sound.Music == null)
            throw new InvalidDataException("Title music missing before campaign handoff.");
        host.content = original;
        host.session = PcSession.New(original);
        host.SynchronizeAudioPlayback(false, 1);
        if (host.sound.Music != intro.Player.MusicCue)
            throw new InvalidDataException("Title music lost at campaign handoff.");
        var prepare = Task.Run(() => PcGameplayWarmup.Prepare(original, default));
        try { host.StartFromTitle(); }
        finally { prepare.GetAwaiter().GetResult(); }
        if (!prepare.Result) throw new InvalidDataException("Opening battle preparation did not reach the skill.");
        if (host.title || !host.session.OpeningActive || host.titleSequencePresentation != null)
            throw new InvalidDataException("New Game did not start the campaign.");
        return new { Passed = true, FirstFrameAndMusicMs = milliseconds, ComparedFrames = compared,
            Handoff = true, GameplayPrepared = true, original.Identity };
    }

    internal static bool TryIntro(string path, string? selected, bool disabled, PcLauncherStartup startup)
    {
        var intro = ReadIntro(path);
        if (intro == null) return false;
        string? profile = null;
        if (PcModFiles.Select(PcModTools.ModsDirectory, selected, disabled) is { } folder)
        {
            var id = PcModFiles.Read<PcModManifest>(folder, "mod.json").Id;
            if (!PcModFiles.ValidId(id)) throw new InvalidDataException("Invalid mod identifier.");
            profile = Path.Combine(PcPlayerSaveStore.DefaultDirectory, "mods", id);
        }
        using var host = new PcGameHost(null, path, intro.Audio, profile);
        host.titleSequencePresentation = intro.Player;
        host.InitializeWindow();
        var music = Task.Run(() =>
        {
            if (intro.Audio == null) return;
            foreach (var cue in PcAudioCues.RequiredMusic.Concat(new[] { "menu-open", "menu-open-2", "victory" }))
                _ = intro.Audio.Clip(cue).Samples;
        });
        var pending = startup.Take();
        var loading = Task.Run(async () =>
        {
            var game = pending == null ? Program.LoadGameContent(path) : await pending.ConfigureAwait(false);
            try
            {
                PcModTools.ApplySelected(game, PcModTools.ModsDirectory, selected, disabled);
                if (PcModTools.SaveDirectory(game) != profile) throw new InvalidDataException("Mod changed during startup.");
                music.GetAwaiter().GetResult();
                if (intro.Audio != null) ValidateAudioBank(game, intro.Audio, deferSamples: true);
                return (game, session: PcSession.New(game));
            }
            catch { game.Dispose(); throw; }
        });
        try
        {
            bool mods = false;
            bool start = false;
            bool? load = null;
            while (!loading.IsCompleted)
            {
                if (Raylib.WindowShouldClose()) return true;
                host.SampleController();
                if (host.Key(KeyboardKey.F4)) mods = true;
                bool switching = PcDisplay.HandleShortcut();
                if (host.Key(KeyboardKey.F9))
                    load = Raylib.IsKeyDown(KeyboardKey.LeftShift) || Raylib.IsKeyDown(KeyboardKey.RightShift);
                host.titleDebt += Math.Clamp(Raylib.GetFrameTime(), 0, .25);
                bool held = !switching && (host.Held(KeyboardKey.H) || host.Held(KeyboardKey.Space));
                while (host.titleDebt >= 1d / 60)
                {
                    host.titleDebt -= 1d / 60;
                    if (!start && intro.Player.Tick(held) == PcTitleSequenceAction.NewGame) start = true;
                }
                host.UpdateAudio();
                Raylib.BeginDrawing();
                Raylib.ClearBackground(Color.Black);
                host.ui.Begin(Raylib.GetScreenWidth(), Raylib.GetScreenHeight(),
                    Raylib.GetRenderWidth() / (float)Math.Max(1, Raylib.GetScreenWidth()));
                if (!PcDisplay.Fullscreen)
                {
                    Raylib.DrawRectangle(0, 0, 1280, 800, Back);
                    host.Text("DRAGON BALL Z", 30, 22, 25);
                    host.Text("Legend of the Super Saiyan", 30, 55, 14);
                    if (host.Button("Load", 990, 24)) load = false;
                }
                host.DrawGameScreen(intro.Player.RenderForDisplay(intro.Artwork));
                if (mods || start || load.HasValue)
                {
                    var dots = new string('.', 1 + (int)(Raylib.GetTime() * 4 % 3));
                    Raylib.DrawRectangle(542, 680, 196, 44, Back);
                    host.Text("Loading game" + dots, 565, 690, 20);
                }
                host.ui.End();
                Raylib.EndDrawing();
            }
            (host.content, host.session) = loading.GetAwaiter().GetResult();
            if (mods) host.OpenMods();
            else if (load.HasValue) host.Load(load.Value);
            else if (start) host.StartFromTitle();
            host.Run();
            return true;
        }
        finally
        {
            _ = music.ContinueWith(done => { _ = done.Exception; }, TaskContinuationOptions.OnlyOnFaulted);
            if (loading.IsCompletedSuccessfully) loading.Result.game.Dispose();
            else _ = loading.ContinueWith(done =>
            {
                if (done.IsCompletedSuccessfully) done.Result.game.Dispose();
                _ = done.Exception;
            }, TaskScheduler.Default);
        }
    }
}
