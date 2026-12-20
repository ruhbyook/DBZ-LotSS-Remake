using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcFirstChapterChecks
{
    internal static string[] Run(PcContent content, byte[] rom)
    {
        void Check(bool value, string name) { if (!value) throw new InvalidOperationException(name); }
        void Reject(Action action, string name)
        {
            try { action(); } catch (Exception ex) when (ex is InvalidOperationException or InvalidDataException or ArgumentException) { return; }
            throw new InvalidOperationException("Accepted " + name);
        }
        var reference = new OriginalEffectData(rom);
        var ambush = 0x060000 | reference.ReadWord(0x06D109);
        Check(reference.ReadByte(ambush) == 5 && reference.ReadWord(ambush + 1) == 0x18, "Original ambush introduction");
        Check(reference.ReadByte(ambush + 4) == 12 && reference.ReadByte(ambush + 5) == 3, "Original ambush completion flag");
        Check(reference.ReadByte(ambush + 15) == 23 && reference.ReadByte(ambush + 16) == 14, "Original step-back movement");
        var movement = 0x060000 | reference.ReadWord(0x06DFAE + 14 * 2);
        Check(reference.ReadByte(movement) == 0 && reference.ReadByte(movement + 1) == 1 && reference.ReadByte(movement + 2) == 16, "Original down/speed/duration");
        Check(reference.ReadByte(ambush + 21) == 17 && reference.ReadByte(ambush + 22) == 8 && reference.ReadByte(ambush + 23) == 0, "Original four-Saibaman battle");
        var win = 0x060000 | reference.ReadWord(ambush + 24);
        Check(reference.ReadByte(win) == 29 && reference.ReadByte(win + 3) == 0x1A && reference.ReadByte(win + 4) == 5 && reference.ReadWord(win + 5) == 0x19, "Original victory gift branch");
        var raditz = 0x060000 | reference.ReadWord(0x06D10B);
        Check(reference.ReadByte(raditz + 5) == 17 && reference.ReadByte(raditz + 6) == 5 && reference.ReadByte(raditz + 7) == 0, "Original Raditz encounter entry");

        void Canonical(PcSession game)
        { Check(PcSession.Restore(content, game.Save()).Save() == game.Save(), "Canonical saved chapter state"); }
        void Drain(PcSession game, bool gift = false)
        {
            for (var i = 0; game.State.Dialogue is not null && i < 30; i++)
            {
                Canonical(game);
                if (gift && game.State.Dialogue.PendingGift.HasValue) return;
                Check(game.CurrentDialoguePage is not null, "Expected chapter text page");
                var copy = PcSession.Restore(content, game.Save());
                game.AdvanceDialogue(); copy.AdvanceDialogue();
                Check(game.Save() == copy.Save(), "Saved chapter dialogue future");
            }
            Check(game.State.Dialogue is null, "Chapter dialogue terminates");
        }
        void ReachBattle(PcSession game)
        {
            Drain(game);
            Check(game.StoryNeedsTicks && game.QuestFlag(3), "Ambush resumes after introduction");
            var ticks = 0;
            while (game.StoryNeedsTicks && ticks++ < 100)
            {
                Canonical(game); var copy = PcSession.Restore(content, game.Save());
                game.TickStory(); copy.TickStory(); Check(game.Save() == copy.Save(), "Saved ambush timer/movement future");
            }
            Check(ticks == 63 && game.State.Y == 183 && game.State.Phase == PcPhase.Battle && game.State.Battle!.Encounter == 8, "PC ambush waits, step-back and battle handoff");
        }
        void WinFixture(PcSession game)
        {
            // Isolated high-level combat fixture. No player save or earned route.
            var rounds = 0;
            while (game.State.Phase == PcPhase.Battle && rounds++ < 50)
            {
                var target = game.State.Battle!.Enemies.FindIndex(e => e.Hp > 0);
                var orders = game.State.Party.Select((p, i) => (p, i)).Where(p => p.p.Hp > 0)
                    .Select((p, card) => new PcOrder(p.i, card, 0, target)).ToArray();
                game.CommitRound(orders); while (game.AdvanceEvent() is not null) { }
            }
            Check(game.State.Phase == PcPhase.Victory, "Ambush physical fixture finishes");
            Canonical(game); var copy = PcSession.Restore(content, game.Save());
            PcBattleDropChecks.FinishVictory(game); PcBattleDropChecks.FinishVictory(copy); Check(game.Save() == copy.Save(), "Saved ambush result handoff");
            Check(game.State.RoomDoor == 4 && game.State.X == 128 && game.State.Y == 168 && game.State.Dialogue?.Script == 0x19, "Original interior respawn and reward message");
        }
        PcSession Fixture()
        {
            var game = PcSession.New(content, skipOpening: true);
            game.State.Party = [PcFighter.Create(content.Data, 0, 0, 20), PcFighter.Create(content.Data, 1, 2, 17)];
            // Only the approach is placed. The door collision triggers the actual owner.
            var room = content.Data.Rooms.Single(r => r.Door == 4);
            game.State.X = room.ReturnX; game.State.Y = room.ReturnY;
            for (var i = 0; i < 24 && game.State.RoomDoor is null; i++) game.Move(0, -1);
            Check(game.State.RoomDoor == 4 && game.State.Story?.Stage == PcStoryStage.PopoIntroduction && game.State.Dialogue?.Script == 0x18, "Door collision starts Popo ambush");
            var before = game.Save(); Check(!game.Move(1, 0) && !game.ToggleFlight(), "Chapter owns field controls");
            Reject(() => game.BeginBattle(0), "bypassing story with another battle");
            Check(game.Save() == before, "Rejected story input is atomic");
            return game;
        }
        var normal = Fixture(); ReachBattle(normal); WinFixture(normal); Drain(normal);
        Check(normal.State.Story is null && normal.QuestFlag(3) && normal.State.Inventory.Select(item=>item.Id).SequenceEqual(content.Data.BattleDropChoices[8][normal.State.AttackRandom&15].Append(0x1A)), "Ambush grants Gohan card exactly once");
        var rewardSave = normal.Save(); Reject(normal.CompleteVictory, "duplicate chapter reward"); Check(normal.Save() == rewardSave, "Duplicate chapter reward is atomic");
        normal.ExitRoom(); normal.EnterRoom(4);
        Check(normal.State.Story is null && normal.VisibleNpcs.Count == 1 && normal.VisibleNpcs[0].Id == 7, "Completed ambush stays completed on revisit");

        var full = Fixture();
        var card = content.Data.Items.First(i => PcSession.CanDiscard(new(i.Id, i.Attributes)));
        full.State.Inventory.Add(new(0x17, content.Data.Items.Single(i => i.Id == 0x17).Attributes));
        while (full.State.Inventory.Count < 24) full.State.Inventory.Add(new(card.Id, card.Attributes));
        ReachBattle(full); WinFixture(full); Drain(full, gift: true);
        Check(full.State.Dialogue?.PendingGift == 0x1A && full.State.Story?.Stage == PcStoryStage.PopoReward, "Full inventory preserves chapter reward owner");
        var pending = full.Save(); Reject(() => full.ReplaceForGift(0), "discarding protected ambush card"); Check(full.Save() == pending, "Rejected chapter discard is atomic");
        var reload = PcSession.Restore(content, pending); full.ReplaceForGift(1); reload.ReplaceForGift(1);
        Check(full.Save() == reload.Save() && full.State.Story is null && full.State.Inventory.Count == 24 && full.State.Inventory[^1].Id == 0x1A, "Saved chapter gift replacement finishes once");
        var bad = JsonSerializer.Deserialize<PcSave>(pending)!; bad.Dialogue!.SourceValue = 0x19;
        Reject(() => PcSession.Restore(content, JsonSerializer.Serialize(bad)), "wrong chapter gift context");
        var timer = Fixture(); Drain(timer); bad = JsonSerializer.Deserialize<PcSave>(timer.Save())!; bad.Story!.RemainingTicks = 0;
        Reject(() => PcSession.Restore(content, JsonSerializer.Serialize(bad)), "invalid chapter timer");

        var contact = PcSession.New(content, skipOpening: true);
        var npc = contact.VisibleNpcs.Single(n => n.TriggerScript == 1);
        contact.State.X = npc.X; contact.State.Y = npc.Y + npc.HalfHeight + 7;
        contact.Move(0, -1);
        Check(contact.State.Phase == PcPhase.Battle && contact.State.Battle!.Encounter == 5 && contact.State.Story?.Stage == PcStoryStage.RaditzBattle, "Actual Raditz collision enters encounter5");
        Canonical(contact); bad = JsonSerializer.Deserialize<PcSave>(contact.Save())!; bad.Battle!.Encounter = 8;
        Reject(() => PcSession.Restore(content, JsonSerializer.Serialize(bad)), "mismatched chapter battle");
        Check(!contact.CampaignPortComplete, "Encounter entry does not claim completed Raditz or campaign");
        return ["IDA/reference-backed Popo ambush door, original text, timed step-back and encounter8 own PC state.",
            "Isolated physical victory returns to original room spawn and grants the Gohan card once; revisit remains completed.",
            "Every chapter text/timer save resumes identically; full-inventory reward and protected-discard saves remain atomic.",
            "Raditz contact enters encounter5 independently; later combat/story checks cover grab/beam and the Gohan-field handoff; complete campaign acceptance stays open."];
    }
}
