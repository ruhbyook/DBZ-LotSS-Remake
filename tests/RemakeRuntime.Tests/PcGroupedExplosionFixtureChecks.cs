using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeRuntime;

internal static class PcGroupedExplosionFixtureChecks
{
    internal static object Run(PcContent content, string? retainedNappaCheckpoint, string destination, ushort componentSeed = 0)
    {
        if (Directory.Exists(destination) || File.Exists(destination))
            throw new IOException("Choose a fresh grouped explosion fixture folder.");
        var checks = 0;
        var futures = 0;
        void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidDataException(message);
        }
        static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
        static string TextHash(string text) => Hash(Encoding.UTF8.GetBytes(text));
        var input = retainedNappaCheckpoint is null ? null : File.ReadAllBytes(retainedNappaCheckpoint);
        var game = input is null
            ? PcSession.New(content, componentSeed, skipOpening: true)
            : PcSession.Restore(content, Encoding.UTF8.GetString(input));
        object? assistance = null;
        if (input is null)
        {
            // Existing PcNappaChecks component recipe, enlarged to two real
            // Earth party records so the actual enemy action takes group entry.
            // No earned route or replacement enemy record is claimed.
            game.State.TestAssisted = true;
            game.State.Map = 5;
            game.State.X = 1312;
            game.State.Y = 1178;
            game.State.WorldPlayerGroup = content.Data.Map(5).PlayerGroup;
            game.State.Party = [PcFighter.Create(content.Data, 9, 1, 9), PcFighter.Create(content.Data, 1, 2, 8)];
            foreach (var player in game.State.Party)
            {
                player.Hp = player.MaxHp = 60000;
                player.Ki = player.MaxKi = 65;
                player.Bp = 100;
            }
            game.State.Hand[0] = new(1, 8, 0);
            game.State.Hand[1] = new(1, 8, 0);
            game.BeginBattle(20);
            var nappa = game.State.Battle!.Enemies.Single();
            var originalEnemy = JsonSerializer.Serialize(nappa);
            nappa.Hp = nappa.MaxHp = 60000;
            nappa.Bp = 100;
            nappa.Ki = nappa.MaxKi = 65;
            nappa.Attack = nappa.Defense = 8;
            nappa.Style = 5;
            game.State.AttackRandom = componentSeed;
            assistance = new
            {
                Recipe = "PcNappaChecks ordinary actual Nappa20 component recipe with two Earth party records",
                Seed = componentSeed, AttackRandomBeforeRound = componentSeed, Map = 5, X = 1312, Y = 1178,
                Party = new[] { new { Actor = 9, Curve = 1, Level = 9 }, new { Actor = 1, Curve = 2, Level = 8 } },
                PartyHpAndMaxHp = 60000, PartyKiAndMaxKi = 65, PartyBp = 100,
                Cards = new[] { new { Index = 0, Attack = 1, Defense = 8, Style = 0 }, new { Index = 1, Attack = 1, Defense = 8, Style = 0 } },
                OriginalEnemy = originalEnemy, NappaHpAndMaxHp = 60000, NappaKiAndMaxKi = 65,
                NappaBp = 100, NappaAttack = 8, NappaDefense = 8, NappaStyle = 5,
                EnemyIdentityReplaced = false, SourceRoutePlayed = false
            };
        }
        Check(game.State is { Map: 5, Phase: PcPhase.Battle, Flying: false, Dialogue: null } &&
            game.State.Battle is { Encounter: 20, Presentation: null, Enemies.Count: 1 } battle &&
            battle.EventCursor == battle.Events.Count && battle.Enemies[0].Id == 14,
            "Actual Nappa14 encounter20 ground planning boundary.");
        Check(game.PlanningPlayers.Count >= 2, "Two actual public order-eligible party records are required.");
        var players = game.PlanningPlayers.Take(2).ToArray();
        var orders = players.Select((player, card) => new PcOrder(player, card, 0, 0)).ToArray();
        foreach (var order in orders)
            Check(game.AvailableSkills(order.Player, order.Card).Contains(0) &&
                game.BattleOrderTargets(order.Player, order.Card, 0).Contains(0),
                "Each chosen physical order is publicly available.");
        var before = game.Save();
        Check(PcSession.Restore(content, before).Save() == before, "Canonical grouped explosion predecessor.");
        Directory.CreateDirectory(destination);
        var beforePath = Path.Combine(destination, "nappa-grouped.before.pcsave.json");
        File.WriteAllText(beforePath, before, new UTF8Encoding(false));
        var plain = PcSession.Restore(content, before);
        var copy = PcSession.Restore(content, before);
        plain.CommitRound(orders);
        var contacts = game.CommitRoundWithGroupedExplosionTrace(orders);
        var copiedContacts = copy.CommitRoundWithGroupedExplosionTrace(orders);
        var after = game.Save();
        Check(plain.Save() == after && copy.Save() == after && contacts.SequenceEqual(copiedContacts),
            "Plain, observed and restored public rounds have identical complete gameplay and immutable contacts.");
        Check(PcSession.Restore(content, after).Save() == after, "Canonical grouped explosion successor.");
        futures++;
        var afterPath = Path.Combine(destination, "nappa-grouped.after.pcsave.json");
        File.WriteAllText(afterPath, after, new UTF8Encoding(false));
        var actualBattle = game.State.Battle!;
        var diagnostic = Path.Combine(destination, "actual-contact-diagnostic.json");
        File.WriteAllText(diagnostic, JsonSerializer.Serialize(new { Orders = orders, Contacts = contacts, actualBattle.Events, game.State.Party, actualBattle.Enemies }, new JsonSerializerOptions { WriteIndented = true }));
        if (contacts.Count < 2)
            return new { Passed = false, Reason = "Public round did not produce two actual grouped Nappa28 contacts.", Checks = checks, SavedFutures = futures, Diagnostic = diagnostic, Before = beforePath, After = afterPath, DeclaredAssistance = assistance };
        Check(contacts.Select(c => c.HeaderEventIndex).Distinct().Count() == 1 &&
            contacts.Select(c => c.GroupOrdinal).SequenceEqual(Enumerable.Range(0, contacts.Count)) &&
            contacts.Select(c => c.PlayerIndex).SequenceEqual(contacts.Select(c => c.PlayerIndex).Order()) &&
            contacts.All(c => c.Action == 28 && c.EnemyIndex == 0 && c.GroupCount >= contacts.Count),
            "One actual group visits its physical party recipients in order.");
        var firstActor = JsonSerializer.Deserialize<BattleRecord>(contacts[0].ActorBeforeJson)!;
        var lastActor = JsonSerializer.Deserialize<BattleRecord>(contacts[^1].ActorBeforeJson)!;
        var cost = content.Data.Actions.Single(a => a.Id == 28).KiCost;
        Check(firstActor.CardId == 14 && lastActor.CurrentKi == firstActor.CurrentKi &&
            actualBattle.Enemies[0].Ki == firstActor.CurrentKi - cost,
            "Actual contacts preserve the caster Ki until one source debit after the group.");
        Check(!actualBattle.Events.Any(e => e.EnemyActor && e.Actor == 0 &&
            e.Action == 28 && e.Kind is PcBattleEventKind.FollowUp or PcBattleEventKind.Pursuit),
            "The grouped cast has no ordinary continuation.");
        var art = content.Data.BattleArtwork!;
        var terrain = content.Data.Map(game.State.Map).TerrainAt(game.State.X, game.State.Y);
        var arena = game.ScriptedBattleBackground ?? art.BackgroundIndex(game.State.Map, terrain);
        var rows = contacts.Select(contact =>
        {
            var party = JsonSerializer.Deserialize<BattleRecord[]>(contact.PartyBeforeJson)!;
            var enemies = JsonSerializer.Deserialize<BattleRecord[]>(contact.EnemiesBeforeJson)!;
            return new
            {
                ActualTrace = contact,
                ActualLocalResult = new { Hits = contact.RawHits, Rank = contact.RawRank, Damage24 = contact.RawDamage, Modifier = contact.EffectiveModifier, contact.NativeModifier, contact.Latch, contact.Staged },
                SelectedActorRecord = enemies[contact.EnemyIndex], SelectedTargetRecord = party[contact.PlayerIndex],
                NormalizedContext = new
                {
                    Party = party.Select((record, index) => new { Index = index, Record = record }),
                    Enemies = enemies.Select((record, index) => new { Index = index, Formation = actualBattle.Enemies[index].FormationSlot, Record = record }),
                    SelectedPlayerIndex = contact.PlayerIndex, SelectedEnemyIndex = contact.EnemyIndex,
                    Actor = 14, Action = 28, Recipient = party[contact.PlayerIndex].CardId,
                    contact.Map, contact.Flags, contact.Air, Encounter = 20, Terrain = terrain, BackgroundIndex = arena,
                    contact.GroupOrdinal, contact.GroupCount, contact.SourceClock4F, contact.SourceClock51, contact.SourcePreviousKaioken,
                    contact.RawHits, contact.RawRank, contact.RawDamage, contact.EffectiveModifier,
                    contact.Latch, contact.Staged, EnemyCast = true, SourceSide14C2 = 1,
                    SourceFlow14C7 = contact.GroupOrdinal == 0 ? 0x44 : 0x54
                },
                EnemyCast = true, SourceSide14C2 = 1, SourceGroupSideB6 = 4,
                SourceFlow14C7 = contact.GroupOrdinal == 0 ? 0x44 : 0x54,
                SourceFlow14C7Qualification = "Source-derived grouped setup: 05:865D OR40 for nonzero action28, selection-message OR04, next-target OR10. Not a retained native register."
            };
        }).ToArray();
        var packet = new
        {
            Format = "lotss-native-grouped-explosion-context-1", ContentIdentity = content.Identity,
            InputCheckpoint = retainedNappaCheckpoint is null ? null : Path.GetFullPath(retainedNappaCheckpoint),
            InputCheckpointSha256 = input is null ? null : Hash(input),
            NativeCheckpoint = beforePath, NativeCheckpointSha256 = TextHash(before),
            AfterCheckpoint = afterPath, AfterCheckpointSha256 = TextHash(after),
            Actor = 14, Action = 28, Effect = 59, EnemyCast = true,
            GroupedContacts = rows, ActualEvents = actualBattle.Events, Orders = orders,
            ActualCasterKiBefore = firstActor.CurrentKi, ActualCasterKiAfter = actualBattle.Enemies[0].Ki, KiCost = cost,
            DeclaredAssistance = assistance, AssistedNativeComponent = game.State.TestAssisted,
            EarnedCampaignCheckpoint = false, OriginalCpuExecuted = false, FiniteKiTrainingSessionUsed = false
        };
        var packetPath = Path.Combine(destination, "nappa-grouped.source-records.json");
        File.WriteAllText(packetPath, JsonSerializer.Serialize(packet, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
        if (input is not null) Check(Hash(File.ReadAllBytes(retainedNappaCheckpoint!)) == Hash(input), "Retained input remains unchanged.");
        return new { Passed = true, Checks = checks, SavedFutures = futures, PublicRounds = 1, ActualContacts = contacts.Count,
            Packet = packetPath, PacketSha256 = Hash(File.ReadAllBytes(packetPath)), Before = beforePath, After = afterPath,
            AssistedNativeComponent = game.State.TestAssisted, EarnedCampaignCheckpoint = false };
    }
}
