using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcFieldMenuArtworkConverter
{
    public static void Upgrade(string rom, string previous, string destination, bool repairNoFlight = false)
    {
        if (File.Exists(destination) || File.Exists(destination + ".partial"))
            throw new IOException("Choose a fresh original field menu content path.");
        var source = new OriginalEffectData(File.ReadAllBytes(rom));
        if (source.ReadWord(0x02E0F2) != 0x0B08 || source.ReadWord(0x02E0F4) != 0x0484 ||
            source.ReadWord(0x02E0F2 + 10 * 4) != 0x0808 || source.ReadWord(0x02E0F4 + 10 * 4) != 0x0544 ||
            source.ReadWord(0x02E233) != 0x04C6 || source.ReadWord(0x01BF63) != 0x0080 ||
            source.ReadByte(0x01A68C) != 0xA9 || source.ReadByte(0x01A68D) != 2)
            throw new InvalidDataException("The original field menu layout differs from its primary pins.");
        byte[] manifest;
        using (var archive = ZipFile.OpenRead(previous))
        using (var input = archive.GetEntry("game.json")!.Open())
        using (var buffer = new MemoryStream()) { input.CopyTo(buffer); manifest = buffer.ToArray(); }
        var node = JsonNode.Parse(manifest)!.AsObject();
        if (node["BattleUi"] is null) throw new InvalidDataException("Package the shared original bitmap UI first.");
        if ((node["FieldMenuArtwork"] is not null) != repairNoFlight)
            throw new InvalidDataException("Choose initial field-menu conversion or an existing menu repair.");
        var rebuilt = Build(source, node["Actors"]!.Deserialize<PcActor[]>()!);
        var art = repairNoFlight ? node["FieldMenuArtwork"]!.Deserialize<PcFieldMenuArtwork>()! : rebuilt;
        // Preserve later inventory/recovery/party artwork and every other packaged field.
        if (repairNoFlight) art.Templates[71] = rebuilt.Templates[71];
        node["FieldMenuArtwork"] = JsonSerializer.SerializeToNode(art);
        var parentIdentity = Convert.ToHexString(SHA256.HashData(manifest));
        node["PreviousContentIdentities"]!.AsArray().Add(parentIdentity);
        node["Opening"]?["CompatibleParentIdentities"]?.AsArray().Add(parentIdentity);
        var partial = destination + ".partial";
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        File.Copy(previous, partial);
        try
        {
            using (var archive = ZipFile.Open(partial, ZipArchiveMode.Update))
            {
                archive.GetEntry("game.json")!.Delete();
                using var output = archive.CreateEntry("game.json", CompressionLevel.Fastest).Open();
                JsonSerializer.Serialize(output, node);
            }
            using (var verified = new PcContent(partial, validateImagePixels: false, deferAnimations: true))
                if (verified.Data.FieldMenuArtwork is null) throw new InvalidDataException("Original field menu did not reload.");
            File.Move(partial, destination);
        }
        catch
        {
            if (File.Exists(partial)) File.Delete(partial);
            throw;
        }
        File.WriteAllText(destination + ".field-menu.json", JsonSerializer.Serialize(new
        {
            Passed = true, ParentSha256 = Hash(previous), ContentSha256 = Hash(destination),
            ParentIdentity = parentIdentity, Menus = art.Templates.Count, Portraits = art.PortraitIndices.Count,
            NewArchivePayloadEntries = 0, ExistingArchivePayloadsPreserved = true,
            RuntimeRomRequired = false, OriginalCpuExecuted = false
        }, new JsonSerializerOptions { WriteIndented = true }));
    }

    public static PcFieldMenuArtwork Build(OriginalEffectData source, IReadOnlyList<PcActor> actors)
    {
        if (source.ReadWord(0x01A4F5 + 71 * 2) != 0xB488 ||
            source.ReadByte(0x01B492) != 0xA9 || source.ReadByte(0x01B493) != 0x4A)
            throw new InvalidDataException("Original no-flight command label dispatch differs.");
        var art = new PcFieldMenuArtwork
        {
            PortraitPositions = Enumerable.Range(0, 9).Select(index => (int)source.ReadWord(0x01C833 + index * 2)).ToArray(),
            PortraitStyles = Enumerable.Range(0, 16).Select(index => (ushort)source.ReadWord(0x01C865 + index * 2)).ToArray(),
            PortraitPalette = Enumerable.Range(0, 32).Select(index => (ushort)source.ReadWord(0x09D200 + index * 2)).ToArray()
        };
        foreach (var kind in new[] { 0, 1, 10, 71 })
        {
            var memory = new EffectVmMemory(new byte[0x20000]);
            memory.WriteByte(0xD66, kind);
            new OriginalMessageWindows(source, memory).Redraw();
            // Source01:A4F5 dispatches kind47 to01:B488, which requests label4A.
            // Kind47 is a window selector, not an index into the label table.
            var label = kind switch { 0 => 0, 1 => 1, 10 => 2, _ => 0x4A };
            new OriginalPlanningMenuArtwork(source, memory).Template(label);
            art.Templates.Add(kind, Enumerable.Range(0, 1024).Select(index => (ushort)memory.ReadWord(0x3000 + index * 2)).ToArray());
            art.Cursors.Add(kind, source.ReadWord(0x02E233 + kind * 3));
        }
        foreach (var kind in new[] { 2, 3, 4, 5, 6, 7, 8, 11, 12, 14, 20, 0x19 })
        {
            var dimensions = source.ReadWord(0x02E0F2 + kind * 4);
            art.Windows.Add(kind, new PcBattleUiWindow(
                source.ReadWord(0x02E0F4 + kind * 4), dimensions & 255, dimensions >> 8,
                source.ReadWord(0x02E233 + kind * 3)));
        }
        foreach (var pair in new[] { (Kind: 5, Label: 4), (Kind: 14, Label: 8) })
        {
            var memory = new EffectVmMemory(new byte[0x20000]);
            new OriginalPlanningMenuArtwork(source, memory).Template(pair.Label);
            art.Templates.Add(pair.Kind, Enumerable.Range(0, 1024)
                .Select(index => (ushort)memory.ReadWord(0x3000 + index * 2)).ToArray());
        }
        foreach (var actor in actors)
        {
            var entry = 0x02A3B4 + actor.Id * 3;
            var pointer = source.ReadWord(entry) | source.ReadByte(entry + 2) << 16;
            if (pointer == 0) continue;
            var memory = new EffectVmMemory(new byte[0x20000]);
            new OriginalGraphicsResourceLoader(source, memory).LoadPlanar(pointer, 0x9000);
            // 01:C987 selects the second 0x100-byte portrait variant for
            // identities marked by 02:A57C before its two split uploads.
            var variant = (source.ReadWord(0x02A57C + actor.Id / 8) &
                source.ReadByte(0x039B9B + (actor.Id & 7))) != 0 ? 0x100 : 0;
            if (memory.ReadWord(0x89) < 0x300 + variant)
                throw new InvalidDataException("Original field portrait resource is too short.");
            var pixels = new byte[1024];
            int[] tileRows = [0, 16, 4, 20]; // 01:C6CB alternates its two source row pairs.
            for (var y = 0; y < 32; y++)
            for (var x = 0; x < 32; x++)
            {
                var tile = tileRows[y / 8] + x / 8;
                var at = 0x9000 + variant + tile * 32 + (y & 7) * 2;
                var bit = 7 - (x & 7);
                pixels[y * 32 + x] = (byte)((memory.ReadByte(at) >> bit & 1) |
                    (memory.ReadByte(at + 1) >> bit & 1) << 1 |
                    (memory.ReadByte(at + 16) >> bit & 1) << 2 |
                    (memory.ReadByte(at + 17) >> bit & 1) << 3);
            }
            art.PortraitIndices.Add(actor.Id, pixels);
            var palette = 0x090000 | source.ReadWord(0x02A284 + actor.Id * 2);
            art.ActorPalettes.Add(actor.Id, Enumerable.Range(0, 16).Select(index => (ushort)source.ReadWord(palette + index * 2)).ToArray());
        }
        PcFieldPartyArtworkConverter.Populate(source, art);
        PcFieldMenuRecoveryArtworkConverter.Populate(source, art);
        return art;
    }

    private static string Hash(string path)
    {
        using var input = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(input));
    }
}
