using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeRuntime;

internal static class PcSyougekihaAlternateFixtureChecks
{
    internal static object Run(PcContent content, string retainedCheckpoint, int actorIdentity, string destination)
    {
        const string vegetaCheckpointSha = "8EB8E0DAC28996EB4180273A4C2C87F6A234488B1A37E6C1043AB5A78DBBE3C5";
        const string superSaiyanCheckpointSha = "B5C19B1CBEE3F7625ADBBEC88EA0896948FC2F0C59930572729BAA35F71D8BA9";
        var expectedSha = actorIdentity switch
        {
            80 => vegetaCheckpointSha,
            59 => superSaiyanCheckpointSha,
            _ => throw new ArgumentOutOfRangeException(nameof(actorIdentity))
        };
        if (Directory.Exists(destination)) throw new IOException("Choose a fresh alternate Syougekiha fixture folder.");
        var retainedBytes = File.ReadAllBytes(retainedCheckpoint);
        if (Hash(retainedBytes) != expectedSha) throw new InvalidDataException("Expected the exact retained final-battle planning input.");
        Directory.CreateDirectory(destination);
        var checks = 0;
        var futures = 0;
        void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidOperationException(message);
        }
        void Canonical(PcSession session)
        {
            var save = session.Save();
            Check(PcSession.Restore(content, save).Save() == save, "Canonical alternate Syougekiha save.");
        }
        void Step(PcSession session, Action<PcSession> action)
        {
            var save = session.Save();
            var loaded = PcSession.Restore(content, save);
            Check(loaded.Save() == save, "Exact alternate public predecessor.");
            action(session);
            action(loaded);
            Check(session.Save() == loaded.Save(), "Exact alternate public saved future.");
            Canonical(session);
            futures++;
        }
        string Write(string name, string value)
        {
            var path = Path.GetFullPath(Path.Combine(destination, name));
            File.WriteAllText(path, value);
            return path;
        }
        var jsonOptions = new JsonSerializerOptions { WriteIndented = true };
        var game = PcSession.Restore(content, System.Text.Encoding.UTF8.GetString(retainedBytes));
        Check(game.State is { Map: 24, Phase: PcPhase.Battle, Flying: false, RoomDoor: null, Dialogue: null } &&
              game.State.Story?.FinalFrieza is { Phase: PcFinalFriezaPhase.Battle } &&
              game.State.Battle is { Encounter: 86, Presentation: null } battle && battle.EventCursor == battle.Events.Count,
            "A retained real final-Frieza planning boundary supplies the alternate cast.");
        Canonical(game);
        var player = game.PlanningPlayers.Single(index => game.State.Party[index].Id == actorIdentity);
        var original = game.Save();
        var originalPath = Write("before-public-input.pcsave.json", original);
        var initialTicks = game.State.Ticks;
        var initialClock51 = game.FrameCounter;
        var initialActor = game.State.Party[player];
        var originalKi = initialActor.Ki;
        Check(originalKi >= 2 && game.State.Battle!.Enemies is [{ Id: 56, Hp: > 0 }], "Real Ki and a living final Frieza permit a public raw1 cast.");

