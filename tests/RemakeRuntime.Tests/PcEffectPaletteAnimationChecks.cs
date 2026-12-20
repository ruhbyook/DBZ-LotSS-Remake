using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;

internal static class PcEffectPaletteAnimationChecks
{
    private sealed record Fixture(byte[] Tiers, int Clock, int Side, int Flash, int Background, int Variant);
    private sealed record Expected(string MemoryHash, string TickHash, string? Error, string ReadHash, int Reads);
    private static readonly int[] handlers = [0xFB89, 0xFBF2, 0xFB8C, 0xFB91, 0xFB9E, 0xFBA4,
        0xFBAA, 0xFBB2, 0xFBBA, 0xFBF5, 0xFBFB, 0xFC09, 0xFC11, 0xFC1A, 0xFC24, 0xFC36,
        0xFC43, 0xFC59, 0xFC6F, 0xFC76, 0xFC8C, 0xFC91, 0xFCAA, 0xFCB3, 0xFCBC, 0xFCC5, 0xFCCE];

    internal static object Run(byte[] rom, string actualSource, string clockSource, string freshResourcesJson)
    {
        var checks = 0;
        void Check(bool value, string reason)
        {
            checks++;
            if (!value) throw new InvalidDataException(reason);
        }
        Check(Hash(rom) == "F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C",
            "Qualified offline graphics input changed.");
        Check(!File.Exists(freshResourcesJson), "Preserve previous collected graphics resources.");
        var source = new OriginalEffectData(rom);
        var collecting = new TraceReader(source.ReadByte);
        var expected = new List<Expected>();
        var observedHandlers = new HashSet<int>();
        var exceptional = 0;
        foreach (var fixture in Fixtures(source))
        {
            var initial = Initial(fixture);
            var originalMemory = new EffectVmMemory(initial);
            var nativeMemory = new EffectVmMemory(initial);
            collecting.ResetTrace();
            var original = Execute(() => new OriginalPaletteAnimation(source, originalMemory).ExecuteTick());
            var native = Execute(() => new EffectPaletteAnimation(collecting, nativeMemory).ExecuteTick());
            Check(original.Error == native.Error, "Palette exception or unsupported-handler behavior differs.");
            Check(original.Tick == native.Tick, "Ordered palette copies or tick flags differ.");
            Check(originalMemory.Bytes.Span.SequenceEqual(nativeMemory.Bytes.Span), "Palette tick changed private visual memory differently.");
            foreach (var tier in fixture.Tiers.Where(tier => tier is > 0 and < 156))
                observedHandlers.Add(source.ReadWord(0x05FA51 + tier * 2));
            if (original.Error is not null) exceptional++;
            expected.Add(new(Hash(nativeMemory.Bytes.Span), Hash(System.Text.Encoding.UTF8.GetBytes(native.Tick)),
                native.Error, collecting.TraceHash(), collecting.ReadCount));
        }
        var capturedGoldens = FixedGoldens(collecting, actualSource, clockSource, Check);
        var resources = collecting.Resources();
        var json = JsonSerializer.SerializeToUtf8Bytes(resources);
        File.WriteAllBytes(freshResourcesJson, json);
        var decoded = JsonSerializer.Deserialize<EffectGraphicsResource[]>(File.ReadAllBytes(freshResourcesJson))!;
        var catalogue = new EffectGraphicsData(decoded);
        var replayReader = new TraceReader(catalogue.ReadByte);
        var replayed = 0;
        foreach (var fixture in Fixtures(source))
        {
            var memory = new EffectVmMemory(Initial(fixture));
            replayReader.ResetTrace();
            var tick = Execute(() => new EffectPaletteAnimation(replayReader, memory).ExecuteTick());
            var prior = expected[replayed++];
            Check(tick.Error == prior.Error && Hash(System.Text.Encoding.UTF8.GetBytes(tick.Tick)) == prior.TickHash,
                "Converted-resource-only replay changed the ordered copy result.");
            Check(Hash(memory.Bytes.Span) == prior.MemoryHash, "Converted-resource-only replay changed full private visual memory.");
            Check(replayReader.ReadCount == prior.Reads && replayReader.TraceHash() == prior.ReadHash,
                "Converted-resource-only replay changed the ordered normalized byte read trace.");
        }
        var replayGoldens = FixedGoldens(catalogue, actualSource, clockSource, Check);
        Check(JsonSerializer.Serialize(capturedGoldens) == JsonSerializer.Serialize(replayGoldens),
            "Retained source goldens changed through converted resource replay.");
        var missing = handlers.Where(handler => !observedHandlers.Contains(handler)).ToArray();
        return new { Passed = missing.Length == 0, Checks = checks, OriginalNativeTicks = expected.Count,
            RomlessNativeReplayTicks = replayed, FullVisualMemoryBytesComparedPerTick = 8192,
            MatchingExceptionalTicks = exceptional, KnownHandlers = handlers, ObservedHandlers = observedHandlers.Order().ToArray(),
            MissingHandlerScenarios = missing, Resources = resources.Length, ResourceBytes = resources.Sum(resource => resource.Data.Length),
            ResourcesSha256 = Hash(json), CapturedGoldens = capturedGoldens,
            OriginalPaletteClassModified = false, OriginalOrderedReadTraceAvailable = false,
            NativeOrderedByteReadsCompared = true, ActualNativePlayerCommands = 0,
            SyntheticPrivateVisualFixtures = true, GameWindowOpened = false, AudioDeviceOpened = false };
    }

