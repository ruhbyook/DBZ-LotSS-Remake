using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcMap22DefeatChecks
{
    internal static object Run(PcContent content, byte[] rom, string retainedField, string retainedFriezaBattle)
    {
        var source = new OriginalEffectData(rom);
        var checks = 0;
        var futures = 0;
        void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidDataException(message);
        }
        static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
        static string TextHash(string text) => Hash(Encoding.UTF8.GetBytes(text));
        void Pin(int address, string expected)
        {
            var bytes = Convert.FromHexString(expected);
            for (var index = 0; index < bytes.Length; index++)
                Check(source.ReadByte(address + index) == bytes[index], $"Required-survivor source pin {address + index:X6}");
        }
        // Root IDA receipt14698. The map table is shared by field and story
        // fights. Scenario26hex selects its separate enemy predicate first.
        Pin(0x05A136, "A21400ADA30EC926F01C");
        Pin(0x05A175, "04");
        Pin(0x05A187, "F5A1");
        Pin(0x05A1F5, "A9092046A2D005A9012046A26B");
        Pin(0x05A177, "0B");
        Pin(0x05A195, "97A1");

        bool OriginalDefeat(int map, int encounter, IReadOnlyList<BattleRecord> party, IReadOnlyList<BattleRecord> enemies, int? roomDoor = null)
        {
            var memory = new EffectVmMemory(new byte[0x20000]);
            memory.WriteByte(0x1A0, map);
            memory.WriteByte(0x1A1, roomDoor.HasValue ? 0x80 : 0);
            if (roomDoor is { } door) memory.WriteByte(0x1BD, door);
            memory.WriteByte(0xEA3, encounter);
            for (var index = 0; index < party.Count; index++)
            {
                memory.WriteByte(0xB00 + index * 32, party[index].SlotFlags);
                memory.WriteByte(0xB01 + index * 32, party[index].CardId);
                memory.WriteByte(0xB18 + index * 32, party[index].Control);
            }
            for (var index = 0; index < enemies.Count; index++)
            {
                memory.WriteByte(0xE00 + index * 32, enemies[index].SlotFlags);
                memory.WriteByte(0xE01 + index * 32, enemies[index].CardId);
            }
            return !new OriginalBattleRoster(source, memory).CheckPlayerDefeat().Zero;
        }
        BattleRecord Row(int id, bool alive) => new()
        {
            CardId = (byte)id, SlotFlags = alive ? (byte)0xC0 : (byte)0x80,
            CurrentHp = alive ? 1 : 0, Control = 0x80
        };
        var exceptions = new List<object>();
        void Predicate(string name, int map, BattleRecord[] party)
        {
            var expected = OriginalDefeat(map, 68, party, [Row(38, true)]);
            var actual = PcOptionalTrainingRules.Defeated(map, party);
            Check(actual == expected, "Existing chapter predicate matches primary source: " + name);
            exceptions.Add(new { Name = name, Map = map, Defeat = actual });
        }
        Predicate("Piccolo absent, living Gohan", 22, [Row(66, true), Row(80, true)]);
        Predicate("Gohan absent, living Piccolo", 22, [Row(61, true), Row(10, true)]);
        Predicate("Both required classes absent, another ready record", 22, [Row(10, true)]);
        Predicate("No ready physical record", 22, [Row(61, false), Row(10, false)]);
        Predicate("Map24 living Goku permits Gohan KO", 24, [Row(66, false), Row(57, true), Row(61, true)]);
        Predicate("Map24 living Gohan permits unrelated Piccolo KO", 24, [Row(66, true), Row(61, false)]);
        Predicate("Map24 Gohan KO without Goku", 24, [Row(66, false), Row(61, true)]);
        Check(!OriginalDefeat(22, 0x26, [Row(66, true), Row(61, false)], [Row(35, true), Row(36, true)]),
            "Scenario26hex uses its separate enemy predicate before the map22 table.");

        var fieldBytes = File.ReadAllBytes(retainedField);
        var battleBytes = File.ReadAllBytes(retainedFriezaBattle);
        var field = PcSession.Restore(content, Encoding.UTF8.GetString(fieldBytes));
        var story = PcSession.Restore(content, Encoding.UTF8.GetString(battleBytes));
        Check(field.State is { Map: 22, Phase: PcPhase.Field, Story: null, Battle: null, Flying: false } &&
            field.State.FirstFriezaField is { Arrived: true } && field.State.Party.Any(p => p.Curve == 2) &&
            field.State.Party.Any(p => p.Curve is >= 3 and <= 6),
            "Retained arrived-Piccolo field includes an unrelated living ally.");
        Check(story.State is { Map: 22, Phase: PcPhase.Battle, Battle: { Encounter: 84, Presentation: null } } &&
            story.State.Story?.Frieza?.Combat is { Phase: PcFriezaCombatPhase.SecondBattle, InterventionComplete: true } &&
            story.State.Party.Any(p => p.Curve == 1 && p.Hp > 0) && story.State.Party.Any(p => p.Curve == 2 && p.Hp > 0),
            "Retained real second-form battle includes living Gohan and arrived Piccolo.");
        Check(story.State.Battle!.EventCursor == story.State.Battle.Events.Count,
            "The retained intervention already released normal battle commands.");
        var map = content.Data.Map(22);
        var cameraX = Math.Clamp(field.State.X - 128, 0, Math.Max(0, map.Width - 256));
        var cameraY = Math.Clamp(field.State.Y - 120, 0, Math.Max(0, map.Height - 224));
        var region = map.Regions.FirstOrDefault(r => (cameraX >> 8) >= r.MinX && (cameraX >> 8) <= r.MaxX &&
            (cameraY >> 8) >= r.MinY && (cameraY >> 8) <= r.MaxY);
        Check(region is { Rate: > 0 } && region.Groups.Contains(68), "Actual arrived field camera permits regional encounter68.");
        var arrivedFieldSave = field.Save();
        field.BeginBattle(68);
        Check(field.State.Story is null && field.State.Battle?.Encounter == 68, "Public ordinary encounter retains its free-field owner.");

        string Domain(string save)
        {
            var node = JsonNode.Parse(save)!.AsObject();
            node.Remove("Phase");
            var battle = node["Battle"]!.AsObject();
            foreach (var key in new[] { "Events", "EventCursor", "Hud", "PhysicalVisuals", "SkillVisuals", "SuperSaiyanVisuals" })
                battle.Remove(key);
            return node.ToJsonString();
        }
        var cases = new List<object>();
        var passed = true;
        void PublicCase(string name, PcSession anchor, int knockedOutCurve, bool expectedEarlyDefeat)
        {
            var game = PcSession.Restore(content, anchor.Save());
            game.State.TestAssisted = true;
            var changed = game.State.Party.Single(p => p.Curve == knockedOutCurve);
            var hpBeforeComponent = changed.Hp;
            changed.Hp = 0;
            var players = game.State.Party.Select(p => p.ToRecord(content.Data)).ToArray();
            var enemies = game.State.Battle!.Enemies.Select(p => p.ToRecord(content.Data)).ToArray();
            Check(OriginalDefeat(game.State.Map, game.State.Battle.Encounter, players, enemies, game.State.RoomDoor) == expectedEarlyDefeat,
                "Original map22 decision for the exact component: " + name);
            var actor = game.PlanningPlayers.First();
            var card = Enumerable.Range(0, game.State.Hand.Count).OrderByDescending(i => game.State.Hand[i].Defense).First();
            var target = game.State.Battle.Enemies.FindIndex(p => p.Hp > 0 && p.BattlePresent && !p.Unavailable);
            Check(game.AvailableSkills(actor, card).Contains(0) && game.BattleOrderTargets(actor, card, 0).Contains(target),
                "Surviving ally has an ordinary publicly offered order: " + name);
            var before = game.Save();
            var copy = PcSession.Restore(content, before);
            Check(copy.Save() == before, "Canonical required-survivor predecessor: " + name);
            PcOrder[] orders = [new(actor, card, 0, target)];
            game.CommitRound(orders);
            copy.CommitRound(orders);
            var after = game.Save();
            Check(copy.Save() == after && PcSession.Restore(content, after).Save() == after,
                "Exact canonical saved future: " + name);
            futures++;
            var actualEarlyDefeat = game.State.Phase == PcPhase.Defeat && Domain(before) == Domain(after) &&
                game.State.Battle!.Events.Count == 0;
            var matches = expectedEarlyDefeat ? actualEarlyDefeat : Domain(before) != Domain(after);
            passed &= matches;
            cases.Add(new
            {
                Name = name, Passed = matches, ExpectedEarlyDefeat = expectedEarlyDefeat, ActualEarlyDefeat = actualEarlyDefeat,
                Phase = game.State.Phase.ToString(), KnockedOutCurve = knockedOutCurve, PriorHp = hpBeforeComponent,
                Orders = orders, BeforeSha256 = TextHash(before), AfterSha256 = TextHash(after),
                BeforeRound = anchor.State.Battle!.Round, AfterRound = game.State.Battle!.Round,
                AfterEvents = game.State.Battle.Events, Party = game.State.Party.Select(p => new { p.Id, p.Curve, p.Hp, p.Ki }),
                ComponentAssistance = "Only the named retained party record HP is set to zero and TestAssisted is marked. Existing producer ancestry is assisted. No hand, RNG, clock, stock, BP, level, position or enemy edits."
            });
        }
        PublicCase("Ordinary map22 Piccolo KO with living humans", field, 2, true);
        PublicCase("First-Frieza Piccolo KO with living Gohan", story, 2, true);
        PublicCase("First-Frieza Gohan KO with living Piccolo", story, 1, true);
        PublicCase("First-Frieza unrelated human KO with both required classes alive", story, 3, false);
        // The native random encounter service stops on maps32+. This separate
        // API compatibility component explicitly starts a battle in a real
        // publicly entered room. It makes no natural house-encounter claim.
        var room = content.Data.Rooms.Single(item => item.Door == 65);
        Check(room.ExteriorMap == 22 && map.Objects.Any(item => item.Id == room.Door && item.Enterable),
            "Actual map22 room65 is an ordinary enterable building.");
        Pin(0x06F98D + 65, "16");
        var interior = PcSession.Restore(content, arrivedFieldSave);
        interior.EnterRoom(room.Door);
        Check(interior.State.RoomDoor == room.Door && interior.State.Map == room.Map &&
            interior.State is { Phase: PcPhase.Field, Story: null, Dialogue: null },
            "Public room entry retains the actual map22 parent without starting a training session.");
        Check(PcSession.Restore(content, interior.Save()).Save() == interior.Save(),
            "The real entered room is canonical before a developer-started battle.");
        interior.BeginBattle(68);
        Check(PcSession.Restore(content, interior.Save()).Save() == interior.Save(),
            "Supported BeginBattle68 inside the real room is canonical.");
        PublicCase("Developer-started battle in publicly entered map22-parent room, Piccolo KO", interior, 2, true);
        Check(Hash(File.ReadAllBytes(retainedField)) == Hash(fieldBytes) &&
            Hash(File.ReadAllBytes(retainedFriezaBattle)) == Hash(battleBytes), "Both retained input files remain read-only.");
        return new
        {
            Passed = passed, Checks = checks, SavedFutures = futures, Cases = cases, SourceExceptions = exceptions,
            DeveloperStartedInteriorBattleCases = 1, NaturalRandomInteriorEncounterClaimed = false,
            FieldCheckpoint = Path.GetFullPath(retainedField), FieldCheckpointSha256 = Hash(fieldBytes),
            FriezaCheckpoint = Path.GetFullPath(retainedFriezaBattle), FriezaCheckpointSha256 = Hash(battleBytes),
            SourceHandler = "05:A136/A15F[22]=4 -> A1F5: class9 then class1; source exception scenario26hex retained",
            AssistedNativeComponents = true, EarnedCampaignCheckpoint = false, OriginalCpuExecuted = false
        };
    }
}
