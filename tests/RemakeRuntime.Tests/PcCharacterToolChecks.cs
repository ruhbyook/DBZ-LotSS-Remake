using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcCharacterToolChecks
{
    internal static string[] Run(PcContent content, string output)
    {
        var checks = 0; var guards = 0; var futures = 0; var rounds = 0;
        void Check(bool value, string why) { if (!value) throw new InvalidOperationException(why); checks++; }
        void Refuse(PcSession game, Action action)
        {
            var before = game.Save();
            try { action(); }
            catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or InvalidDataException)
            { Check(before == game.Save(), "Testing command rejection is atomic"); guards++; return; }
            throw new InvalidOperationException("Invalid testing edit accepted");
        }
        void Step(PcSession game, Action<PcSession> command)
        {
            var before = game.Save(); var clone = PcSession.Restore(content, before);
            Check(clone.Save() == before, "Canonical character test save");
            command(game); command(clone);
            Check(game.Save() == clone.Save(), "Exact character test saved future");
            Check(PcSession.Restore(content, game.Save()).Save() == game.Save(), "Edited future reloads"); futures++;
        }
        string Stats(PcSession game) => JsonSerializer.Serialize(game.State.Party.Select(p => new { p.Id, p.Curve, p.Level, p.Bp, p.MaxHp, p.MaxKi, p.BodyFlags, p.Status, p.StatusGate, p.Kaioken, p.PowerCard, p.BattlePowerBackup }));
        string Economy(PcSession game) => JsonSerializer.Serialize(new { game.State.Inventory, game.State.Hand, game.State.Ticks, game.State.AttackRandom, game.State.DefenseRandom, game.State.X, game.State.Y, game.State.StoredParty, game.State.StoryFlags });
        var game = PcSession.New(content, skipOpening: true);
        Check(game.CanOpenCharacterTools && !game.State.TestAssisted && !game.Save().Contains("TestAssisted"), "Ordinary saves remain unassisted and unchanged in shape");
        var info = game.CharacterTestInfo; var xp = info[0].NextLevelExperience!.Value - 1;
        var stats = Stats(game); var economy = Economy(game);
        Step(game, g => g.EditCharactersForTesting([new(0, 5, 0, xp), new(1, 1, 0, 0)]));
        Check(game.State.TestAssisted && game.State.Party[0].Hp == 5 && game.State.Party[0].Ki == 0 && game.State.Party[0].Experience == xp, "HP/Ki/XP batch applied and explicitly assisted");
        Check(Stats(game) == stats && Economy(game) == economy, "Manual edits give no level, stat, item, random or time gains");
        File.WriteAllText(PcCapturePaths.State(content, output, "character-tools-field"), game.Save());
        var p = game.State.Party[0];
        var bad = new PcCharacterEdit[] { new(-1, 5, 0, 0), new(99, 5, 0, 0), new(0, 0, 0, 0), new(0, p.MaxHp + 1, 0, 0), new(0, 5, -1, 0), new(0, 5, p.MaxKi + 1, 0), new(0, 5, 0, -1), new(0, 5, 0, 0x1000000) };
        foreach (var edit in bad) Refuse(game, () => game.EditCharactersForTesting([new(1, 5, 0, 0), edit]));
        Refuse(game, () => game.EditCharactersForTesting([]));
        Refuse(game, () => game.EditCharactersForTesting(null!));
        Refuse(game, () => game.EditCharactersForTesting([null!]));
        Refuse(game, () => game.EditCharactersForTesting([new(0, 5, 0, 0), new(0, 1, 0, 0)]));
        var opening = PcSession.New(content);
        Check(!opening.CanOpenCharacterTools, "Opening dialogue is not an edit boundary");
        Refuse(opening, () => opening.EditCharactersForTesting([new(0, 5, 0, 0)]));
        var recovery = PcSession.Restore(content, game.Save()); recovery.State.Inventory = [new(0, 0)]; recovery.BeginFieldRecovery(0, 0);
        Check(!recovery.CanOpenCharacterTools, "Active incremental recovery is not an edit boundary");
        Refuse(recovery, () => recovery.EditCharactersForTesting([new(0, 5, 0, 0)]));
        foreach (var kind in new[] { 0, 1, 2, 3 })
        {
            var inactive = PcSession.New(content, skipOpening: true);
            if (kind == 0) inactive.State.Party[0].Hp = 0;
            if (kind == 1) inactive.State.Party[0].BodyFlags = 128;
            if (kind == 2) inactive.State.Party[0].Unavailable = true;
            if (kind == 3) inactive.State.Party[0] = new() { Id = 84, Curve = 12, Level = 0, Hp = 5, MaxHp = 51, Ki = 0, MaxKi = 6 };
            Check(!inactive.CharacterTestInfo[0].Editable, "KO/occupied/unavailable/guest testing rows are read-only");
            Refuse(inactive, () => inactive.EditCharactersForTesting([new(0, 5, 0, 0)]));
        }
        var capped = PcSession.New(content, skipOpening: true); capped.State.Party[0] = PcFighter.Create(content.Data, 0, 0, content.Data.Combat.LevelCaps[0]);
        Check(capped.CharacterTestInfo[0].NextLevelExperience is null, "No bogus next-level threshold at cap");
        Step(capped, g => g.EditCharactersForTesting([new(0, 1, 0, 0xFFFFFF)]));
        Check(capped.State.Party[0].Experience == 0xFFFFFF, "Full XP field range is retained");
        // Actual battle item use after explicit PC editing. The editor itself
        // must not substitute for the source healing/critical-growth command.
        var healing = PcSession.New(content, skipOpening: true); healing.BeginBattle(74);
        var before = healing.State.Party[0]; var level = before.Level; var bp = before.Bp;
        Step(healing, g => g.EditCharactersForTesting([new(0, 5, 0, g.State.Party[0].Experience)]));
        Check(healing.State.Party[0].Level == level && healing.State.Party[0].Bp == bp, "Setting HP5 does not award a power-up");
        healing.State.Inventory = [new(0, 0)]; Step(healing, g => g.UseBattleItem(0, 0));
        Check(healing.State.Party[0].Level == level + 1 && healing.State.Party[0].Hp == healing.State.Party[0].MaxHp && healing.State.Party[0].Ki == healing.State.Party[0].MaxKi, "Normal Kami battle card triggers critical recovery after HP5 test edit");
        stats = Stats(healing); economy = Economy(healing);
        Step(healing, g => g.EditCharactersForTesting([new(0, 1, 0, g.State.Party[0].Experience)]));
        Step(healing, g => g.EditCharactersForTesting([new(0, g.State.Party[0].MaxHp, g.State.Party[0].MaxKi, g.State.Party[0].Experience)]));
        Check(Stats(healing) == stats && Economy(healing) == economy, "Full heal shortcut changes resources only and spends no card");
        File.WriteAllText(PcCapturePaths.State(content, output, "character-tools-battle-healing"), healing.Save());
        // One-XP-below is an XP edit, followed by actual native combat/reward.
        Step(game, g => g.EditCharactersForTesting([new(0, g.State.Party[0].MaxHp, g.State.Party[0].MaxKi, xp), new(1, g.State.Party[1].MaxHp, g.State.Party[1].MaxKi, g.State.Party[1].Experience)]));
        var oldLevel = game.State.Party[0].Level; game.BeginBattle(74);
        foreach (var foe in game.State.Battle!.Enemies) { foe.Hp = 1; foe.Bp = 1; foe.Ki = 0; }
        while (game.State.Phase == PcPhase.Battle)
        {
            Check(++rounds <= 20, "Small-foe test combat terminates");
            var target = game.State.Battle!.Enemies.FindIndex(e => e.Hp > 0 && !e.Unavailable);
            for (var i = 0; i < 5; i++) game.State.Hand[i] = new(8, 8, 0);
            Step(game, g => g.CommitRound(g.PlanningPlayers.Take(5).Select((player, card) => new PcOrder(player, card, 0, target)).ToArray()));
            Check(!game.CanOpenCharacterTools, "Resolved round/events cannot be edited mid-presentation");
            Refuse(game, () => game.EditCharactersForTesting([new(0, 5, 0, 0)]));
            while (game.State.Battle!.EventCursor < game.State.Battle.Events.Count) Step(game, g => g.AdvanceEvent());
        }
        Check(game.State.Phase == PcPhase.Victory, "Actual native victory reached");
        Step(game, g => PcBattleDropChecks.FinishVictory(g));
        Check(game.State.Party[0].Level > oldLevel && game.State.Party[0].Hp == game.State.Party[0].MaxHp && game.State.TestAssisted, "One XP below becomes a normal earned level-up in the explicitly assisted session");
        File.WriteAllText(PcCapturePaths.State(content, output, "character-tools-level-up"), game.Save());
        return [$"Independent character testing tools: {checks} assertions, {guards} atomic input/boundary guards, {futures} exact saved futures and {rounds} actual small-foe battle rounds; HP5 then Kami critical growth, manual full heal without growth, XP-before-threshold then native victory/level-up and assisted-save flag pass. Native dialog compiles; no window/physical UI acceptance, ROM/core or earned whole-campaign claim."];
    }
}
