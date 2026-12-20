using System.Buffers.Binary;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;

internal static class PcEffectImpactAnimationChecks
{
    public sealed record Fixture(string Kind, int Tier, int Handler, int Phase, int Side, int Variant, int Steps = 1);
    public sealed record Outcome(string Output, string? Error);
    public sealed record Golden(string ActionMemory, string Memory, string Video, Outcome Action, Outcome Upload,
        string ReadTrace, int ByteReads, int ReplacementReads);
    public sealed record Archive(Fixture[] Fixtures, Golden[] Goldens,
        EffectGraphicsResource[] Resources, EffectGraphicsReplacement[] Replacements);
    private static readonly int[] supportedHandlers = [0xE24F, 0xE253, 0xE260, 0xE2BD, 0xE2F8, 0xE31F, 0xE342, 0xE347, 0xE38E, 0xE446, 0xE565, 0xE5AA, 0xE61B, 0xE655, 0xE659, 0xE6B1, 0xE6D6, 0xE7FF, 0xE845, 0xE87F, 0xE8DC, 0xE921, 0xE97B, 0xE9A2, 0xE9D4, 0xEA0E, 0xEA52, 0xEA6F, 0xEA8C, 0xEAD0, 0xEAEB, 0xEB31, 0xEB36, 0xEC61, 0xECE4, 0xED46, 0xED4A, 0xED88, 0xEDB4, 0xEE01, 0xEE5E, 0xEE99, 0xEED4, 0xEF26, 0xEF5A, 0xEFCC, 0xF06A, 0xF0EA, 0xF0EE, 0xF119, 0xF156, 0xF167, 0xF410, 0xF480, 0xF54F, 0xF6EF, 0xF6F4, 0xF6F9, 0xF6FE, 0xF703, 0xF708, 0xF70D, 0xF712, 0xF717, 0xF76B, 0xF77A, 0xF782, 0xF7B3, 0xF7C2, 0xF7CA, 0xF820];

