using System.Diagnostics;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcBattleFullPlaybackChecks
{
    // The optional orders file reuses a previously retained, legal source
    // case. With no file, the first legal physical order is selected publicly.
    public static object Run(PcContent content, string checkpoint, string outputDirectory,
        string? ordersFile = null, bool requireMatchedStatic = false)
    {
        if (Directory.Exists(outputDirectory)) throw new IOException("Choose fresh full-battle evidence.");
        Directory.CreateDirectory(outputDirectory);
        var game = checkpoint == "-" ? PcSession.New(content, skipOpening: true)
            : PcSession.LoadSave(content, File.ReadAllText(checkpoint));
        if (checkpoint == "-")
        {
            game.State.TestAssisted = true;
            game.BeginBattle(0);
        }
        var checks = 0;
        void Check(bool condition, string message)
        { checks++; if (!condition) throw new InvalidDataException(message); }
        Check(game.State.Phase == PcPhase.Battle && game.State.Battle is { Presentation: null } &&
            game.PlanningPlayers.Count > 0, "The input permits a real normal battle order.");
        var before = game.Save();
        var orders = ordersFile is null ? ChoosePhysical(game)
            : JsonSerializer.Deserialize<PcOrder[]>(File.ReadAllText(ordersFile))
                ?? throw new InvalidDataException("Missing public orders.");
        File.WriteAllText(Path.Combine(outputDirectory, "before.pcsave.json"), before);
        File.WriteAllText(Path.Combine(outputDirectory, "orders.json"), JsonSerializer.Serialize(orders));
        var control = PcSession.Restore(content, before);
        game.CommitRound(orders);
        control.CommitRound(orders);
        Check(game.Save() == control.Save(), "The same legal public orders have an exact resolved round.");
        var resolved = game.Save();
        File.WriteAllText(Path.Combine(outputDirectory, "resolved.pcsave.json"), resolved);
        var view = new PcBattleUiSelection(PcBattleUiMode.Playback, 0,
            orders[0].Player, orders[0].Card, orders[0].Skill, orders[0].Target, orders);
        var samples = new List<object>();
        var timings = new List<object>();
        var headers = 0;
        var nativeMovies = 0;
        var matchedStatic = 0;
        var unavailableStatic = 0;
        var futures = 0;
        var pictures = 0;
        var sampledOwners = new HashSet<string>();

        void Sample(string owner, string label)
        {
            var saved = game.Save();
            var timer = Stopwatch.StartNew();
            var pixels = PcBattleUiRenderer.Render(game, view);
            timer.Stop();
            var drawingMilliseconds = timer.Elapsed.TotalMilliseconds;
            var source = FullRaster(game);
            Check(source is not null, "The actual owned presentation supplies its full source raster.");
            var presentation = game.State.Battle!.Presentation!;
            var rows = presentation.NativeHeader is not null || presentation.NativeSkill is not null ? 167 : 40;
            Check(pixels.AsSpan(0, rows * 256 * 4).SequenceEqual(source!.Pixels.AsSpan(0, rows * 256 * 4)),
                "The UI contains the source-owned complete upper viewport at its real coordinates.");
            if (rows == 40)
            {
                var arena = PcBattleRenderer.Render(game);
                Check(pixels.AsSpan(40 * 256 * 4, 127 * 256 * 4).SequenceEqual(arena.AsSpan(0, 127 * 256 * 4)),
                    "A matched static owner retains every qualified arena pixel.");
            }
            Check(game.Save() == saved, "Full-raster drawing preserves clocks, resources, RNG and saved private state.");
            var restored = PcSession.Restore(content, saved);
            Check(restored.Save() == saved, "The actual full-view checkpoint is canonical.");
            Check(PcBattleUiRenderer.Render(restored, view).AsSpan().SequenceEqual(pixels),
                "Restoring the actual checkpoint preserves the complete battle picture.");
            var future = PcSession.Restore(content, saved);
            for (var step = 0; step < 3 && restored.State.Battle?.Presentation is not null; step++)
            {
                Tick(restored);
                Tick(future);
                Check(restored.Save() == future.Save(), "A saved full-view presentation has an exact public future.");
            }
            futures++;
            File.WriteAllBytes(Path.Combine(outputDirectory, label + ".rgba"), pixels);
            File.WriteAllText(Path.Combine(outputDirectory, label + ".pcsave.json"), saved);
            samples.Add(new { Owner = owner, Label = label, Event = presentation.Event,
                presentation.Frame, presentation.Frames, ExactUpperSourceRows = rows,
                PixelSha256 = Sha(pixels), Width = 256, Height = 239,
                SourceMask = source.Settings?.Rows?[0].MainScreen,
                DrawMilliseconds = drawingMilliseconds });
            pictures++;
        }

        var battle = game.State.Battle!;
        while (battle.EventCursor < battle.Events.Count)
        {
            var eventIndex = battle.EventCursor;
            var begin = Stopwatch.StartNew();
            game.BeginBattlePresentation();
            begin.Stop();
            timings.Add(new { Operation = "BeginBattlePresentation", Event = eventIndex,
                Milliseconds = begin.Elapsed.TotalMilliseconds });
            var steps = 0;
            while (battle.Presentation is { } presentation)
            {
                Check(++steps <= 20000, "The existing public presentation reaches its natural event boundary.");
                string? owner = null;
                if (presentation.NativeHeader is not null) owner = "header";
                else if (presentation.NativeSkill is not null && presentation.NativeGraphics is not null) owner = "native";
                else if (presentation.NativeGraphics is { Interactive: null, Exit: not null } shadow)
                {
                    if (shadow.NativeFrames == presentation.Frames) owner = "static";
                    else if (presentation.Frame == 0) unavailableStatic++;
                }
                if (owner is not null)
                {
                    if (sampledOwners.Add(owner))
                    {
                        if (owner == "header") headers++;
                        if (owner == "native") nativeMovies++;
                        if (owner == "static") matchedStatic++;
                        Sample(owner, owner + "-entry-event-" + presentation.Event);
                    }
                    else if ((presentation.NativeHeader is { Steps: >= 10 } ||
                        presentation.Frame >= Math.Min(10, presentation.Frames - 1)) &&
                        sampledOwners.Add(owner + "-later"))
                        Sample(owner, owner + "-later-event-" + presentation.Event);
                }
                // Measure the public host-order clock/presentation step alone.
                // Save serialization and image comparisons are outside this span.
                var beforeFrame = presentation.Frame;
                var finalFrame = presentation.Frames - 1;
                var tick = Stopwatch.StartNew();
                Tick(game);
                tick.Stop();
                if (steps <= 16 || beforeFrame == finalFrame)
                    timings.Add(new { Operation = "PublicTick", Event = eventIndex,
                        Owner = owner ?? "legacy", Frame = beforeFrame,
                        Milliseconds = tick.Elapsed.TotalMilliseconds });
            }
            Check(battle.EventCursor > eventIndex, "The public presentation retires its real event.");
            while (control.State.Battle!.EventCursor < battle.EventCursor) control.AdvanceEvent();
            Check(Resources(game) == Resources(control),
                "Presentation preserves the control's full party, enemies, hand, inventory, RNG and money.");
        }
        Check(headers > 0, "The real public round exercised an owned original header.");
        if (requireMatchedStatic) Check(matchedStatic > 0, "The retained source case exercises a matched static shadow.");
        var after = game.Save();
        Check(PcSession.Restore(content, after).Save() == after, "The retired full-round checkpoint remains canonical.");
        File.WriteAllText(Path.Combine(outputDirectory, "after.pcsave.json"), after);
        File.WriteAllText(Path.Combine(outputDirectory, "samples.json"), JsonSerializer.Serialize(samples));
        File.WriteAllText(Path.Combine(outputDirectory, "timings.json"), JsonSerializer.Serialize(timings));
        return new { Passed = true, Checks = checks, PublicRounds = 1, OwnedHeaders = headers,
            OwnedNativeMovies = nativeMovies, MatchedStaticShadows = matchedStatic,
            DifferentDurationStaticShadows = unavailableStatic, SavedFutures = futures, Pictures = pictures,
            Timings = timings, NoPerformanceThresholdApplied = true, NoNewSourceFilms = true,
            InputSha256 = checkpoint == "-" ? null : Sha(File.ReadAllBytes(checkpoint)),
            GeneratedAssistedNewGameBattle = checkpoint == "-", AdditionalFixtureEdits = false,
            SourceMaskComponentProof = "Existing PcBattleFullRasterChecks source-DMA/full-raster comparison" };
    }

    private static PcOrder[] ChoosePhysical(PcSession game)
    {
        foreach (var player in game.PlanningPlayers)
        foreach (var card in Enumerable.Range(0, game.State.Hand.Count))
        {
            if (!game.AvailableSkills(player, card).Contains(0)) continue;
            var targets = game.BattleOrderTargets(player, card, 0);
            if (targets.Count > 0) return [new(player, card, 0, targets[0])];
        }
        throw new InvalidDataException("The retained hand has no legal physical order.");
    }

    private static void Tick(PcSession game)
    {
        if (game.NativeSelectionGate is { Kind: EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation })
            game.ConfirmNativeSelection();
        if (game.SuperSaiyanNeedsConfirmation) game.ConfirmSuperSaiyanCaption();
        game.TickBattleClock();
        game.TickMotionAudioRelease();
        game.TickBattlePresentation();
    }

    private static EffectBattleRaster? FullRaster(PcSession game)
    {
        // The production read-only view remains internal. This narrow test
        // access avoids expanding the player's public command surface.
        var method = typeof(PcSession).GetMethod("RenderNativeBattleFull", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingMethodException("Missing native full battle raster.");
        try { return (EffectBattleRaster?)method.Invoke(game, null); }
        catch (TargetInvocationException error) when (error.InnerException is not null)
        { ExceptionDispatchInfo.Capture(error.InnerException).Throw(); throw; }
    }

    private static string Resources(PcSession game) => JsonSerializer.Serialize(new
    {
        game.State.Party, game.State.StoredParty, game.State.Hand, game.State.Inventory,
        game.State.AttackRandom, game.State.DefenseRandom, game.State.Zeni,
        Enemies = game.State.Battle!.Enemies
    });

    private static string Sha(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
}
