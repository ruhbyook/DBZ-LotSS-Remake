using System.Security.Cryptography;
using DbzLotss.RemakeDataCompiler;

namespace DbzLotss.RemakeRuntime.Tests;

public static class PcFieldDialogueChecks
{
    public static object Run(PcContent content, PcContent parent, byte[] rom, string freshOutput)
    {
        if (Directory.Exists(freshOutput)) throw new IOException("Choose fresh dialogue captures.");
        Directory.CreateDirectory(freshOutput);
        var checks = 0;
        var futures = 0;
        var pictures = 0;
        void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidDataException(message);
            checks++;
        }
        PcSession Bulma(PcContent data)
        {
            var game = PcSession.New(data, skipOpening: true);
            game.State.Map = 58; game.State.RoomDoor = 0;
            game.State.X = 103; game.State.Y = 158; game.State.Facing = 1;
            game.Talk();
            Check(game.State.Dialogue?.Npc == 2 && game.State.Dialogue.Script == 18,
                "Actual Talk selects Bulma's original first conversation.");
            return game;
        }
        var art = content.Data.DialogueArtwork!;
        Check(art.Glyphs["\u201c"] == 0x7E && art.Glyphs["\u201d"] == 0x7F && art.Glyphs["?"] == 0x3E,
            "Native opening/closing quote glyphs remain distinct from real question marks.");
        Check(content.Data.Messages.SelectMany(message => message.Operations).SelectMany(operation => operation.Pages ?? [])
            .All(page => !page.Text.Contains('\uFFFD')), "Every packaged dialogue page is free of damaged Unicode.");
        var reference = PcDialogueArtworkConverter.ReferencePage(rom, 18);
        File.WriteAllBytes(Path.Combine(freshOutput, "bulma-reference.rgba"), reference);
        var before = Bulma(parent);
        before.State.Dialogue!.Reveal!.Cursor = 21;
        var oldSave = before.Save();
        var migrated = PcSession.LoadSave(content, oldSave);
        Check(migrated.State.Dialogue!.Reveal!.Cursor == 21 &&
            migrated.State.Party.Select(fighter => (fighter.Hp, fighter.Ki, fighter.Experience))
                .SequenceEqual(before.State.Party.Select(fighter => (fighter.Hp, fighter.Ki, fighter.Experience))) &&
            migrated.State.Inventory.SequenceEqual(before.State.Inventory),
            "An earlier mid-text save preserves its cursor and actual resources.");
        Check(migrated.CurrentDialoguePage!.Text.StartsWith("\u201cGohan's") &&
            migrated.CurrentDialoguePage.Text.EndsWith("him!\u201d"), "Bulma uses the original quotation marks.");
        File.WriteAllText(Path.Combine(freshOutput, "bulma-mid-text.pcsave.json"), migrated.Save());
        foreach (var speed in Enumerable.Range(0, 5))
        {
            var game = Bulma(content);
            game.SetTextSpeed(speed);
            var ticks = 0;
            while (game.DialogueTextRevealing)
            {
                if (++ticks > 2048) throw new InvalidDataException("Dialogue text did not finish.");
                var saved = game.Save();
                var copy = PcSession.Restore(content, saved);
                if (ticks % 17 == 0)
                {
                    var blank = new byte[256 * 239 * 4];
                    var first = PcDialogueRenderer.Compose(game, blank, displayFrame: 0);
                    var second = PcDialogueRenderer.Compose(copy, blank, displayFrame: 0);
                    Check(first.AsSpan().SequenceEqual(second) && game.Save() == saved,
                        "Partial native text restores exact pixels without changing gameplay.");
                    pictures++;
                }
                game.TickDialogueText(); copy.TickDialogueText();
                Check(game.Save() == copy.Save(), "All five text speeds preserve their exact saved futures.");
                futures++;
            }
            var backdrop = new byte[256 * 239 * 4];
            for (var at = 3; at < backdrop.Length; at += 4) backdrop[at] = 255;
            var raster = PcDialogueRenderer.Compose(game, backdrop, displayFrame: 0);
            var portrait = art.Portraits.Single(item => item.Id == 107);
            var different = new List<(int X, int Y)>();
            for (var y = 0; y < 239; y++)
            for (var x = 0; x < 256; x++)
            {
                if (x >= portrait.X && x < portrait.X + portrait.Width && y >= portrait.Y && y < portrait.Y + portrait.Height) continue;
                var at = (y * 256 + x) * 4;
                if (!raster.AsSpan(at, 4).SequenceEqual(reference.AsSpan(at, 4))) different.Add((x, y));
            }
            Check(different.Count == 0, "Native font, original line breaks, border and arrow match the source page. Differences " +
                different.Count + " first " + string.Join(",", different.Take(8)));
            var beforeBlink = game.Save();
            Check(!raster.AsSpan().SequenceEqual(PcDialogueRenderer.Compose(game, backdrop, displayFrame: 8)) &&
                game.Save() == beforeBlink, "The original continuation arrow blinks without advancing saved gameplay.");
            var world = PcFieldRenderer.Render(game, 256, 239);
            File.WriteAllBytes(Path.Combine(freshOutput, $"bulma-speed{speed}.rgba"), PcDialogueRenderer.Compose(game, world, displayFrame: 0));
            File.WriteAllText(Path.Combine(freshOutput, $"bulma-speed{speed}.pcsave.json"), game.Save());
            var inventory = game.State.Inventory.Count;
            game.ConfirmDialogue();
            Check(game.State.Dialogue is not null && game.CurrentDialoguePage is not null, "Confirmation reaches the original gift receipt.");
            game.AdvanceDialogue();
            Check(game.State.Dialogue is null && game.State.Inventory.Count == inventory + 1 &&
                game.State.Inventory[^1].Id == 23, "The conversation grants one Dragon Radar and returns field control.");
        }
        return new { Passed = true, Checks = checks, SavedFutures = futures, PartialPictures = pictures,
            TextSpeeds = 5, SourcePageComparisons = 5, ComparedPortraitRegion = false,
            PortraitIdentity = 107, OriginalGlyphsAndLayout = true, OriginalSaveInputPreserved = oldSave == before.Save(),
            PreparedFixture = "Repositioned fresh Goku/Piccolo at Bulma in room0. Actual Talk and dialogue/reward commands used.",
            OriginalCpuExecuted = false, GameWindowOpened = false, AudioDeviceOpened = false };
    }
}
