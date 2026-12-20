using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcFieldPartyArtworkConverter
{
    public static void Populate(OriginalEffectData source, PcFieldMenuArtwork art)
    {
        var party = new PcFieldPartyArtwork
        {
            Palette = Enumerable.Range(0, 32).Select(index =>
                (ushort)(index == 0 || index >= 28 ? 0 : source.ReadWord(0x08DD44 + index * 2))).ToArray(),
            Numbers = Enumerable.Range(0, 9).Select(index => source.ReadWord(0x019158 + index * 2)).ToArray(),
            Heads = Enumerable.Range(0, 9).Select(index => source.ReadWord(0x0192E9 + index * 2)).ToArray(),
            GridCursors = Enumerable.Range(0, 9).Select(index => source.ReadWord(0x01BD32 + index * 2)).ToArray(),
            SkillCursor = source.ReadWord(0x02E233 + 19 * 3)
        };
        var memory = new EffectVmMemory(new byte[0x20000]);
        var labels = new OriginalPlanningMenuArtwork(source, memory);
        memory.WriteByte(0xD66, 15);
        new OriginalMessageWindows(source, memory).Redraw();
        for (var at = 0x6C0; at < 0x800; at += 2) memory.WriteWord(0x3000 + at, 0x2400);
        // Original A77B reads seven three-byte records from A7D2. Its first
        // two records use a26-tile fill, and the others use fixed templates.
        for (var record = 0; record < 7; record++)
        {
            var entry = 0x01A7D2 + record * 3;
            var id = source.ReadByte(entry);
            var destination = source.ReadWord(entry + 1);
            if (record < 2)
                for (var column = 0; column < 26; column++) memory.WriteWord(0x3000 + destination + column * 2, 0x2525);
            else labels.AttributeTemplate(id, destination);
        }
        foreach (var destination in party.Numbers) labels.AttributeTemplate(13, destination - 0x38);
        party.Grid = Tiles(memory);
        party.EmptyCells = party.Heads.Select(destination =>
        {
            var empty = new EffectVmMemory(new byte[0x20000]);
            var drawing = new OriginalPlanningMenuArtwork(source, empty);
            drawing.AttributeTemplate(0x30, destination + 0x38);
            OriginalHudResource.Draw(source, empty, 0x31, destination + 0x42, null);
            return Tiles(empty);
        }).ToArray();

        memory = new EffectVmMemory(new byte[0x20000]);
        foreach (var kind in new[] { 16, 17, 18, 19 })
        {
            memory.WriteByte(0xD66, kind);
            new OriginalMessageWindows(source, memory).Redraw();
        }
        labels = new OriginalPlanningMenuArtwork(source, memory);
        labels.AttributeTemplate(12, 0xC6);
        // 01:90E8 special-cases window10hex: the portrait mask belongs
        // at058C, not the grid cell's0094 which erases the stats border.
        labels.AttributeTemplate(13, 0x58C);
        labels.Label(0x12, 0x306);
        labels.Label(0x13, 0x406);
        labels.Template(14);
        labels.Label(0x14, 0x2A0);
        memory.WriteWord(0x340C, 0x24EE);
        memory.WriteWord(0x340E, 0x24EF);
        memory.WriteWord(0x3386, 0x24EB);
        memory.WriteWord(0x3388, 0x250E);
        party.Detail = Tiles(memory);

        for (var style = 0; style < 7; style++)
        {
            var favorite = new EffectVmMemory(new byte[0x20000]);
            OriginalHudResource.Draw(source, favorite, 0x2C, 0x68C, null);
            OriginalHudResource.Draw(source, favorite, 0x20 + style, 0x68E, null);
            party.Favorite.Add(style, Tiles(favorite));
        }
        memory = new EffectVmMemory(new byte[0x20000]);
        memory.WriteByte(0xD66, 4);
        new OriginalMessageWindows(source, memory).Redraw();
        labels = new OriginalPlanningMenuArtwork(source, memory);
        labels.Label(0x1E, 0x5E4);
        labels.AttributeTemplate(3, 0x672);
        party.OrderConfirmation = Tiles(memory);
        art.Party = party;
    }

    private static ushort[] Tiles(EffectVmMemory memory) =>
        Enumerable.Range(0, 1024).Select(index => (ushort)memory.ReadWord(0x3000 + index * 2)).ToArray();
}