        if (actorIdentity == 80)
        {
            Check(player == 2 && initialActor is { Hp: 625, Ki: 149 } &&
                  game.State.Ticks == 22746 && game.FrameCounter == 750,
                "Vegeta retains the original mode2 card-transfer clock and resources.");
        }
        else
        {
            Check(player == 0 && initialActor is { Id: 59, Hp: 770, Ki: 189, Bp: 4999999, Status: 0 } &&
                  game.State.Story!.FinalFrieza!.Transformed && game.State.Ticks == 22746 && game.FrameCounter == 750,
                "The retained transformation component supplies a ready Super Saiyan with original resources.");
        }
        var inventory = game.State.Inventory.ToArray();
        var hand = game.State.Hand.ToArray();
        var itemSlot = Array.FindIndex(inventory, item => item.Id == 12);
        Check(itemSlot >= 0 && game.ItemTargetsHand(itemSlot), "The retained inventory actually holds the Ki-style item.");
        var card = game.HandItemTargets(itemSlot).OrderByDescending(index => hand[index].Defense)
            .ThenByDescending(index => hand[index].Attack).ThenBy(index => index).First();
        Check(actorIdentity == 80
                ? card == 1 && hand[card] is { Attack: 6, Defense: 4, Style: 6 }
                : card == 2 && hand[card] is { Attack: 3, Defense: 7, Style: 6 },
            "Keep the original highest-defense card and its actual attack value.");
        Step(game, session => Check(session.UseHandItem(itemSlot, card) == 12,
            "Publicly consume the actually held Ki-style hand item."));
        Check(game.State.Inventory.SequenceEqual(inventory.Where((_, index) => index != itemSlot)) &&
              game.State.Hand.SequenceEqual(hand.Select((value, index) => index == card ? value with { Style = 5 } : value)),
            "The public item removes one held entry and changes only the selected card style.");
        var changed = JsonNode.Parse(game.Save())!.AsObject();
        var prior = JsonNode.Parse(original)!.AsObject();
        changed.Remove("Hand");
        changed.Remove("Inventory");
        prior.Remove("Hand");
        prior.Remove("Inventory");
        Check(changed.ToJsonString() == prior.ToJsonString(),
            "The public hand item preserves fighters, story, random state and both clocks.");
        var publicHandItem = new
        {
            Item = 12, OriginalSlot = itemSlot, TargetCard = card, OriginalCard = hand[card],
            SelectedCard = game.State.Hand[card], PreItemCheckpoint = originalPath,
            PreItemCheckpointSha256 = Hash(File.ReadAllBytes(originalPath))
        };
        Check(game.State.Ticks == initialTicks && game.FrameCounter == initialClock51, "No clock is reset or advanced to steer the alternate cast.");
        var resolved = game.Data.ResolveAction(actorIdentity, 1, game.State.Hand[card].Attack);
        Check(resolved is { ActionId: 1, KiCost: 2 } && game.AvailableSkills(player, card).Contains(1) &&
              game.BattleOrderTargets(player, card, 1).Contains(0) && !game.BattleOrderTargets(player, card, 1).Contains(PcSession.AllBattleTargets),
            "The actual body exposes affordable chosen-only slot1/raw1 through its normal public menu.");
        var before = game.Save();
        var beforePath = Write("before-cast.pcsave.json", before);
        var handBefore = game.State.Hand.ToArray();
        var economyBefore = JsonSerializer.Serialize(new { game.State.Inventory, game.State.Zeni, game.State.StoredParty });
        var previousKaioken = game.State.Party.Any(fighter => fighter.Kaioken is { PreviousActive: true });
        var plain = PcSession.Restore(content, before);
        var restored = PcSession.Restore(content, before);
        PcOrder[] orders = [new(player, card, 1, 0)];
        plain.CommitRound(orders);
        var contacts = game.CommitRoundWithKiTrace(orders);
        var replay = restored.CommitRoundWithKiTrace(orders);
        var after = game.Save();
        var afterPath = Write("after-cast.pcsave.json", after);
        Write("actual-contact-diagnostic.json", JsonSerializer.Serialize(new
        {
            ActorIdentity = actorIdentity, PlayerIndex = player, Card = card, Resolved = resolved, Contacts = contacts,
            Replay = replay, OriginalKi = originalKi, AfterParty = game.State.Party, Battle = game.State.Battle,
            PlainEqualsTraced = plain.Save() == after, RestoredEqualsTraced = restored.Save() == after,
            SourceClock4F = unchecked((ushort)game.State.Ticks), SourceClock51 = game.FrameCounter
        }, jsonOptions));
        Check(plain.Save() == after && restored.Save() == after && contacts.SequenceEqual(replay),
            "Plain, traced and restored public rounds preserve all exact outcomes, resources, events and RNG.");
        Canonical(game);
        futures++;
        var primaries = contacts.Where(contact => contact.Actor == player && contact.CasterIdentity == actorIdentity && contact.Action == 1).ToArray();
        Check(primaries.Length > 0, "The public alternate order produces at least one true primary raw1 contact; retain the actual diagnostic if blocked.");
        var contact = primaries[0];
        var battleAfter = game.State.Battle!;
        var observed = battleAfter.Events[contact.EventIndex];
        Check(contact is { Target: 0, TargetIdentity: 56, EnemyFormation: 0, Map: 24, Air: false, FlowFlags: 0 } &&
              observed is { EnemyActor: false, Target: 0, Action: 1, Kind: PcBattleEventKind.Damage } && observed.Actor == player &&
              contact.Modifier == (contact.RawHits == 0 ? 1 : 0) && contact.Damage == observed.Damage &&
              contact.Missed == observed.Missed && contact.Ko == observed.Ko,
            "The selected source case is the first actual alternate-body primary, retaining its exact result.");
        var actualKiSpent = originalKi - game.State.Party[player].Ki;
        Check(actualKiSpent == 2 * primaries.Length && game.State.Hand.Take(handBefore.Length - 1).SequenceEqual(handBefore.Where((_, index) => index != card)) &&
              economyBefore == JsonSerializer.Serialize(new { game.State.Inventory, game.State.Zeni, game.State.StoredParty }),
            "Every actual raw1 execution spends its original two Ki while the round consumes one public card and preserves held resources.");
        Check(game.State.Ticks == initialTicks && game.FrameCounter == initialClock51,
            "Actual forced/second contacts retain the same original unreset clocks.");
        var players = JsonSerializer.Deserialize<BattleRecord[]>(contact.PlayerRecordsJson!)!;
        var enemies = JsonSerializer.Deserialize<BattleRecord[]>(contact.EnemyRecordsJson!)!;
        var actor = players[player];
        var target = enemies[contact.Target];
        Check(actor.CardId == actorIdentity && target.CardId == 56 && actor.ActionId == 1 &&
              actor.CardAttack == handBefore[card].Attack && actor.CardDefense == handBefore[card].Defense && actor.Mode == 5 &&
              actor.ActionMetadata == resolved.Metadata && actor.ActionScale == resolved.Scale,
            "Source rows are actual per-event working records rather than inferred post-round status or card values.");
        var profile = new { Hits = contact.RawHits, contact.Rank, contact.Modifier, contact.RawDamage, contact.Latch, contact.Staged };
        var profilesPath = Write("actual-profiles.json", JsonSerializer.Serialize(new[] { profile }, jsonOptions));
        var art = content.Data.BattleArtwork!;
        var terrain = game.Data.Map(game.State.Map).TerrainAt(game.State.X, game.State.Y);
        var background = game.ScriptedBattleBackground ?? art.BackgroundIndex(game.State.Map, terrain);
        var sourceClock4F = unchecked((ushort)game.State.Ticks);
        var sourceClock51 = game.FrameCounter;
        var normalized = new
        {
            Party = players.Select((record, index) => new { Index = index, Record = record }),
            Enemies = enemies.Select((record, index) => new { Index = index, Formation = battleAfter.Enemies[index].FormationSlot, Record = record }),
            PlayerIndex = player, SelectedEnemyIndex = contact.Target, Map = game.State.Map, Flags = art.MapFlags[game.State.Map],
            Air = game.State.Flying, Encounter = battleAfter.Encounter, Terrain = terrain, BackgroundIndex = background,
            SelectionFinish = true, SourceFlow14C7 = contact.FlowFlags, SourceClock4F = (int)sourceClock4F,
            SourceClock51 = (int)sourceClock51, SourcePreviousKaioken = previousKaioken, contact.RawDamage, contact.Latch, contact.Staged
        };
        var packet = new
        {
            Format = "lotss-native-selected-syougekiha-context-1", ContentIdentity = content.Identity,
            RetainedCheckpoint = Path.GetFullPath(retainedCheckpoint), RetainedCheckpointSha256 = expectedSha,
            NativeCheckpoint = beforePath, NativeCheckpointSha256 = Hash(File.ReadAllBytes(beforePath)),
            AfterCheckpoint = afterPath, AfterCheckpointSha256 = Hash(File.ReadAllBytes(afterPath)),
            Map = game.State.Map, MapFlags = art.MapFlags[game.State.Map], game.State.X, game.State.Y, Terrain = terrain,
            BackgroundIndex = background, ScriptedBattleBackground = game.ScriptedBattleBackground,
            VenueSha256 = Hash(content.Pixels(art.Backgrounds[background])), Encounter = battleAfter.Encounter, Air = game.State.Flying,
            Actor = actorIdentity, Action = 1, Effect = 0x20, Skill = 1, Card = card, Target = contact.Target, PlayerIndex = player,
            SelectedEnemyIndex = contact.Target, SelectedEnemyIdentity = target.CardId, Resolved = resolved, Hand = handBefore,
            Players = players, Enemies = enemies, SelectedActorRecord = actor, SelectedTargetRecord = target,
            SelectedActorFamily = art.Poses!.Families[actorIdentity], SelectedTargetFamily = art.Poses.Families[target.CardId],
            SelectedActorAttributes = art.LargeActors[actorIdentity], SelectedTargetAttributes = art.LargeActors[target.CardId],
            SourceSelectionFinish = true, SourceClock4F = (int)sourceClock4F, SourceClock51 = (int)sourceClock51,
            SourcePreviousKaioken = previousKaioken, SourceFlow14C7 = contact.FlowFlags, NormalizedContext = normalized,
            SourceClockQualification = "Elapsed Ticks is004F; resettable FrameCounter is0051. Both original counters are retained without new ticks.",
            Formations = battleAfter.Enemies.Select(enemy => enemy.FormationSlot), ActualEvents = battleAfter.Events,
            ActualEventIndex = contact.EventIndex, ActualTrace = contact, ActualTraces = contacts, ActualLocalResult = profile,
            PrimaryRaw1Contacts = primaries.Length, ActualRoundKiSpent = actualKiSpent, PublicHandItem = publicHandItem,
            Profiles = profilesPath, ProfilesSha256 = Hash(File.ReadAllBytes(profilesPath)), RetainedAssistedComponent = true,
            Provenance = actorIdentity == 80 ? "Unedited retained native final-battle component with one actually held public hand item." :
                "Retained assisted transformation component from PcFinalFriezaChecks. Its original setup includes Vegeta knockout and the transformation mask. This fixture adds only the public use of one actually held Ki-style item.",
            DeclaredNewAssistance = "None. Preserve all original fighters, stock, cards apart from an explicitly used held item, random state, clock values and actual forced turns.",
            DirectStateEdited = false, InventoryInjected = false, StatsEdited = false, RandomStateEdited = false,
            ExtraClockTicks = 0, PostRoundRetainedGlobalUsed = false, SourceFidelityQualified = false,
            OriginalCpuExecuted = false, CampaignComplete = false
        };
        var packetPath = Write("syougekiha.source-records.json", JsonSerializer.Serialize(packet, jsonOptions));
        Check(Hash(File.ReadAllBytes(retainedCheckpoint)) == expectedSha, "The original retained input remains byte-identical and read-only.");
        var report = new { Passed = true, Checks = checks, SavedFutures = futures, Actor = actorIdentity,
            PublicOrders = 1, PrimaryRaw1Contacts = primaries.Length, ActualRoundKiSpent = actualKiSpent,
            ActualContact = contact, ActualContacts = contacts, SourceClock4F = sourceClock4F, SourceClock51 = sourceClock51,
            Packet = packetPath, PacketSha256 = Hash(File.ReadAllBytes(packetPath)), Profiles = profilesPath,
            ProfilesSha256 = Hash(File.ReadAllBytes(profilesPath)), OriginalInputSha256 = expectedSha,
            DirectStateEdited = false, ExtraClockTicks = 0, RetainedAssistedComponent = true,
            SourceFidelityQualified = false, OriginalCpuExecuted = false, CampaignComplete = false };
        Write("report.json", JsonSerializer.Serialize(report, jsonOptions));
        return report;
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
}