    internal static object Run(byte[] rom, string freshResourcesJson)
    {
        const string romPin = "F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C";
        if (Hash(rom) != romPin) throw new InvalidDataException("The qualified offline graphics input changed.");
        var output = Path.GetFullPath(freshResourcesJson);
        if (File.Exists(output))
            throw new IOException("Choose a fresh impact resource evidence path.");
        var source = new OriginalEffectData(rom);
        var collecting = new TraceReader(source.ReadByte, address =>
        {
            if (EffectGraphicsData.Normalize(address) != 0x088000) return null;
            // The qualified English asset replaces only the font conversion
            // to9000. The Core loader consumes explicit converted bytes.
            return new ReadOnlyMemory<byte>(Enumerable.Range(0, 0x1800).Select(index => source.ReadByte(0x118036 + index)).ToArray());
        });
        var fixtures = Fixtures(source).ToArray();
        var goldens = new List<Golden>();
        var observedHandlers = new HashSet<int>();
        var checks = 0;
        var exceptionalActions = 0;
        var exceptionalUploads = 0;
        var transferDescriptors = 0;
        var currentLabel = "initial";
        void Check(bool condition, string reason)
        {
            checks++;
            if (!condition) throw new InvalidDataException(currentLabel + " " + reason);
        }
        foreach (var fixture in fixtures)
        {
            var initial = Initial(fixture);
            var originalMemory = new EffectVmMemory(initial);
            var nativeMemory = new EffectVmMemory(initial);
            var videoSeed = VideoSeed(fixture.Variant);
            var originalVideo = new OriginalVideoMemory(videoSeed.Vram, videoSeed.Cgram, videoSeed.Oam);
            var nativeVideo = new EffectVideoMemory(videoSeed.Vram, videoSeed.Cgram, videoSeed.Oam);
            var originalImpact = new OriginalImpactAnimation(source, originalMemory);
            var nativeImpact = new EffectImpactAnimation(collecting, nativeMemory);
            for (var step = 0; step < fixture.Steps; step++)
            {
                currentLabel = $"Impact {fixture.Kind}/tier{fixture.Tier}/handler{fixture.Handler:X4}/phase{fixture.Phase:X2}/side{fixture.Side}/step{step}";
                collecting.ResetTrace();
                var expected = Execute(() => OriginalAction(fixture, source, originalMemory, originalImpact));
                var actual = Execute(() => NativeAction(fixture, collecting, nativeMemory, nativeImpact));
                Compare(expected, actual, "impact/load output", Check);
                var actionMemory = Hash(nativeMemory.Bytes.Span);
                Check(originalMemory.Bytes.Span.SequenceEqual(nativeMemory.Bytes.Span),
                    "full action memory differs at " + FirstDifference(originalMemory.Bytes.Span, nativeMemory.Bytes.Span));
                if (expected.Error is not null) exceptionalActions++;
                else if (fixture.Kind == "Tick" && supportedHandlers.Contains(fixture.Handler)) observedHandlers.Add(fixture.Handler);
                var expectedUpload = Execute(() => Upload(fixture, source, originalMemory, originalVideo));
                var actualUpload = Execute(() => Upload(fixture, collecting, nativeMemory, nativeVideo));
                Compare(expectedUpload, actualUpload, "ordered uploads/transfers/register writes", Check);
                if (expectedUpload.Error is not null) exceptionalUploads++;
                else
                {
                    using var uploadDocument = JsonDocument.Parse(actualUpload.Output);
                    transferDescriptors += uploadDocument.RootElement.GetProperty("Transfers").GetArrayLength();
                }
                Check(originalMemory.Bytes.Span.SequenceEqual(nativeMemory.Bytes.Span),
                    "full post-upload memory differs at " + FirstDifference(originalMemory.Bytes.Span, nativeMemory.Bytes.Span));
                Check(originalVideo.Vram.Span.SequenceEqual(nativeVideo.Vram.Span), "all65536 private VRAM bytes differ");
                Check(originalVideo.Cgram.Span.SequenceEqual(nativeVideo.Cgram.Span), "all512 private CGRAM bytes differ");
                Check(originalVideo.Oam.Span.SequenceEqual(nativeVideo.Oam.Span), "all544 private OAM bytes differ");
                Check(Video(originalVideo) == Video(nativeVideo), "private video address/latch/HDMA state differs");
                goldens.Add(new(actionMemory, Hash(nativeMemory.Bytes.Span), Video(nativeVideo), actual, actualUpload,
                    collecting.TraceHash(), collecting.ByteReads, collecting.ReplacementReads));
                AdvanceClocks(originalMemory);
                AdvanceClocks(nativeMemory);
            }
        }
        Check(supportedHandlers.All(observedHandlers.Contains),
            "implemented handlers without a successful scenario " + string.Join(',', supportedHandlers.Where(handler => !observedHandlers.Contains(handler)).Select(handler => handler.ToString("X4"))));
        var archive = new Archive(fixtures, goldens.ToArray(), collecting.Resources(), collecting.Replacements());
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        using (var stream = File.Create(output)) JsonSerializer.Serialize(stream, archive);
        Archive replay;
        using (var stream = File.OpenRead(output))
            replay = JsonSerializer.Deserialize<Archive>(stream) ?? throw new InvalidDataException("Missing collected impact assets.");
        var catalogue = new EffectGraphicsData(replay.Resources, replay.Replacements);
        var replayReader = new TraceReader(catalogue.ReadByte, catalogue.PlanarReplacement);
        var replayIndex = 0;
        foreach (var fixture in replay.Fixtures)
        {
            var memory = new EffectVmMemory(Initial(fixture));
            var seed = VideoSeed(fixture.Variant);
            var video = new EffectVideoMemory(seed.Vram, seed.Cgram, seed.Oam);
            var impact = new EffectImpactAnimation(replayReader, memory);
            for (var step = 0; step < fixture.Steps; step++)
            {
                currentLabel = $"Converted-only {fixture.Kind}/tier{fixture.Tier}/phase{fixture.Phase:X2}/side{fixture.Side}/step{step}";
                replayReader.ResetTrace();
                var action = Execute(() => NativeAction(fixture, replayReader, memory, impact));
                var actionHash = Hash(memory.Bytes.Span);
                var upload = Execute(() => Upload(fixture, replayReader, memory, video));
                var golden = replay.Goldens[replayIndex++];
                Compare(golden.Action, action, "converted-only action", Check);
                Compare(golden.Upload, upload, "converted-only upload", Check);
                Check(actionHash == golden.ActionMemory && Hash(memory.Bytes.Span) == golden.Memory,
                    "converted-only full128KiB visual memory changed");
                Check(Video(video) == golden.Video, "converted-only full video buffers or ports changed");
                Check(replayReader.ByteReads == golden.ByteReads && replayReader.ReplacementReads == golden.ReplacementReads &&
                    replayReader.TraceHash() == golden.ReadTrace, "converted-only ordered resource/replacement reads changed");
                AdvanceClocks(memory);
            }
        }
        Check(replayIndex == goldens.Count, "converted-only replay omitted a handler invocation");
        return new
        {
            Passed = true, Checks = checks, Fixtures = fixtures.Length, OriginalNativeInvocations = goldens.Count,
            ConvertedResourceOnlyReplayInvocations = replayIndex, FullVisualMemoryBytesComparedPerInvocation = 0x20000,
            PrivateVramBytesComparedPerInvocation = 65536, PrivateCgramBytesComparedPerInvocation = 512,
            PrivateOamBytesComparedPerInvocation = 544, OrderedTransferDescriptors = transferDescriptors,
            MatchingExceptionalActions = exceptionalActions, MatchingExceptionalUploads = exceptionalUploads,
            KnownHandlers = supportedHandlers, ObservedSuccessfulHandlers = observedHandlers.Order().ToArray(),
            Resources = archive.Resources.Length, ResourceBytes = archive.Resources.Sum(resource => resource.Data.Length),
            ExplicitReplacements = archive.Replacements.Select(replacement => new { replacement.Address, Bytes = replacement.Data.Length, Sha256 = Hash(replacement.Data) }).ToArray(),
            ResourcesJson = output, ResourcesSha256 = FileHash(output), SourceRomSha256 = romPin,
            ReferenceAssemblySha256 = FileHash(typeof(OriginalImpactAnimation).Assembly.Location),
            CoreAssemblySha256 = FileHash(typeof(EffectImpactAnimation).Assembly.Location),
            OriginalImpactModified = false, OriginalOrderedReadTraceAvailable = false,
            NativeOrderedResourceReadsCompared = true, SyntheticPrivateVisualFixtures = true,
            ActualNativePlayerCommands = 0, CpuFallbackCalls = 0, GameWindowOpened = false, AudioDeviceOpened = false
        };
    }

