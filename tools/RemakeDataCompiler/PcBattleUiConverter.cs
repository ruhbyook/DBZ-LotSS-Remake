using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcBattleUiConverter
{
    public static void Upgrade(string rom, string previous, string destination)
    {
        var partial = destination + ".partial";
        var report = destination + ".battle-ui.json";
        if (File.Exists(destination) || File.Exists(partial) || File.Exists(report))
            throw new IOException("Choose a fresh original battle interface destination.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        byte[] original;
        using (var archive = ZipFile.OpenRead(previous))
        using (var input = archive.GetEntry("game.json")!.Open())
        using (var output = new MemoryStream()) { input.CopyTo(output); original = output.ToArray(); }
        var document = JsonNode.Parse(original)!.AsObject();
        if (document["BattleUi"] is not null) throw new InvalidDataException("Battle interface is already present.");
        var parent = Convert.ToHexString(SHA256.HashData(original));
        var bytes = File.ReadAllBytes(rom);
        var source = new OriginalEffectData(bytes);
        var graphics = new OriginalBattleGraphics(bytes);
        var scratch = new EffectVmMemory(new byte[0x20000]);
        new OriginalGraphicsResourceLoader(source, scratch).LoadPlanar(0x088000, 0x9000);
        var art = new PcBattleUiData
        {
            Font = scratch.Bytes.Slice(0x9000, scratch.ReadWord(0x89)).ToArray(),
            Palette = Enumerable.Range(0, 32).Select(index => (ushort)source.ReadWord(0x08DD44 + index * 2)).ToArray(),
            FavoriteTiles = Enumerable.Range(0, 8).Select(index => (ushort)source.ReadWord(0x1D8445 + index * 2)).ToArray(),
            Glyphs = PcWorldConverter.Glyphs.GroupBy(item => item.Value)
                .ToDictionary(group => group.Key, group => group.First().Key),
            EnemyRows = Enumerable.Range(0, 5).Select(index => source.ReadWord(0x01AF1C + index * 2)).ToArray()
        };
        foreach (var (id, attribute) in Enumerable.Range(0x0F, 0x12).Select(id => (id, (int?)8))
            .Concat(Enumerable.Range(0x20, 8).Select(id => (id, (int?)null)))
            .Concat(new (int, int?)[] { (0x27, 8), (0x2A, 0), (0x2C, null), (0x43, null) }).Distinct())
        {
            var memory = new EffectVmMemory(new byte[0x20000]);
            var pointer = 0x020000 | source.ReadWord(0x02DA16 + id * 2);
            var width = source.ReadByte(pointer); var height = source.ReadByte(pointer + 1);
            var columns = width <= 0x80 ? width + 1 : 1;
            var rows = height <= 0x80 ? height + 1 : 1;
            if (columns > 32 || rows > 32) throw new InvalidDataException("Invalid battle tile resource dimensions.");
            OriginalHudResource.Draw(source, memory, id, 0, attribute);
            art.Resources.Add(id | (attribute ?? 255) << 8, new(columns, rows,
                Enumerable.Range(0, rows).SelectMany(row => Enumerable.Range(0, columns)
                    .Select(column => (ushort)memory.ReadWord(0x3000 + row * 64 + column * 2))).ToArray()));
        }
        art.MessageTiles.Add(1, PcScouterUiConverter.Caption(source, 1, 9));
        art.MessageTiles.Add(3, PcScouterUiConverter.Caption(source, 3, 0x33, immediate: true));
        art.MessageTiles.Add(13, PcScouterUiConverter.Caption(source, 13, 0x25));
        art.MessageTiles.Add(14, PcScouterUiConverter.Caption(source, 14, 0x25));
        var hudMemory = new EffectVmMemory(new byte[0x20000]);
        var hudVideo = new OriginalVideoMemory(new byte[65536], new byte[512], new byte[544]);
        new OriginalBattleScreenResources(source, hudMemory, hudVideo).Initialize();
        art.CombatTiles = Enumerable.Range(0, 1024).Select(index => (ushort)hudMemory.ReadWord(0x3000 + index * 2)).ToArray();
        foreach (var id in new[] { 0x35, 0x36, 0x37, 0x4B, 0x4C })
        {
            var memory = new EffectVmMemory(new byte[0x20000]);
            new OriginalPlanningMenuArtwork(source, memory).Template(id);
            art.Templates.Add(id, Enumerable.Range(0, 1024).Select(index =>
                (ushort)memory.ReadWord(0x3000 + index * 2)).ToArray());
        }
        foreach (var id in new[] { 0x0B, 0x0E, 0x13, 0x21, 0x22, 0x23, 0x24, 0x26, 0x27, 0x28, 0x49, 0x4B })
        {
            var dimensions = source.ReadWord(0x02E0F2 + id * 4);
            var width = dimensions < 0x8000 ? dimensions & 255 : id == 0x0B ? 10 : 0;
            var height = dimensions < 0x8000 ? dimensions >> 8 : 0;
            art.Windows.Add(id, new(source.ReadWord(0x02E0F4 + id * 4), width, height,
                source.ReadWord(0x02E233 + id * 3)));
        }
        var labelCount = NameTableCount(0x02AB66, 44);
        var actionCount = NameTableCount(0x02AEA6, 69);
        var itemCount = NameTableCount(0x02B0D9, 40);
        for (var index = 0; index < labelCount; index++) ReadName(art.Labels, 0x02AB66, index);
        var unusableActorNames = new List<object>();
        foreach (var actor in document["Actors"]!.AsArray())
        {
            var index=actor!["Id"]!.GetValue<int>();
            if(index==103)
            {
                var pointer=source.ReadWord(0x02ACE8+index*2);
                var length=source.ReadByte(0x020000|pointer);
                if(pointer!=0xABE6||length!=0xE9)
                    throw new InvalidDataException("The known unused actor103 name reference changed.");
                // This pointer is one byte inside party label6, so its first
                // letter is interpreted as233 glyphs. Actor103 occurs only in
                // standalone encounter109, absent from native campaign routes.
                unusableActorNames.Add(new { Actor=index,Pointer="02:ABE6",Length=length,
                    SourceHeader="02:ABE5",StandaloneEncounter=109 });
                continue;
            }
            ReadName(art.ActorLabels,0x02ACE8,index);
        }
        // 03:86F3 names the unexpanded list selector. Runtime menus expose
        // only their supported entries, so expansion-only enemy actions such
        // as raw50 never address an inactive pointer as a skill-menu label.
        var menuSelectors = document["Actors"]!.AsArray()
            .SelectMany(actor => actor!["Skills"]!.AsArray())
            .Where(skill => skill!["Slot"]!.GetValue<int>() > 0)
            .Select(skill => checked((byte)skill!["Selector"]!.GetValue<int>()))
            .Where(PcSession.SupportsSkillSelector)
            .Select(selector => selector == 0 ? 0x44 : (int)selector)
            .Append(0x44).Distinct().Order().ToArray();
        foreach (var selector in menuSelectors)
        {
            if (selector >= actionCount) throw new InvalidDataException("A supported menu selector has no original label table entry.");
            ReadName(art.ActionLabels, 0x02AEA6, selector);
            if (!art.ActionLabels.ContainsKey(selector))
                throw new InvalidDataException("A supported menu selector has an inactive original label pointer.");
        }
        for (var index = 0; index < itemCount; index++) ReadName(art.ItemLabels, 0x02B0D9, index);
        // Action zero uses the counted action-name entry44 in the source menu.
        art.ActionLabels[0] = art.ActionLabels[0x44].ToArray();
        var sharedMemory = new EffectVmMemory(new byte[0x20000]);
        new OriginalGraphicsResourceLoader(source, sharedMemory).LoadPlanar(0x08EB84, 0x9000);
        var shared = sharedMemory.Bytes.Slice(0x9000, sharedMemory.ReadWord(0x89)).ToArray();
        var sharedVram = new byte[65536];
        shared.CopyTo(sharedVram, 0);
        var fieldDecoder = new PcFieldArtConverter(source);
        foreach (var map in document["Maps"]!.AsArray())
        {
            var id = map!["Id"]!.GetValue<int>();
            if (id >= 64) continue;
            var pointer = source.ReadWord(0x06F876 + id * 3) | source.ReadByte(0x06F878 + id * 3) << 16;
            var colors = new ushort[96];
            art.Palette.CopyTo(colors, 0);
            for (var index = 0; index < 64; index++) colors[index + 32] = (ushort)source.ReadWord(pointer + index * 2);
            colors[33] = 0; // 01:F4B2 clears WRAM0242 before planning.
            art.PlanningPalettes.Add(id, colors);
        }
        foreach (var id in Enumerable.Range(0, 106).Where(graphics.HasIdentity))
        {
            // 01:9A53's selected fighter and the two1D:8583 battle faces
            // use distinct UI layouts/VRAM banks. Keep their cropped offsets.
            art.Portraits.Add(id, Portrait(id, 0xC0, 0xC1, 0x1000, 120, 32, 0));
            art.ItemPortraits.Add(id, Portrait(id, 0xA0, 0xA0, 0x0E00, 176, 48, 0));
            art.LeftPortraits.Add(id, Portrait(id, 0xA0, 0xA6, 0x2C00, 32, 192, 0x4000));
            art.RightPortraits.Add(id, Portrait(id, 0xA0, 0xA8, 0x2C80, 224, 192, 0x4000));
            // Support/card-only actors (83 is Yajirobe's three-pose card)
            // own portraits but have no original planning pose23.
            if (graphics.PoseCount(id) <= 23) continue;
            var loaded = graphics.Load(id, 23, new(new byte[8192], new byte[8192]));
            var pointer = 0x020000 | source.ReadWord(0x02A597 + id * 2);
            var columns = source.ReadByte(pointer);
            var rows = source.ReadByte(pointer + 1);
            if (columns is < 1 or > 32 || rows is < 1 or > 32)
                throw new InvalidDataException("Invalid original planning actor tile grid.");
            var pixels = new byte[columns * 8 * rows * 8 * 4];
            var colors = source.ReadWord(0x1ECB06 + id * 4) | source.ReadByte(0x1ECB08 + id * 4) << 16;
            for (var y = 0; y < rows * 8; y++)
            for (var x = 0; x < columns * 8; x++)
            {
                var tile = source.ReadByte(pointer + 2 + (y / 8) * columns + x / 8);
                if (tile == 255) continue;
                var address = tile * 32 + (y & 7) * 2;
                var color = Decode4(loaded.Memory.Tiles, address, 7 - (x & 7));
                if (color != 0) Pixel(pixels, (y * columns * 8 + x) * 4, source.ReadWord(colors + color * 2));
            }
            var originX = -unchecked((sbyte)source.ReadByte(0x01FBB3 + columns / 2));
            var originY = -unchecked((sbyte)source.ReadByte(0x01FBB3 + rows / 2));
            art.PlanningActors.Add(id, new(columns * 8, rows * 8, originX, originY, pixels));
            // AA94 contains rear ground-shadow objects; keep the historic data key.
            var smallPointer = 0x020000 | source.ReadWord(0x02AA94 + source.ReadByte(0x01FD10 + id) * 2);
            var small = fieldDecoder.Layout(smallPointer, sharedVram, new byte[256], 0);
            art.SmallPlanningActors.Add(id, new(small.Width, small.Height, small.X, small.Y, small.Pixels));
            var positions = new int[10];
            for (var slot = 0; slot < 5; slot++)
            {
                var type = source.ReadByte(0x01FCA7 + id);
                var packed = slot < 3 ? source.ReadWord(0x01FC2D + slot * 18 + type * 2) :
                    source.ReadWord(0x01FC87 + (slot - 3) * 16 + type * 2);
                if (slot < 3) packed = (packed - (source.ReadWord(0x01FD79 + id * 2) - 0x200)) & 65535;
                positions[slot * 2] = packed & 255;
                positions[slot * 2 + 1] = packed >> 8;
            }
            art.PlanningPositions.Add(id, positions);
            // 01:F4B2's fixed ground strip is placed before the actor-specific
            // alignment adjustment, using its tile resource and native palette.
            var packedOrigin = source.ReadWord(0x01FC2D + source.ReadByte(0x01FCA7 + id) * 2);
            var size = source.ReadByte(0x01FD10 + id);
            var stripPointer = 0x020000 | source.ReadWord(0x02AB20 + size * 2);
            var stripTiles = size + 4;
            var strip = new byte[stripTiles * 8 * 8];
            for (var y = 0; y < 8; y++)
            for (var x = 0; x < stripTiles * 8; x++)
            {
                var word = source.ReadWord(stripPointer + x / 8 * 2);
                var xx = (word & 0x4000) == 0 ? x & 7 : 7 - (x & 7);
                var yy = (word & 0x8000) == 0 ? y : 7 - y;
                var color = Decode4(shared, (word & 1023) * 32 + yy * 2, 7 - xx);
                if (color != 0) strip[y * stripTiles * 8 + x] = (byte)(((word >> 10) & 7) * 16 + color);
            }
            var tileDestination = (((packedOrigin >> 8) & 248) * 8 +
                ((((packedOrigin & 255) + 4) & 255) >> 2 & 254));
            tileDestination = (tileDestination & 0xFF00) | ((tileDestination - ((size + 4) & 254)) & 255);
            art.PlanningGround.Add(id, new(stripTiles * 8,
                tileDestination % 64 / 2 * 8, tileDestination / 64 * 8 - 1, strip));
        }
        art.RightPortraits[0x96] = TrainingShipPortrait(File.ReadAllBytes(rom));
        document["BattleUi"] = JsonSerializer.SerializeToNode(art);
        foreach (var identities in new[] { document["PreviousContentIdentities"]!.AsArray(),
                     document["Opening"]!["CompatibleParentIdentities"]!.AsArray() })
            if (!identities.Any(identity => identity!.GetValue<string>() == parent)) identities.Add(parent);
        File.Copy(previous, partial);
        using (var archive = ZipFile.Open(partial, ZipArchiveMode.Update))
        {
            archive.GetEntry("game.json")!.Delete();
            using var output = archive.CreateEntry("game.json", CompressionLevel.Fastest).Open();
            JsonSerializer.Serialize(output, document);
        }
        using (var loaded = new PcContent(partial, validateImagePixels: false, deferAnimations: true))
            if (loaded.Data.BattleUi is null ||
                JsonSerializer.Serialize(loaded.Data.BattleUi) != JsonSerializer.Serialize(art))
                throw new InvalidDataException("Original battle interface failed its native loader round trip.");
        File.Move(partial, destination);
        File.WriteAllText(report, JsonSerializer.Serialize(new { Passed = true, ParentIdentity = parent,
            SourceSha256 = FileSha(rom), ContentSha256 = FileSha(destination),
            PlanningActors = art.PlanningActors.Count, Portraits = art.Portraits.Count,
            UnusableLegacyActorNameReferences=unusableActorNames,
            ExistingArchivePayloadsRetained = true, ExistingGlobalImagesRetained = true,
            RuntimeRequiresRom = false, SourceCpuExecuted = false }, new JsonSerializerOptions { WriteIndented = true }));

        void ReadName(Dictionary<int, byte[]> names, int table, int index)
        {
            var low = source.ReadWord(table + index * 2);
            if (low < 0x8000) return; // Inactive pointer slots have no source label.
            var pointer = 0x020000 | low;
            var length = source.ReadByte(pointer);
            if (length > 64) throw new InvalidDataException($"Invalid original battle label length at{table:X6}[{index}] pointer{pointer:X6} length{length}.");
            names.Add(index, Enumerable.Range(1, length).Select(at => source.ReadByte(pointer + at)).ToArray());
        }

        int NameTableCount(int table, int expected)
        {
            // The first payload follows these three contiguous tables. Actor
            // names instead share earlier party payloads and keep their105
            // actual identity entries plus the unused native slot105.
            var bytes = source.ReadWord(table) - (table & 65535);
            if ((bytes & 1) != 0 || bytes / 2 != expected)
                throw new InvalidDataException("Unrecognized original battle name table extent.");
            return bytes / 2;
        }

        PcBattleUiSprite Portrait(int identity, int request, int flags, int destination, int xPosition, int yPosition, int objectBase) => DecodePortrait(source,identity,request,flags,destination,xPosition,yPosition,objectBase);
    }

    public static PcBattleUiSprite TrainingShipPortrait(byte[] rom) => DecodePortrait(new OriginalEffectData(rom),0x96,0xA0,0xA8,0x2C80,224,192,0x4000);

    public static PcBattleUiSprite TrainingPlanetPortrait(byte[] rom) => DecodePortrait(new OriginalEffectData(rom),85,0xA0,0xA8,0x2C80,224,192,0x4000);

    private static PcBattleUiSprite DecodePortrait(OriginalEffectData source,int identity,int request,int flags,int destination,int xPosition,int yPosition,int objectBase)
{
            var memory = new EffectVmMemory(new byte[0x20000]);
            memory.WriteByte(0xD75, request); memory.WriteWord(0xD7A, destination);
            memory.WriteByte(0xD00, flags); memory.WriteByte(0xD01, identity);
            memory.WriteWord(0xD02, yPosition | xPosition << 8); memory.WriteByte(0xD86, 128);
            var portraits = new OriginalUiPortraits(source, memory);
            portraits.RefreshRequested();
            var vram = new byte[65536];
            foreach (var queue in new[] { 0x800, 0x808 })
                memory.Bytes.Slice(memory.ReadWord(queue + 3), memory.ReadWord(queue + 6))
                    .CopyTo(vram.AsMemory(memory.ReadWord(queue + 1) * 2));
            var count = portraits.AppendObjects();
            var sprites = Enumerable.Range(0, count).Select(index =>
            {
                var at = index * 4;
                var flags = memory.ReadByte(0x600 + at / 16) >> (at % 16 / 2) & 3;
                return (X: memory.ReadByte(0x400 + at) - ((flags & 1) != 0 ? 256 : 0),
                    Y: memory.ReadByte(0x401 + at), Tile: memory.ReadByte(0x402 + at),
                    Attributes: memory.ReadByte(0x403 + at), Size: (flags & 2) != 0 ? 16 : 8);
            }).ToArray();
            var left = sprites.Min(sprite => sprite.X); var top = sprites.Min(sprite => sprite.Y);
            var width = sprites.Max(sprite => sprite.X + sprite.Size) - left;
            var height = sprites.Max(sprite => sprite.Y + sprite.Size) - top;
            var pixels = new byte[width * height * 4];
            var priority = new byte[width * height];
            foreach (var sprite in sprites.AsEnumerable().Reverse())
            for (var y = 0; y < sprite.Size; y++)
            for (var x = 0; x < sprite.Size; x++)
            {
                var xx = (sprite.Attributes & 64) != 0 ? sprite.Size - 1 - x : x;
                var yy = (sprite.Attributes & 128) != 0 ? sprite.Size - 1 - y : y;
                var tile = sprite.Tile + ((sprite.Attributes & 1) << 8) + xx / 8 + yy / 8 * 16;
                var color = Decode4(vram, objectBase + tile * 32 + (yy & 7) * 2, 7 - (xx & 7));
                if (color != 0)
                {
                    var pixel = (sprite.Y - top + y) * width + sprite.X - left + x;
                    Pixel(pixels, pixel * 4,
                        memory.ReadWord(0x300 + (((sprite.Attributes >> 1) & 7) * 16 + color) * 2));
                    priority[pixel] = (byte)(3 + ((sprite.Attributes >> 4) & 3) * 3);
                }
            }
            return new(width, height, left - xPosition, top - (yPosition - 1), pixels) { Priority = priority };
        }

    private static int Decode4(byte[] tiles, int at, int bit) =>
        ((tiles[at] >> bit) & 1) | (((tiles[at + 1] >> bit) & 1) << 1) |
        (((tiles[at + 16] >> bit) & 1) << 2) | (((tiles[at + 17] >> bit) & 1) << 3);

    private static void Pixel(byte[] pixels, int at, int rgb)
    {
        for (var channel = 0; channel < 3; channel++)
        { var value = (rgb >> (channel * 5)) & 31; pixels[at + channel] = (byte)(value << 3 | value >> 2); }
        pixels[at + 3] = 255;
    }
    private static string FileSha(string path)
    { using var input = File.OpenRead(path); return Convert.ToHexString(SHA256.HashData(input)); }
}
