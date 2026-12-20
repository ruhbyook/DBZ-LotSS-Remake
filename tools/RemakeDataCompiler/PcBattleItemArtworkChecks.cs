using System.Security.Cryptography;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcBattleItemArtworkChecks
{
    public static object Verify(PcContent content, OriginalEffectData source, string outputDirectory)
    {
        var art = content.Data.FieldMenuArtwork?.BattleItems;
        if (art is null) return new { Available = false };
        var checks = 0;
        var portraits = 0;
        var descriptions = 0;
        var previews = 0;
        var pixels = 0;
        var compositions = new List<object>();
        void Check(bool condition, string message)
        { checks++; if (!condition) throw new InvalidDataException(message); }

        var originalItems = content.Data.Items.Where(item => content.Data.BattleUi!.ItemLabels.ContainsKey(item.Id)).ToArray();
        Check(art.Items.Keys.OrderBy(id => id).SequenceEqual(originalItems.Select(item => item.Id).OrderBy(id => id)),
            "Every source-named item has its panel and inactive legacy definitions remain outside the original UI table.");
        foreach (var item in originalItems)
        {
            Check(art.Items.TryGetValue(item.Id, out var panel), "Every converted item retains its original menu panels.");
            var memory = new EffectVmMemory(new byte[0x20000]);
            memory.WriteByte(0x61, 1); memory.WriteByte(0x100, item.Id);
            memory.WriteByte(0x101, item.Attributes); memory.WriteByte(0xD00, 0x99);
            memory.WriteWord(0xD02, 0xB030); memory.WriteByte(0xD66, 0x0D);
            for (var at = 0; at < 512; at += 4) memory.WriteByte(0x401 + at, 240);
            new OriginalMessageWindows(source, memory).Redraw();
            new OriginalPlanningMenuArtwork(source, memory).Template(7);
            new OriginalPlanningMenuArtwork(source, memory).AttributeTemplate(0x2A, 0x128);
            // Exact method bodies are lifted from current OriginalRaditzPlanning,
            // separately from the compiler's simplified pure metadata builder.
            new OriginalItemPreviewGolden(source, memory).DrawSelectedItemPreview();
            var previewWords = panel!.Preview.ToArray();
            if ((item.Attributes & 0x80) != 0)
            {
                previewWords[art.CategoryCursors[0] / 2] = 0x2927;
                if ((item.Attributes & 0x18) != 0) previewWords[art.CategoryCursors[1] / 2] = 0x2927;
            }
            Check(RegionEqual(previewWords, memory, 0x11C, 10, 8),
                "The item preview matches the original retained selection/price routine for item" + item.Id);
            previews++;
            var ui = new OriginalUiPortraits(source, memory);
            ui.RefreshRequested(); ui.AppendObjects();
            var vram = new byte[65536];
            foreach (var queue in new[] { 0x800, 0x808 })
                memory.Bytes.Slice(memory.ReadWord(queue + 3), memory.ReadWord(queue + 6))
                    .CopyTo(vram.AsMemory(memory.ReadWord(queue + 1) * 2));
            var video = new OriginalVideoMemory(vram, memory.Bytes.Span.Slice(0x200, 512),
                memory.Bytes.Span.Slice(0x400, 544));
            var expectedPortrait = OriginalSpriteLayerRenderer.Render(video);
            var nativePortrait = new byte[256 * 224 * 4];
            var image = panel.Portrait;
            for (var y = 0; y < image.Height; y++)
            for (var x = 0; x < image.Width; x++)
            {
                var left = 176 + image.OriginX + x; var top = 47 + image.OriginY + y;
                if ((uint)left < 256 && (uint)top < 224)
                    image.Pixels.AsSpan((y * image.Width + x) * 4, 4)
                        .CopyTo(nativePortrait.AsSpan((top * 256 + left) * 4, 4));
            }
            Check(nativePortrait.AsSpan().SequenceEqual(expectedPortrait),
                "The complete item90 portrait matches the original sprite raster for item" + item.Id);
            portraits++;
            // The lifted source routine seeded the genuine item-family request,
            // six-row text clear and item index. Finish its source message.
            var messages = new PcCaptionMessageReference(source, memory, null, _ => { }, false);
            var completed = false;
            for (var tick = 0; tick < 2048; tick++)
            {
                messages.ExecuteTick();
                memory.WriteByte(0x800, 0); memory.WriteByte(0x808, 0);
                if ((memory.ReadByte(0x71B) & 15) != 3 && memory.ReadByte(0x71B) >= 128) continue;
                completed = true;
                break;
            }
            Check(completed && RegionEqual(panel.Description, memory, 0x598, 16, 6),
                "The source-selected description retains all six rows for item" + item.Id);
            descriptions++;
        }

        foreach (var id in new[] { 6, 15 }.Where(art.Items.ContainsKey))
        foreach (var detail in new[] { false, true })
        {
            var game = PcSession.New(content, skipOpening: true);
            game.State.TestAssisted = true;
            game.BeginBattle(0);
            game.State.Inventory.Clear();
            var definition = content.Data.Items.Single(item => item.Id == id);
            game.State.Inventory.Add(new(id, definition.Attributes));
            var before = game.Save();
            var baseFrame = PcBattleUiRenderer.Render(game, new(PcBattleUiMode.Commands, 1, 0, 0, 0, 0, []));
            var view = new PcBattleItemMenuView(detail ? PcBattleItemMenuPage.Detail : PcBattleItemMenuPage.List,
                0, 0, 0, [], false, false, 0);
            var native = PcFieldMenuRenderer.ComposeBattleItems(game, baseFrame, view);
            var memory = new EffectVmMemory(new byte[0x20000]);
            memory.WriteByte(0x61, 1); memory.WriteByte(0xD00, 0x99);
            memory.WriteWord(0xD02, 0xB030); memory.WriteByte(0x100, id);
            memory.WriteByte(0x101, definition.Attributes);
            memory.WriteByte(0x1B2, 1); memory.WriteByte(0xD66, 0x0B);
            for (var at = 0; at < 512; at += 4) memory.WriteByte(0x401 + at, 240);
            var windows = new OriginalMessageWindows(source, memory);
            windows.Redraw();
            new OriginalPlanningMenuArtwork(source, memory).ItemLabel(id, 0x108);
            memory.WriteWord(0x3106, Cursor(game.FrameCounter));
            memory.WriteByte(0xD66, 0x0C); windows.Redraw();
            memory.WriteByte(0xD66, 0x0D); windows.Redraw();
            var labels = new OriginalPlanningMenuArtwork(source, memory);
            labels.Template(7); labels.AttributeTemplate(0x2A, 0x128);
            new OriginalItemPreviewGolden(source, memory).DrawSelectedItemPreview();
            var messages = new PcCaptionMessageReference(source, memory, null, _ => { }, false);
            for (var tick = 0; tick < 2048 && (memory.ReadByte(0x71B) & 15) != 3; tick++)
            {
                messages.ExecuteTick(); memory.WriteByte(0x800, 0); memory.WriteByte(0x808, 0);
            }
            memory.WriteByte(0xD66, 0x18); windows.Redraw(); labels.Label(0x16, 0x4DE);
            var amount = game.State.Zeni & 65535;
            if (amount == 0)
                for (var digit = 0; digit < 3; digit++) memory.WriteWord(0x34EA + digit * 2, 0x2480);
            else
            {
                labels.Number16(amount, 0x4EA);
                for (var digit = 0; digit < 3; digit++)
                    memory.WriteWord(0x34EA + digit * 2, 0x2400 | memory.ReadByte(0xD6E - digit));
            }
            if (detail)
            {
                memory.WriteByte(0xD66, 0x0E); windows.Redraw(); labels.Template(8);
                memory.WriteWord(0x336A, Cursor(game.FrameCounter));
            }
            var ui = new OriginalUiPortraits(source, memory);
            // Caption queue draining is separate from the item resource request.
            memory.WriteByte(0xD75, 0x90); memory.WriteWord(0xD7A, 0x1000);
            ui.RefreshRequested(); ui.AppendObjects();
            var vram = new byte[65536];
            foreach (var queue in new[] { 0x800, 0x808 })
                memory.Bytes.Slice(memory.ReadWord(queue + 3), memory.ReadWord(queue + 6))
                    .CopyTo(vram.AsMemory(memory.ReadWord(queue + 1) * 2));
            content.Data.BattleUi!.Font.CopyTo(vram, 0x4000);
            memory.Bytes.Span.Slice(0x3000, 2048).CopyTo(vram.AsSpan(0x5800));
            var cgram = memory.Bytes.Span.Slice(0x200, 512).ToArray();
            for (var index = 0; index < 32; index++)
            { var color = source.ReadWord(0x08DD44 + index * 2); cgram[index * 2] = (byte)color; cgram[index * 2 + 1] = (byte)(color >> 8); }
            var expected = OriginalTiledBackgroundRenderer.Render(new(vram, cgram, memory.Bytes.Span.Slice(0x400, 544)),
                [new(0,0), new(0,0), new(0x2C,2)], 20, 0, false,
                mode1: true, bg3Priority: true, renderHeight: 239);
            var compared = 0;
            for (var at = 0; at < 256 * 239; at++)
            {
                if (expected[at * 4 + 3] == 0) continue;
                compared++;
                Check(expected.AsSpan(at * 4, 4).SequenceEqual(native.AsSpan(at * 4, 4)),
                    $"Source item panels differ at{at % 256},{at / 256} for item{id}/detail{detail}.");
            }
            Check(game.Save() == before, "Drawing the original item panels preserves all actual resources and saves.");
            Check(PcFieldMenuRenderer.ComposeBattleItems(PcSession.Restore(content, before), baseFrame, view)
                .AsSpan().SequenceEqual(native), "The original item panels have an exact saved picture.");
            var label = "item-panels-" + id + (detail ? "-detail" : "-list");
            File.WriteAllBytes(Path.Combine(outputDirectory, label + "-native.rgba"), native);
            File.WriteAllBytes(Path.Combine(outputDirectory, label + "-source.rgba"), expected);
            compositions.Add(new { Item = id, Detail = detail, SourcePixels = compared,
                NativeSha256 = Convert.ToHexString(SHA256.HashData(native)) });
            pixels += compared;
        }
        return new { Passed = true, Checks = checks, SourceItemPreviews = previews,
            SourceItemPortraits = portraits, SourceItemDescriptions = descriptions,
            SourceCompositions = compositions, SourcePixels = pixels,
            DeclaredComponentInventoryOnly = true, PublicItemUseClaimed = false, SourceCpuExecuted = false };
    }

    private static bool RegionEqual(ushort[] words, EffectVmMemory memory, int destination, int columns, int rows)
    {
        for (var row = 0; row < rows; row++)
        for (var column = 0; column < columns; column++)
        {
            var offset = destination + row * 64 + column * 2;
            if (words[offset / 2] != memory.ReadWord(0x3000 + offset)) return false;
        }
        return true;
    }
    private static ushort Cursor(long clock) => (ushort)((clock & 8) == 0 ? 0x2927 : 0x2928);
}
