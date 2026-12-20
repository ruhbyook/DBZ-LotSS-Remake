using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcBattleItemArtworkConverter
{
    public static void Upgrade(string rom, string previous, string destination)
    {
        if (File.Exists(destination) || File.Exists(destination + ".partial"))
            throw new IOException("Choose a fresh battle item panel package.");
        byte[] before;
        using (var archive = ZipFile.OpenRead(previous))
        using (var input = archive.GetEntry("game.json")!.Open())
        using (var copy = new MemoryStream()) { input.CopyTo(copy); before = copy.ToArray(); }
        var game = JsonNode.Parse(before)!.AsObject();
        var field = game["FieldMenuArtwork"]?.AsObject()
            ?? throw new InvalidDataException("Package the original field menu first.");
        if (field["BattleItems"] is not null) throw new InvalidDataException("Battle item panels already exist.");
        var ui = game["BattleUi"]!.Deserialize<PcBattleUiData>()!;
        var items = game["Items"]!.Deserialize<PcItemDefinition[]>()!;
        var source = new OriginalEffectData(File.ReadAllBytes(rom));
        var art = Build(source, items);
        if (!art.Items.Keys.OrderBy(id => id).SequenceEqual(ui.ItemLabels.Keys.OrderBy(id => id)))
            throw new InvalidDataException("The original item panel/name domains differ.");
        foreach (var panel in art.Items.Values)
        foreach (var word in panel.Preview.Concat(panel.Description))
            if (word != 0 && (word & 1023) * 16 + 15 >= ui.Font.Length)
                throw new InvalidDataException("An item panel requires a glyph outside the qualified bitmap font.");
        field["BattleItems"] = JsonSerializer.SerializeToNode(art);
        var parent = Convert.ToHexString(SHA256.HashData(before));
        var parents = game["PreviousContentIdentities"]?.AsArray() ?? new JsonArray();
        if (game["PreviousContentIdentities"] is null) game["PreviousContentIdentities"] = parents;
        if (!parents.Any(value => value!.GetValue<string>() == parent)) parents.Add(parent);
        if (game["Opening"] is { } opening)
        {
            var compatible = opening["CompatibleParentIdentities"]?.AsArray() ?? new JsonArray();
            if (opening["CompatibleParentIdentities"] is null) opening["CompatibleParentIdentities"] = compatible;
            if (!compatible.Any(value => value!.GetValue<string>() == parent)) compatible.Add(parent);
        }
        var partial = destination + ".partial";
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        File.Copy(previous, partial);
        try
        {
            using (var archive = ZipFile.Open(partial, ZipArchiveMode.Update))
            {
                archive.GetEntry("game.json")!.Delete();
                using var output = archive.CreateEntry("game.json", CompressionLevel.Fastest).Open();
                JsonSerializer.Serialize(output, game);
            }
            using (var loaded = new PcContent(partial, validateImagePixels: false, deferAnimations: true))
                if (JsonSerializer.Serialize(loaded.Data.FieldMenuArtwork!.BattleItems) != JsonSerializer.Serialize(art))
                    throw new InvalidDataException("Original battle item panels failed the native loader round trip.");
            File.Move(partial, destination);
        }
        catch
        {
            if (File.Exists(partial)) File.Delete(partial);
            throw;
        }
        File.WriteAllText(destination + ".battle-items.json", JsonSerializer.Serialize(new
        {
            Passed = true, ParentIdentity = parent, ParentSha256 = FileSha(previous), ContentSha256 = FileSha(destination),
            SourceSha256 = FileSha(rom), Items = art.Items.Count, SourceRequest = 0x90,
            InactiveLegacyItemDefinitionsPreserved = items.Where(item => !art.Items.ContainsKey(item.Id)).Select(item => item.Id).ToArray(),
            ExistingArchivePayloadsRetained = true, ExistingGraphicsAudioAndPalettesUnchanged = true,
            NewArchivePayloadEntries = 0, SourceCpuExecuted = false, RuntimeRequiresRom = false
        }, new JsonSerializerOptions { WriteIndented = true }));
    }

    public static PcBattleItemArtwork Build(OriginalEffectData source, IReadOnlyList<PcItemDefinition> items)
    {
        var money = new EffectVmMemory(new byte[0x20000]);
        money.WriteByte(0xD66, 0x18);
        new OriginalMessageWindows(source, money).Redraw();
        new OriginalPlanningMenuArtwork(source, money).Label(0x16, 0x4DE);
        var panels = new Dictionary<int, PcBattleItemPanel>();
        // The original counted item-name table ends at its first payload.
        // Older converted Items also retain inactive trailing definitions;
        // those remain in game.json but have no original menu-name/text row.
        var nameBytes = source.ReadWord(0x02B0D9) - 0xB0D9;
        if (nameBytes <= 0 || (nameBytes & 1) != 0)
            throw new InvalidDataException("Invalid original item-name table extent.");
        var nameCount = nameBytes / 2;
        foreach (var item in items.Where(item => item.Id >= 0 && item.Id < nameCount))
        {
            var memory = Preview(source, item.Id);
            var preview = Words(memory);
            var portraits = new OriginalUiPortraits(source, memory);
            portraits.RefreshRequested();
            portraits.AppendObjects();
            var vram = new byte[65536];
            foreach (var queue in new[] { 0x800, 0x808 })
                memory.Bytes.Slice(memory.ReadWord(queue + 3), memory.ReadWord(queue + 6))
                    .CopyTo(vram.AsMemory(memory.ReadWord(queue + 1) * 2));
            var video = new OriginalVideoMemory(vram, memory.Bytes.Span.Slice(0x200, 512),
                memory.Bytes.Span.Slice(0x400, 544));
            var rendered = OriginalSpriteLayerRenderer.RenderWithPriority(video);
            var opaque = Enumerable.Range(0, 256 * 224).Where(at => rendered.Pixels[at * 4 + 3] != 0).ToArray();
            if (opaque.Length == 0) throw new InvalidDataException("Original item portrait has no displayed pixels for item" + item.Id);
            var left = opaque.Min(at => at % 256); var right = opaque.Max(at => at % 256);
            var top = opaque.Min(at => at / 256); var bottom = opaque.Max(at => at / 256);
            var width = right - left + 1; var height = bottom - top + 1;
            var pixels = new byte[width * height * 4]; var priorities = new byte[width * height];
            for (var y = 0; y < height; y++)
            {
                rendered.Pixels.AsSpan(((top + y) * 256 + left) * 4, width * 4)
                    .CopyTo(pixels.AsSpan(y * width * 4));
                rendered.Priority.AsSpan((top + y) * 256 + left, width).CopyTo(priorities.AsSpan(y * width));
            }
            var portrait = new PcBattleUiSprite(width, height, left - 176, top - 47, pixels) { Priority = priorities };
            panels.Add(item.Id, new(preview, Description(source, item.Id), portrait));
        }
        var category = source.ReadWord(0x02E233 + 0x0C * 3);
        return new(Words(money), panels)
        {
            CategoryCursors = [category + source.ReadWord(0x01BF61), category + source.ReadWord(0x01BF63), category + source.ReadWord(0x01BF65)]
        };
    }

    // Extracted pure writes from OriginalRaditzPlanning.DrawSelectedItemPreview
    // and its source01:CACB price tail. No selection controller is advanced.
    internal static EffectVmMemory Preview(OriginalEffectData source, int item)
    {
        var memory = new EffectVmMemory(new byte[0x20000]);
        memory.WriteByte(0x61, 1);
        memory.WriteByte(0xD66, 0x0D);
        new OriginalMessageWindows(source, memory).Redraw();
        new OriginalPlanningMenuArtwork(source, memory).Template(7);
        new OriginalPlanningMenuArtwork(source, memory).AttributeTemplate(0x2A, 0x128);
        memory.WriteByte(0xD00, 0x99); memory.WriteByte(0xD01, item);
        memory.WriteWord(0xD02, 0xB030); memory.WriteByte(0xD75, 0x90);
        memory.WriteWord(0xD7A, 0x1000);
        for (var cursor = 0; cursor < 512; cursor += 4) memory.WriteByte(0x401 + cursor, 240);
        memory.WriteWord(0x22, 0x228);
        OriginalHudResource.Draw(source, memory, 0x2D, 0x228, null);
        var price = item == 0x0F ? 0 : source.ReadByte(0x01CB8B + item);
        if (price == 255) OriginalHudResource.Draw(source, memory, 0x2F, memory.ReadWord(0x22), null);
        else
        {
            new OriginalBattleResultNumber(memory).FormatDigits(price);
            int[] digits = [memory.ReadByte(0xD6E) & 15, memory.ReadByte(0xD6D) & 15, memory.ReadByte(0xD6C) & 15];
            var destination = memory.ReadWord(0x22);
            if (digits[0] != 0) Digit(destination, 0x356C + digits[0]);
            destination += 2;
            if (digits[0] != 0 || digits[1] != 0) Digit(destination, (digits[1] == 0 ? 0x3562 : 0x3563) + digits[1]);
            destination += 2;
            Digit(destination, (digits[2] == 0 ? 0x3562 : 0x3563) + digits[2]);
        }
        return memory;

        void Digit(int destination, int tile)
        {
            memory.WriteWord(0x3000 + destination, tile);
            memory.WriteWord(0x3040 + destination,
                tile == 0x3562 || tile == 0x3569 ? 0xB562 : tile == 0x356B ? 0xB56B : tile + 0x10);
        }
    }

    internal static ushort[] Description(OriginalEffectData source, int item)
    {
        var memory = new EffectVmMemory(new byte[0x20000]);
        memory.WriteByte(0x61, 1); memory.WriteByte(0x25, 2);
        memory.WriteByte(0xD66, 0x0C);
        new OriginalMessageWindows(source, memory).Redraw();
        for (var row = 0; row < 6; row++)
        for (var column = 0; column < 16; column++)
            memory.WriteWord(0x3598 + row * 0x40 + column * 2, 0x2401);
        // Source selects the item text family directly rather than a new
        // field/story script.725=7 reaches StartTick's actual item index.
        new OriginalBattleVisualScript(source, memory).InitializeFieldTable();
        memory.WriteByte(0xD7C, item); memory.WriteByte(0x71B, 0xC0);
        memory.WriteByte(0x725, 7); memory.WriteByte(0x733, 0);
        var runner = new PcCaptionMessageReference(source, memory, null, _ => { }, false);
        for (var tick = 0; tick < 2048; tick++)
        {
            try { runner.ExecuteTick(); }
            catch (InvalidDataException error)
            {
                throw new InvalidDataException($"Source item description {item} failed. Phase{memory.ReadByte(0x71B):X2}, index{memory.ReadWord(0x723):X4}, family{memory.ReadByte(0x733):X2}.", error);
            }
            memory.WriteByte(0x800, 0); memory.WriteByte(0x808, 0);
            if ((memory.ReadByte(0x71B) & 15) == 3 || memory.ReadByte(0x71B) < 128) return Words(memory);
        }
        throw new InvalidDataException("The original item description did not reach its complete text boundary.");
    }

    private static ushort[] Words(EffectVmMemory memory) => Enumerable.Range(0, 1024)
        .Select(index => (ushort)memory.ReadWord(0x3000 + index * 2)).ToArray();
    private static string FileSha(string path)
    { using var stream = File.OpenRead(path); return Convert.ToHexString(SHA256.HashData(stream)); }
}
