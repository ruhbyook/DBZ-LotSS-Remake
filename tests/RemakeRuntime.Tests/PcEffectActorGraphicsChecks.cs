using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;

internal static class PcEffectActorGraphicsChecks
{
    private sealed record Fixture(int Identity, int Pose, int Variant);
    private sealed record Golden(string Memory, string Result, string? Error);

    internal static object Run(byte[] rom, string freshResources)
    {
        if (Convert.ToHexString(SHA256.HashData(rom)) != "F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C")
            throw new InvalidDataException("Qualified actor graphics source changed.");
        if (File.Exists(freshResources)) throw new IOException("Preserve earlier actor resource data.");
        var checks = 0;
        void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidDataException(message);
            checks++;
        }
        var sourceData = new OriginalEffectData(rom);
        var sourceGraphics = new OriginalBattleGraphics(rom);
        var collector = new Collector(sourceData);
        var nativeGraphics = new EffectActorGraphics(collector);
        var fixtures = new List<Fixture>();
        var goldens = new List<Golden>();
        var identities = 0;
        var exceptional = 0;
        for (var identity = 0; identity < 106; identity++)
        {
            var present = sourceGraphics.HasIdentity(identity);
            Check(present == nativeGraphics.HasIdentity(identity), "Actor identity availability differs.");
            if (!present) continue;
            identities++;
            var poses = sourceGraphics.PoseCount(identity);
            Check(poses == nativeGraphics.PoseCount(identity), "Actor pose count differs.");
            for (var pose = 0; pose < poses; pose++)
            for (var variant = 0; variant < 3; variant++)
            {
                var fixture = new Fixture(identity, pose, variant);
                fixtures.Add(fixture);
                var initial = Initial(variant);
                var sourceMemory = new EffectVmMemory(initial);
                var nativeMemory = new EffectVmMemory(initial);
                var tiles = Pattern(variant, 7);
                var scratch = Pattern(variant, 11);
                var source = Observe(sourceMemory, () => sourceGraphics.Load(identity, pose,
                    variant == 2 ? null : new OriginalActorGraphicsMemory(tiles, scratch), sourceMemory));
                var native = Observe(nativeMemory, () => nativeGraphics.Load(identity, pose,
                    variant == 2 ? null : new EffectActorGraphicsMemory(tiles, scratch), nativeMemory));
                Check(source == native, $"Actor graphics differ at {identity}/{pose}/{variant}.");
                Check(sourceMemory.Bytes.Span.SequenceEqual(nativeMemory.Bytes.Span), "Actor load scratch state differs.");
                if (source.Error is not null) exceptional++;
                if (variant < 2) Check(source.Error is null, "Initialized actor graphics load must succeed.");
                goldens.Add(source);
            }
        }

        var displayFixtures = 0;
        var displayGoldens = new List<Golden>();
        foreach (var identity in new[] { 0, 9, 51, 56, 59, 61, 66, 80, 83 })
        foreach (var lane in new[] { 0, 2, 4, 6 })
        foreach (var variant in Enumerable.Range(0, 8))
        {
            var initial = DisplayInitial(identity, lane, variant);
            var sourceMemory = new EffectVmMemory(initial);
            var nativeMemory = new EffectVmMemory(initial);
            var source = Observe(sourceMemory, () => new OriginalActorDisplay(sourceData, sourceGraphics, sourceMemory).ExecuteDisplayAndFade(lane));
            var native = Observe(nativeMemory, () => new EffectActorDisplay(collector, nativeGraphics, nativeMemory).ExecuteDisplayAndFade(lane));
            Check(source == native, $"Actor display/fade differs at {identity}/{lane}/{variant}.");
            Check(sourceMemory.Bytes.Span.SequenceEqual(nativeMemory.Bytes.Span), "Actor display/fade memory differs.");
            displayGoldens.Add(source);
            displayFixtures++;
        }

