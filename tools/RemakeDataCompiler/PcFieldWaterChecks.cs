using System.Security.Cryptography;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcFieldWaterChecks
{
    public static object Run(PcContent content, byte[] rom, string output)
    {
        if (Directory.Exists(output)) throw new IOException("Choose fresh water evidence.");
        Directory.CreateDirectory(output);
        var source = new OriginalEffectData(rom);
        var water = content.Data.FieldWater ?? throw new InvalidDataException("Missing water metadata.");
        var checks = 0;
        var backgroundFrames = 0;
        var fullFrames = 0;
        var savedFutures = 0;
        var contexts = new List<object>();
        void Check(bool value, string reason)
        {
            checks++;
            if (!value) throw new InvalidDataException(reason);
        }

        foreach (var map in content.Data.Maps)
        {
            var original = new OriginalFieldMap(source, (byte)map.Id, alternate: map.Id >= 48);
            if (!water.Maps.TryGetValue(map.Id, out var animation))
            {
                Check(PcFieldRenderer.RenderMap(content, map, 0, 0, 32, 32, 0)
                    .SequenceEqual(PcFieldRenderer.RenderMap(content, map, 0, 0, 32, 32, 24)),
                    "Unaffected/interior map remains static " + map.Id);
                continue;
            }
            Check(!map.Interior && source.ReadByte(0x02E41B + map.Id) < 128,
                "Animated map obeys the source exterior/map flags.");
            var atlas = content.Image(map.Atlas);
            var waterTile = Array.FindIndex(map.Tiles, tile => TileHasWater(tile, atlas.Width, animation));
            Check(waterTile >= 0, "Animated map has a source water tile.");
            var x = Math.Clamp(waterTile % (map.Width / 8) * 8 - 24, 0, map.Width - 64);
            var y = Math.Clamp(waterTile / (map.Width / 8) * 8 - 24, 0, map.Height - 64);
            var phases = new List<string>();
            foreach (var clock in new long[] { 0, 7, 8, 15, 16, 23, 24, 31, 32, 255, 256, 65535, 65536 })
            {
                var expected = original.RenderViewport(x, y, 64, 64, unchecked((byte)clock));
                var actual = PcFieldRenderer.RenderMap(content, map, x, y, 64, 64, clock);
                Check(actual.SequenceEqual(expected), $"Source/native water BG map{map.Id} clock{clock}");
                phases.Add(Convert.ToHexString(SHA256.HashData(actual)));
                backgroundFrames++;
            }
            contexts.Add(new { Map = map.Id, X = x, Y = y, Hashes = phases });
        }

        // Position-only component fixture on the new game's actual map. Stats,
        // cards, party, inventory and RNG come directly from the native factory.
        var game = PcSession.New(content, skipOpening: true);
        var field = content.Data.Map(game.State.Map);
        Check(water.Maps.ContainsKey(field.Id), "The starting world map has water.");
        var ready = false;
        for (var y = 128; y < field.Height - 128 && !ready; y += 8)
        for (var x = 128; x < field.Width - 128 && !ready; x += 8)
        {
            if (field.TerrainAt(x, y) != 0 || field.TerrainAt(x - 8, y) != 0 ||
                field.TerrainAt(x + 8, y) != 0 || field.TerrainAt(x, y - 4) != 0 || field.TerrainAt(x, y + 4) != 0)
                continue;
            game.State.X = x; game.State.Y = y;
            if (game.VisibleObjects.Any(obj => Math.Abs(obj.X - x) < 160 && Math.Abs(obj.Y - y) < 152)) continue;
            var first = PcFieldRenderer.RenderMap(content, field, x - 128, y - 120 + 1, 256, 224, 0);
            var second = PcFieldRenderer.RenderMap(content, field, x - 128, y - 120 + 1, 256, 224, 8);
            ready = !first.SequenceEqual(second);
        }
        Check(ready, "A source-clear landed position exposes animated water beside the player.");
        game.State.TestAssisted = true;
        game.State.LastMovedTick = -1;
        var initialX = game.State.X;
        var initialY = game.State.Y;
        var attack = game.State.AttackRandom;
        var defense = game.State.DefenseRandom;
        var frameHashes = new HashSet<string>();
        for (var i = 0; i < 33; i++)
        {
            var save = game.Save();
            var actual = PcFieldRenderer.Render(game, showNpcs: false);
            var expected = OriginalFullFrame(game);
            Check(actual.SequenceEqual(expected), "Source/native full field with static landed player " + game.State.Ticks);
            Check(game.Save() == save, "Water rendering preserves saved gameplay state.");
            var copy = PcSession.Restore(content, save);
            Check(copy.Save() == save && PcFieldRenderer.Render(copy, showNpcs: false).SequenceEqual(actual),
                "Water and standing player resume exactly from a canonical save.");
            frameHashes.Add(Convert.ToHexString(SHA256.HashData(actual)));
            if (i is 0 or 8 or 16 or 24)
                File.WriteAllBytes(Path.Combine(output, "landed-water-" + i + ".rgba224"), actual);
            game.Move(0, 0); copy.Move(0, 0);
            Check(game.Save() == copy.Save() && game.State.X == initialX && game.State.Y == initialY &&
                game.State.AttackRandom == attack && game.State.DefenseRandom == defense,
                "Ordinary idle input advances water without movement or RNG changes.");
            fullFrames++; savedFutures++;
        }
        Check(frameHashes.Count >= 2, "Water visibly animates while the landed player stays still.");
        return new { Passed = true, Checks = checks, BackgroundFrames = backgroundFrames,
            FullSourceFrames = fullFrames, SavedFutures = savedFutures, Maps = contexts,
            PositionOnlyFixtureAssistance = true, NewStatsCardsOrRngEdits = 0, OriginalCpuExecuted = false };

        byte[] OriginalFullFrame(PcSession session)
        {
            var state = session.State;
            var map = content.Data.Map(state.Map);
            var memory = new EffectVmMemory(new byte[0x20000]);
            var family = state.WorldPlayerGroup ?? map.PlayerGroup;
            memory.WriteByte(0x1D2, family); memory.WriteByte(0x1D3, map.ObjectGroup);
            memory.WriteByte(0x1E2, family); memory.WriteByte(0x1E7, source.ReadByte(0x02E41B + map.Id));
            memory.WriteByte(0xD59, state.Facing); memory.WriteByte(0x1E3, content.Data.StandingPoses[state.Facing]);
            memory.WriteWord(0x1A2, state.X); memory.WriteWord(0x1A4, state.Y);
            memory.WriteWord(0x33, Math.Clamp(state.X - 128, 0, map.Width - 256));
            memory.WriteWord(0x35, Math.Clamp(state.Y - 120, 0, map.Height - 224));
            memory.WriteWord(0x4F, unchecked((ushort)state.Ticks));
            var graphics = new OriginalFieldGraphics(source, false);
            graphics.LoadGroup((byte)family);
            graphics.LoadGroup((byte)map.ObjectGroup);
            graphics.LoadPalettes(memory);
            // OriginalFieldRenderer.DrawWalkingPlayer/DrawPlayerPose, with
            // the fixture's empty object buffers and no walking animation.
            var table = 0x020000 | source.ReadWord(0x028000 + family * 2);
            memory.WriteWord(0, source.ReadWord(table + memory.ReadByte(0x1E3) * 2));
            memory.WriteByte(2, 2);
            memory.WriteByte(3, state.Facing == 3 ? 64 : 0);
            memory.WriteByte(9, 0);
            memory.WriteByte(0x0E, 240);
            memory.WriteWord(0x0C, state.X);
            memory.WriteWord(0x0A, state.Y - (family == 1 ? 8 : 12));
            new OriginalSpriteLayoutWriter(source, memory).Append(cameraRelative: true);
            var sprites = PcZarbonReference.OamPixels(memory, graphics.Vram.Span, out var priorities);
            var fieldMap = new OriginalFieldMap(source, (byte)map.Id);
            var layer = fieldMap.RenderLayer(memory.ReadWord(0x33), memory.ReadWord(0x35) + 1,
                256, 224, unchecked((byte)state.Ticks));
            for (var pixel = 0; pixel < 256 * 224; pixel++)
                if (sprites[pixel * 4 + 3] != 0 && priorities[pixel] > layer.Priority[pixel])
                    sprites.AsSpan(pixel * 4, 4).CopyTo(layer.Pixels.AsSpan(pixel * 4, 4));
            return layer.Pixels;
        }
    }

    private static bool TileHasWater(int tile, int width, PcFieldWaterMap water)
    {
        for (var y = 0; y < 8; y++)
        for (var x = 0; x < 8; x++)
            if (water.Indices[(tile / (width / 8) * 8 + y) * width + tile % (width / 8) * 8 + x] != 0)
                return true;
        return false;
    }
}