    private static IEnumerable<Fixture> Fixtures(OriginalEffectData source)
    {
        var phases = new[] { 0x80, 0x81, 0x82, 0x83, 0x8A, 0x9E, 0xBC, 0xFF };
        for (var tier = 0; tier < 156; tier++)
        {
            var handler = source.ReadWord(0x05E117 + tier * 2);
            foreach (var phase in phases)
            for (var side = 0; side < 2; side++)
                yield return new("Tick", tier, handler, phase, side, (tier + phase + side) & 255);
            yield return new("Load", tier, handler, 0x80, 0, tier);
        }
        foreach (var handler in supportedHandlers)
        {
            var tier = Enumerable.Range(0, 156).First(index => source.ReadWord(0x05E117 + index * 2) == handler);
            for (var side = 0; side < 2; side++) yield return new("Tick", tier, handler, 0x80, side, side, 4);
        }
        foreach (var side in new[] { 0, 1 })
        foreach (var lane in new[] { 0, 1, 2, 3, 4, 0x10, 0x11 }) yield return new("Start", 5, 0, 0x80, side, lane);
        foreach (var side in new[] { 0, 1 })
        foreach (var phase in new[] { 0, 0x80, 0x81, 0xFF })
        foreach (var moving in new[] { 0, 1 }) yield return new("Side", 5, 0xFF33, phase, side, moving);
        foreach (var control in new[] { 0, 1, 2, 3, 4, 8, 12, 15 }) yield return new("Transfer", 5, 0, 0x80, 0, control);
        foreach (var control in new[] { 0, 8, 15 }) yield return new("TimedTransfer", 5, 0, 0x80, 0, control);
        yield return new("FullTransfer", 5, 0, 0x80, 0, 0);
        yield return new("BadQueue", 5, 0, 0x80, 0, 0);
        yield return new("BadBus", 5, 0, 0x80, 0, 0);
        yield return new("Font", 5, 0, 0x80, 0, 0);
        yield return new("FontUnreplaced", 5, 0, 0x80, 0, 0);
        yield return new("Inactive", 5, 0, 0, 0, 0);
        yield return new("Tick", 156, -1, 0x80, 0, 0);
    }

