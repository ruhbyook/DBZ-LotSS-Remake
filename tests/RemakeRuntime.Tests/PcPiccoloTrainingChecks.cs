using System.Text.Json;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcPiccoloTrainingChecks
{
    internal static string[] Run(PcContent content, byte[] rom)
    {
        var data = content.Data; var source = new OriginalEffectData(rom);
        void Check(bool ok, string name) { if (!ok) throw new InvalidOperationException(name); }
        void Reject(Action act, string name) { try { act(); } catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or InvalidDataException) { return; } throw new InvalidOperationException("Accepted " + name); }
        var comparisons = 0;
        for (var i = 0; i < data.Actors.Count; i++) Check(data.Combat.SelectorProfiles[i] == source.ReadByte(0x03903D+i), "Source action profile");
        for (var i = 0; i < 17; i++) Check(data.Combat.SelectorSchedules[i].SequenceEqual(Enumerable.Range(0, 6).Select(n => source.ReadByte(0x030000 | (source.ReadWord(0x038FB5+i*2)+n)))), "Source action schedule");
        Check(data.Combat.RawSelectorCosts.SequenceEqual(Enumerable.Range(0, 256).Select(n => source.ReadByte(0x03884B+n))), "Source raw selector costs");
        PcSession Fixture(bool tough)
        {
            var game = PcSession.New(content, skipOpening: true);
            game.State.Map = 3; game.State.X = 128; game.State.Y = 51; game.State.Facing = 1;
            game.State.Party = [PcFighter.Create(data, 9, 1, 5)];
            var goku = PcFighter.Create(data, 0, 0); goku.Hp = 0;
            var piccolo = PcFighter.Create(data, 1, 2, 4);
            piccolo.MaxHp = piccolo.Hp = tough ? 200 : 20; piccolo.MaxKi = piccolo.Ki = 100; piccolo.Bp = tough ? 5000 : 100;
            game.State.StoredParty = [goku, piccolo]; game.State.StoryFlags.Add("chapter:gohan-training");
            if (tough) game.State.Party[0].Hp = 14;
            else { game.State.Party[0].Bp = 100000; game.State.Party[0].MaxHp = game.State.Party[0].Hp = 1000; }
            return game;
        }
        void Step(PcSession game, Action<PcSession> action)
        {
            var saved = game.Save(); var copy = PcSession.Restore(content, saved);
            Check(copy.Save() == saved, "Canonical training save");
            action(game); action(copy); Check(game.Save() == copy.Save(), "Saved training future"); comparisons++;
        }
        void Dialogue(PcSession game)
        {
            for (var i = 0; game.State.Dialogue is not null && i < 25; i++)
            {
                Check(game.CurrentDialoguePage is not null, "Actual training dialogue page"); Step(game, g => g.AdvanceDialogue());
            }
        }
        void Start(PcSession game)
        {
            Step(game, g => g.Talk()); Check(game.State.Dialogue?.Script == 169, "Original training offer");
            Dialogue(game); Check(game.State.Story?.Stage == PcStoryStage.PiccoloPreparation, "Message19 enters independent fieldscript4");
            for (var i = 0; i < 16; i++) Step(game, g => g.TickStory());
            Check(game.State.Phase == PcPhase.Battle && game.State.Battle!.Encounter == 29, "Original Piccolo encounter29");
            var enemy = game.State.Battle!.Enemies.Single(); var retained = game.State.TrainingOpponent!;
            Check(enemy.Hp == retained.Hp && enemy.Bp == retained.Bp && enemy.MaxHp == retained.MaxHp && enemy.Ki == retained.Ki && enemy.RosterIdentity == 1 && enemy.Curve == 2, "Retained earned Piccolo replaces zero-HP template");
            Check(game.State.StoredParty.Single(p => p.Curve == 2).RosterIdentity is null, "Stored party does not alias the opponent");
        }
        void Combat(PcSession game)
        {
            for (var round = 0; game.State.Phase == PcPhase.Battle && round < 60; round++)
            {
                game.State.Hand[0] = new(8, 8, 1);
                Step(game, g => g.CommitRound([new(0, 0, 0, 0)]));
                while (game.State.Battle!.EventCursor < game.State.Battle.Events.Count) Step(game, g => g.AdvanceEvent());
            }
            Check(game.State.Phase is PcPhase.Defeat or PcPhase.Victory, "Training battle reaches result");
        }
        foreach (var ki in new[] { 0, 100 })
        {
            var probe = Fixture(true); Start(probe);
            probe.State.Party[0].Hp = probe.State.Party[0].MaxHp = 5000;
            probe.State.Hand[0] = new(1, 8, 1);
            var enemy = probe.State.Battle!.Enemies.Single(); enemy.Attack = 8; enemy.Defense = 8; enemy.Style = 5; enemy.ActionCursor = 2; enemy.Ki = ki;
            Step(probe, g => g.CommitRound([new(0, 0, 0, 0)]));
            var action = probe.State.Battle!.Events.First(e => e.EnemyActor);
            Check(action.Action == (ki == 0 ? 0 : 9), "Piccolo source cursor selects beam and zero-Ki physical fallback");
            Check(probe.State.Battle.Enemies[0].Ki == 0 || probe.State.Battle.Enemies[0].Ki < ki, "Piccolo Ki cost consumed");
        }
        var loss = Fixture(true); Start(loss); var stored = JsonSerializer.Serialize(loss.State.StoredParty);
        Combat(loss); Check(loss.CanReturnFromTrainingLoss, "Training defeat is nonfatal");
        var enemyAfter = JsonSerializer.Serialize(loss.State.Battle!.Enemies.Single());
        Step(loss, g => g.CompleteTrainingLoss());
        Check(loss.State.Phase == PcPhase.Field && loss.State.Party[0].Hp == 6 && loss.State.TrainingLosses == 1 && loss.State.Story is null, "Loss revives6 and increments attempts");
        Check(JsonSerializer.Serialize(loss.State.TrainingOpponent) == enemyAfter && JsonSerializer.Serialize(loss.State.StoredParty) == stored, "Enemy HP/Ki/cursor retained independently");
        Step(loss, g => g.Talk()); Check(loss.State.Dialogue?.Script == 299, "Immediate retry refuses low HP"); Dialogue(loss);
        // Map3 has actual spring terrain40 at112/384. Face its north edge.
        loss.State.X = 116; loss.State.Y = 380; loss.State.Facing = 0; loss.State.Party[0].Ki = 0;
        var status = loss.State.Party[0].Status; var exp = loss.State.Party[0].Experience; var bp = loss.State.Party[0].Bp;
        Step(loss, g => g.Search()); Check(loss.State.Dialogue?.Script == 95, "Source spring Search message");
        Step(loss, g => g.AdvanceDialogue());
        Check(loss.State.Dialogue?.WaitTicks == 96 && loss.State.Party[0].Hp == loss.State.Party[0].MaxHp && loss.State.Party[0].Ki == loss.State.Party[0].MaxKi, "Spring restores HP/Ki with96-tick wait");
        for (var i = 0; i < 96; i++) Step(loss, g => g.TickDialogue());
        Check(loss.State.Dialogue is null && loss.State.Party[0].Status == status && loss.State.Party[0].Experience == exp && loss.State.Party[0].Bp == bp, "Spring preserves status/XP/BP");
        var retainedHp = loss.State.TrainingOpponent!.Hp;
        loss.State.X = 128; loss.State.Y = 51; loss.State.Facing = 1; Start(loss);
        Check(loss.State.Battle!.Enemies.Single().Hp == retainedHp && loss.State.TrainingLosses == 1, "Retry keeps wounded Piccolo and attempt count");
        var invalid = JsonSerializer.Deserialize<PcSave>(loss.Save())!; invalid.TrainingOpponent!.Id = 2;
        Reject(() => PcSession.Restore(content, JsonSerializer.Serialize(invalid)), "wrong retained opponent");
        foreach (var level in new[] { 5, 46, 47, 48 }) foreach (var flag in new[] { false, true })
        {
            var game = Fixture(false); Start(game); Combat(game); Check(game.State.Phase == PcPhase.Victory, "Training victory");
            if (flag) game.State.StoryFlags.Add("quest:2");
            if (level == 5 && !flag)
                for (var i = 0; i < 24; i++) game.State.Inventory.Add(new(i == 0 ? 0x17 : 0, data.Items.Single(x => x.Id == (i == 0 ? 0x17 : 0)).Attributes));
            Step(game, g => PcBattleDropChecks.FinishVictory(g));
            var sawFull = false;
            for (var i = 0; game.State.Story?.Stage == PcStoryStage.PiccoloReward && i < 20; i++)
            {
                if (game.State.Dialogue!.PendingGift.HasValue)
                {
                    sawFull = true; var before = game.Save(); Reject(() => game.ReplaceForGift(0), "protected gift discard"); Check(game.Save() == before, "Protected gift rejection atomic");
                    Step(game, g => g.ReplaceForGift(1));
                }
                else Step(game, g => g.AdvanceDialogue());
            }
            Check(game.State.Story?.Stage == PcStoryStage.PiccoloFarewell && game.State.Inventory.Count(x => x.Id == 0x1D) == 1, "Gift1D awarded once before farewell");
            Check(sawFull == (level == 5 && !flag), "Full inventory owner checked");
            game.State.Party[0] = PcFighter.Create(data, 9, 1, level);
            var gohan = game.State.Party[0]; gohan.Bp += 731; gohan.MaxKi += 19; gohan.Hp = 1; gohan.Ki = 0;
            var expected = PcReferenceCombat.LevelUp(rom, gohan.ToRecord(data), 1, gohan.Experience, flag ? 2 : 3);
            Dialogue(game); gohan = game.State.Party[0];
            Check(gohan.Level == expected.Level && gohan.Bp == expected.Bp && gohan.MaxKi == expected.MaxKi && gohan.Ki == expected.Ki && gohan.MaxHp == expected.MaxHp && gohan.Hp == expected.Hp && gohan.Experience == expected.Experience, "Scripted level grant matches pure original including caps");
            Check(game.State.Story?.Stage == PcStoryStage.TrainingJourney && game.State.Story.Scene?.Kind == PcEarlySceneKind.SnakeWay, "Original caption5 enters Snake Way");
            Check(PcSession.Restore(content, game.Save()).Save() == game.Save(), "Victory boundary saves without emulator state");
            var after = game.Save(); Reject(game.CompleteVictory, "duplicate training rewards"); Check(game.Save() == after, "Duplicate reward rejection atomic");
        }
        return [$"Independent Piccolo offer/preparation/battle/loss/spring/retry/gift/farewell/caption owners pass {comparisons} saved-future comparisons.",
            "Piccolo beam/zero-Ki cycle,retained HP/Ki/action cursor,6HP revival,low-health refusal and original terrain40 spring recovery work; player saves untouched.",
            "Eight scripted Gohan level/flag/cap outcomes match the existing pure original grant; full-inventory protected replacement and duplicate reward guards pass.",
            "Snake Way/King Kai field handoff has separate checks; complete training,combat and original cinematic/audio acceptance remain open."];
    }
}