    private static (string Tick, string? Error) Execute(Func<object> execute)
    {
        try { return (JsonSerializer.Serialize(execute()), null); }
        catch (Exception error) when (error is InvalidDataException or NotSupportedException or ArgumentOutOfRangeException)
        { return ("null", error.GetType().FullName + " " + error.Message); }
    }

    private static IEnumerable<Fixture> Fixtures(OriginalEffectData source)
    {
        for (var tier = 1; tier < 156; tier++)
            for (var clock = 0; clock < 256; clock++)
                for (var side = 0; side < 2; side++)
                {
                    var lanes = new byte[4];
                    lanes[(clock >> 3) & 3] = (byte)tier;
                    yield return new(lanes, clock, side, 0, (clock >> 1) & 14, clock);
                }
        var shared = new[] { 0xFB8C, 0xFB91, 0xFC11, 0xFC1A }.Select(handler =>
            Enumerable.Range(1, 155).First(tier => source.ReadWord(0x05FA51 + tier * 2) == handler)).Select(tier => (byte)tier).ToArray();
        foreach (var flash in new[] { 0, 1, 2, 255 })
            for (var clock = 0; clock < 256; clock++)
                for (var side = 0; side < 2; side++)
                    yield return new(shared, clock, side, flash, (clock >> 1) & 14, clock);
        yield return new(new byte[4], 0, 0, 0, 0, 0);
        yield return new([156, 0, 0, 0], 255, 0, 0, 14, 0);
        yield return new([0, 0, 0, 255], 255, 1, 0, 14, 0);
    }

    private static byte[] Initial(Fixture fixture)
    {
        var memory = new byte[8192];
        for (var index = 0; index < memory.Length; index++) memory[index] = (byte)((index * 73 + 19) ^ (index >> 5));
        fixture.Tiers.CopyTo(memory, 0x1502);
        memory[0x14C2] = (byte)fixture.Side;
        memory[0x51] = (byte)fixture.Clock;
        memory[0x4F] = 173;
        memory[0xB0] = (byte)fixture.Background;
        memory[0xB7] = fixture.Variant % 19 == 0 ? (byte)0x48 : (byte)0x32;
        memory[0x1E7] = (byte)(fixture.Variant & 1);
        memory[0x153D] = (byte)fixture.Flash;
        memory[0x715] = 255;
        var active = fixture.Side == 0 ? 0x1400 : 0x1440;
        memory[active + 0x34] = (byte)((fixture.Variant >> 3) & 31);
        memory[active + 0x12] = fixture.Variant % 17 == 0 ? (byte)0x29 : (byte)49;
        memory[active + 0x20] = (byte)((fixture.Variant % 17) switch { 1 => 0x4B, 2 => 0x4F, 3 => 0x2B, _ => 56 });
        memory[active + 0x1B] = fixture.Variant % 11 == 0 ? (byte)6 : (byte)(fixture.Variant & 7);
        return memory;
    }

