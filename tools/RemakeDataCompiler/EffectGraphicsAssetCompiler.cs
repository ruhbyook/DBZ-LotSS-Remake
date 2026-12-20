using System.Security.Cryptography;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class EffectGraphicsAssetCompiler
{
    public static PcNativeBattleGraphicsAssets ExpandForBodySwitchResult(byte[] rom, PcNativeBattleGraphicsAssets previous)
    {
        ArgumentNullException.ThrowIfNull(previous);
        if (Convert.ToHexString(SHA256.HashData(rom)) != previous.Programs.SourceSha256)
            throw new InvalidDataException("Body Switch graphics and conversion source differ.");
        var collector = new ResourceCollector(new OriginalEffectData(rom), previous.Resources);
        EffectBattleCaptionResources.Collect(collector, previous.Programs, new ushort[] { 0x3A });
        return previous with { Resources = collector.Export() };
    }

    public static PcNativeBattleGraphicsAssets ExpandForGohanReactions(byte[] rom, PcNativeBattleGraphicsAssets previous)
    {
        ArgumentNullException.ThrowIfNull(previous);
        if (Convert.ToHexString(SHA256.HashData(rom)) != previous.Programs.SourceSha256)
            throw new InvalidDataException("Gohan reaction graphics and conversion source differ.");
        var collector=new ResourceCollector(new OriginalEffectData(rom),previous.Resources);
        EffectBattleCaptionResources.Collect(collector,previous.Programs,new ushort[]{0xEE,0xEF});
        return previous with {Resources=collector.Export()};
    }

    public static PcNativeBattleGraphicsAssets ExpandForSkippedTurns(byte[] rom, PcNativeBattleGraphicsAssets previous)
    {
        ArgumentNullException.ThrowIfNull(previous);
        if (Convert.ToHexString(SHA256.HashData(rom)) != previous.Programs.SourceSha256)
            throw new InvalidDataException("Status graphics and conversion source differ.");
        var collector=new ResourceCollector(new OriginalEffectData(rom),previous.Resources);
        EffectBattleCaptionResources.Collect(collector,previous.Programs,new ushort[]{0x55});
        return previous with {Resources=collector.Export()};
    }

    public static PcNativeBattleGraphicsAssets ExpandForEscapes(byte[] rom, PcNativeBattleGraphicsAssets previous)
    {
        ArgumentNullException.ThrowIfNull(previous);
        if (Convert.ToHexString(SHA256.HashData(rom)) != previous.Programs.SourceSha256)
            throw new InvalidDataException("Escape graphics and conversion source differ.");
        var collector=new ResourceCollector(new OriginalEffectData(rom),previous.Resources);
        EffectBattleCaptionResources.Collect(collector,previous.Programs,new ushort[]{0x5E,0xED});
        return previous with {Resources=collector.Export()};
    }

    public static PcNativeBattleGraphicsAssets ExpandForHelpers(byte[] rom, PcNativeBattleGraphicsAssets previous)
    {
        ArgumentNullException.ThrowIfNull(previous);
        if (Convert.ToHexString(SHA256.HashData(rom)) != previous.Programs.SourceSha256)
            throw new InvalidDataException("Helper graphics and conversion source differ.");
        var collector = new ResourceCollector(new OriginalEffectData(rom),previous.Resources);
        var memory = new EffectVmMemory(new byte[0x20000]);
        // Gohan's intervention briefly requests portraitFE -> source identity83.
        // It is a distinct portrait from normal battle actor09.
        memory.WriteByte(0x61,2);
        memory.WriteByte(0x1420,0xFE);
        new EffectBattlePortrait(collector,memory).RefreshLeft();
        new EffectUiPortraits(collector,memory).AppendObjects();
        EffectBattleCaptionResources.Collect(collector,previous.Programs,new ushort[]{0x42});
        return previous with {Resources=collector.Export()};
    }

    public static PcNativeBattleGraphicsAssets ExpandForSetup(byte[] rom, PcNativeBattleGraphicsAssets previous)
    {
        ArgumentNullException.ThrowIfNull(previous);
        if (Convert.ToHexString(SHA256.HashData(rom)) != previous.Programs.SourceSha256)
            throw new InvalidDataException("Native graphics assets and conversion source differ.");
        var source = new OriginalEffectData(rom);
        var collector = new ResourceCollector(source, previous.Resources);
        var graphics = new EffectActorGraphics(collector);
        for (var identity = 0; identity < 106; identity++)
        {
            if (!graphics.HasIdentity(identity)) continue;
            for (var pose = 0; pose < graphics.PoseCount(identity); pose++)
                graphics.Load(identity, pose, new EffectActorGraphicsMemory(new byte[8192], new byte[8192]));
            foreach (var slot in new[] { 0x1400, 0x1440 })
            {
                var memory = new EffectVmMemory(new byte[0x20000]);
                memory.WriteByte(slot + 0x20, identity);
                memory.WriteByte(slot + 0x22, slot == 0x1400 ? 2 : 5);
                var palette = new EffectActorPalette(collector, memory);
                palette.LoadPalette(slot);
                if (identity == 9)
                {
                    memory.WriteByte(slot + 0x21, 0x1E);
                    palette.LoadPalette(slot);
                }
            }
        }
        foreach (var flags in new[] { 0, 2 })
        for (var arena = 0; arena < 20; arena++)
        {
            var memory = new EffectVmMemory(new byte[0x20000]);
            new EffectBattleBackground(collector, memory).InitializeIndex(arena, flags);
            new EffectBattleBackgroundUpload(memory, new EffectVideoMemory()).Upload();
        }
        var scratch = new EffectVmMemory(new byte[0x20000]);
        new EffectGraphicsResourceLoader(collector, scratch).LoadPlanar(0x08EB84, 0x9000);
        foreach (var (address, count) in new[]
        {
            (0x10827D, 32), (0x0D8200, 128), (0x059B89, 8), (0x05C011, 24),
            (0x05C273, 64), (0x059C0B, 12), (0x059C17, 64), (0x05EE56, 8), (0x05EF20, 6),
            (0x08ED80, 128), (0x01FD79, 212), (0x05C1B8, 16), (0x1D8968, 105), (0x1D8A0D, 106), (0x05F3A2, 8)
        })
            for (var offset = 0; offset < count; offset++) collector.ReadByte(address + offset);
        // Procedural effect backgrounds use four maps independently of the arena.
        for (var variant = 0; variant < 4; variant++)
        for (var lane = 2; lane <= 4; lane++)
        {
            var memory = new EffectVmMemory(new byte[0x20000]);
            memory.WriteByte(0x1507, 1);
            memory.WriteByte(0x1508, variant);
            memory.WriteByte(0x150A, lane);
            var background = new EffectBackgroundAnimation(collector, memory);
            for (var phase = 0; phase < 5; phase++) background.ExecuteTick(0);
        }
        // Collect the map/tail structures consumed by every supported
        // UpdateSkillBeam tier, including either side's alternate tail.
        var beamIndices = Enumerable.Range(0, 156)
            .Where(tier => collector.ReadWord(0x05E117 + tier * 2) == 0xF167)
            .Select(tier => (tier & 15) * 2).Distinct();
        foreach (var index in beamIndices)
        {
            var map = 0x170000 | collector.ReadWord(0x178000 + index);
            collector.ReadWord(map); // Initial destination precedes map words.
            var terminated = false;
            for (var offset = 2; offset < 0x8000; offset += 2)
            {
                if (collector.ReadWord(map + offset) != 0xFFFF) continue;
                terminated = true;
                break;
            }
            if (!terminated) throw new InvalidDataException("Unterminated converted skill beam map.");
            var tail = 0x170000 | collector.ReadWord(0x178018 + index);
            foreach (var sideOffset in index == 0x0E ? new[] { 0, 0x0C } : new[] { 0 })
            {
                var pointer = tail + sideOffset;
                var length = collector.ReadWord(pointer);
                var frames = collector.ReadByte(pointer + 2);
                collector.ReadByte(pointer + 3);
                for (var offset = 0; offset < length * frames; offset++)
                    collector.ReadByte(pointer + 4 + offset);
            }
        }
        foreach (var map in new[] { 0x1783EC, 0x178464 })
        {
            var terminated = false;
            for (var offset = 0; offset < 0x8000; offset += 2)
            {
                if (collector.ReadWord(map + offset) != 0xFFFF) continue;
                terminated = true;
                break;
            }
            if (!terminated) throw new InvalidDataException("Unterminated converted impact map.");
        }
        for (var offset = 0; offset <= 14; offset += 2)
            CollectSpriteLayout(collector, 0x100000 | collector.ReadWord(0x1081ED + offset));
        for (var index = 0; index < 21; index++)
        {
            var offset = collector.ReadByte(0x1D8968 + index * 5);
            CollectSpriteLayout(collector, 0x100000 | collector.ReadWord(0x1092B1 + offset));
        }
        for (var offset = 0; offset < 0x50; offset += 2)
            CollectSpriteLayout(collector, 0x1B0000 | collector.ReadWord(0x1B8000 + offset));
        // The second table contains seven pointers before its first layout at BA67.
        for (var offset = 0x50; offset < 0x5E; offset += 2)
            CollectSpriteLayout(collector, 0x170000 | collector.ReadWord(0x17BA09 + offset));
        // Physical tier0 retains a raw map in venues with the source80 flag.
        var physical = new EffectVmMemory(new byte[0x20000]);
        physical.WriteByte(0x1546, 0x80);
        new EffectImpactAnimation(collector, physical).ExecuteTick();
        EffectBattleEntryResources.Collect(collector, previous.Programs);
        // Preserve the already-supported source font replacement when packaging
        // this existing resource. No runtime ROM hook is retained or executed.
        var font = new EffectVmMemory(new byte[0x20000]);
        new OriginalGraphicsResourceLoader(source, font).LoadPlanar(0x088000, 0x9000);
        var replacements = previous.Replacements.ToDictionary(
            item => EffectGraphicsData.Normalize(item.Address));
        replacements[EffectGraphicsData.Normalize(0x088000)] =
            new(0x088000, font.Bytes.Slice(0x9000, 0x1800).ToArray());
        return previous with
        {
            Resources = collector.Export(),
            Replacements = replacements.OrderBy(item => item.Key).Select(item => item.Value).ToArray()
        };
    }

    // Offline only. Inputs come from retained typed contacts or explicitly
    // declared result/clock projections. The native player never receives ROM.
    public static PcNativeBattleGraphicsAssets ExpandForGroupedInputs(byte[] rom,
        PcNativeBattleGraphicsAssets previous, IEnumerable<EffectOrdinarySkillInput> inputs,
        int frameBudget = 1800)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        if (frameBudget < 1) throw new ArgumentOutOfRangeException(nameof(frameBudget));
        var expanded = ExpandForSetup(rom, previous);
        var collector = new ResourceCollector(new OriginalEffectData(rom), expanded.Resources);
        var programs = new EffectGraphicsProgramProvider(expanded.Programs);
        foreach (var input in inputs)
        {
            var initial = EffectOrdinarySkillInitializer.InitializeGrouped(collector, input);
            var callbacks = new EffectActorPresentationServices(collector,
                _ => throw new NotSupportedException("Grouped resource collection requested its text lifecycle."));
            var actors = new EffectActorAnimation(programs, collector,
                new EffectActorAnimationSeed(initial.Memory.Bytes.Span), callbacks);
            var player = new EffectBattleFramePlayer(actors, collector, initial.Video);
            player.ApplyWrites(initial.PpuWrites);
            for (var frame = 0; frame < frameBudget && !player.Completed; frame++)
                player.Advance(render: false);
            if (!player.Completed)
                throw new InvalidDataException("Grouped resource collection exceeded its native frame budget.");
        }
        return expanded with { Resources = collector.Export() };
    }

    // Offline graphics data collection. These are resource requests, not new
    // gameplay outcomes or baked body/arena movies. The player receives only
    // the converted fragments read by the same native owner.
    public static PcNativeBattleGraphicsAssets ExpandForSharedZoom(byte[] rom,
        PcNativeBattleGraphicsAssets previous, byte soundProgram = 2)
    {
        var expanded = ExpandForSetup(rom, previous);
        var collector = new ResourceCollector(new OriginalEffectData(rom), expanded.Resources);
        var requests = Enumerable.Range(0, 128).Select(index => collector.ReadByte(0x1D8C67 + index))
            .Where(request => request != 255).Distinct().ToArray();
        foreach (var request in requests)
        {
            var memory = new EffectVmMemory(new byte[0x20000]);
            memory.WriteByte(0x24, 0x8C);
            memory.WriteByte(0x121B, request);
            memory.WriteByte(0x121C, 0x82);
            memory.WriteByte(0x121E, 4);
            memory.WriteByte(0x15E8, 1);
            memory.WriteByte(0xB7, 0x12);
            var resident = new EffectBattleGraphicsResidency(memory.Bytes.Span,
                new EffectVideoMemory(), new byte[] { 0x3C, 0x61, 0x69, 0x73 }, new byte[] { 2, 3, 4, 5 });
            var zoom = new EffectBattleSharedZoom(collector, resident, soundProgram);
            while (!zoom.Completed) zoom.Advance(render: false);
            _ = EffectBattleSharedZoomReturn.Initialize(collector, zoom.Capture(), 0);
        }
        // Rank-four impacts select class4/5/6 and high-map IDs.
        foreach (var request in Enumerable.Range(0x80, 7))
        foreach (var requestClass in new[] { 4, 5, 6 })
        {
            var memory = new EffectVmMemory(new byte[0x20000]);
            memory.WriteByte(0x24, 0x8C);
            memory.WriteByte(0x121B, request);
            memory.WriteByte(0x121C, requestClass);
            memory.WriteByte(0x121E, 4);
            memory.WriteByte(0x15E8, 2);
            memory.WriteByte(0xB7, 6);
            var resident = new EffectBattleGraphicsResidency(memory.Bytes.Span,
                new EffectVideoMemory(), new byte[] { 0x3C, 0x61, 0x69, 0x73 }, new byte[] { 2, 3, 4, 5 });
            var zoom = new EffectBattleSharedZoom(collector, resident, soundProgram);
            while (!zoom.Completed) zoom.Advance(render: false);
            _ = EffectBattleSharedZoomReturn.Initialize(collector, zoom.Capture(), 0);
        }
        return expanded with { Resources = collector.Export() };
    }

    public static EffectGraphicsResource[] CollectBattleResults(byte[] rom,
        EffectGraphicsProgramData programs)
    {
        if (Convert.ToHexString(SHA256.HashData(rom)) != programs.SourceSha256)
            throw new InvalidDataException("Result artwork and native graphics source differ.");
        var source = new OriginalEffectData(rom);
        var refusalBody = Convert.FromHexString("ADE414C9E8D02AA5ACF026E6ACA00014C220A90FA4992000A94200992200A94000992400A97000992600E220207BC064B7");
        var refusalText = Convert.FromHexString("7E8E010A1B1A42540157051A54FF01541B3F7FFDFFFF");
        if (source.ReadWord(0x078F82 + 0xE8 * 2) != 0xA942 ||
            refusalBody.Where((v,i)=>source.ReadByte(0x0590CC+i)!=v).Any() ||
            refusalText.Where((v,i)=>source.ReadByte(0x07A942+i)!=v).Any())
            throw new InvalidDataException("Unexpected native Vegeta refusal body/text.");
        var collector = new ResourceCollector(source, []);
        EffectBattleCaptionResources.Collect(collector, programs,
            new ushort[] { 1, 2, 3, 4, 7, 0x0B, 0x0C, 0x21, 0x30, 0x40, 0x49, 0x5F, 0x60, 0x61, 0x64, 0x65, 0x67, 0xA4, 0xA5, 0xA6, 0xA7, 0xA8, 0xA9, 0xAA, 0xAB, 0xAC, 0xAD, 0xE8, 0x13F });
        // 05:90D9 requests identity0F/pose24 for E8, not the active actor's
        // combat pose. Collect this bounded body and its palette as UI data.
        var refusal = new EffectVmMemory(new byte[0x20000]);
        refusal.WriteWord(0x1420, 0xA40F); refusal.WriteWord(0x1422, 0x42);
        new EffectActorGraphics(collector).Load(0x0F, 0x24, new EffectActorGraphicsMemory(new byte[8192], new byte[8192]));
        new EffectActorPalette(collector, refusal).LoadPalette(0x1400);
        var memory = new EffectVmMemory(new byte[0x20000]);
        var actors = new EffectActorGraphics(collector);
        foreach (var identity in Enumerable.Range(0, 106).Where(actors.HasIdentity).Concat(new[] { 0x55, 0x81, 0x83, 0x96 }))
        {
            memory.WriteWord(0x55, 0); memory.WriteByte(0x61, 1);
            memory.WriteByte(0xD00, 0xA6); memory.WriteByte(0xD01, identity);
            memory.WriteByte(0xD02, 0xC0); memory.WriteByte(0xD03, 0x20); memory.WriteByte(0xD40, 12);
            memory.WriteByte(0xD04, 0xA8); memory.WriteByte(0xD05, identity);
            memory.WriteByte(0xD06, 0xC0); memory.WriteByte(0xD07, 0xE0); memory.WriteByte(0xD41, 13);
            new EffectUiPortraits(collector, memory).AppendObjects();
        }
        return collector.Export();
    }

    private static void CollectSpriteLayout(IEffectGraphicsData data, int pointer)
    {
        data.ReadByte(pointer);
        for (var offset = 1; offset < 65536; offset += 4)
        {
            if (data.ReadByte(pointer + offset) == 0x80) return;
            for (var part = 1; part < 4; part++) data.ReadByte(pointer + offset + part);
        }
        throw new InvalidDataException("Unterminated converted sprite layout.");
    }

    private sealed class ResourceCollector : IEffectGraphicsData
    {
        private readonly OriginalEffectData source;
        private readonly SortedDictionary<int, byte> bytes = [];

        public ResourceCollector(OriginalEffectData source, IEnumerable<EffectGraphicsResource> previous)
        {
            this.source = source;
            foreach (var resource in previous)
            for (var index = 0; index < resource.Data.Length; index++)
                Add(EffectGraphicsData.Normalize(resource.Address + index), resource.Data[index]);
        }

        private void Add(int address, byte value)
        {
            if (bytes.TryGetValue(address, out var earlier) && earlier != value)
                throw new InvalidDataException($"Conflicting converted graphics data at {address:X6}.");
            bytes[address] = value;
        }

        public byte ReadByte(int address)
        {
            var value = source.ReadByte(address);
            Add(EffectGraphicsData.Normalize(address), value);
            return value;
        }

        public int ReadWord(int address) => ReadByte(address) | ReadByte(address + 1) << 8;

        public int ImpactResourcePointer(byte tier)
        {
            var address = 0x05E0B1 + ReadByte(0x1D92B2 + tier) * 3;
            return ReadWord(address) | ReadByte(address + 2) << 16;
        }

        public EffectGraphicsResource[] Export()
        {
            var result = new List<EffectGraphicsResource>();
            var current = new List<byte>();
            var start = -1;
            foreach (var entry in bytes)
            {
                if (entry.Key != start + current.Count)
                {
                    if (current.Count != 0) result.Add(new(start, EffectGraphicsResourceKind.LookupTable, current.ToArray()));
                    start = entry.Key;
                    current.Clear();
                }
                current.Add(entry.Value);
            }
            if (current.Count != 0) result.Add(new(start, EffectGraphicsResourceKind.LookupTable, current.ToArray()));
            return result.ToArray();
        }
    }
}
