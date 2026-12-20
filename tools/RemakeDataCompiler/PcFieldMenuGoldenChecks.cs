using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcFieldMenuGoldenChecks
{
    public static object Run(PcContent content, byte[] rom, string outputDirectory)
    {
        if (Directory.Exists(outputDirectory)) throw new IOException("Choose fresh field menu source goldens.");
        Directory.CreateDirectory(outputDirectory);
        var source = new OriginalEffectData(rom);
        var art = content.Data.FieldMenuArtwork ?? throw new InvalidDataException("Missing original field menu artwork.");
        var ui = content.Data.BattleUi ?? throw new InvalidDataException("Missing original bitmap UI.");
        var checks = 0;
        void Check(bool value, string reason)
        {
            checks++;
            if (!value) throw new InvalidDataException(reason);
        }
        var fontMemory = new EffectVmMemory(new byte[0x20000]);
        new OriginalGraphicsResourceLoader(source, fontMemory).LoadPlanar(0x088000, 0x9000);
        var font = fontMemory.Bytes.Slice(0x9000, fontMemory.ReadWord(0x89)).ToArray();
        var palette = Enumerable.Range(0, 32).Select(index => (ushort)source.ReadWord(0x08DD44 + index * 2)).ToArray();
        Check(font.AsSpan().SequenceEqual(ui.Font) && palette.SequenceEqual(ui.Palette),
            "The packaged UI font and palette match the original resource.");
        Check(art.PortraitPositions.SequenceEqual(Enumerable.Range(0, 9).Select(index => source.ReadWord(0x01C833 + index * 2))),
            "All nine source field-head destinations are preserved.");
        Check(source.ReadWord(0x01A4F5 + 71 * 2) == 0xB488 &&
            source.ReadByte(0x01B492) == 0xA9 && source.ReadByte(0x01B493) == 0x4A,
            "The original no-flight window dispatch independently selects command label4A.");
        var panelGoldens = new List<object>();
        var panels = new Dictionary<int, ushort[]>();
        foreach (var (kind, label, rows) in new[] { (0, 0, 5), (1, 1, 5), (10, 2, 3), (71, source.ReadByte(0x01B493), 4) })
        {
            var memory = new EffectVmMemory(new byte[0x20000]);
            memory.WriteByte(0xD66, kind);
            new OriginalMessageWindows(source, memory).Redraw();
            new OriginalPlanningMenuArtwork(source, memory).Template(label);
            var tiles = Enumerable.Range(0, 1024).Select(index => (ushort)memory.ReadWord(0x3000 + index * 2)).ToArray();
            Check(tiles.SequenceEqual(art.Templates[kind]), "Original panel tilemap differs for kind " + kind);
            Check(art.Cursors[kind] == source.ReadWord(0x02E233 + kind * 3), "Original cursor anchor differs for kind " + kind);
            panels.Add(kind, tiles);
            foreach (var row in Enumerable.Range(0, rows))
            foreach (var phase in new[] { 0, 8 })
            {
                var expectedTiles = tiles.ToArray();
                var destination = source.ReadWord(0x02E233 + kind * 3) + source.ReadWord(0x01BF61 + row * 2);
                expectedTiles[destination / 2] = (ushort)((phase & 8) == 0 ? 0x2927 : 0x2928);
                var native = new byte[256 * 239 * 4];
                PcBattleUiRenderer.Rasterize(ui, expectedTiles, native);
                var original = SourceRaster(expectedTiles, []);
                ComparePixels($"panel-{kind}-{row}-{phase}", native, original);
                panelGoldens.Add(new { Kind = kind, Row = row, Phase = phase, Width = 256, Height = 239,
                    Sha256 = Convert.ToHexString(SHA256.HashData(native)), SourceEqual = true });
                if (row == 0) File.WriteAllBytes(Path.Combine(outputDirectory, $"panel-{kind}-{phase}.rgba"), native);
            }
        }

        var heads = 0;
        foreach (var profile in new[]
        {
            (Identity:0,Roster:0,Giant:false), (Identity:1,Roster:2,Giant:false),
            (Identity:9,Roster:1,Giant:false), (Identity:59,Roster:0,Giant:false),
            (Identity:80,Roster:7,Giant:false), (Identity:16,Roster:1,Giant:true)
        })
        {
            var image = NativeHead(profile.Identity, profile.Roster, profile.Giant, 0x84);
            var original = SourceRaster(new ushort[1024], [(profile.Identity, profile.Roster, profile.Giant, 0x84)]);
            ComparePixels("head-" + profile.Identity, image, original);
            File.WriteAllBytes(Path.Combine(outputDirectory, "head-" + profile.Identity + ".rgba"), image);
            heads++;
        }

        var composition = 0;
        var game = PcSession.New(content, skipOpening: true);
        foreach (var kind in new[] { 0, 1, 10, 71 })
        {
            game.State.Flying = kind == 10;
            game.State.Map = kind == 71
                ? content.Data.Maps.First(map => map.Interior || (PcFieldMusicRules.Flags(map.Id) & 0x82) != 0).Id : 0;
            var profiles = game.State.Party.Select((member, index) =>
                (member.Id, (int)member.ToRecord(content.Data).OriginalRosterIndex,
                    (member.ToRecord(content.Data).SlotFlags & 2) != 0, source.ReadWord(0x01C833 + index * 2))).ToArray();
            var expectedTiles = panels[kind == 1 ? 0 : kind].ToArray();
            if (kind == 1)
                for (var index = 0; index < 1024; index++)
                    if (panels[1][index] != 0) expectedTiles[index] = panels[1][index];
            var cursor = source.ReadWord(0x02E233 + kind * 3);
            expectedTiles[cursor / 2] = 0x2927;
            var view = new PcFieldMenuView(kind == 1 ? PcFieldMenuPage.General : PcFieldMenuPage.Commands);
            var saved = game.Save();
            var native = PcFieldMenuRenderer.Compose(game, new byte[256 * 239 * 4], view, 0);
            var original = SourceRaster(expectedTiles, profiles);
            ComparePixels("composed-" + kind, native, original);
            Check(game.Save() == saved, "Composing the field menu changes no native state.");
            File.WriteAllBytes(Path.Combine(outputDirectory, "composed-" + kind + ".rgba"), native);
            composition++;
        }
        var numbers = VerifyPackedNumbers();
        var bytes = VerifyByteNumbers();
        var statuses = 0;
        game.State.Map = 0;
        game.State.Flying = false;
        foreach (var projection in new[] { false, true })
        {
            if (projection)
            {
                // Explicit visual-stat projection exercises the original
                // packed limits without claiming a played campaign outcome.
                var member = game.State.Party[0];
                member.Bp = 0xFFFFFF;
                member.Experience = 0xFFFFFF;
                member.Hp = member.MaxHp = 65535;
                member.Ki = member.MaxKi = 65535;
                member.BattleRage = 255;
            }
            foreach (var detail in new[] { false, true })
            {
                var view = new PcFieldMenuView(detail ? PcFieldMenuPage.StatusDetail : PcFieldMenuPage.StatusList) { Actor = 0 };
                var expected = SourceStatus(view);
                var native = PcFieldMenuRenderer.Compose(game, new byte[256 * 239 * 4], view, 0);
                ComparePixels($"status-{(detail ? "detail" : "grid")}-{(projection ? "packed-max" : "actual")}", native, expected);
                File.WriteAllBytes(Path.Combine(outputDirectory, $"status-{(detail ? "detail" : "grid")}-{(projection ? "packed-max" : "actual")}.rgba"), native);
                statuses++;
            }
        }
        File.WriteAllText(Path.Combine(outputDirectory, "panels.json"), JsonSerializer.Serialize(panelGoldens));
        return new { Passed = true, Checks = checks, SourcePanelCursorPixels = panelGoldens.Count,
            SourceFieldHeads = heads, SourceFullPanelHeadCompositions = composition,
            SourcePackedNumberCases = numbers, SourceByteNumberCases = bytes, Width = 256, Height = 239,
            SourceStatusFullComposites = statuses, DeclaredMaximum24BitVisualStatProjection = true,
            DeclaredComponentIdentityAndClockProfiles = true, SourceCpuExecuted = false,
            SourceFilms = 0, NoPublicGameplayOrders = true };

        void ComparePixels(string name, byte[] native, byte[] original)
        {
            var equal = native.AsSpan().SequenceEqual(original);
            if (!equal)
            {
                File.WriteAllBytes(Path.Combine(outputDirectory, name + ".native.rgba"), native);
                File.WriteAllBytes(Path.Combine(outputDirectory, name + ".source.rgba"), original);
            }
            Check(equal, "Original/native239-row pixels differ at " + name);
        }

        byte[] SourceRaster(ushort[] tiles, (int Identity, int Roster, bool Giant, int Destination)[] portraits, bool status = false)
        {
            var memory = new EffectVmMemory(new byte[0x20000]);
            var vram = new byte[65536];
            var cgram = new byte[512];
            font.CopyTo(vram, 0x4000);
            for (var index = 0; index < 32; index++) Color(index, palette[index]);
            if (status)
            {
                Color(0, 0);
                for (var index = 28; index < 32; index++) Color(index, 0);
            }
            for (var index = 0; index < 1024; index++)
            {
                vram[0x5800 + index * 2] = (byte)tiles[index];
                vram[0x5801 + index * 2] = (byte)(tiles[index] >> 8);
                vram[0xD000 + index * 2] = 255;
            }
            for (var index = 0; index < 32; index++) Color(96 + index, source.ReadWord(0x09D200 + index * 2));
            foreach (var (portrait, slot) in portraits.Select((portrait, slot) => (portrait, slot)))
            {
                var tileBase = source.ReadWord(0x01C845 + slot * 2);
                memory.WriteByte(0xD75, 0xA0);
                memory.WriteByte(0xD01, portrait.Identity);
                memory.WriteWord(0xD7A, 0x5000 + tileBase * 16);
                new OriginalUiPortraits(source, memory).RefreshRequested();
                foreach (var queue in new[] { 0x800, 0x808 })
                    memory.Bytes.Slice(memory.ReadWord(queue + 3), memory.ReadWord(queue + 6))
                        .CopyTo(vram.AsMemory(memory.ReadWord(queue + 1) * 2));
                var attributes = source.ReadWord(0x01C865 + (portrait.Giant ? 15 : portrait.Roster) * 2);
                if ((attributes >> 10 & 7) == 5)
                {
                    var pointer = 0x090000 | source.ReadWord(0x02A284 + portrait.Identity * 2);
                    for (var color = 0; color < 16; color++) Color(80 + color, source.ReadWord(pointer + color * 2));
                }
                int[] rows = [0, 16, 4, 20];
                for (var row = 0; row < 4; row++)
                for (var column = 0; column < 4; column++)
                {
                    var word = attributes | tileBase + rows[row] + column;
                    var at = 0xD000 + portrait.Destination + row * 64 + column * 2;
                    vram[at] = (byte)word;
                    vram[at + 1] = (byte)(word >> 8);
                }
            }
            return OriginalTiledBackgroundRenderer.Render(new OriginalVideoMemory(vram, cgram, new byte[544]),
                [new(0x68, 5), new(0x60, 3), new(0x2C, 2)], enabledLayers: portraits.Length > 0 ? (byte)5 : (byte)4,
                objectSelection: 0, opaqueBackdrop: status, mode1: true, bg3Priority: true, renderHeight: 239);

            void Color(int index, int rgb)
            { cgram[index * 2] = (byte)rgb; cgram[index * 2 + 1] = (byte)(rgb >> 8); }
        }

        byte[] NativeHead(int identity, int roster, bool giant, int destination)
        {
            var pixels = art.PortraitIndices[identity];
            var style = art.PortraitStyles[giant ? 15 : roster] >> 10 & 7;
            var custom = style == 5 ? art.ActorPalettes[identity] : null;
            var result = new byte[256 * 239 * 4];
            var left = destination / 2 % 32 * 8;
            var top = destination / 2 / 32 * 8 - 1;
            for (var y = 0; y < 32; y++)
            for (var x = 0; x < 32; x++)
            {
                var index = pixels[y * 32 + x];
                if (index == 0) continue;
                var rgb = custom is null ? art.PortraitPalette[(style - 6) * 16 + index] : custom[index];
                var at = ((top + y) * 256 + left + x) * 4;
                for (var channel = 0; channel < 3; channel++)
                { var value = rgb >> (channel * 5) & 31; result[at + channel] = (byte)(value << 3 | value >> 2); }
                result[at + 3] = 255;
            }
            return result;
        }

        byte[] SourceStatus(PcFieldMenuView view)
        {
            var memory = new EffectVmMemory(new byte[0x20000]);
            var drawing = new OriginalPlanningMenuArtwork(source, memory);
            for (var index = 0; index < game.State.Party.Count; index++)
            {
                var member = game.State.Party[index];
                var record = member.ToRecord(game.Data);
                var at = 0xB00 + index * 32;
                memory.WriteByte(at, record.SlotFlags);
                memory.WriteByte(at + 1, record.CardId);
                memory.WriteByte(at + 2, record.Level);
                memory.WriteWord(at + 3, record.CurrentHp);
                memory.WriteWord(at + 5, record.CurrentKi);
                memory.WriteWord(at + 7, (int)record.BaseBattlePower);
                memory.WriteByte(at + 9, (int)(record.BaseBattlePower >> 16));
                memory.WriteWord(at + 10, record.MaxHp);
                memory.WriteWord(at + 12, record.MaxKi);
                memory.WriteByte(at + 14, record.PriorityValue);
                memory.WriteWord(at + 15, member.Experience);
                memory.WriteByte(at + 17, member.Experience >> 16);
                memory.WriteByte(at + 25, record.StatusCounter);
                memory.WriteByte(at + 27, record.FavoriteCardStyle);
                memory.WriteByte(at + 28, record.OriginalRosterIndex);
            }
            var headProfiles = new List<(int, int, bool, int)>();
            if (view.Page == PcFieldMenuPage.StatusList)
            {
                Window(15);
                for (var at = 0x6C0; at < 0x800; at += 2) memory.WriteWord(0x3000 + at, 0x2400);
                for (var record = 0; record < 7; record++)
                {
                    var entry = 0x01A7D2 + record * 3;
                    var destination = source.ReadWord(entry + 1);
                    if (record < 2)
                        for (var column = 0; column < 26; column++) memory.WriteWord(0x3000 + destination + column * 2, 0x2525);
                    else OriginalHudResource.Draw(source, memory, source.ReadByte(entry), destination, 0);
                }
                for (var index = 0; index < 9; index++)
                {
                    var at = 0xB00 + index * 32;
                    var position = source.ReadWord(0x019158 + index * 2);
                    if (memory.ReadByte(at) >= 192) drawing.DrawTrainingPanelStats(index * 32, position);
                    OriginalHudResource.Draw(source, memory, 13, position - 0x38, 0);
                    var head = source.ReadWord(0x0192E9 + index * 2);
                    if (memory.ReadByte(at) < 192)
                    {
                        OriginalHudResource.Draw(source, memory, 0x30, head + 0x38, 0);
                        OriginalHudResource.Draw(source, memory, 0x31, head + 0x42, null);
                    }
                    if (memory.ReadByte(at) != 0)
                        headProfiles.Add((memory.ReadByte(at + 1), memory.ReadByte(at + 28), (memory.ReadByte(at) & 2) != 0, head));
                }
                memory.WriteWord(0x3000 + source.ReadWord(0x01BD32 + view.Cursor * 2), 0x2927);
            }
            else
            {
                foreach (var kind in new[] { 16, 17, 18, 19 }) Window(kind);
                OriginalHudResource.Draw(source, memory, 12, 0xC6, 0);
                var member = game.State.Party[view.Actor];
                var record = member.ToRecord(game.Data);
                if (record.SlotFlags >= 192) drawing.DrawTrainingPanelStats(view.Actor * 32, 0xCC);
                OriginalHudResource.Draw(source, memory, 13, 0x94, 0);
                drawing.Label(0x12, 0x306);
                drawing.Label(0x13, 0x406);
                drawing.Template(14);
                drawing.Label(record.OriginalRosterIndex, 0x120);
                drawing.Label(0x14, 0x2A0);
                memory.WriteWord(0x340C, 0x24EE);
                memory.WriteWord(0x340E, 0x24EF);
                memory.WriteWord(0x3386, 0x24EB);
                memory.WriteWord(0x3388, 0x250E);
                var rage = new EffectVmMemory(new byte[0x20000]);
                rage.WriteByte(0xB02, record.PriorityValue);
                new OriginalPlanningMenuArtwork(source, rage).DrawBattleSelectedStats(0);
                memory.WriteWord(0x3310, rage.ReadWord(0x3196));
                memory.WriteWord(0x3312, rage.ReadWord(0x3198));
                Packed(member.Experience, 0x38C);
                var next = game.CharacterTestInfo[view.Actor].NextLevelExperience;
                if (next is not null && (record.OriginalRosterIndex < 8 || record.OriginalRosterIndex == 11))
                    Packed((next.Value - member.Experience) & 0xFFFFFF, 0x48C);
                if (record.StatusCounter >= 128) memory.WriteWord(0x30D6, 0x2130);
                if ((record.SlotFlags & 32) != 0) memory.WriteWord(0x30D8, 0x2132);
                OriginalHudResource.Draw(source, memory, 0x2C, 0x68C, null);
                OriginalHudResource.Draw(source, memory, 0x20 + record.FavoriteCardStyle, 0x68E, null);
                var skills = game.Data.Actor(member.Id).Skills.Where(skill => skill.Slot > 0 && skill.Selector != 255).ToArray();
                for (var index = 0; index < skills.Length; index++) drawing.ActionLabel(skills[index].Selector, 0x3A2 + index * 0x80);
                if (skills.Length > 0)
                {
                    var cost = source.ReadByte(0x03884B + skills[view.Cursor].Selector);
                    // A9B4 formats three fixed decimal positions after the
                    // same source word conversion (the cost table is a byte).
                    for (var digit = 0; digit < 3; digit++)
                        memory.WriteWord(0x32B4 + digit * 2, 0x2480 | cost / (digit == 0 ? 100 : digit == 1 ? 10 : 1) % 10);
                    memory.WriteWord(0x3000 + source.ReadWord(0x02E233 + 19 * 3) + view.Cursor * 0x80, 0x2927);
                }
                headProfiles.Add((record.CardId, record.OriginalRosterIndex, (record.SlotFlags & 2) != 0, 0x58C));
            }
            return SourceRaster(Enumerable.Range(0, 1024).Select(index => (ushort)memory.ReadWord(0x3000 + index * 2)).ToArray(),
                headProfiles.ToArray(), status: true);

            void Window(int kind)
            { memory.WriteByte(0xD66, kind); new OriginalMessageWindows(source, memory).Redraw(); }
            void Packed(int value, int destination)
            {
                new OriginalBattleResultNumber(memory).FormatDigits(value);
                for (var index = 7; index >= 0; index--)
                    memory.WriteWord(0x3000 + destination + (7 - index) * 2, 0x2400 | memory.ReadByte(0xD6C + index));
            }
        }

        int VerifyPackedNumbers()
        {
            var count = 0;
            foreach (var value in new[] { 0, 1, 9999999, 10000000, 12345678, 15999999, 0xFFFFFF })
            foreach (var last in new[] { 6, 7 })
            foreach (var leading in new[] { false, true })
            foreach (var zeroDigit in new[] { false, true })
            {
                var memory = new EffectVmMemory(new byte[0x20000]);
                new OriginalBattleResultNumber(memory).FormatDigits(value);
                var first = last;
                if (!leading)
                    while (first >= (zeroDigit ? 1 : 0) && memory.ReadByte(0xD6C + first) == 0x80) first--;
                var expected = Enumerable.Range(0, first + 1).Select(index => (byte)memory.ReadByte(0xD6C + first - index)).ToArray();
                Check(expected.SequenceEqual(PcBattleUiNumbers.PackedGlyphs(value, last, leading, zeroDigit)),
                    $"Original packed24 digits {value}/{last}/{leading}/{zeroDigit}");
                count++;
            }
            return count;
        }

        int VerifyByteNumbers()
        {
            var count = 0;
            foreach (var value in new[] { 0, 1, 9, 10, 99, 159, 160, 255 })
            {
                var memory = new EffectVmMemory(new byte[0x20000]);
                memory.WriteByte(0xB02, value);
                new OriginalPlanningMenuArtwork(source, memory).DrawBattleSelectedStats(0);
                byte[] expected = [(byte)memory.ReadWord(0x3196), (byte)memory.ReadWord(0x3198)];
                Check(expected.SequenceEqual(PcBattleUiNumbers.ByteGlyphs(value)), "Original packed-byte level/Rage glyphs " + value);
                count++;
            }
            return count;
        }
    }
}