    private static object FixedGoldens(IEffectGraphicsData data, string actualPath, string clocksPath, Action<bool, string> check)
    {
        var copied = 0;
        var ramMirrorBytes = 0;
        var cgram = 0;
        var finalTicksWithoutNextDraw = 0;
        var unknownFlashBytes = 0;
        foreach (var (path, pin) in new[] {
            (actualPath, "7A08A14E1EB47630DD18A0DDDD4D79D8A7C7AC8CA77DBC97F8B4F5E2056A07AC"),
            (clocksPath, "52D526E0DF9B3B16EC5D0684DB30084520F475EC1C60673E4C4805B9C1B89F7B") })
        {
            var bytes = File.ReadAllBytes(path);
            check(Hash(bytes) == pin, "Retained palette golden source changed.");
            using var document = JsonDocument.Parse(bytes);
            check(document.RootElement.GetProperty("Passed").GetBoolean(), "Retained palette golden source did not pass.");
            foreach (var row in document.RootElement.GetProperty("Cases").EnumerateArray())
            {
                var events = row.GetProperty("PaletteEvents").EnumerateArray().ToDictionary(value => value.GetProperty("AfterFrame").GetInt32());
                var draws = row.GetProperty("DrawComponents");
                foreach (var tick in row.GetProperty("PaletteCopies").EnumerateArray())
                {
                    var frame = tick.GetProperty("AfterFrame").GetInt32();
                    var expected = new byte[512];
                    var known = new bool[512];
                    foreach (var copy in tick.GetProperty("Copies").EnumerateArray())
                    {
                        var source = copy.GetProperty("Source").GetInt32();
                        var destination = copy.GetProperty("Destination").GetInt32() - 0x200;
                        var length = copy.GetProperty("Length").GetInt32();
                        for (var index = 0; index < length; index++)
                        {
                            var address = source + index;
                            var isRam = (address & 65535) < 0x2000 && ((address >> 16) & 127) < 0x40;
                            known[destination + index] = !isRam;
                            if (isRam) ramMirrorBytes++;
                            else expected[destination + index] = data.ReadByte(address);
                        }
                    }
                    var background = tick.GetProperty("ActiveLayers").GetInt32() & 14;
                    if (background != 0)
                    {
                        var offset = (background & 8) != 0 ? 0xC0 : (background & 4) != 0 ? 0x80 : 0x40;
                        for (var index = 0; index < 2; index++) { expected[index] = expected[offset + index]; known[index] = known[offset + index]; }
                    }
                    if (events.TryGetValue(frame, out var paletteEvent) && paletteEvent.GetProperty("Flashed").GetBoolean())
                    {
                        for (var index = 0x40; index < 0x100; index++) { known[index] = false; unknownFlashBytes++; }
                        known[0] = known[1] = false;
                    }
                    var observed = tick.GetProperty("PaletteRam").GetBytesFromBase64();
                    check(observed.Length == 512, "Retained same-boundary palette RAM length changed.");
                    for (var index = 0; index < 512; index++)
                        if (known[index]) { check(expected[index] == observed[index], "Retained resource-copy palette byte differs at " + frame + "/" + index); copied++; }
                    if (frame + 1 >= draws.GetArrayLength()) { finalTicksWithoutNextDraw++; continue; }
                    var next = draws[frame + 1].GetProperty("Components").GetProperty("PaletteState").GetProperty("Cgram").GetBytesFromBase64();
                    for (var index = 0; index < 512; index++)
                        if (known[index]) { check(next[index] == (expected[index] & ((index & 1) == 0 ? 255 : 127)), "Retained next-draw CGRAM byte differs at " + frame + "/" + index); cgram++; }
                }
            }
        }
        return new { KnownResourcePaletteBytes = copied, KnownNextDrawCgramBytes = cgram,
            UnknownLowMemoryCopyBytesNotSeededFromOutput = ramMirrorBytes,
            FlashBytesWithoutFullInputState = unknownFlashBytes, FinalTicksWithoutNextCapturedCgram = finalTicksWithoutNextDraw };
    }

    private static string Hash(ReadOnlySpan<byte> bytes) => Convert.ToHexString(SHA256.HashData(bytes));

    private sealed class TraceReader(Func<int, byte> read) : IEffectGraphicsData
    {
        private readonly SortedDictionary<int, byte> resources = [];
        private readonly MemoryStream trace = new();
        public int ReadCount { get; private set; }
        public void ResetTrace() { trace.SetLength(0); ReadCount = 0; }
        public byte ReadByte(int address)
        {
            var value = read(address);
            var normalized = EffectGraphicsData.Normalize(address);
            if (resources.TryGetValue(normalized, out var prior) && prior != value) throw new InvalidDataException("Graphics lookup changed during collection.");
            resources[normalized] = value;
            Span<byte> entry = stackalloc byte[5];
            BinaryPrimitives.WriteInt32LittleEndian(entry, normalized);
            entry[4] = value;
            trace.Write(entry);
            ReadCount++;
            return value;
        }
        public int ReadWord(int address) => ReadByte(address) | ReadByte(address + 1) << 8;
        public int ImpactResourcePointer(byte tier) => throw new InvalidOperationException("Palette animation does not read impact resources.");
        public string TraceHash() => Hash(trace.GetBuffer().AsSpan(0, checked((int)trace.Length)));
        public EffectGraphicsResource[] Resources()
        {
            var result = new List<EffectGraphicsResource>();
            var start = -1;
            var bytes = new List<byte>();
            foreach (var item in resources)
            {
                if (start < 0 || item.Key != start + bytes.Count)
                {
                    if (bytes.Count != 0) result.Add(new(start, EffectGraphicsResourceKind.LookupTable, bytes.ToArray()));
                    start = item.Key;
                    bytes.Clear();
                }
                bytes.Add(item.Value);
            }
            if (bytes.Count != 0) result.Add(new(start, EffectGraphicsResourceKind.LookupTable, bytes.ToArray()));
            return result.ToArray();
        }
    }
}
