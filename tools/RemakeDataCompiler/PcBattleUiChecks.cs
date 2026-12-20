using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcBattleUiChecks
{
    public static object Run(PcContent content, string rom, string checkpoint, string outputDirectory)
    {
        if (Directory.Exists(outputDirectory)) throw new IOException("Choose fresh original battle UI evidence.");
        Directory.CreateDirectory(outputDirectory);
        var art = content.Data.BattleUi ?? throw new InvalidDataException("Missing original battle interface assets.");
        var source = new OriginalEffectData(File.ReadAllBytes(rom));
        var fullRasterChecks = PcBattleFullRasterChecks.Verify(source);
        var portraitChecks = PcBattleUiPortraitChecks.Verify(art, source);
        var numberChecks = PcBattleUiHudChecks.Verify(source);
        var compositionChecks = PcBattleUiCompositionChecks.Verify(content, source, outputDirectory);
        var itemPanelChecks = PcBattleItemArtworkChecks.Verify(content, source, outputDirectory);
        var checks = 0;
        void Check(bool condition, string reason)
        { checks++; if (!condition) throw new InvalidDataException(reason); }
        var goldens = new List<object>();
        foreach (var (command, template) in new[] { (0x22, 0x35), (0x23, 0x36), (0x24, 0x37), (0x26, -1), (0x27, -1), (0x28, -1) })
        {
            var memory = new EffectVmMemory(new byte[0x20000]);
            memory.WriteByte(0xD66, command);
            memory.WriteByte(0x1BB, 3);
            new OriginalMessageWindows(source, memory).Redraw();
            if (template >= 0) new OriginalPlanningMenuArtwork(source, memory).Template(template);
            var tiles = Enumerable.Range(0, 1024).Select(index => (ushort)memory.ReadWord(0x3000 + index * 2)).ToArray();
            var native = new byte[256 * 224 * 4];
            PcBattleUiRenderer.Rasterize(art, tiles, native);
            var vram = new byte[65536];
            art.Font.CopyTo(vram, 0x4000);
            var cgram = new byte[512];
            for (var index = 0; index < 32; index++)
            { cgram[index * 2] = (byte)art.Palette[index]; cgram[index * 2 + 1] = (byte)(art.Palette[index] >> 8); }
            for (var index = 0; index < tiles.Length; index++)
            { vram[0x5800 + index * 2] = (byte)tiles[index]; vram[0x5801 + index * 2] = (byte)(tiles[index] >> 8); }
            var original = OriginalMode1Renderer.Render(new OriginalVideoMemory(vram, cgram, new byte[544]),
                [new(0x68, 5), new(0x60, 3), new(0x2C, 2)], enabledLayers: 4, opaqueBackdrop: false);
            Check(native.AsSpan().SequenceEqual(original), "Source bitmap glyph/window pixels differ for command " + command);
            var name = "command-" + command.ToString("X2");
            File.WriteAllBytes(Path.Combine(outputDirectory, name + ".rgba"), native);
            goldens.Add(new { Command = command, Template = template, Width = 256, Height = 224,
                Sha256 = Convert.ToHexString(SHA256.HashData(native)), SourceEqual = true });
        }
        var game = checkpoint == "-" ? PcSession.New(content, skipOpening: true)
            : PcSession.LoadSave(content, File.ReadAllText(checkpoint));
        if (checkpoint == "-")
        {
            game.State.TestAssisted = true;
            game.BeginBattle(0);
        }
        Check(game.State.Battle is not null && game.State.Phase == PcPhase.Battle, "The retained input is a real battle.");
        var before = game.Save();
        File.WriteAllText(Path.Combine(outputDirectory, "before.pcsave.json"), before);
        var planning = game.PlanningPlayers;
        var player = planning.FirstOrDefault();
        var card = Enumerable.Range(0, game.State.Hand.Count).FirstOrDefault(index => game.AvailableSkills(player, index).Count > 0);
        var skills = game.AvailableSkills(player, card);
        var skill = skills.FirstOrDefault();
        var targets = game.BattleOrderTargets(player, card, skill);
        var target = targets.FirstOrDefault();
        var images = 0;
        foreach (var mode in Enum.GetValues<PcBattleUiMode>().Where(mode => mode != PcBattleUiMode.Playback))
        {
            var selection = new PcBattleUiSelection(mode, 0, player, card, skill, target, []);
            var pixels = PcBattleUiRenderer.Render(game, selection);
            Check(pixels.Length == 256 * 239 * 4, "The original battle frame has the complete menu surface.");
            Check(game.Save() == before, "Drawing a source-styled menu altered combat resources, RNG or save state.");
            var restored = PcSession.Restore(content, before);
            Check(PcBattleUiRenderer.Render(restored, selection).AsSpan().SequenceEqual(pixels),
                "A canonical retained save renders the same battle menu.");
            File.WriteAllBytes(Path.Combine(outputDirectory, mode + ".rgba"), pixels);
            images++;
        }
        File.WriteAllText(Path.Combine(outputDirectory, "source-goldens.json"), JsonSerializer.Serialize(goldens));
        return new { Passed = true, Checks = checks, SourceWindowPixelComparisons = goldens.Count, SourcePortraitComparisons = portraitChecks, FullRaster = fullRasterChecks, SourceHudChecks = numberChecks, CompleteSourceComposition = compositionChecks, SourceItemPanels = itemPanelChecks,
            ReadOnlyPlanningModes = images, NativeCheckpointSha256 = checkpoint == "-" ? null : FileSha(checkpoint), GeneratedNewGameFixture = checkpoint == "-",
            SourceRomSha256 = FileSha(rom), NoPublicOrdersCommitted = true, NoGameplayWrites = true,
            Width = 256, Height = 239, SourceCpuExecuted = false };
    }

    private static string FileSha(string path)
    { using var input = File.OpenRead(path); return Convert.ToHexString(SHA256.HashData(input)); }
}