    private static byte[] Initial(Fixture fixture)
    {
        var bytes = new byte[0x20000];
        for (var index = 0x9000; index < bytes.Length; index++) bytes[index] = (byte)((index * 73 + 19) ^ (index >> 5));
        for (var index = 0x200; index < 0x620; index++) bytes[index] = (byte)(index * 29 + fixture.Variant);
        void B(int address, int value) => bytes[address] = unchecked((byte)value);
        void W(int address, int value) => BinaryPrimitives.WriteUInt16LittleEndian(bytes.AsSpan(address, 2), unchecked((ushort)value));
        var active = fixture.Side == 0 ? 0x1400 : 0x1440;
        foreach (var address in new[] { 0x1400, 0x1440 })
        {
            B(address, 0xC0); B(address + 1, address == 0x1400 ? 0 : 14);
            B(address + 0x20, address == 0x1400 ? 0 : 14);
            B(address + 0x21, (fixture.Variant & 3) == 0 ? 2 : 0x19);
            B(address + 0x34, new[] { 0, 3, 5, 7, 24 }[fixture.Variant % 5]);
            W(address + 0x24, 0x80); W(address + 0x26, 0x60); W(address + 0x37, 0x78);
        }
        B(0x14C2, fixture.Side); W(0x20, active); W(0x2F, 0x1234); W(0x31, 0x5678);
        B(0x0E, 0xA8); B(6, 0x5A); W(0x70F, 0xABCD); W(0x711, 0x1234); W(0x713, 0xFFFF);
        W(0x4F, fixture.Variant == 255 ? 65535 : fixture.Variant); W(0x51, fixture.Variant == 255 ? 65535 : fixture.Variant * 3);
        W(0x55, (fixture.Variant & 8) == 0 ? 0 : 0x1FC); W(0xA8, (fixture.Variant & 1) == 0 ? 0 : 0x8180);
        B(0x1540, fixture.Tier); B(0x1541, fixture.Kind == "Start" ? fixture.Variant : 2);
        B(0x1546, fixture.Kind == "Inactive" ? 0 : fixture.Phase); B(0x1548, fixture.Variant & 3);
        B(0x14CC, fixture.Variant % 5); W(0x14CD, fixture.Variant % 5); B(0x14D4, fixture.Variant & 3);
        B(0xB7, new[] { 0x20, 0x28, 0x3B, 0x50, 0x54, 0x55, 0x5A }[fixture.Variant % 7]);
        B(0xB9, (fixture.Variant & 1) == 0 ? 0 : 0x81); B(0xB0, 0x10); B(0x1D6, (fixture.Variant & 4) == 0 ? 0 : 0x60);
        B(0x1558, 0x80); B(0x1559, (fixture.Variant & 1) == 0 ? 0 : 8); W(0x155A, 0x60); W(0x155C, 0x80);
        B(0x1560, 0x80); W(0x1562, 0x60); W(0x1564, 0x80); B(0x1569, 0); W(0x156A, 0x60); W(0x156C, 0x80);
        W(0x17DB, (fixture.Variant & 1) == 0 ? 0x100 : 0xFF00); W(0x17DD, 0x100);
        B(0x715, 1); B(0x62, 0x18); B(0xBA, (fixture.Variant & 2) == 0 ? 0 : 0x80);
        if (fixture.Kind == "Side") B(0x1551, fixture.Phase);
        void Queue(int descriptor, int control, int bank, int source, int length)
        {
            B(descriptor, control); W(descriptor + 1, 0x7FF0); W(descriptor + 3, source); B(descriptor + 5, bank); W(descriptor + 6, length);
        }
        if (fixture.Kind is "Transfer" or "TimedTransfer")
        {
            Queue(0x800, 0x80 | fixture.Variant, fixture.Variant == 15 ? 0x90 : 0x7F,
                fixture.Variant == 15 ? 0x82BD : 0xFFF8, 32);
            Queue(0x808, 0x81, (fixture.Variant & 1) == 0 ? 0 : 0x80, 0x100, 16);
        }
        if (fixture.Kind == "FullTransfer") Queue(0x800, 0x80, 0x7E, 0, 0);
        if (fixture.Kind == "BadQueue")
        {
            for (var address = 0x800; address < 0xB00; address += 8) Queue(address, 0x80, 0x7F, 0, 8);
            B(0xB00, 0xC0);
        }
        if (fixture.Kind == "BadBus") Queue(0x800, 0x80, 0x40, 0x8000, 8);
        return bytes;
    }

