using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeRuntime;

internal static class PcWorldFlightChecks
{
    internal static object Run(PcContent content, byte[] rom, string outputDirectory)
    {
        if (Directory.Exists(outputDirectory)) throw new IOException("Choose fresh world flight captures.");
        Directory.CreateDirectory(outputDirectory);
        var checks = 0;
        var sourceSamples = 0;
        var savedFutures = 0;
        void Check(bool value, string reason)
        {
            checks++;
            if (!value) throw new InvalidDataException(reason);
        }
        var data = content.Data;
        var flight = data.WorldFlight ?? throw new InvalidDataException("Missing world flight animation metadata.");
        var art = data.FieldFlightArtwork ?? throw new InvalidDataException("Missing world flight artwork.");
        foreach (var context in flight.Contexts)
        {
            foreach (var pose in flight.StoppedPoses.Concat(data.FlyingPoses)
                .SelectMany(pose => new[] { (int)pose, pose + 1 }).Append(0).Distinct())
                Visible($"field/player/{context.Family}/{context.Group}/{pose}");
            foreach (var facing in Enumerable.Range(0, 4))
            foreach (var stopped in new[] { false, true })
                Visible(PcWorldFlightData.Streak(context.Family, context.Group, facing, stopped));
        }
        Check(flight.Contexts.Contains(new(0, 17)), "Restored Goku's field graphics context remains covered.");

        // Fixed coordinates and explicit clock/motion selections are component
        // projections. They assert the original player layer independently of
        // map scrolling, water palettes, routes and encounter outcomes.
        var original = PcSession.New(content, skipOpening: true);
        foreach (var facing in Enumerable.Range(0, 4))
        foreach (var mode in new[] { "idle", "moving", "fast", "fast-idle" })
        foreach (var clock in new[] { 0, 1, 8, 9 })
        {
            var state = JsonSerializer.Deserialize<PcSave>(original.Save())!;
            state.X = 128;
            state.Y = 112;
            state.Facing = facing;
            state.Flying = true;
            state.Ticks = clock;
            var stopped = mode is "idle" or "fast-idle";
            var fast = mode is "fast" or "fast-idle";
            state.LastMovedTick = stopped ? -1 : clock;
            state.FastFlightTick = fast ? clock : null;
            var source = PcWorldFlightReference.Sprites(rom, state.Map, 0, data.Map(state.Map).ObjectGroup,
                state.X, state.Y, facing, clock, stopped, fast);
            var native = Compose(flight.Sprites(data, state, 0, data.Map(state.Map).ObjectGroup));
            Check(native.Pixels.AsSpan().SequenceEqual(source.Pixels),
                $"Original/native flight body, streak and shadow pixels {facing}/{mode}/{clock}");
            Check(native.Priority.AsSpan().SequenceEqual(source.Priority),
                $"Original/native flight sprite priorities {facing}/{mode}/{clock}");
            sourceSamples++;
            File.WriteAllBytes(Path.Combine(outputDirectory, $"component-{facing}-{mode}-{clock}.rgba"), native.Pixels);
        }

