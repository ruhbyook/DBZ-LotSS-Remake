using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;

internal static class PcEffectMode0RendererChecks
{
    internal static object Run()
    {
        var checks = 0;
        var fullFrames = 0;
        var arenas = 0;
        var refusals = 0;
        var results = new List<object>();
        void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidDataException(message);
        }
        foreach (var fixture in Fixtures())
        {
            var source = new OriginalVideoMemory(fixture.Vram, fixture.Cgram, fixture.Oam);
            var native = new EffectVideoMemory(fixture.Vram, fixture.Cgram, fixture.Oam);
            source.OamPorts.WriteAddressLow(fixture.FirstAddress);
            source.OamPorts.WriteAddressHigh(fixture.Rotation);
            native.OamPorts.WriteAddressLow(fixture.FirstAddress);
            native.OamPorts.WriteAddressHigh(fixture.Rotation);
            var beforeSource = Fingerprint(source);
            var beforeNative = Fingerprint(native);
            var full = EffectMode0Renderer.Render(native, fixture.Frame);
            var expected = Expected(source, fixture.Frame, false);
            Check(full.AsSpan().SequenceEqual(expected), fixture.Name + " exact full Mode0RGBA differs atbyte " + FirstDifference(full, expected));
            fullFrames++;
            var arena = EffectMode0Renderer.RenderArena(native, fixture.Frame);
            var expectedArena = Expected(source, fixture.Frame, true);
            Check(arena.AsSpan().SequenceEqual(expectedArena), fixture.Name + " exact arenaRGBA differs atbyte " + FirstDifference(arena, expectedArena));
            Check(arena.AsSpan(127 * 256 * 4, 256 * 4).IndexOfAnyExcept((byte)0) < 0, fixture.Name + " final arena HUD row is transparent");
            arenas++;
            Check(Fingerprint(source) == beforeSource && Fingerprint(native) == beforeNative,
                fixture.Name + " rendering changed video buffers or OAM port state");
            if (fixture.Frame.Rows is null && fixture.Frame.Brightness == 15)
                Check(EffectMode0Renderer.Render(native, fixture.Frame.Backgrounds, fixture.Frame.MainScreen,
                    fixture.Frame.ObjectSelection, fixture.Frame.OpaqueBackdrop, fixture.Frame.FixedSubtract,
                    fixture.Frame.FixedSubtractLayers, fixture.Frame.FixedAdd, fixture.Frame.FixedAddLayers).AsSpan().SequenceEqual(full),
                    fixture.Name + " source-compatible overload differs");
            results.Add(new { fixture.Name, fixture.Frame.MainScreen, fixture.Frame.ObjectSelection,
                fixture.Frame.Brightness, fixture.FirstAddress, fixture.Rotation, PerRowSettings = fixture.Frame.Rows is not null,
                FullSha256 = Hash(full), ArenaSha256 = Hash(arena) });
        }
        var empty = new EffectVideoMemory();
        EffectMode0Layer[] layers = [new(0, 0), new(0, 0), new(0, 0), new(0, 0)];
        void Refuse(EffectMode0Frame frame)
        {
            try { EffectMode0Renderer.Render(empty, frame); }
            catch (ArgumentException) { refusals++; return; }
            throw new InvalidDataException("Malformed Mode0 snapshot settings accepted.");
        }
        Refuse(new(layers.Take(3).ToArray()));
        Refuse(new([new(0, 8), new(0, 0), new(0, 0), new(0, 0)]));
        Refuse(new(layers, MainScreen: 32));
        Refuse(new(layers, Brightness: 16));
        Refuse(new(layers) { Rows = new EffectMode0Row[223] });
        Refuse(new(layers) { FixedSubtract = 1 });
        Refuse(new(layers) { FixedAddLayers = 1 });
        Refuse(new(layers) { FixedAdd = 1, FixedAddLayers = 1, FixedSubtract = 1, FixedSubtractLayers = 1 });
        return new
        {
            Passed = true, Checks = checks, FullSourceFrames = fullFrames, ArenaSourceFrames = arenas,
            FullFramePixels = 256 * 224, ArenaVisibleRows = 127, ArenaFirstRow = 40, TransparentHudRows = 1,
            MalformedSettingsRefused = refusals, Cases = results, FullObjectSizeModes = 8,
            SpriteSelectionLimit = 32, ObjectTileLimit = 34, OriginalReferenceModified = false,
            PrivateVideoStateReadOnly = true, TimingPipelineUsedByCore = false, SourceCpuExecuted = false,
            NewContentImages = 0, GameWindowOpened = false, AudioDeviceOpened = false
        };
    }

    private sealed record Fixture(string Name, byte[] Vram, byte[] Cgram, byte[] Oam,
        EffectMode0Frame Frame, byte FirstAddress, byte Rotation);

    private static IEnumerable<Fixture> Fixtures()
    {
        uint seed = 0x6C6F7473;
        for (var index = 0; index < 48; index++)
        {
            var vram = Bytes(65536, ref seed);
            var cgram = Bytes(512, ref seed);
            var oam = Bytes(544, ref seed);
            var layers = new EffectMode0Layer[4];
            for (var layer = 0; layer < layers.Length; layer++)
                layers[layer] = new EffectMode0Layer((byte)Next(ref seed), (byte)(Next(ref seed) & 7),
                    (ushort)Next(ref seed), (ushort)Next(ref seed), ((index >> layer) & 1) != 0);
            var mask = new byte[] { 0, 1, 2, 4, 8, 16, 30, 31 }[index & 7];
            var objects = (byte)(((index & 7) << 5) | (Next(ref seed) & 31));
            var mathMask = (byte)((Next(ref seed) & 63) | 1);
            var brightness = (byte)(index % 6 == 0 ? 0 : index % 6 == 1 ? 7 : 15);
            var frame = new EffectMode0Frame(layers, mask, objects, (index & 1) != 0, brightness)
            {
                FixedSubtract = index % 5 == 1 ? index % 31 + 1 : 0,
                FixedSubtractLayers = index % 5 == 1 ? mathMask : (byte)0,
                FixedAdd = index % 5 == 2 ? index % 31 + 1 : 0,
                FixedAddLayers = index % 5 == 2 ? mathMask : (byte)0
            };
            if (index % 8 == 3)
                frame = frame with
                {
                    Rows = Enumerable.Range(0, 224).Select(row => new EffectMode0Row(
                        row is < 40 or >= 167 ? (byte)17 : row % 13 == 0 ? (byte)16 : (byte)30,
                        (byte)(row < 167 ? objects : objects ^ 1))).ToArray()
                };
            yield return new("random-" + index, vram, cgram, oam, frame, (byte)Next(ref seed), (byte)((index & 1) * 128 | ((index >> 1) & 1)));
        }
        foreach (var name in new[] { "sprite32", "tiles34", "spriteX256", "wrappedXY", "objectPriority", "rectangularFlip" })
        {
            var vram = new byte[65536];
            var cgram = new byte[512];
            var oam = new byte[544];
            for (var index = 0; index < 256; index++)
            {
                var color = (index * 97 + 123) & 32767;
                cgram[index * 2] = (byte)color;
                cgram[index * 2 + 1] = (byte)(color >> 8);
            }
            for (var tile = 0; tile < 256; tile++)
            for (var row = 0; row < 8; row++)
            {
                vram[tile * 32 + row * 2] = (byte)(0x81 | (tile & 15));
                vram[tile * 32 + row * 2 + 1] = (byte)(0x5A ^ row * 7);
                vram[tile * 32 + row * 2 + 16] = (byte)(0x3C ^ tile);
                vram[tile * 32 + row * 2 + 17] = (byte)(0xA5 ^ row);
            }
            for (var index = 0; index < 128; index++) oam[index * 4 + 1] = 0xF0;
            void Sprite(int index, int x, int y, int character, int attributes, bool large)
            {
                oam[index * 4] = (byte)x; oam[index * 4 + 1] = (byte)y;
                oam[index * 4 + 2] = (byte)character; oam[index * 4 + 3] = (byte)attributes;
                var shift = (index & 3) * 2;
                oam[512 + index / 4] |= (byte)((((x >> 8) & 1) | (large ? 2 : 0)) << shift);
            }
            var sprites = name is "sprite32" or "tiles34" or "spriteX256" ? 40 : 8;
            for (var index = 0; index < sprites; index++)
                Sprite(index, name == "spriteX256" && index < 16 ? 256 : name == "wrappedXY" ? 508 : 64 + index % 8 * 8,
                    name == "wrappedXY" ? 252 : 80, index, (index % 8 << 1) | (index % 4 << 4) | (index % 2 * 192),
                    name is "tiles34" or "spriteX256" or "wrappedXY" or "rectangularFlip");
            var selection = (byte)(name == "rectangularFlip" ? 6 << 5 : 0);
            var frame = new EffectMode0Frame([new(0, 0), new(0, 0), new(0, 0), new(0, 0)], 16, selection, false)
            {
                FixedAdd = name == "objectPriority" ? 9 : 0,
                FixedAddLayers = name == "objectPriority" ? (byte)16 : (byte)0
            };
            yield return new(name, vram, cgram, oam, frame, 0, 0);
            yield return new(name + "-rotated", vram, cgram, oam, frame, 12, 128);
        }
    }

    private static byte[] Expected(OriginalVideoMemory video, EffectMode0Frame frame, bool arena)
    {
        var layers = frame.Backgrounds.Select(layer => new OriginalMode0Layer(layer.Screen, layer.TileBase,
            layer.ScrollX, layer.ScrollY, layer.LargeTiles)).ToArray();
        var images = new Dictionary<(byte, byte), byte[]>();
        var result = new byte[256 * (arena ? 128 : 224) * 4];
        for (var outputRow = 0; outputRow < (arena ? 127 : 224); outputRow++)
        {
            var y = outputRow + (arena ? 40 : 0);
            var row = frame.Rows?[y];
            var mask = row?.MainScreen ?? frame.MainScreen;
            var objects = row?.ObjectSelection ?? frame.ObjectSelection;
            if (arena && (mask & 1) != 0) continue;
            if (arena) mask &= 30;
            if (!images.TryGetValue((mask, objects), out var image))
            {
                image = OriginalMode0Renderer.Render(video, layers, mask, objects, frame.OpaqueBackdrop,
                    frame.FixedSubtract, frame.FixedSubtractLayers, frame.FixedAdd, frame.FixedAddLayers);
                images.Add((mask, objects), image);
            }
            image.AsSpan(y * 1024, 1024).CopyTo(result.AsSpan(outputRow * 1024, 1024));
        }
        if (frame.Brightness != 15)
            for (var index = 0; index < result.Length; index++)
                if ((index & 3) != 3) result[index] = (byte)(result[index] * frame.Brightness / 15);
        return result;
    }
    private static byte[] Bytes(int length, ref uint seed)
    {
        var result = new byte[length];
        for (var index = 0; index < length; index++) result[index] = (byte)Next(ref seed);
        return result;
    }
    private static uint Next(ref uint seed)
    {
        seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5; return seed;
    }
    private static string Hash(ReadOnlySpan<byte> bytes) => Convert.ToHexString(SHA256.HashData(bytes));
    private static string Fingerprint(OriginalVideoMemory video) => JsonSerializer.Serialize(new
        { Vram = Hash(video.Vram.Span), Cgram = Hash(video.Cgram.Span), Oam = Hash(video.Oam.Span),
            video.VramControl, video.VramWordAddress, video.HdmaEnable, OamPorts = JsonSerializer.Serialize(video.OamPorts.State) });
    private static string Fingerprint(EffectVideoMemory video) => JsonSerializer.Serialize(new
        { Vram = Hash(video.Vram.Span), Cgram = Hash(video.Cgram.Span), Oam = Hash(video.Oam.Span),
            video.VramControl, video.VramWordAddress, video.HdmaEnable, OamPorts = JsonSerializer.Serialize(video.OamPorts.State) });
    private static int FirstDifference(ReadOnlySpan<byte> left, ReadOnlySpan<byte> right)
    {
        for (var index = 0; index < Math.Min(left.Length, right.Length); index++) if (left[index] != right[index]) return index;
        return left.Length == right.Length ? -1 : Math.Min(left.Length, right.Length);
    }
}