    private static object OriginalAction(Fixture fixture, OriginalEffectData source, EffectVmMemory memory, OriginalImpactAnimation impact)
        => fixture.Kind switch
        {
            "Tick" or "Inactive" => impact.ExecuteTick(), "Side" => impact.ExecuteSideLaneTick(),
            "Load" => impact.LoadTierGraphics((byte)fixture.Tier), "Start" => impact.StartTierGraphics((byte)fixture.Tier),
            "Font" or "FontUnreplaced" => LoadOriginalFont(source, memory, fixture.Kind == "Font" ? 0x9000 : 0x10000),
            _ => Array.Empty<EffectVideoWrite>()
        };
    private static object NativeAction(Fixture fixture, IEffectGraphicsData data, EffectVmMemory memory, EffectImpactAnimation impact)
    {
        if (fixture.Kind is "Font" or "FontUnreplaced")
        {
            var destination = fixture.Kind == "Font" ? 0x9000 : 0x10000;
            new EffectGraphicsResourceLoader(data, memory).LoadPlanar(0x088000, destination);
            return new { Resource = 0x088000, Destination = destination };
        }
        return fixture.Kind switch
        {
            "Tick" or "Inactive" => impact.ExecuteTick(), "Side" => impact.ExecuteSideLaneTick(),
            "Load" => impact.LoadTierGraphics((byte)fixture.Tier), "Start" => impact.StartTierGraphics((byte)fixture.Tier),
            _ => Array.Empty<EffectVideoWrite>()
        };
    }
    private static object LoadOriginalFont(OriginalEffectData data, EffectVmMemory memory, int destination)
    {
        var type = typeof(OriginalImpactAnimation).Assembly.GetType("DbzLotss.RemakeGame.OriginalGraphicsResourceLoader", true)!;
        var loader = Activator.CreateInstance(type, BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, [data, memory], null)!;
        try { type.GetMethod("LoadPlanar")!.Invoke(loader, [0x088000, destination]); }
        catch (TargetInvocationException error) when (error.InnerException is { } inner)
        { ExceptionDispatchInfo.Capture(inner).Throw(); throw; }
        return new { Resource = 0x088000, Destination = destination };
    }
    private static object Upload(Fixture fixture, OriginalEffectData data, EffectVmMemory memory, OriginalVideoMemory video)
    {
        var callbacks = new List<EffectVideoWrite>();
        var transfers = new OriginalVideoTransfers(data, memory, video);
        var upload = fixture.Kind == "TimedTransfer"
            ? transfers.ExecuteTimedUpload(write => callbacks.Add(new(write.Address, write.Value)))
            : transfers.ExecuteBlankingUpload();
        return new
        {
            upload.PaletteUploaded, Transfers = upload.Transfers.Select(transfer => new EffectVramTransfer(transfer.Descriptor,
                transfer.Control, transfer.SourceBank, transfer.SourceAddress, transfer.DestinationWord, transfer.Length)).ToArray(),
            RegisterWrites = upload.RegisterWrites.Select(write => new EffectVideoWrite(write.Address, write.Value)).ToArray(),
            CallbackWrites = callbacks.ToArray()
        };
    }
    private static object Upload(Fixture fixture, IEffectGraphicsData data, EffectVmMemory memory, EffectVideoMemory video)
    {
        var callbacks = new List<EffectVideoWrite>();
        var transfers = new EffectVideoTransfers(data, memory, video);
        var upload = fixture.Kind == "TimedTransfer" ? transfers.ExecuteTimedUpload(callbacks.Add) : transfers.ExecuteBlankingUpload();
        return new { upload.PaletteUploaded, upload.Transfers, upload.RegisterWrites, CallbackWrites = callbacks.ToArray() };
    }
    private static Outcome Execute(Func<object> action)
    {
        try { return new(JsonSerializer.Serialize(action()), null); }
        catch (Exception error) when (error is InvalidDataException or NotSupportedException or ArgumentOutOfRangeException or IndexOutOfRangeException)
        { return new("null", error.GetType().FullName + " " + error.Message); }
    }
    private static void Compare(Outcome expected, Outcome actual, string label, Action<bool, string> check)
        => check(expected.Error == actual.Error && expected.Output == actual.Output, label + " differs " + expected.Error + "/" + actual.Error);
    private static void AdvanceClocks(EffectVmMemory memory)
    {
        memory.WriteWord(0x4F, memory.ReadWord(0x4F) + 1);
        memory.WriteWord(0x51, memory.ReadWord(0x51) + 1);
    }
    private static (byte[] Vram, byte[] Cgram, byte[] Oam) VideoSeed(int variant)
        => (Enumerable.Range(0, 65536).Select(index => (byte)(index * 13 + variant)).ToArray(),
            Enumerable.Range(0, 512).Select(index => (byte)(index * 17 + variant)).ToArray(),
            Enumerable.Range(0, 544).Select(index => (byte)(index * 23 + variant)).ToArray());
    private static string Video(OriginalVideoMemory video) => JsonSerializer.Serialize(new
    {
        Vram = Hash(video.Vram.Span), Cgram = Hash(video.Cgram.Span), Oam = Hash(video.Oam.Span),
        video.VramControl, video.VramWordAddress, OamPorts = JsonSerializer.Serialize(video.OamPorts.State), video.HdmaEnable
    });
    private static string Video(EffectVideoMemory video) => JsonSerializer.Serialize(new
    {
        Vram = Hash(video.Vram.Span), Cgram = Hash(video.Cgram.Span), Oam = Hash(video.Oam.Span),
        video.VramControl, video.VramWordAddress, OamPorts = JsonSerializer.Serialize(video.OamPorts.State), video.HdmaEnable
    });
    private static int FirstDifference(ReadOnlySpan<byte> left, ReadOnlySpan<byte> right)
    {
        for (var index = 0; index < Math.Min(left.Length, right.Length); index++) if (left[index] != right[index]) return index;
        return left.Length == right.Length ? -1 : Math.Min(left.Length, right.Length);
    }
    private static string Hash(ReadOnlySpan<byte> bytes) => Convert.ToHexString(SHA256.HashData(bytes));
    private static string FileHash(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    private sealed class TraceReader(Func<int, byte> read, Func<int, ReadOnlyMemory<byte>?> replacement) : IEffectGraphicsData
    {
        private readonly SortedDictionary<int, byte> resources = [];
        private readonly Dictionary<int, byte[]> replacements = [];
        private readonly MemoryStream trace = new();
        public int ByteReads { get; private set; }
        public int ReplacementReads { get; private set; }
        public void ResetTrace() { trace.SetLength(0); ByteReads = 0; ReplacementReads = 0; }
        public byte ReadByte(int address)
        {
            var value = read(address);
            var normalized = EffectGraphicsData.Normalize(address);
            if (resources.TryGetValue(normalized, out var prior) && prior != value)
                throw new InvalidDataException("Graphics asset changed during collection.");
            resources[normalized] = value;
            Span<byte> entry = stackalloc byte[6];
            entry[0] = 0; BinaryPrimitives.WriteInt32LittleEndian(entry[1..], normalized); entry[5] = value;
            trace.Write(entry); ByteReads++; return value;
        }
        public int ReadWord(int address) => ReadByte(address) | ReadByte(address + 1) << 8;
        public int ImpactResourcePointer(byte tier)
        {
            var resource = ReadByte(0x1D92B2 + tier);
            var pointer = 0x05E0B1 + resource * 3;
            return ReadWord(pointer) | ReadByte(pointer + 2) << 16;
        }
        public ReadOnlyMemory<byte>? PlanarReplacement(int address)
        {
            var value = replacement(address);
            var normalized = EffectGraphicsData.Normalize(address);
            Span<byte> entry = stackalloc byte[9];
            entry[0] = 1; BinaryPrimitives.WriteInt32LittleEndian(entry[1..], normalized);
            BinaryPrimitives.WriteInt32LittleEndian(entry[5..], value?.Length ?? -1); trace.Write(entry);
            if (value is { } bytes)
            {
                if (replacements.TryGetValue(normalized, out var prior) && !prior.AsSpan().SequenceEqual(bytes.Span))
                    throw new InvalidDataException("Graphics replacement changed during collection.");
                replacements[normalized] = bytes.ToArray(); trace.Write(bytes.Span);
            }
            ReplacementReads++; return value;
        }
        public string TraceHash() => Hash(trace.GetBuffer().AsSpan(0, checked((int)trace.Length)));
        public EffectGraphicsReplacement[] Replacements() => replacements.OrderBy(item => item.Key)
            .Select(item => new EffectGraphicsReplacement(item.Key, item.Value)).ToArray();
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
                    start = item.Key; bytes.Clear();
                }
                bytes.Add(item.Value);
            }
            if (bytes.Count != 0) result.Add(new(start, EffectGraphicsResourceKind.LookupTable, bytes.ToArray()));
            return result.ToArray();
        }
    }
}
