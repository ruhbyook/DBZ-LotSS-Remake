using System.Security.Cryptography;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcWholePlanningGoldenChecks
{
    public static object Run(PcContent content, byte[] rom, string output)
    {
        if (Directory.Exists(output)) throw new IOException("Choose fresh whole-planning source evidence.");
        Directory.CreateDirectory(output);
        var source = new OriginalEffectData(rom);
        var graphics = new OriginalBattleGraphics(rom);
        var checks = 0;
        var cases = new List<object>();
        foreach (var air in new[] { false, true })
        foreach (var mode in new[] { PcBattleUiMode.Commands, PcBattleUiMode.Attack, PcBattleUiMode.GeneralMenu })
        {
            var game = PcSession.New(content, skipOpening: true);
            game.State.TestAssisted = true;
            if (air && !game.ToggleFlight()) throw new InvalidDataException("Source planning flight setup failed.");
            game.BeginBattle(0);
            if (game.State.Party.Count != 2 || game.State.Party[0].Id != 0 || game.State.Party[1].Id != 1 ||
                game.State.Battle!.Enemies.Count > 3)
                throw new InvalidDataException("The retained generated first-map component changed its source planning roster.");
            var saved = game.Save();
            var memory = new EffectVmMemory(new byte[0x20000]);
            var video = new OriginalVideoMemory(new byte[65536], new byte[512], new byte[544]);
            memory.WriteByte(0x1BC, air ? 1 : 0);
            memory.WriteByte(0x61, 1);
            memory.WriteByte(0x24, 2); memory.WriteByte(0x25, 3);
            memory.WriteByte(0xEA3, 5); memory.WriteByte(0x1303, 2);
            memory.WriteByte(0xD67, 128); memory.WriteByte(0xD66, 0x20); memory.WriteWord(0xD7D, 16);
            memory.WriteByte(0xEA0, game.State.Battle.Enemies.Count);
            memory.WriteByte(0x1BB, game.State.Party.Count);
            for (var index = 0; index < game.State.Party.Count; index++)
                WriteFighter(0xB00 + index * 32, game.State.Party[index]);
            for (var index = 0; index < game.State.Battle.Enemies.Count; index++)
            {
                var enemy = game.State.Battle.Enemies[index];
                WriteFighter(0xE00 + enemy.FormationSlot * 32, enemy);
            }
            for (var index = 0; index < 128; index++) memory.WriteByte(0x401 + index * 4, 240);
            for (var at = 0x4000; at < 0x4800; at += 2) memory.WriteWord(at, 255);
            InitializePlanningBackdrop();
            new OriginalBattlePlanningDisplay(source, graphics, memory, video).InitializeRaditz();

            var windows = new OriginalMessageWindows(source, memory);
            memory.WriteByte(0xD66, 0x22);
            // Source01:B61E supplies the lower plane before any windows/cards.
            windows.PrepareDialogue();
            var baseline = memory.Bytes.Slice(0x3000, 2048).ToArray();
            for (var at = 0x580; at <= 0x7FE; at += 2)
                Require(memory.ReadWord(0x3000 + at) == 0x3D40, "The complete source lower plane is initialized.");
            windows.Redraw();
            var artwork = new OriginalPlanningMenuArtwork(source, memory);
            artwork.Template(0x35);
            memory.WriteByte(0xD66, 0x21); windows.Redraw();
            for (var index = 0; index < game.State.Hand.Count; index++)
            {
                var card = game.State.Hand[index]; var at = 0x140 + index * 6;
                memory.WriteWord(at + 1, 0x5D4 + index * 8);
                memory.WriteByte(at + 3, card.Attack);
                memory.WriteByte(at + 4, card.Defense);
                memory.WriteByte(at + 5, card.Style);
            }
            artwork.PartyAndCards();
            var command = 0x22;
            if (mode == PcBattleUiMode.Attack)
            { command = 0x23; memory.WriteByte(0xD66, command); windows.Redraw(); artwork.Template(0x36); }
            if (mode == PcBattleUiMode.GeneralMenu)
            { command = 0x24; memory.WriteByte(0xD66, command); windows.Redraw(); artwork.Template(0x37); }
            var cursor = source.ReadWord(0x02E233 + command * 3);
            memory.WriteWord(0x3000 + cursor, (game.FrameCounter & 8) == 0 ? 0x2927 : 0x2928);

            memory.WriteWord(0x55, 0);
            var writer = new OriginalSpriteLayoutWriter(source, memory);
            for (var slot = 0; slot < 3; slot++)
            {
                var actor = 0xE00 + slot * 32;
                if ((memory.ReadByte(actor) & 64) == 0) continue;
                memory.WriteWord(0, 0x5000 + slot * 256); memory.WriteByte(2, 0x7E);
                memory.WriteByte(0xC, memory.ReadByte(actor + 15)); memory.WriteByte(0xA, memory.ReadByte(actor + 16));
                memory.WriteByte(3, 0); memory.WriteByte(0x10, 2); memory.WriteByte(0x12, source.ReadByte(0x01F980) + 1);
                writer.AppendFieldLayout();
            }
            var vram = video.Vram.ToArray();
            memory.Bytes.Span.Slice(0x4000, 2048).CopyTo(vram.AsSpan(0xD000));
            memory.Bytes.Span.Slice(0x3000, 2048).CopyTo(vram.AsSpan(0x5800));
            var original = OriginalTiledBackgroundRenderer.Render(new OriginalVideoMemory(vram,
                memory.Bytes.Span.Slice(0x200, 512), memory.Bytes.Span.Slice(0x400, 544)),
                [new(0x68, 5), new(0x60, 3), new(0x2C, 2)], 23, 0, true,
                mode1: true, bg3Priority: true, renderHeight: 239);
            var selection = new PcBattleUiSelection(mode, 0, 0, 0, 0, 0, []);
            var native = PcBattleUiRenderer.Render(game, selection);
            var name = (air ? "Air-" : "Ground-") + mode;
            File.WriteAllBytes(Path.Combine(output, name + ".native.rgba"), native);
            File.WriteAllBytes(Path.Combine(output, name + ".source.rgba"), original);
            File.WriteAllBytes(Path.Combine(output, name + ".source-vram.bin"), vram);
            File.WriteAllBytes(Path.Combine(output, name + ".source-cgram.bin"), memory.Bytes.Slice(0x200, 512).ToArray());
            File.WriteAllBytes(Path.Combine(output, name + ".source-oam.bin"), memory.Bytes.Slice(0x400, 544).ToArray());
            File.WriteAllBytes(Path.Combine(output, name + ".source-tiles.bin"), memory.Bytes.Slice(0x3000, 2048).ToArray());
            File.WriteAllBytes(Path.Combine(output, name + ".source-lower-baseline.bin"), baseline);
            Require(game.Save() == saved, "Native planning render changes no live gameplay state.");
            Require(PcBattleUiRenderer.Render(PcSession.Restore(content, saved), selection).SequenceEqual(native),
                "The complete native planning picture has an exact saved future.");
            var mismatch = -1;
            for (var pixel = 0; pixel < 256 * 239; pixel++)
                if (!native.AsSpan(pixel * 4, 4).SequenceEqual(original.AsSpan(pixel * 4, 4))) { mismatch = pixel; break; }
            Require(mismatch < 0, $"Complete original planning picture differs at{mismatch % 256},{mismatch / 256} for{mode}.");
            cases.Add(new { Mode = mode.ToString(), Air = air, Width = 256, Height = 239, PixelsCompared = 256 * 239,
                LowerPanelPixelsCompared = 256 * (239 - 175),
                NativeSha256 = Convert.ToHexString(SHA256.HashData(native)),
                SourceSha256 = Convert.ToHexString(SHA256.HashData(original)) });

            void InitializePlanningBackdrop()
            {
                var loader = new OriginalGraphicsResourceLoader(source, memory);
                // Retained field palettes precede00:8E96's shared screen setup.
                var field = source.ReadWord(0x06F876 + game.State.Map * 3) |
                    source.ReadByte(0x06F878 + game.State.Map * 3) << 16;
                for (var index = 0; index < 128; index++) memory.WriteByte(0x240 + index, source.ReadByte(field + index));
                Load(0x0983FA, 0x6000, true);
                Load(0x088000, 0x4000, true);
                for (var index = 0; index < 64; index++) memory.WriteByte(0x200 + index, source.ReadByte(0x08DD44 + index));
                var backgroundIndex = air ? (game.Data.BattleArtwork!.MapFlags[game.State.Map] & 1) != 0 ? 5 : 2 : source.ReadByte(0x02E44B + game.State.Map);
                var background = source.ReadWord(0x02E47B + backgroundIndex * 2);
                var entry = 0x02E4AA + (background & 255) * 3;
                var palette = source.ReadWord(entry) | source.ReadByte(entry + 2) << 16;
                for (var index = 0; index < 128; index++) memory.WriteByte(0x280 + index, source.ReadByte(palette + index));
                entry = 0x02E489 + (background >> 8) * 3;
                Load(source.ReadWord(entry) | source.ReadByte(entry + 2) << 16, 0xC000, false);
                void Load(int resource, int destination, bool planar)
                {
                    if (planar) loader.LoadPlanar(resource, 0x9000); else loader.LoadRaw(resource, 0x9000);
                    video.SetVramAddress((ushort)(destination / 2), 128);
                    for (var index = 0; index < memory.ReadWord(0x89); index++)
                        video.WriteVramPort((index & 1) != 0, (byte)memory.ReadByte(0x9000 + index));
                }
            }
            void WriteFighter(int at, PcFighter fighter)
            {
                var row = fighter.ToRecord(content.Data);
                memory.WriteByte(at, row.SlotFlags); memory.WriteByte(at + 1, row.CardId);
                memory.WriteByte(at + 2, row.Level); memory.WriteWord(at + 3, row.CurrentHp);
                memory.WriteWord(at + 5, row.CurrentKi); memory.WriteWord(at + 7, (int)row.BaseBattlePower);
                memory.WriteByte(at + 9, (int)(row.BaseBattlePower >> 16)); memory.WriteWord(at + 10, row.MaxHp);
                memory.WriteWord(at + 12, row.MaxKi); memory.WriteByte(at + 25, row.StatusCounter);
                memory.WriteByte(at + 27, row.FavoriteCardStyle); memory.WriteByte(at + 28, row.OriginalRosterIndex);
            }
        }
        return new { Passed = true, Checks = checks, Cases = cases, SourceCpuExecuted = false,
            SourceFilms = 0, NewPublicOrders = 0, WholePictureIncludingTransparentAndLowerRows = true,
            Assistance = "Generated NewGame battle0 component. Native stats/cards copied into private visual source records. Source first-entry planning graphics metadata initialized without mechanics or CPU replay." };

        void Require(bool value, string reason)
        { checks++; if (!value) throw new InvalidDataException(reason); }
    }
}