        var resources = collector.Resources();
        var serialized = JsonSerializer.SerializeToUtf8Bytes(resources);
        File.WriteAllBytes(freshResources, serialized);
        var restored = JsonSerializer.Deserialize<EffectGraphicsResource[]>(File.ReadAllBytes(freshResources))!;
        var nativeData = new EffectGraphicsData(restored);
        var replayGraphics = new EffectActorGraphics(nativeData);
        for (var index = 0; index < fixtures.Count; index++)
        {
            var fixture = fixtures[index];
            var memory = new EffectVmMemory(Initial(fixture.Variant));
            var observed = Observe(memory, () => replayGraphics.Load(fixture.Identity, fixture.Pose,
                fixture.Variant == 2 ? null : new EffectActorGraphicsMemory(Pattern(fixture.Variant, 7), Pattern(fixture.Variant, 11)), memory));
            Check(observed == goldens[index], "Serialized-resource actor replay differs.");
        }
        var displayIndex = 0;
        foreach (var identity in new[] { 0, 9, 51, 56, 59, 61, 66, 80, 83 })
        foreach (var lane in new[] { 0, 2, 4, 6 })
        foreach (var variant in Enumerable.Range(0, 8))
        {
            var memory = new EffectVmMemory(DisplayInitial(identity, lane, variant));
            var observed = Observe(memory, () => new EffectActorDisplay(nativeData, replayGraphics, memory).ExecuteDisplayAndFade(lane));
            Check(observed == displayGoldens[displayIndex++], "Serialized-resource actor display/fade differs.");
        }
        return new
        {
            Passed = true, Checks = checks, Identities = identities, PoseLoadFixtures = fixtures.Count,
            DisplayAndFadeFixtures = displayFixtures, MatchingExceptionalLoads = exceptional,
            SuccessfulDisplays = displayGoldens.Count(golden => golden.Error is null),
            MatchingExceptionalDisplays = displayGoldens.Count(golden => golden.Error is not null),
            NativeResourceReplayLoads = fixtures.Count, NativeResourceReplayDisplays = displayFixtures,
            Resources = resources.Length, ResourceBytes = resources.Sum(resource => resource.Data.Length),
            ResourcesSha256 = Convert.ToHexString(SHA256.HashData(serialized)),
            SyntheticPrivateVisualFixtures = true, ActualNativePlayerCommands = 0,
            GameWindowOpened = false, AudioDeviceOpened = false
        };
    }

    private static Golden Observe(EffectVmMemory memory, Func<object> operation)
    {
        object? result = null;
        string? error = null;
        try { result = operation(); }
        catch (Exception exception) when (exception is InvalidDataException or ArgumentOutOfRangeException or NotSupportedException)
        { error = exception.GetType().FullName + "/" + exception.Message; }
        return new(Convert.ToHexString(SHA256.HashData(memory.Bytes.Span)),
            Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(result, result?.GetType() ?? typeof(object)))), error);
    }

    private static byte[] Pattern(int variant, int multiplier)
        => Enumerable.Range(0, 8192).Select(index => variant == 0 ? (byte)0 : (byte)(index * multiplier + 17)).ToArray();

    private static byte[] Initial(int variant)
    {
        var bytes = new byte[0x20000];
        for (var index = 0; index < 256; index++) bytes[index] = (byte)(index * 3 + variant);
        return bytes;
    }

    private static byte[] DisplayInitial(int identity, int lane, int variant)
    {
        var memory = new EffectVmMemory(new byte[0x20000]);
        var actor = new[] { 0x1400, 0x1440, 0x1460, 0x1480 }[lane / 2];
        memory.WriteByte(actor + 0x20, variant == 7 ? 128 : identity);
        memory.WriteByte(actor + 0x21, 128 | (variant == 1 ? 6 : 0));
        memory.WriteByte(actor + 0x22, variant % 2 == 0 ? 0 : 0xC0);
        memory.WriteByte(actor + 0x23, 1);
        memory.WriteWord(actor + 0x24, variant < 4 ? 96 : 280);
        memory.WriteWord(actor + 0x26, variant < 4 ? 90 : 210);
        memory.WriteByte(actor + 0x29, new[] { 0, 2, 0x82, 16, 0x90, 1, 0x81, 0 }[variant]);
        memory.WriteByte(actor + 0x34, 0);
        memory.WriteByte(0x1474, variant == 5 ? 0x13 : 0);
        memory.WriteByte(0xB7, variant == 6 ? 0x49 : 0);
        memory.WriteByte(0xB9, variant == 6 ? 128 : 0);
        memory.WriteWord(0x33, 30);
        memory.WriteWord(0x35, 50);
        return memory.Bytes.ToArray();
    }

    private sealed class Collector(OriginalEffectData source) : IEffectGraphicsData
    {
        private readonly SortedDictionary<int, byte> bytes = [];
        public byte ReadByte(int address)
        {
            var value = source.ReadByte(address);
            bytes[EffectGraphicsData.Normalize(address)] = value;
            return value;
        }
        public int ReadWord(int address) => ReadByte(address) | ReadByte(address + 1) << 8;
        public int ImpactResourcePointer(byte tier)
        {
            var pointer = 0x05E0B1 + ReadByte(0x1D92B2 + tier) * 3;
            return ReadWord(pointer) | ReadByte(pointer + 2) << 16;
        }
        public EffectGraphicsResource[] Resources()
        {
            var resources = new List<EffectGraphicsResource>();
            var current = new List<byte>();
            var start = -1;
            foreach (var entry in bytes)
            {
                if (entry.Key != start + current.Count)
                {
                    if (current.Count != 0) resources.Add(new(start, EffectGraphicsResourceKind.TileGraphics, current.ToArray()));
                    current.Clear();
                    start = entry.Key;
                }
                current.Add(entry.Value);
            }
            if (current.Count != 0) resources.Add(new(start, EffectGraphicsResourceKind.TileGraphics, current.ToArray()));
            return resources.ToArray();
        }
    }
}
