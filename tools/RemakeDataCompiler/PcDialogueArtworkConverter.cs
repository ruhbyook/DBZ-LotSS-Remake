using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcDialogueArtworkConverter
{
    public static void Upgrade(string rom, string previous, string destination)
    {
        if (File.Exists(destination) || File.Exists(destination + ".partial"))
            throw new IOException("Choose a fresh dialogue asset path.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        var source = new OriginalEffectData(File.ReadAllBytes(rom));
        var world = new PcWorldConverter(source);
        byte[] manifest;
        using (var zip = ZipFile.OpenRead(previous))
        using (var input = zip.GetEntry("game.json")!.Open())
        using (var output = new MemoryStream()) { input.CopyTo(output); manifest = output.ToArray(); }
        var parent = Convert.ToHexString(SHA256.HashData(manifest));
        var document = JsonNode.Parse(manifest)!.AsObject();
        if (document.ContainsKey("DialogueArtwork")) throw new InvalidDataException("Dialogue artwork is already present.");
        var messages = document["Messages"]!.Deserialize<PcMessageScript[]>()!;
        var count = (source.ReadWord(0x078000) - 0x8000) / 2;
        var pages = 0;
        foreach (var message in messages)
        {
            var fresh = message.Id < count ? world.Message(message.Id) : message.Id >= 65536
                ? new PcMessageScript(message.Id, [new("text", message.Id - 65536, world.Text(1, message.Id - 65536))]) : null;
            if (fresh is null || fresh.Operations.Length != message.Operations.Length)
                throw new InvalidDataException($"The dialogue operation graph changed at{message.Id}.");
            for (var operation = 0; operation < message.Operations.Length; operation++)
            {
                var old = message.Operations[operation];
                var next = fresh.Operations[operation];
                if (old.Kind != next.Kind || old.Value != next.Value || (old.Pages?.Length ?? 0) != (next.Pages?.Length ?? 0))
                    throw new InvalidDataException($"The dialogue service graph changed at{message.Id}/{operation}.");
                if (old.Pages is null) continue;
                for (var page = 0; page < old.Pages.Length; page++)
                {
                    var before = old.Pages[page];
                    var after = next.Pages![page];
                    if (before.Portrait != after.Portrait) throw new InvalidDataException("Dialogue portrait identity changed.");
                    if (before.Text != after.Text)
                        throw new InvalidDataException("The original dialogue text changed.");
                    old.Pages[page] = before with { Family = after.Family };
                    pages++;
                }
            }
        }
        if (messages.SelectMany(message => message.Operations).SelectMany(operation => operation.Pages ?? [])
            .Any(page => page.Text.Contains('\uFFFD')))
            throw new InvalidDataException("Damaged dialogue characters remain.");
        var scratch = new EffectVmMemory(new byte[0x20000]);
        new OriginalGraphicsResourceLoader(source, scratch).LoadPlanar(0x088000, 0x9000);
        var font = scratch.Bytes.Slice(0x9000, scratch.ReadWord(0x89)).ToArray();
        var art = new PcDialogueArtwork
        {
            Font = Atlas(1), Symbols = Atlas(2),
            Glyphs = PcWorldConverter.Glyphs.GroupBy(item => item.Value).ToDictionary(group => group.Key, group => group.First().Key),
            Windows = new[] { 2, 3 }.Select(Window).ToArray(),
            Portraits = messages.SelectMany(message => message.Operations).SelectMany(operation => operation.Pages ?? [])
                .Where(page => page.Portrait is >= 0 and <= 151).Select(page => page.Portrait!.Value).Append(0x93).Distinct().Order().Select(Portrait).ToArray()
        };
        document["DialogueArtwork"] = JsonSerializer.SerializeToNode(art);
        document["Messages"] = JsonSerializer.SerializeToNode(messages);
        document["PreviousContentIdentities"]!.AsArray().Add(parent);
        document["Opening"]!["CompatibleParentIdentities"]!.AsArray().Add(parent);
        File.Copy(previous, destination + ".partial");
        using (var zip = ZipFile.Open(destination + ".partial", ZipArchiveMode.Update))
        {
            zip.GetEntry("game.json")!.Delete();
            using var output = zip.CreateEntry("game.json", CompressionLevel.Fastest).Open();
            JsonSerializer.Serialize(output, document);
        }
        using (var verified = new PcContent(destination + ".partial", validateImagePixels: false, deferAnimations: true))
        {
            if (verified.Data.DialogueArtwork?.Portraits.Length != art.Portraits.Length ||
                !verified.Data.PreviousContentIdentities.Contains(parent))
                throw new InvalidDataException("Native dialogue or parent-save compatibility failed.");
        }
        File.Move(destination + ".partial", destination);
        File.WriteAllText(destination + ".conversion.json", JsonSerializer.Serialize(new { Passed = true,
            Pages = pages, OriginalTextPreserved = true, Portraits = art.Portraits.Length, ParentIdentity = parent,
            LegacyPortraitReferencesWithoutSourceGraphics = messages.SelectMany(message => message.Operations)
                .SelectMany(operation => operation.Pages ?? []).Where(page => page.Portrait is > 151)
                .Select(page => page.Portrait!.Value).Distinct().ToArray(),
            ExistingArchivePayloadsRetained = true, RuntimeRequiresRom = false, OriginalCpuExecuted = false },
            new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine($"Preserved {pages} original text pages, packaged {art.Portraits.Length} original portraits.");

        void Pixel(byte[] pixels, int at, int color)
        {
            var rgb = source.ReadWord(0x08DD44 + color * 2);
            for (var channel = 0; channel < 3; channel++)
            {
                var value = rgb >> (channel * 5) & 31;
                pixels[at + channel] = (byte)(value << 3 | value >> 2);
            }
            pixels[at + 3] = 255;
        }

        byte[] Atlas(int palette)
        {
            var pixels = new byte[128 * 192 * 4];
            for (var tile = 0; tile < 384; tile++)
            for (var y = 0; y < 8; y++)
            for (var x = 0; x < 8; x++)
            {
                var at = tile * 16 + y * 2;
                var color = (font[at] >> (7 - x) & 1) | (font[at + 1] >> (7 - x) & 1) << 1;
                if (color != 0) Pixel(pixels, ((tile / 16 * 8 + y) * 128 + tile % 16 * 8 + x) * 4, palette * 4 + color);
            }
            return pixels;
        }

        PcDialogueWindow Window(int family)
        {
            var memory = new EffectVmMemory(new byte[0x20000]);
            memory.WriteByte(0xD66, source.ReadByte(0x01D42E + family));
            var windows = new OriginalMessageWindows(source, memory);
            windows.Redraw();
            windows.RestorePortrait();
            var pixels = new byte[256 * 239 * 4];
            for (var y = 0; y < 239; y++)
            for (var x = 0; x < 256; x++)
            {
                var yy = y + 1;
                var word = memory.ReadWord(0x3000 + ((yy / 8) * 32 + x / 8) * 2);
                if (word == 0) continue;
                var row = (yy & 7) ^ ((word & 32768) != 0 ? 7 : 0);
                var bit = (x & 7) ^ ((word & 16384) != 0 ? 0 : 7);
                var at = (word & 1023) * 16 + row * 2;
                var color = (font[at] >> bit & 1) | (font[at + 1] >> bit & 1) << 1;
                if (color != 0) Pixel(pixels, (y * 256 + x) * 4, (word >> 10 & 7) * 4 + color);
            }
            var start = source.ReadWord(0x01CCB4 + family * 2) / 2;
            return new(family, start % 32 * 8, start / 32 * 8 - 1, pixels);
        }

        PcDialoguePortrait Portrait(int identity)=>ResolvePortrait(source,identity);
    }
    // Shared offline source portrait resolver; dynamic F4 substitutions may
    // reference identities that never occur literally in the message table.
    public static PcDialoguePortrait ResolvePortrait(OriginalEffectData source,int identity)
    {
        ArgumentNullException.ThrowIfNull(source);
        if(identity is<0 or>151)throw new ArgumentOutOfRangeException(nameof(identity));
        var memory = new EffectVmMemory(new byte[0x20000]);
        memory.WriteByte(0xD75, 0xA0); memory.WriteWord(0xD7A, 0xE00);
        memory.WriteByte(0xD00, 0xA0); memory.WriteByte(0xD01, identity);
        memory.WriteWord(0xD02, 0x30B0); memory.WriteByte(0xD86, 128);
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
        var left = sprites.Min(sprite => sprite.X);
        var top = sprites.Min(sprite => sprite.Y);
        var width = sprites.Max(sprite => sprite.X + sprite.Size) - left;
        var height = sprites.Max(sprite => sprite.Y + sprite.Size) - top;
        var pixels = new byte[width * height * 4];
        foreach (var sprite in sprites.AsEnumerable().Reverse())
        for (var y = 0; y < sprite.Size; y++)
        for (var x = 0; x < sprite.Size; x++)
        {
            var xx = (sprite.Attributes & 64) != 0 ? sprite.Size - 1 - x : x;
            var yy = (sprite.Attributes & 128) != 0 ? sprite.Size - 1 - y : y;
            var tile = sprite.Tile + ((sprite.Attributes & 1) << 8) + xx / 8 + yy / 8 * 16;
            var at = tile * 32 + (yy & 7) * 2;
            var bit = 7 - (xx & 7);
            var color = (vram[at] >> bit & 1) | (vram[at + 1] >> bit & 1) << 1 |
                (vram[at + 16] >> bit & 1) << 2 | (vram[at + 17] >> bit & 1) << 3;
            if (color == 0) continue;
            var rgb = memory.ReadWord(0x300 + ((sprite.Attributes >> 1 & 7) * 16 + color) * 2);
            var output = ((sprite.Y - top + y) * width + sprite.X - left + x) * 4;
            for (var channel = 0; channel < 3; channel++)
            {
                var value = rgb >> (channel * 5) & 31;
                pixels[output + channel] = (byte)(value << 3 | value >> 2);
            }
            pixels[output + 3] = 255;
        }
        return new(identity, left, top, width, height, pixels);
    }
    public static byte[] ReferencePage(byte[] rom, int scriptIndex)
    {
        var source = new OriginalEffectData(rom);
        var memory = new EffectVmMemory(new byte[0x20000]);
        var script = new OriginalBattleVisualScript(source, memory);
        script.InitializeFieldTable();
        script.Start(scriptIndex);
        var runner = new PcCaptionMessageReference(source, memory);
        var ready = false;
        for (var tick = 0; tick < 2048; tick++)
        {
            runner.ExecuteTick();
            if ((memory.ReadByte(0x71B) & 15) is 2 or 3) { ready = true; break; }
        }
        if (!ready) throw new InvalidDataException("The reference field page did not reach its input gate.");
        memory.WriteWord(0x4F, 0);
        runner.ExecuteTick();
        var fontMemory = new EffectVmMemory(new byte[0x20000]);
        new OriginalGraphicsResourceLoader(source, fontMemory).LoadPlanar(0x088000, 0x9000);
        var font = fontMemory.Bytes.Slice(0x9000, fontMemory.ReadWord(0x89)).ToArray();
        var result = new byte[256 * 239 * 4];
        for (var y = 0; y < 239; y++)
        for (var x = 0; x < 256; x++)
        {
            var destination = (y * 256 + x) * 4;
            result[destination + 3] = 255;
            var row = y + 1;
            var word = memory.ReadWord(0x3000 + ((row / 8) * 32 + x / 8) * 2);
            if (word == 0) continue;
            var yy = (row & 7) ^ ((word & 32768) != 0 ? 7 : 0);
            var bit = (x & 7) ^ ((word & 16384) != 0 ? 0 : 7);
            var at = (word & 1023) * 16 + yy * 2;
            var color = (font[at] >> bit & 1) | (font[at + 1] >> bit & 1) << 1;
            if (color == 0) continue;
            var rgb = source.ReadWord(0x08DD44 + (((word >> 10 & 7) * 4 + color) * 2));
            for (var channel = 0; channel < 3; channel++)
            {
                var value = rgb >> (channel * 5) & 31;
                result[destination + channel] = (byte)(value << 3 | value >> 2);
            }
        }
        return result;
    }

}