        var game = PcSession.New(content, skipOpening: true);
        game.State.TestAssisted = true;
        var starting = game.Save();
        var map = data.Map(game.State.Map);
        var ready = false;
        for (var y = 64; y < map.Height - 64 && !ready; y += 32)
        for (var x = 64; x < map.Width - 64 && !ready; x += 32)
        {
            var prepared = JsonNode.Parse(starting)!;
            prepared["X"] = x;
            prepared["Y"] = y;
            game = PcSession.Restore(content, prepared.ToJsonString());
            ready = game.ToggleFlight();
        }
        Check(ready, "Position-only fixture preparation finds source-clear flight terrain.");
        var idleX = game.State.X;
        var idleY = game.State.Y;
        var attack = game.State.AttackRandom;
        var defense = game.State.DefenseRandom;
        var pictures = new HashSet<string>();
        for (var tick = 0; tick < 16; tick++)
        {
            var beforeClock = game.State.Ticks;
            game.Move(0, 0);
            Check(game.State.Ticks == beforeClock + 1 && game.State.X == idleX && game.State.Y == idleY,
                "Normal idle input advances the original field clock without displacement.");
            var saved = game.Save();
            var copy = PcSession.Restore(content, saved);
            var pixels = PcFieldRenderer.Render(game);
            Check(saved == copy.Save() && pixels.AsSpan().SequenceEqual(PcFieldRenderer.Render(copy)) && game.Save() == saved,
                "Idle bob/pose/shadow phase resumes with canonical state and read-only rendering.");
            pictures.Add(Convert.ToHexString(SHA256.HashData(pixels)));
            if (tick is 0 or 4 or 8) File.WriteAllBytes(Path.Combine(outputDirectory, $"world-idle-{tick}.rgba224"), pixels);
            game.Move(0, 0, true);
            copy.Move(0, 0, true);
            Check(game.Save() == copy.Save() && game.State.FastFlightTick == game.State.Ticks,
                "Fast-flight presentation input has an exact saved next-tick future.");
            var fastSave = game.Save();
            var fastCopy = PcSession.Restore(content, fastSave);
            Check(PcFieldRenderer.Render(game).AsSpan().SequenceEqual(PcFieldRenderer.Render(fastCopy)),
                "Fast stopped-flight streak phase survives save/restore.");
            savedFutures++;
        }
        Check(pictures.Count > 1 && game.State.AttackRandom == attack && game.State.DefenseRandom == defense,
            "Ordinary idle flight visibly animates while preserving mechanics RNG.");
        var movementStart = game.Save();
        var movingFastCases = 0;
        foreach (var direction in new[] { (X: 1, Y: 0), (X: -1, Y: 0), (X: 0, Y: 1), (X: 0, Y: -1) })
        {
            var candidate = PcSession.Restore(content, movementStart);
            var beforeX = candidate.State.X;
            var beforeY = candidate.State.Y;
            if (!candidate.Move(direction.X, direction.Y, true) || candidate.State.Phase != PcPhase.Field ||
                candidate.State.Story is not null || !candidate.State.Flying) continue;
            Check(Math.Abs(candidate.State.X - beforeX) + Math.Abs(candidate.State.Y - beforeY) == 4 &&
                candidate.State.LastMovedTick == candidate.State.Ticks && candidate.State.FastFlightTick == candidate.State.Ticks,
                "Actual fast movement retains its four-pixel displacement and source motion presentation.");
            var saved = candidate.Save();
            File.WriteAllBytes(Path.Combine(outputDirectory, "world-fast.rgba224"), PcFieldRenderer.Render(candidate));
            var restored = PcSession.Restore(content, saved);
            Check(saved == restored.Save() && PcFieldRenderer.Render(candidate).AsSpan().SequenceEqual(PcFieldRenderer.Render(restored)),
                "An actual moving fast-flight picture resumes at its exact source phase.");
            candidate.Move(0, 0);
            restored.Move(0, 0);
            Check(candidate.Save() == restored.Save() && candidate.State.LastMovedTick != candidate.State.Ticks &&
                candidate.State.FastFlightTick is null,
                "Actual released movement becomes stopped ordinary flight with an exact saved future.");
            movingFastCases++;
            break;
        }
        Check(movingFastCases == 1, "A source-clear legal moving fast-flight save was exercised.");
        return new { Passed = true, Checks = checks, OriginalComponentSamples = sourceSamples,
            ExactSavedFutures = savedFutures, MovingFastSavedCases = movingFastCases, IdlePictures = pictures.Count, Contexts = flight.Contexts.Length,
            PositionOnlyAssistedFixture = true, ClockOnlyComponentProjections = true,
            NewSourceFilms = 0, NoWindow = true, NoAudioDevice = true };

        void Visible(string id)
        {
            var entry = data.Images.Any(image => image.Id == id) ? content.Pixels(id)
                : art.Images.TryGetValue(id, out var extra) ? extra.Pixels : throw new InvalidDataException("Missing flight image " + id);
            Check(Enumerable.Range(0, entry.Length / 4).Any(pixel => entry[pixel * 4 + 3] != 0),
                "Source flight artwork is present and visible " + id);
        }

        (byte[] Pixels, byte[] Priority) Compose(PcWorldFlightSprite[] sprites)
        {
            var pixels = new byte[256 * 224 * 4];
            var priorities = new byte[256 * 224];
            foreach (var sprite in sprites.AsEnumerable().Reverse())
            {
                var extra = data.Images.Any(image => image.Id == sprite.Image) ? null : art.Images.GetValueOrDefault(sprite.Image);
                var image = extra?.Image ?? content.Image(sprite.Image);
                var rgba = extra?.Pixels ?? content.Pixels(sprite.Image);
                var left = sprite.X + (sprite.Flip ? image.OriginX - image.Width : -image.OriginX);
                var top = sprite.Y - image.OriginY;
                for (var y = 0; y < image.Height; y++)
                for (var x = 0; x < image.Width; x++)
                {
                    var dx = left + x;
                    var dy = top + y;
                    if ((uint)dx >= 256 || (uint)dy >= 224) continue;
                    var at = y * image.Width + (sprite.Flip ? image.Width - 1 - x : x);
                    if (rgba[at * 4 + 3] == 0) continue;
                    rgba.AsSpan(at * 4, 4).CopyTo(pixels.AsSpan((dy * 256 + dx) * 4, 4));
                    priorities[dy * 256 + dx] = image.Priority?[at] ?? 9;
                }
            }
            return (pixels, priorities);
        }
    }
}
