using System.Buffers.Binary;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;

internal static class PcEffectPresentationServicesChecks
{
    public sealed record Fixture(string Kind, int Side = 0, int Value = 0, int Variant = 0);
    public sealed record Outcome(string Result, string[] Events, string? Error);
    public sealed record Golden(string ActionMemory, string Memory, string Video, Outcome Action,
        Outcome Upload, string ReadTrace, int ByteReads, int ReplacementReads);
    public sealed record Archive(Fixture[] Fixtures, Golden[] Goldens,
        EffectGraphicsResource[] Resources, EffectGraphicsReplacement[] Replacements);

    internal static object Run(byte[] rom, string freshResourcesJson)
    {
        const string sourcePin = "F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C";
        if (Hash(rom) != sourcePin) throw new InvalidDataException("The qualified offline graphics input changed.");
        var path = Path.GetFullPath(freshResourcesJson);
        if (File.Exists(path)) throw new IOException("Choose a fresh callback resource evidence path.");
        var source = new OriginalEffectData(rom);
        var collecting = new TraceReader(source.ReadByte, address =>
            EffectGraphicsData.Normalize(address) == 0x088000
                ? new ReadOnlyMemory<byte>(Enumerable.Range(0, 0x1800).Select(index => source.ReadByte(0x118036 + index)).ToArray())
                : (ReadOnlyMemory<byte>?)null);
        var fixtures = Fixtures().ToArray();
        var goldens = new List<Golden>();
        var checks = 0;
        var exceptions = 0;
        var events = 0;
        var current = "initial";
        void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidDataException(current + " " + message);
        }
        foreach (var fixture in fixtures)
        {
            current = JsonSerializer.Serialize(fixture);
            var initial = Initial(fixture);
            var originalMemory = new EffectVmMemory(initial);
            var nativeMemory = new EffectVmMemory(initial);
            var originalVideo = new OriginalVideoMemory();
            var nativeVideo = new EffectVideoMemory();
            collecting.ResetTrace();
            var expected = Execute(output => SourceAction(fixture, source, originalMemory, output));
            var actual = Execute(output => NativeAction(fixture, collecting, nativeMemory, output));
            Compare(expected, actual, "callback result/ordered events/exception", Check);
            var expectedRefusal = fixture.Kind is "UiUnsupported" or "UiBadLayout" or "ScriptNoDefeated" or "ScriptBadId" ||
                fixture.Kind == "Sound" && fixture.Value is < 0 or > 255;
            Check((expected.Error is not null) == expectedRefusal, "source callback did not take its intended success/refusal path");
            if (fixture.Kind == "Message")
                Check(actual.Events.Length == (fixture.Value == 0xCA ? 7 : 1), "message multiplication/text event count differs");
            Check(originalMemory.Bytes.Span.SequenceEqual(nativeMemory.Bytes.Span),
                "full callback memory differs at " + FirstDifference(originalMemory.Bytes.Span, nativeMemory.Bytes.Span));
            var actionHash = Hash(nativeMemory.Bytes.Span);
            var expectedUpload = Execute(_ => Upload(source, originalMemory, originalVideo));
            var actualUpload = Execute(_ => Upload(collecting, nativeMemory, nativeVideo));
            Compare(expectedUpload, actualUpload, "queued uploads", Check);
            Check(expectedUpload.Error is null, "source post-callback transfer queue is malformed");
            Check(originalMemory.Bytes.Span.SequenceEqual(nativeMemory.Bytes.Span),
                "full post-upload memory differs at " + FirstDifference(originalMemory.Bytes.Span, nativeMemory.Bytes.Span));
            Check(Video(originalVideo) == Video(nativeVideo), "private video buffers or port state differ");
            goldens.Add(new(actionHash, Hash(nativeMemory.Bytes.Span), Video(nativeVideo), actual,
                actualUpload, collecting.TraceHash(), collecting.ByteReads, collecting.ReplacementReads));
            if (actual.Error is not null) exceptions++;
            events += actual.Events.Length;
        }
        var archive = new Archive(fixtures, goldens.ToArray(), collecting.Resources(), collecting.Replacements());
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using (var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write))
            JsonSerializer.Serialize(stream, archive);
        var replay = Replay(path);
        return new
        {
            Passed = true, Checks = checks, SourceNativeCases = fixtures.Length,
            MatchingExceptionalCallbacks = exceptions, OrderedPresentationEvents = events,
            CasesByKind = fixtures.GroupBy(fixture => fixture.Kind).Select(group => new { Kind = group.Key, Cases = group.Count() }),
            FullPrivateMemoryBytesPerComparison = 0x20000,
            PrivateVideoBytesPerComparison = 65536 + 512 + 544,
            Resources = archive.Resources.Length, ResourceBytes = archive.Resources.Sum(resource => resource.Data.Length),
            ExplicitReplacements = archive.Replacements.Select(item => new { item.Address, Bytes = item.Data.Length, Sha256 = Hash(item.Data) }),
            Replay = replay, ResourcesJson = path, ResourcesSha256 = FileHash(path),
            SourceRomSha256 = sourcePin,
            ReferenceAssemblySha256 = FileHash(typeof(OriginalEffectData).Assembly.Location),
            CoreAssemblySha256 = FileHash(typeof(EffectActorPresentationServices).Assembly.Location),
            SourceCallbacksModified = false, SourceOrderedResourceTraceAvailable = false,
            NativeResourceTraceReplayed = true, PrivateSyntheticVisualFixtures = true,
            TimedTextPlaybackCovered = false, TextRequestsObserved = true,
            ActualPlayerCommands = 0, CpuFallbackCalls = 0, GameWindowOpened = false, AudioDeviceOpened = false
        };
    }

    internal static object Replay(string resourcesJson)
    {
        Archive archive;
        using (var stream = File.OpenRead(resourcesJson))
            archive = JsonSerializer.Deserialize<Archive>(stream) ?? throw new InvalidDataException("Missing callback evidence.");
        if (archive.Fixtures.Length != archive.Goldens.Length)
            throw new InvalidDataException("Callback evidence case count differs.");
        var catalogue = new EffectGraphicsData(archive.Resources, archive.Replacements);
        var reader = new TraceReader(catalogue.ReadByte, catalogue.PlanarReplacement);
        var checks = 0;
        for (var index = 0; index < archive.Fixtures.Length; index++)
        {
            var fixture = archive.Fixtures[index];
            var golden = archive.Goldens[index];
            var memory = new EffectVmMemory(Initial(fixture));
            var video = new EffectVideoMemory();
            void Check(bool condition, string message)
            {
                checks++;
                if (!condition) throw new InvalidDataException("Converted callback " + JsonSerializer.Serialize(fixture) + " " + message);
            }
            reader.ResetTrace();
            var action = Execute(output => NativeAction(fixture, reader, memory, output));
            Compare(golden.Action, action, "result/ordered events/exception", Check);
            Check(Hash(memory.Bytes.Span) == golden.ActionMemory, "full callback memory changed");
            var upload = Execute(_ => Upload(reader, memory, video));
            Compare(golden.Upload, upload, "queued uploads", Check);
            Check(Hash(memory.Bytes.Span) == golden.Memory, "full post-upload memory changed");
            Check(Video(video) == golden.Video, "private video buffers or ports changed");
            Check(reader.TraceHash() == golden.ReadTrace && reader.ByteReads == golden.ByteReads &&
                reader.ReplacementReads == golden.ReplacementReads, "ordered converted-resource reads changed");
        }
        return new { Passed = true, Checks = checks, ConvertedResourceOnlyCases = archive.Fixtures.Length,
            SourceRomReads = 0, SourceClassCalls = 0, TimedTextPlaybackCovered = false };
    }

    private static IEnumerable<Fixture> Fixtures()
    {
        for (var side = 0; side < 2; side++)
        {
            for (var variant = 0; variant < 4; variant++) yield return new("Copy", side, Variant: variant);
            foreach (var identity in new[] { 1, 57, 59, 0xFE, 0xFF })
            foreach (var training in new[] { 0, 1, 2 }) yield return new("Portrait", side, identity, training);
        }
        foreach (var identity in new[] { 1, 0x81, 0x83, 0x96 })
        foreach (var slot in new[] { 0, 7 }) yield return new("UiRequest", slot, identity);
        yield return new("UiItem", Value: 0);
        yield return new("UiItem", Value: 5);
        yield return new("UiInactive");
        yield return new("UiBusy");
        yield return new("UiUnsupported");
        foreach (var slot in new[] { 0, 7 })
        foreach (var flags in new[] { 0xA0, 0xAF }) yield return new("UiObjects", slot, flags);
        yield return new("UiBadLayout");
        yield return new("FieldTable");
        yield return new("BattleTable");
        foreach (var value in new[] { 9, 0x137, 0x138, 0x11E })
        foreach (var variant in new[] { 0, 1, 2 }) yield return new("Script", Value: value, Variant: variant);
        yield return new("ScriptNoDefeated", Value: 0x11E);
        yield return new("ScriptBadId", Value: 65536);
        yield return new("Decode", Value: 9);
        yield return new("Decode", Value: 0x137);
        yield return new("Decode", Value: 9, Variant: 1);
        foreach (var number in new[] { 0, 9, 10, 9999999, 10000000, 0xFFFFFF })
            yield return new("Number", Value: number);
        foreach (var value in new[] { 9, 0xBD, 0xCA })
        foreach (var hits in new[] { 0, 8, 9, 20, 21, 34, 35, 48, 49, 255 })
            yield return new("Message", Value: value, Variant: hits);
        yield return new("MessageTimer", Value: 9, Variant: 0x62);
        yield return new("MessageTimer", Value: 9, Variant: 0x67);
        for (var occupied = 0; occupied <= 8; occupied++)
        foreach (var sound in new[] { 7, 0x80 }) yield return new("Sound", Value: sound, Variant: occupied);
        yield return new("Sound", Value: 0, Variant: 3);
        yield return new("Sound", Value: 255, Variant: 0);
        yield return new("Sound", Value: -1);
        yield return new("Sound", Value: 256);
    }

    private static byte[] Initial(Fixture fixture)
    {
        var memory = new EffectVmMemory(new byte[0x20000]);
        for (var address = 0x9000; address < 0x20000; address++)
            memory.WriteByte(address, (address * 31 + 17) ^ (address >> 4));
        memory.WriteByte(0x1401, 5); memory.WriteByte(0x1441, 14);
        memory.WriteByte(0x1420, 9); memory.WriteByte(0x1460, 14);
        memory.WriteByte(0x1422, 2); memory.WriteByte(0x1462, 5);
        memory.WriteByte(0x14C2, fixture.Side); memory.WriteByte(0x145C, 5);
        memory.WriteWord(0x14C3, 0x20); memory.WriteWord(0x14C5, 0x40);
        memory.WriteByte(0x1412, 3); memory.WriteByte(0x1452, 28);
        memory.WriteWord(0x4F, 22746); memory.WriteWord(0x51, 750);
        memory.WriteWord(0xB0C, 600); memory.WriteWord(0xB05, 400);
        memory.WriteByte(0x810, 0x5A);
        int[] identities = [9, 1, 0, 10, 11, 12, 13, 97, 84];
        for (var index = 0; index < identities.Length; index++)
        {
            var record = 0xB00 + index * 32;
            memory.WriteByte(record, 0x40); memory.WriteByte(record + 1, identities[index]);
            memory.WriteWord(record + 3, 100 + index * 30); memory.WriteWord(record + 10, 500 + index);
            memory.WriteWord(record + 7, 10000 + index * 100); memory.WriteByte(record + 9, 1);
        }
        memory.WriteWord(0xB0C, 600); memory.WriteWord(0xB05, 400);
        if (fixture.Kind == "Copy")
        {
            if (fixture.Variant == 1)
                for (var index = 0; index < 7; index++) memory.WriteWord(0xB03 + index * 32, 1000);
            if (fixture.Variant == 2)
                for (var index = 0; index < 9; index++) memory.WriteByte(0xB00 + index * 32, 0);
            memory.WriteWord(2, 0x20);
            if (fixture.Variant == 3)
            {
                memory.WriteByte(0xB40, 0); memory.WriteByte(0xB60, 0);
                memory.WriteWord(0xB03, 65535);
            }
        }
        if (fixture.Kind == "Portrait")
        {
            memory.WriteByte(0x1D6, fixture.Variant == 0 ? 0 : 0x80);
            memory.WriteByte(0x1E7, fixture.Variant == 2 ? 2 : 0);
        }
        if (fixture.Kind.StartsWith("Ui", StringComparison.Ordinal))
        {
            memory.WriteByte(0xD75, 0xA0 | fixture.Side);
            memory.WriteByte(0xD01 + fixture.Side * 4, fixture.Value);
            memory.WriteWord(0xD7A, fixture.Side == 0 ? 0x2C00 : 0x2E80);
            if (fixture.Kind == "UiItem") memory.WriteByte(0xD75, 0x90);
            if (fixture.Kind == "UiInactive") memory.WriteByte(0xD75, 0x7F);
            if (fixture.Kind == "UiBusy")
            {
                memory.WriteByte(0x800, 0x80); memory.WriteWord(0x801, 0x1000);
                memory.WriteWord(0x803, 0x9000); memory.WriteByte(0x805, 0x7E); memory.WriteWord(0x806, 2);
            }
            if (fixture.Kind == "UiUnsupported") memory.WriteByte(0xD75, 0x80);
            if (fixture.Kind is "UiObjects" or "UiBadLayout")
            {
                memory.WriteByte(0xD75, 0);
                memory.WriteByte(0xD00 + fixture.Side * 4, fixture.Kind == "UiBadLayout" ? 0xA0 : fixture.Value);
                memory.WriteByte(0xD01 + fixture.Side * 4, 1);
                memory.WriteByte(0xD02 + fixture.Side * 4, 176);
                memory.WriteByte(0xD03 + fixture.Side * 4, 48);
                memory.WriteByte(0xD40 + fixture.Side, fixture.Kind == "UiBadLayout" ? 16 : 14);
                memory.WriteWord(0x55, 4); memory.WriteWord(0x400, 0x3456);
                memory.WriteByte(0x402, 0x12); memory.WriteByte(0x403, 0x78);
                memory.WriteByte(0x600, 3); memory.WriteByte(0xD85, 3);
            }
        }
        if (fixture.Kind.StartsWith("Script", StringComparison.Ordinal) || fixture.Kind == "Decode")
        {
            memory.WriteByte(0x14D2, fixture.Kind == "ScriptNoDefeated" ? 0 : fixture.Variant == 2 ? 0x81 : 3);
            if (fixture.Variant == 1)
            {
                memory.WriteByte(0x15F1, 2); memory.WriteWord(0x15F2, 0x20); memory.WriteWord(0x15F4, 0x40);
                memory.WriteByte(0x15F6, 57); memory.WriteByte(0x15F7, 56);
            }
        }
        if (fixture.Kind == "Decode" && fixture.Variant == 1)
        {
            memory.WriteByte(0x71E, 3); memory.WriteByte(0x71F, 2);
            memory.WriteWord(0x721, 0x400); memory.WriteWord(0x731, 0x8002);
        }
        if (fixture.Kind is "Message" or "MessageTimer")
        {
            memory.WriteByte(0x14CC, fixture.Kind == "Message" ? fixture.Variant : 3);
            memory.WriteByte(0xB7, fixture.Kind == "MessageTimer" ? fixture.Variant : 0x22);
        }
        if (fixture.Kind == "Sound")
            for (var index = 0; index < fixture.Variant; index++) memory.WriteByte(0x1309 + index, index + 1);
        return memory.Bytes.ToArray();
    }

    private static object? SourceAction(Fixture fixture, OriginalEffectData data, EffectVmMemory memory, List<string> events)
    {
        void Multiply(byte left, byte right) => events.Add($"Multiply:{left},{right}");
        switch (fixture.Kind)
        {
            case "Copy":
                var copy = SourceObject("OriginalBattleCopy", data, memory);
                Invoke(copy, "Apply");
                events.Add("Copy:" + JsonSerializer.Serialize(copy.GetType().GetProperty("Source", MemberFlags)!.GetValue(copy)));
                return null;
            case "Portrait":
                Invoke(SourceObject("OriginalBattlePortrait", data, memory), "RefreshSelected", fixture.Side, fixture.Value);
                events.Add("Portrait:" + JsonSerializer.Serialize(new EffectPortraitRequest(fixture.Side, fixture.Value,
                    (byte)memory.ReadByte(fixture.Side == 0 ? 0xD01 : 0xD05), (ushort)memory.ReadWord(0xD7A))));
                return null;
            case "UiObjects": case "UiBadLayout":
                return Invoke(SourceObject("OriginalUiPortraits", data, memory), "AppendObjects");
            case "UiRequest": case "UiItem": case "UiInactive": case "UiBusy": case "UiUnsupported":
                return Invoke(SourceObject("OriginalUiPortraits", data, memory), "TryRefreshRequested");
            case "Message": case "MessageTimer":
                new OriginalBattleVisualScript(data, memory).InitializeBattleTable();
                Invoke(SourceObject("OriginalEffectMessage", data, memory, (Action<byte, byte>)Multiply), "Start", fixture.Value);
                ObserveText(memory, fixture.Value, true, events);
                return null;
            case "Number":
                Invoke(new OriginalBattleResultNumber(memory), "FormatValue", fixture.Value);
                return null;
            case "Sound":
                var slot = Enumerable.Range(0, 8).FirstOrDefault(index => memory.ReadByte(0x1309 + index) == 0, -1);
                OriginalSoundQueue.Enqueue(memory, fixture.Value);
                events.Add("Sound:" + JsonSerializer.Serialize(new EffectSoundRequest((byte)fixture.Value, slot >= 0,
                    slot < 0 ? -1 : fixture.Value == 0x80 ? 0 : slot, fixture.Value == 0x80 && slot >= 0)));
                return null;
            default:
                var script = new OriginalBattleVisualScript(data, memory);
                if (fixture.Kind == "FieldTable") { script.InitializeFieldTable(); return null; }
                script.InitializeBattleTable();
                if (fixture.Kind == "BattleTable") return null;
                script.StartSelected(fixture.Value);
                if (fixture.Kind != "Decode") { ObserveText(memory, fixture.Value, false, events); return null; }
                return new { Location = script.ResolveCommand(), Command = script.ReadNext(), Tiles = script.ResolveTiles(Multiply) };
        }
    }

    private static object? NativeAction(Fixture fixture, IEffectGraphicsData data, EffectVmMemory memory, List<string> events)
    {
        var services = new EffectActorPresentationServices(data,
            request => events.Add("Text:" + JsonSerializer.Serialize(request)),
            request => events.Add("Sound:" + JsonSerializer.Serialize(request)),
            request => events.Add("Copy:" + JsonSerializer.Serialize(request)),
            request => events.Add("Portrait:" + JsonSerializer.Serialize(request)));
        void Multiply(byte left, byte right) => events.Add($"Multiply:{left},{right}");
        switch (fixture.Kind)
        {
            case "Copy": services.StageCopy(memory); return null;
            case "Portrait": services.RefreshPortrait(memory, fixture.Side, fixture.Value); return null;
            case "UiObjects": case "UiBadLayout": return new EffectUiPortraits(data, memory).AppendObjects();
            case "UiRequest": case "UiItem": case "UiInactive": case "UiBusy": case "UiUnsupported":
                return new EffectUiPortraits(data, memory).TryRefreshRequested();
            case "Message": case "MessageTimer":
                new EffectBattleVisualScript(data, memory).InitializeBattleTable();
                services.StartMessage(memory, fixture.Value, Multiply); return null;
            case "Number": new EffectBattleResultNumber(memory).FormatValue(fixture.Value); return null;
            case "Sound": services.DispatchSound(memory, fixture.Value); return null;
            default:
                var script = new EffectBattleVisualScript(data, memory);
                if (fixture.Kind == "FieldTable") { script.InitializeFieldTable(); return null; }
                script.InitializeBattleTable();
                if (fixture.Kind == "BattleTable") return null;
                if (fixture.Kind != "Decode") { services.StartVisualScript(memory, fixture.Value); return null; }
                script.StartSelected(fixture.Value);
                return new { Location = script.ResolveCommand(), Command = script.ReadNext(), Tiles = script.ResolveTiles(Multiply) };
        }
    }

    private static void ObserveText(EffectVmMemory memory, int visual, bool effectMessage, List<string> events)
        => events.Add("Text:" + JsonSerializer.Serialize(new EffectTextRequest((ushort)visual, effectMessage,
            (ushort)memory.ReadWord(0x738), (byte)memory.ReadByte(0x73A), (ushort)memory.ReadWord(0x72C),
            (byte)memory.ReadByte(0x71B), (ushort)memory.ReadWord(0x726), (byte)memory.ReadByte(0x1640),
            (byte)memory.ReadByte(0x1642), (byte)memory.ReadByte(0x1644), memory.Bytes.Slice(0x1610, 0x20).ToArray())));

    private const BindingFlags MemberFlags = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private static object SourceObject(string name, params object[] arguments)
    {
        var type = typeof(OriginalEffectData).Assembly.GetType("DbzLotss.RemakeGame." + name, true)!;
        return Activator.CreateInstance(type, MemberFlags, null, arguments, null)!;
    }
    private static object? Invoke(object instance, string method, params object[] arguments)
    {
        try { return instance.GetType().GetMethod(method, MemberFlags)!.Invoke(instance, arguments); }
        catch (TargetInvocationException error) when (error.InnerException is { } inner)
        { ExceptionDispatchInfo.Capture(inner).Throw(); throw; }
    }
    private static Outcome Execute(Func<List<string>, object?> action)
    {
        var events = new List<string>();
        try { return new(JsonSerializer.Serialize(action(events)), events.ToArray(), null); }
        catch (Exception error) when (error is InvalidDataException or NotSupportedException or ArgumentException or IndexOutOfRangeException)
        { return new("null", events.ToArray(), error.GetType().FullName + " " + error.Message); }
    }
    private static void Compare(Outcome expected, Outcome actual, string label, Action<bool, string> check)
        => check(expected.Result == actual.Result && expected.Error == actual.Error && expected.Events.SequenceEqual(actual.Events),
            label + " differs " + expected.Error + "/" + actual.Error);

    private static object Upload(OriginalEffectData data, EffectVmMemory memory, OriginalVideoMemory video)
    {
        var result = new OriginalVideoTransfers(data, memory, video).ExecuteBlankingUpload();
        return new { result.PaletteUploaded,
            Transfers = result.Transfers.Select(item => new EffectVramTransfer(item.Descriptor, item.Control,
                item.SourceBank, item.SourceAddress, item.DestinationWord, item.Length)).ToArray(),
            RegisterWrites = result.RegisterWrites.Select(item => new EffectVideoWrite(item.Address, item.Value)).ToArray() };
    }
    private static object Upload(IEffectGraphicsData data, EffectVmMemory memory, EffectVideoMemory video)
    {
        var result = new EffectVideoTransfers(data, memory, video).ExecuteBlankingUpload();
        return new { result.PaletteUploaded, result.Transfers, result.RegisterWrites };
    }
    private static string Video(OriginalVideoMemory video) => JsonSerializer.Serialize(new
        { Vram = Hash(video.Vram.Span), Cgram = Hash(video.Cgram.Span), Oam = Hash(video.Oam.Span),
            video.VramControl, video.VramWordAddress, video.HdmaEnable, OamPorts = video.OamPorts.State });
    private static string Video(EffectVideoMemory video) => JsonSerializer.Serialize(new
        { Vram = Hash(video.Vram.Span), Cgram = Hash(video.Cgram.Span), Oam = Hash(video.Oam.Span),
            video.VramControl, video.VramWordAddress, video.HdmaEnable, OamPorts = video.OamPorts.State });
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
