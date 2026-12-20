using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcChapterDefeatChecks
{
    internal static object Run(PcContent content, byte[] rom, string map9Fixture, string destination)
    {
        if (Directory.Exists(destination) || File.Exists(destination))
            throw new IOException("Preserve previous chapter defeat evidence.");
        var checks = 0;
        var sourceCases = 0;
        var futures = 0;
        void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidDataException(message);
        }
        static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
        var fixtureBytes = File.ReadAllBytes(map9Fixture);
        Check(Hash(fixtureBytes) == "D4F9A809F0761B49DB525C8F02EA5163E4459594851F5BAA65BB808BEFF462AB",
            "Exact retained neutral Namek field fixture.");
        Check(Hash(rom) == "F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C",
            "Pinned read-only cartridge qualification.");
        var source = new OriginalEffectData(rom);
        var maps = new[] { 5, 8, 9, 10, 11, 12, 13, 15, 16, 17, 20, 21, 22, 23, 24, 25, 26, 27 };
        var groups = new[] { new[] { 0, 1, 9, 10 }, new[] { 57, 61, 66, 67 } };
        var slots = new[] { 0, 2, 5, 8 };
        foreach (var map in maps)
        foreach (var identities in groups)
        for (var occupied = 0; occupied < 16; occupied++)
        for (var ready = 0; ready < 16; ready++)
        {
            var rows = Enumerable.Range(0, 9).Select(_ => new BattleRecord()).ToArray();
            var memory = new EffectVmMemory(new byte[0x20000]);
            memory.WriteByte(0x1A0, map);
            memory.WriteByte(0xEA3, 1);
            for (var index = 0; index < identities.Length; index++)
            {
                var present = (occupied & (1 << index)) != 0;
                var alive = present && (ready & (1 << index)) != 0;
                var flags = (byte)(present ? alive ? 0xC0 : 0x80 : 0);
                var row = rows[slots[index]];
                row.CardId = (byte)identities[index];
                row.SlotFlags = flags;
                row.Control = 128;
                row.MaxHp = 100;
                row.CurrentHp = (ushort)(alive ? 100 : 0);
                memory.WriteByte(0xB00 + slots[index] * 32, flags);
                memory.WriteByte(0xB01 + slots[index] * 32, identities[index]);
            }
            var expected = new OriginalBattleRoster(source, memory).CheckPlayerDefeat();
            Check(PcOptionalTrainingRules.Defeated(map, rows) == !expected.Zero,
                "Chapter predicate matches source occupied/missing/alternate/sparse records.");
            sourceCases++;
        }
        var roomAliases = new List<object>();
        foreach (var room in content.Data.Rooms.Where(room => maps.Contains(room.ExteriorMap)))
        {
            var sourceParent = source.ReadByte(0x06F98D + room.Door);
            var pairedShip = room.Door is 158 or 159 && sourceParent is 20 or 21 && room.ExteriorMap is 20 or 21;
            Check(sourceParent == room.ExteriorMap || pairedShip,
                "Ordinary room parents retain their source identity; paired story ships retain their qualified alias.");
            var sourceHandler = source.ReadWord(0x05A17F + source.ReadByte(0x05A15F + (sourceParent & 31)) * 2);
            var nativeHandler = source.ReadWord(0x05A17F + source.ReadByte(0x05A15F + (room.ExteriorMap & 31)) * 2);
            Check(sourceHandler == nativeHandler, "Every native room uses the original survivor predicate.");
            if (sourceParent != room.ExteriorMap)
                roomAliases.Add(new { room.Door, SourceParent = sourceParent, NativeParent = room.ExteriorMap, Handler = sourceHandler });
        }

        var scenario26Cases = 0;
        foreach (var gohanReady in new[] { false, true })
        for (var enemyMask = 0; enemyMask < 4; enemyMask++)
        {
            var memory = new EffectVmMemory(new byte[0x20000]);
            memory.WriteByte(0x1A0, 9);
            memory.WriteByte(0xEA3, 0x26);
            memory.WriteByte(0xB00, gohanReady ? 0xC0 : 0x80);
            memory.WriteByte(0xB01, 9);
            memory.WriteByte(0xB20, 0xC0);
            memory.WriteByte(0xB21, 10);
            for (var enemy = 0; enemy < 2; enemy++)
            {
                memory.WriteByte(0xE00 + enemy * 32, (enemyMask & (1 << enemy)) != 0 ? 64 : 0);
                memory.WriteByte(0xE01 + enemy * 32, 0x23 + enemy);
            }
            var expected = new OriginalBattleRoster(source, memory).CheckPlayerDefeat();
            Check(expected.Handler == 0x05A21C && !expected.Zero == (!gohanReady || enemyMask != 3),
                "Scenario26hex overrides the map and requires Gohan plus both warriors.");
            scenario26Cases++;
        }
        foreach (var venue in PcOptionalTrainingRules.Venues)
        for (var roll = 0; roll < 8; roll++)
            Check(PcOptionalTrainingRules.Encounter(venue, roll) != 0x26,
                "Current bounty data cannot bypass scenario26hex through course precedence.");

        var game = PcSession.Restore(content, Encoding.UTF8.GetString(fixtureBytes));
        Check(game.State is { Map: 9, Phase: PcPhase.Field, Story: null, RoomDoor: null, Battle: null } &&
            game.State.Party[0].Id == 9 && game.State.Party.Skip(1).Any(player => player.Hp > 0),
            "Retained ordinary field has Gohan and living partners.");
        // Declared component setup. The retained input is never rewritten.
        // Public BeginBattle and CommitRound remain the normal entrypoints.
        game.State.TestAssisted = true;
        game.BeginBattle(19);
        game.State.Party[0].Hp = 0;
        var player = game.PlanningPlayers.First();
        var card = Enumerable.Range(0, game.State.Hand.Count).First(index =>
            game.AvailableSkills(player, index).Contains(0) &&
            game.BattleOrderTargets(player, index, 0).Contains(0));
        PcOrder[] orders = [new(player, card, 0, 0)];
        var before = game.Save();
        var copy = PcSession.Restore(content, before);
        Check(copy.Save() == before, "Declared required-KO planning save is canonical.");
        Directory.CreateDirectory(destination);
        var beforePath = Path.GetFullPath(Path.Combine(destination, "map9-required-gohan-before.pcsave.json"));
        File.WriteAllText(beforePath, before, new UTF8Encoding(false));
        game.CommitRound(orders);
        copy.CommitRound(orders);
        Check(game.Save() == copy.Save(), "Ordinary public entry has an exact saved continuation.");
        Check(PcSession.Restore(content, game.Save()).Save() == game.Save(), "Successor is canonical.");
        futures++;
        var afterPath = Path.GetFullPath(Path.Combine(destination, "map9-required-gohan-after.pcsave.json"));
        File.WriteAllText(afterPath, game.Save(), new UTF8Encoding(false));
        var passed = game.State.Phase == PcPhase.Defeat;
        if (passed)
        {
            Check(game.State.Battle!.Events.Count == 0, "Required loss owns entry before another contact.");
            var prior = PcSession.Restore(content, before);
            Check(game.State.Ticks == prior.State.Ticks && game.FrameCounter == prior.FrameCounter &&
                game.State.AttackRandom == prior.State.AttackRandom && game.State.DefenseRandom == prior.State.DefenseRandom &&
                game.State.Hand.SequenceEqual(prior.State.Hand) &&
                game.State.Inventory.SequenceEqual(prior.State.Inventory) && game.State.Zeni == prior.State.Zeni,
                "Already-lost entry spends no card, resource, clock or RNG state.");
        }
        Check(File.ReadAllBytes(map9Fixture).AsSpan().SequenceEqual(fixtureBytes), "Retained source save stays immutable.");
        return new
        {
            Passed = passed, Stage = "OrdinaryMap9RequiredSurvivor", Checks = checks,
            SourceCases = sourceCases, Scenario26SourceCases = scenario26Cases, QualifiedRoomAliases = roomAliases, SavedFutures = futures, Orders = orders,
            Before = beforePath, After = afterPath, ActualPhase = game.State.Phase,
            FixtureSha256 = Hash(fixtureBytes), DeclaredAssistance = new[] { "TestAssisted", "PublicEncounter19Entry", "GohanHp0" },
            Scenario26PublicCasesOwnedByWarriorChecks = true, OriginalCpuExecuted = false,
            RuntimeRomRequired = false, EarnedCampaignCheckpoint = false
        };
    }
}
