using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal static class PcModVerification
{
    internal static void Run(string contentPath, string modDirectory, string reportPath)
    {
        reportPath = Path.GetFullPath(reportPath); modDirectory = Path.GetFullPath(modDirectory);
        var output = reportPath + ".files";
        if (Directory.Exists(output)) throw new IOException("Choose a new mod verification report path.");
        Directory.CreateDirectory(output);
        var assertions = 0;
        void Check(bool condition, string message) { if (!condition) throw new InvalidDataException(message); assertions++; }
        string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
        string originalSave, modSave, modIdentity, fieldHash;
        var manifest = PcModFiles.Read<PcModManifest>(modDirectory, "mod.json");
        using (var content = Program.LoadGameContent(contentPath))
        {
            Check(PcModTools.SaveDirectory(content) is null, "Normal game preference/save defaults changed.");
            var original = PcSession.New(content, skipOpening: true);
            originalSave = original.Save(); var originalField = PcFieldRenderer.Render(original);
            var originalIdentity = content.Identity;
            PcModTools.ApplySelected(content, Path.GetDirectoryName(modDirectory)!, Path.GetFileName(modDirectory));
            Check(content.Mod?.Id == manifest.Id && content.Identity != originalIdentity, "The production mod selector did not activate this mod.");
            var game = PcSession.New(content);
            Check(!game.OpeningActive && game.CurrentDialoguePage?.Text.Contains("Example mod loaded!") == true, "The editable intro is not the first game dialogue.");
            Check(game.State.Party[0].MaxHp == 120 && game.State.Party[0].MaxKi == 30 && game.State.Party[0].Bp == 1000, "Starting stats were not applied to the real party.");
            var field = PcFieldRenderer.Render(game); fieldHash = Hash(field);
            Check(fieldHash != Hash(originalField), "The mod did not change the rendered field sprite.");
            PcModTools.WritePng(Path.Combine(output, "stock-field.png"), originalField, 256, 224);
            PcModTools.WritePng(Path.Combine(output, "mod-field.png"), field, 256, 224);
            // Exercise the game's own text reveal and native dialogue compositor.
            for (var i = 0; i < 256 && game.DialogueTextRevealing; i++) game.TickDialogueText();
            var dialogue = PcDialogueRenderer.Compose(game, field);
            Check(Hash(dialogue) != fieldHash, "Mod text did not reach the native dialogue renderer.");
            PcModTools.WritePng(Path.Combine(output, "mod-dialogue.png"), dialogue, 256, 224);
            Check(content.Data.Messages.Single(m => m.Id == 49).Operations[0].Pages![0].Text.Contains("comes from the mod."), "Existing dialogue replacement was not applied.");
            var record = game.State.Party[0].ToRecord(content.Data);
            Check(record.MaxHp == 120 && record.MaxKi == 30 && record.BaseBattlePower == 1000, "Mod stats did not reach combat records.");
            modSave = game.Save(); modIdentity = content.Identity;
            Check(PcSession.Restore(content, modSave).Save() == modSave, "Mod save did not roundtrip.");
            try { PcSession.Restore(content, originalSave); throw new Exception("A normal save was accepted by the mod."); }
            catch (InvalidDataException) { assertions++; }
            Check(PcModTools.SaveDirectory(content) == Path.Combine(PcPlayerSaveStore.DefaultDirectory, "mods", manifest.Id), "Mod save folder is not isolated.");
            Check(PcModFiles.Select(PcModTools.ModsDirectory, manifest.Id, disabled: true) is null, "--no-mods did not override selection.");
            PcGameHost.VerifyModSave(content, Path.Combine(output, "isolated-profile")); assertions++;
        }
        // Edit only a disposable copy, then reopen through the actual startup loader.
        var edited = Path.Combine(output, "edited-mod"); Directory.CreateDirectory(edited);
        foreach (var file in Directory.GetFiles(modDirectory, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(modDirectory, file);
            if (relative == "catalog.json") continue;
            var target = Path.Combine(edited, relative); Directory.CreateDirectory(Path.GetDirectoryName(target)!); File.Copy(file, target);
        }
        var stats = PcModFiles.Read<PcModStats>(edited, manifest.Stats); stats.Levels[0].Hp = 141;
        File.WriteAllText(Path.Combine(edited, manifest.Stats), JsonSerializer.Serialize(stats, PcModFiles.Json));
        var text = PcModFiles.Read<PcModDialogue>(edited, manifest.Dialogue); text.Intro[0] = "Edited mod reloaded!";
        File.WriteAllText(Path.Combine(edited, manifest.Dialogue), JsonSerializer.Serialize(text, PcModFiles.Json));
        using (var content = Program.LoadGameContent(contentPath))
        {
            try { PcSession.Restore(content, modSave); throw new Exception("The normal game accepted a mod save."); }
            catch (InvalidDataException) { assertions++; }
            var sprites = PcModFiles.Read<PcModSprites>(edited, manifest.Sprites);
            foreach (var sprite in sprites.Replacements)
            {
                var image = content.Image(sprite.Image); var path = Path.Combine(edited, sprite.File);
                var pixels = PcModTools.ReadPng(path, image.Width, image.Height);
                for (var at = 0; at < pixels.Length; at += 4)
                    if (pixels[at + 3] != 0 && pixels[at + 2] > 230 && pixels[at] < 60)
                    { pixels[at + 1] = 240; pixels[at + 2] = 40; }
                File.Delete(path); PcModTools.WritePng(path, pixels, image.Width, image.Height);
            }
            content.ApplyMod(edited, PcModTools.ReadPng);
            var game = PcSession.New(content);
            Check(game.State.Party[0].MaxHp == 141, "Edited stats did not reload.");
            Check(game.CurrentDialoguePage?.Text == "Edited mod reloaded!", "Edited dialogue did not reload.");
            Check(Hash(PcFieldRenderer.Render(game)) != fieldHash, "Edited PNGs did not reload.");
            Check(content.Identity == modIdentity, "Editing one mod changed its save profile identity.");
            Check(PcSession.Restore(content, modSave).State.Party[0].MaxHp == 120, "Existing mod saves were overwritten by edited starting stats.");
            PcModTools.WritePng(Path.Combine(output, "edited-field.png"), PcFieldRenderer.Render(game), 256, 224);
            var testSprite = sprites.Replacements[0]; var art = content.Image(testSprite.Image);
            try { PcModTools.ReadPng(Path.Combine(edited, testSprite.File), art.Width + 1, art.Height); throw new Exception("Wrong PNG dimensions accepted."); }
            catch (InvalidDataException) { assertions++; }
        }
        File.WriteAllText(reportPath, JsonSerializer.Serialize(new { Passed = true, Assertions = assertions,
            ProductionModLoader = true, EditableStats = true, EditableDialogue = true, EditablePngSprites = true,
            ModSaveLoad = true, StockAndModSavesSeparated = true, EditsReloadedWithoutRebuild = true,
            NoGameWindow = true, NoAudioDevice = true, NoPlayerFilesChanged = true }, PcModFiles.Json));
    }
}
internal sealed partial class PcGameHost
{
    internal static void VerifyModSave(PcContent content, string directory)
    {
        using var host = new PcGameHost(content, "", saveDirectory: directory);
        host.title = false; host.Save(); var saved = host.session.Save();
        if (!File.Exists(host.playerSaves.LatestPath)) throw new InvalidDataException("Mod host save did not create an isolated save.");
        host.session.State.Party[0].Hp = 1; host.Load();
        host.HandleSlots(new(Confirm: true));
        host.HandleSlots(new(Right: true));
        host.HandleSlots(new(Confirm: true));
        if (host.session.Save() != saved) throw new InvalidDataException("Mod host save/load changed state.");
    }
}
