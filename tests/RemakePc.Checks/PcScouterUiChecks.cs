using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal static class PcScouterUiChecks
{
    internal static object Run(PcContent content, string output)
    {
        if (Directory.Exists(output)) throw new IOException("Choose a fresh Scouter picture directory.");
        Directory.CreateDirectory(output);
        var checks = 0;
        var futures = 0;
        var ticks = 0;
        var pictures = new List<object>();
        void Check(bool value, string reason)
        { checks++; if (!value) throw new InvalidDataException(reason); }
        Check(content.Data.BattleUi?.Scouter is not null, "Original Scouter bitmap assets are packaged.");
        foreach (var overload in new[] { false, true })
        {
            var game = PcSession.New(content, skipOpening: true);
            game.State.TestAssisted = true;
            // This is a presentation component fixture. Activation, scan,
            // confirmation and costs all use the existing public mechanics.
            game.State.Inventory = [new(17, 64), new(13, 208)];
            game.UseFieldUtility(0);
            var encounter = overload ? 18 : content.Data.Encounters.First(entry => entry.Slots.Count(id => id.HasValue) == 2).Id;
            game.BeginBattle(encounter);
            for (var index = 0; index < game.State.Battle!.Enemies.Count; index++)
                game.State.Battle.Enemies[index].Bp = overload ? 590000 : index == 0 ? 17000 : 15000;
            var control = PcSession.Restore(content, game.Save());
            var caseName = overload ? "overload" : "two-targets";
            var photographed = new HashSet<string>();
            var count = 0;
            while (game.ScouterScanning)
            {
                Check(++count < 4000, "Native Scouter presentation finishes in its original bounded mechanics.");
                var scan = game.State.Battle!.ScouterScan!;
                var key = $"{scan.Phase}-{scan.Cursor}";
                if (photographed.Add(key)) Capture(game, caseName + "-" + key);
                if (scan.Phase == PcScouterPhase.Broken)
                {
                    game.ConfirmBrokenScouter();
                    control.ConfirmBrokenScouter();
                }
                else
                {
                    game.TickScouter();
                    control.TickScouter();
                    ticks++;
                }
                Check(game.Save() == control.Save(), "Native viewport rendering preserves every scan tick, resource and random state.");
            }
            Check(overload ? game.State.Scouter is null : game.ScouterActive,
                "Break clears the scanner and a normal scan retains its existing lifetime.");
            Check(game.CanOpenBattleItems, "Natural completion restores normal battle planning.");
            Capture(game, caseName + "-planning");
        }
        return new { Passed = true, Checks = checks, SavedFutures = futures, NativeTicks = ticks,
            Pictures = pictures, DesktopUiUsed = false, AudioDeviceOpened = false, OriginalCpuExecuted = false,
            DeclaredAssistance = "Developer stock17+13, public activation and BeginBattle; only enemyBP17000/15000 or590000 prepared after entry. No player/RNG/card edits or earned campaign claim." };

        void Capture(PcSession game, string name)
        {
            var saved = game.Save();
            var selection = new PcBattleUiSelection(PcBattleUiMode.Commands, 0, 0, 0, 0, 0, []);
            var pixels = PcBattleUiRenderer.Render(game, selection);
            Check(game.Save() == saved, "Drawing the source Scouter UI is state-pure.");
            Check(pixels.Length == 256 * 239 * 4, "Scouter stays inside the original full game viewport.");
            var restored = PcSession.Restore(content, saved);
            Check(restored.Save() == saved && PcBattleUiRenderer.Render(restored, selection).SequenceEqual(pixels),
                "Saved Counting/Reading/Overload/Broken reproduce the exact native picture.");
            if (game.ScouterScanning)
            {
                var next = PcSession.Restore(content, saved);
                if (game.State.Battle!.ScouterScan!.Phase == PcScouterPhase.Broken)
                { restored.ConfirmBrokenScouter(); next.ConfirmBrokenScouter(); }
                else { restored.TickScouter(); next.TickScouter(); }
                Check(restored.Save() == next.Save(), "A saved source UI boundary retains its exact next public future.");
                futures++;
            }
            File.WriteAllBytes(Path.Combine(output, name + ".rgba"), pixels);
            File.WriteAllText(Path.Combine(output, name + ".pcsave.json"), saved);
            pictures.Add(new { Name = name, Width = 256, Height = 239,
                Sha256 = Convert.ToHexString(SHA256.HashData(pixels)),
                Phase = game.State.Battle?.ScouterScan?.Phase.ToString(),
                Reading = game.State.Battle?.ScouterScan?.Reading });
        }
    }
}
