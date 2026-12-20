using DbzLotss.RemakeRuntime;
using Raylib_cs;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    private static object VerifyOriginalButtonActions(PcContent content, string checkpoint, string output)
    {
        var checks = 0;
        void Check(bool value, string reason)
        { checks++; if (!value) throw new InvalidDataException(reason); }
        using var host = new PcGameHost(content, string.Empty);
        host.title = false; host.session = PcSession.LoadSave(content, File.ReadAllText(checkpoint));
        var game = host.session; host.ResetOrders();
        var before = game.Save(); var ordinary = PcBattleUiRenderer.Render(game, host.OriginalBattleSelection());
        host.UpdateOriginalBattlePlanning(new() { EnemyInfo = true });
        Check(host.originalEnemyInfoHeld && host.OriginalBattleSelection().EnemyInfo,
            "The original X-held action displays enemy BP without a Scouter item.");
        var enemy = PcBattleUiRenderer.Render(game, host.OriginalBattleSelection());
        Check(!ordinary.SequenceEqual(enemy) && game.Save() == before && !game.ScouterActive,
            "Enemy inspection changes only the displayed panel, with no item, RNG, card or gameplay cost.");
        File.WriteAllBytes(Path.Combine(output, "enemy-bp-held.rgba"), enemy);
        host.UpdateOriginalBattlePlanning(new());
        Check(!host.originalEnemyInfoHeld && ordinary.SequenceEqual(PcBattleUiRenderer.Render(game, host.OriginalBattleSelection())),
            "Releasing X restores the original party display and cursor.");
        var foe = game.State.Battle!.Enemies.Single(row => row.FormationSlot == 0);
        var original = foe.Id;
        foreach (var id in new[] { 53, 54, 55, 56, 78, 99, 100, 104 })
        {
            foe.Id = id;
            Check(!game.CanInspectBattleEnemies, "All eight source Frieza records block X inspection.");
            host.UpdateOriginalBattlePlanning(new() { EnemyInfo = true });
            Check(!host.originalEnemyInfoHeld, "The actual host preserves Frieza's hidden BP.");
        }
        foreach (var id in new[] { 2, 14, 15, 27, 37, 40, 43, 46, 49, 75 })
        { foe.Id = id; Check(game.CanInspectBattleEnemies, "Ordinary/boss and optional Vegeta opponents remain inspectable."); }
        foe.Id = original;
        host.controllerInput.Sample(true, PcControllerButton.None, 0, 0, 1f / 60, true);
        host.controllerInput.Sample(true, PcControllerButton.North, 0, 0, 1f / 60, true);
        Check(host.ControllerPressed(KeyboardKey.Y) && host.ControllerHeld(KeyboardKey.Y) &&
            !host.ControllerPressed(KeyboardKey.I) && !host.ControllerPressed(KeyboardKey.Space),
            "SNES X/north follows keyboard Y instead of the PC items/fight shortcuts.");
        host.controllerInput.Sample(true, PcControllerButton.West, 0, 0, 1f / 60, true);
        Check(host.ControllerPressed(KeyboardKey.T) && host.ControllerHeld(KeyboardKey.T) &&
            !host.ControllerPressed(KeyboardKey.J) && !host.ControllerPressed(KeyboardKey.Space),
            "SNES Y/west follows keyboard T instead of search/fight shortcuts.");
        Check(game.Save() == before, "All button/inspection checks preserve the original battle state.");
        return new { Passed = true, Checks = checks, HoldAndRelease = true, NoScouterRequired = true,
            FriezaExclusions = 8, ControllerNorthWest = true, NoWindow = true, NoAudioDevice = true };
    }
}
