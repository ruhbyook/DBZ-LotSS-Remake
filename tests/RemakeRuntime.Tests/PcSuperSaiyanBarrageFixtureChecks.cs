using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeRuntime;

// Capture a public SS Goku barrage from the retained assisted transformation
// component. This adds one held Porunga wish and one ordinary battle order.
internal static class PcSuperSaiyanBarrageFixtureChecks
{
    internal static object Run(PcContent content, string retainedCheckpoint, string destination)
        => RunCore(content, retainedCheckpoint, destination, charged: false);

    internal static object RunCharged(PcContent content, string retainedCheckpoint, string destination)
        => RunCore(content, retainedCheckpoint, destination, charged: true);

    private static object RunCore(PcContent content, string retainedCheckpoint, string destination, bool charged)
    {
        const string expectedInputSha = "C063D17D086BB720F6401C6139FA046810B17A1AE9A0BFB3D4766298C137BB8B";
        var inputBytes = File.ReadAllBytes(retainedCheckpoint);
        if (Hash(inputBytes) != expectedInputSha || Directory.Exists(destination))
            throw new IOException("Provide the exact14524 ready SS Goku save and a fresh output folder.");
        Directory.CreateDirectory(destination);
        var checks = 0;
        var futures = 0;
        var options = new JsonSerializerOptions { WriteIndented = true };
        void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidOperationException(message);
        }
        void Canonical(PcSession session)
        {
            var save = session.Save();
            Check(PcSession.Restore(content, save).Save() == save, "Canonical SS Goku barrage save.");
        }
        void Step(PcSession session, Action<PcSession> action)
        {
            var before = session.Save();
            var restored = PcSession.Restore(content, before);
            action(session);
            action(restored);
            Check(session.Save() == restored.Save(), "Exact saved future for the public SS Goku barrage action.");
            Canonical(session);
            futures++;
        }
        string Write(string name, string value)
        {
            var path = Path.GetFullPath(Path.Combine(destination, name));
            File.WriteAllText(path, value);
            return path;
        }
        var game = PcSession.Restore(content, System.Text.Encoding.UTF8.GetString(inputBytes));
        Check(game.State is { Map: 24, Phase: PcPhase.Battle, Flying: false, Dialogue: null, RoomDoor: null } &&
              game.State.Story?.FinalFrieza is { Phase: PcFinalFriezaPhase.Battle, Transformed: true } &&
              game.State.Battle is { Encounter: 86, Presentation: null } initialBattle &&
              initialBattle.EventCursor == initialBattle.Events.Count && game.PlanningPlayers.Contains(0) &&
              game.State.Party[0] is { Id: 59, Hp: 770, Ki: 189, Bp: 4999999, Status: 0 },
            "The exact retained final-Frieza planning boundary supplies ready SS Goku and original resources.");
        Canonical(game);
        var beforeItem = game.Save();
        var beforeItemPath = Write("before-porunga.pcsave.json", beforeItem);
        var ticks = game.State.Ticks;
        var clock51 = game.FrameCounter;
        var inventory = game.State.Inventory.ToArray();
        var porungaSlot = Array.FindIndex(inventory, item => item.Id == 15);
        Check(porungaSlot >= 0 && game.CanUsePorungaWish(porungaSlot, PcPorungaWish.Hand),
            "The retained inventory actually holds an unused Porunga hand wish.");
        Step(game, session => session.UsePorunga(porungaSlot, PcPorungaWish.Hand));
        Check(game.State.Hand.All(card => card is { Attack: 8, Defense: 8, Style: 5 }) &&
              game.State.Inventory.Count == inventory.Length &&
              game.State.Inventory[porungaSlot] is { Id: 15, Porunga: { Charge: 100, UsedWishes: 128 } } &&
              game.State.Inventory.Where((_, index) => index != porungaSlot)
                  .SequenceEqual(inventory.Where((_, index) => index != porungaSlot)),
            "The public wish changes the hand and spends exactly one wish on the existing stock entry.");
        var beforeDomain = JsonNode.Parse(beforeItem)!.AsObject();
        var afterDomain = JsonNode.Parse(game.Save())!.AsObject();
        foreach (var field in new[] { "Hand", "Inventory" })
        {
            beforeDomain.Remove(field);
            afterDomain.Remove(field);
        }
        Check(JsonNode.DeepEquals(beforeDomain, afterDomain),
            "The public wish preserves fighters, story, RNG, economy and both clocks.");
        JsonElement? publicPowerCard = null;
        if (charged)
        {
            var beforeCharge = game.Save();
            var beforeChargePath = Write("before-power-card.pcsave.json", beforeCharge);
            var chargeStock = game.State.Inventory.ToArray();
            var chargeSlot = Array.FindIndex(chargeStock, item => item.Id == 6);
            var fighter = game.State.Party[0];
            var beforePower = fighter.Bp;
            var beforeBackup = fighter.BattlePowerBackup;
            Check(chargeSlot >= 0 && fighter.PowerCard is null && game.BattleItemTargets(chargeSlot).Contains(0),
                "The retained inventory actually holds an unused Kami card that publicly targets SS Goku.");
            Step(game, session => session.UseBattleItem(chargeSlot, 0));
            var expectedPower = (beforePower + (beforePower >> 1)) & 0xFFFFFF;
            Check(game.State.Inventory.SequenceEqual(chargeStock.Where((_, index) => index != chargeSlot)) &&
                  game.State.Party[0].PowerCard == 6 && game.State.Party[0].Bp == expectedPower &&
                  game.State.Party[0].BattlePowerBackup == beforeBackup,
                "Exactly the held Kami card is consumed and its public BP increase and charge marker are retained.");
            var oldDomain = JsonNode.Parse(beforeCharge)!.AsObject();
            var newDomain = JsonNode.Parse(game.Save())!.AsObject();
            foreach (var domain in new[] { oldDomain, newDomain })
            {
                domain.Remove("Inventory");
                var caster = domain["Party"]![0]!.AsObject();
                caster.Remove("Bp");
                caster.Remove("PowerCard");
            }
            Check(JsonNode.DeepEquals(oldDomain, newDomain) && game.State.Ticks == ticks && game.FrameCounter == clock51,
                "The public charge changes only held stock, caster BP and its marker, preserving RNG, HP, Ki and clocks.");
            publicPowerCard = JsonSerializer.SerializeToElement(new
            {
                Item = 6, OriginalSlot = chargeSlot, Target = 0, BeforeBp = beforePower,
                AfterBp = game.State.Party[0].Bp, BeforePowerCard = (byte?)null, AfterPowerCard = game.State.Party[0].PowerCard,
                BattlePowerBackup = beforeBackup, BeforeCheckpoint = beforeChargePath,
                BeforeCheckpointSha256 = Hash(File.ReadAllBytes(beforeChargePath)), PublicBattlePowerChanged = true,
                DirectStatsEdited = false
            });
        }
        var resolved = content.Data.ResolveAction(59, 2, game.State.Hand[0].Attack);
        Check(resolved is { ActionId: 3, KiCost: 4 } && game.AvailableSkills(0, 0).Contains(2) &&
              game.BattleOrderTargets(0, 0, 2).Contains(0) &&
              !game.BattleOrderTargets(0, 0, 2).Contains(PcSession.AllBattleTargets),
            "SS Goku's slot2 selector38 and the public eight-star Ki card expose chosen-only raw3.");
        var before = game.Save();
        var beforePath = Write("before-cast.pcsave.json", before);
        var hand = game.State.Hand.ToArray();
        var ki = game.State.Party[0].Ki;
        var economy = JsonSerializer.Serialize(new { game.State.Inventory, game.State.Zeni, game.State.StoredParty });
        var previousKaioken = game.State.Party.Any(fighter => fighter.Kaioken is { PreviousActive: true });
        var plain = PcSession.Restore(content, before);
        var restoredCast = PcSession.Restore(content, before);
        PcOrder[] orders = [new(0, 0, 2, 0)];
        plain.CommitRound(orders);
        var contacts = game.CommitRoundWithKiTrace(orders);
        var replay = restoredCast.CommitRoundWithKiTrace(orders);
        var after = game.Save();
        var afterPath = Write("after-cast.pcsave.json", after);
        Write("actual-contact-diagnostic.json", JsonSerializer.Serialize(new
        {
            Contacts = contacts, Replay = replay, Battle = game.State.Battle, Party = game.State.Party,
            PlainEqualsTraced = plain.Save() == after, RestoredEqualsTraced = restoredCast.Save() == after
        }, options));
        Check(plain.Save() == after && restoredCast.Save() == after && contacts.SequenceEqual(replay),
            "Plain, traced and restored public orders have identical full outcomes, resources, RNG and observations.");
        Canonical(game);
        futures++;
        var primary = contacts.Where(contact => contact.Actor == 0 && contact.CasterIdentity == 59 && contact.Action == 3).ToArray();
        Check(primary.Length > 0, "The public order reaches a real SS Goku raw3 contact; retain diagnostics if blocked.");
        var contact = primary[0];
        var battle = game.State.Battle!;
        var observed = battle.Events[contact.EventIndex];
        Check(contact is { Actor: 0, Target: 0, CasterIdentity: 59, TargetIdentity: 56, EnemyFormation: 0,
                  Map: 24, Flags: 1, Air: false, Action: 3, FlowFlags: 2, CasterFavorite: 6 } &&
              observed is { Actor: 0, Target: 0, EnemyActor: false, Action: 3, Kind: PcBattleEventKind.Damage } &&
              observed.Damage == contact.Damage && observed.Ko == contact.Ko && contact.Missed == (contact.RawHits == 0),
            "The observation belongs to the actual chosen SS Goku barrage and its precise damage event.");
        Check(game.State.Party[0].Ki == ki - 4 * primary.Length &&
              economy == JsonSerializer.Serialize(new { game.State.Inventory, game.State.Zeni, game.State.StoredParty }),
            "Only actual raw3 contacts spend Ki; battle stock, money and stored fighters remain unchanged.");
        var players = JsonSerializer.Deserialize<BattleRecord[]>(contact.PlayerRecordsJson!)!;
        var enemies = JsonSerializer.Deserialize<BattleRecord[]>(contact.EnemyRecordsJson!)!;
        var actor = players[contact.Actor];
        var target = enemies[contact.Target];
        var art = content.Data.BattleArtwork!;
        var playerPulse = PcActorPalettePulse.Kind(actor.SlotFlags, art.LargeActors[actor.CardId], previousKaioken);
        var enemyPulse = PcActorPalettePulse.Kind(target.SlotFlags, art.LargeActors[target.CardId], previousKaioken);
        Check(actor.CardId == 59 && actor.ActionId == 3 && actor.CurrentKi == ki && actor.FavoriteCardStyle == 6 &&
              actor.CardAttack == 8 && actor.CardDefense == 8 && actor.Mode == 5 &&
              actor.ActionMetadata == resolved.Metadata && actor.ActionScale == resolved.Scale &&
              playerPulse == (charged ? 3 : 0) && enemyPulse == 0 && (!charged || !previousKaioken),
            "Actual precontact rows retain the chosen card, pre-debit Ki, favorite6 and the public item's source palette kind.");
        var owner = battle.SkillVisuals?.GetValueOrDefault(contact.EventIndex);
        while (battle.EventCursor < contact.EventIndex) Step(game, session => session.AdvanceEvent());
        Step(game, session => session.BeginBattlePresentation());
        var movie = game.State.Battle!.Presentation!;
        if (owner is null)
            Check(movie.SkillClip is null && movie.MotionClip is null && movie.Frames == 42,
                "The current unowned favorite6 barrage uses its real finite fallback.");
        var presentationPath = Write("presentation-start.pcsave.json", game.Save());
        Check(game.State.Ticks == ticks && game.FrameCounter == clock51,
            "Public item, cast and event selection introduce no clock ticks or source-clock reset.");
        var terrain = content.Data.Map(game.State.Map).TerrainAt(game.State.X, game.State.Y);
        var background = game.ScriptedBattleBackground ?? art.BackgroundIndex(game.State.Map, terrain);
        Check(terrain == 0 && background == 0, "The retained cast keeps its actual ground venue.");
        var profile = new { Hits = contact.RawHits, contact.Rank, contact.Modifier, contact.RawDamage, contact.Latch, contact.Staged };
        var profilesPath = Write("actual-profiles.json", JsonSerializer.Serialize(new[] { profile }, options));
        var sourceClock4F = (int)unchecked((ushort)game.State.Ticks);
        var sourceClock51 = (int)game.FrameCounter;
        var normalized = new
        {
            Party = players.Select((record, index) => new { Index = index, Record = record }),
            Enemies = enemies.Select((record, index) => new { Index = index, Formation = battle.Enemies[index].FormationSlot, Record = record }),
            PlayerIndex = contact.Actor, SelectedEnemyIndex = contact.Target, Map = game.State.Map, Flags = art.MapFlags[game.State.Map],
            Air = false, Encounter = battle.Encounter, Terrain = terrain, BackgroundIndex = background, SelectionFinish = true,
            SourceFlow14C7 = contact.FlowFlags, SourceClock4F = sourceClock4F, SourceClock51 = sourceClock51,
            FrameCounter = sourceClock4F, SourcePreviousKaioken = previousKaioken,
            contact.RawDamage, contact.Latch, contact.Staged
        };
        var packet = JsonSerializer.SerializeToElement(new
        {
            Format = "lotss-native-selected-barrage-context-1", ContentIdentity = content.Identity,
            RetainedCheckpoint = Path.GetFullPath(retainedCheckpoint), RetainedCheckpointSha256 = expectedInputSha,
            NativeCheckpoint = beforePath, NativeCheckpointSha256 = Hash(File.ReadAllBytes(beforePath)),
            AfterCheckpoint = afterPath, AfterCheckpointSha256 = Hash(File.ReadAllBytes(afterPath)),
            PresentationCheckpoint = presentationPath, PresentationCheckpointSha256 = Hash(File.ReadAllBytes(presentationPath)),
            Map = game.State.Map, MapFlags = art.MapFlags[game.State.Map], game.State.X, game.State.Y, Terrain = terrain,
            GroundStandingQualified = true, BackgroundIndex = background, VenueSha256 = Hash(content.Pixels(art.Backgrounds[background])),
            Encounter = battle.Encounter, Air = false, Actor = 59, Action = 3, Effect = 0x22, Skill = 2, Card = 0,
            Target = contact.Target, PlayerIndex = contact.Actor, SelectedEnemyIndex = contact.Target, SelectedEnemyIdentity = target.CardId,
            Resolved = resolved, Hand = hand, Players = players, Enemies = enemies, SelectedActorRecord = actor, SelectedTargetRecord = target,
            SelectedActorFamily = art.Poses!.Families[59], SelectedTargetFamily = art.Poses.Families[target.CardId],
            SelectedActorAttributes = art.LargeActors[59], SelectedTargetAttributes = art.LargeActors[target.CardId],
            SourceSelectionFinish = true, SourceFlow14C7 = contact.FlowFlags,
            SourceClock4F = sourceClock4F, SourceClock51 = sourceClock51, FrameCounter = sourceClock4F,
            SourcePreviousKaioken = previousKaioken, SourcePlayerPalettePulse = playerPulse, SourceEnemyPalettePulse = enemyPulse,
            SourcePulseQualification = "C1C8 kinds derived from the immutable precontact flags/attributes and retained previous-Kaioken state; no source film sampled yet.",
            NormalizedContext = normalized, Formations = battle.Enemies.Select(enemy => enemy.FormationSlot),
            ActualTrace = contact, ActualTraces = contacts, ActualLocalResult = profile, ActualEventIndex = contact.EventIndex,
            ActualEvents = battle.Events, ActualVisual = owner,
            ObservedMovie = new { movie.SkillClip, movie.MotionClip, movie.Frames, movie.PlayerIdentity, movie.EnemyIdentity },
            Profiles = profilesPath, ProfilesSha256 = Hash(File.ReadAllBytes(profilesPath)),
            PublicHandWish = new { Item = 15, OriginalSlot = porungaSlot, Wish = PcPorungaWish.Hand,
                BeforeCheckpoint = beforeItemPath, BeforeCheckpointSha256 = Hash(File.ReadAllBytes(beforeItemPath)) },
            AssistedComponent = true, RetainedAssistedComponent = true,
            Provenance = "Retained assisted SS transformation component and its already-used ChiChi card. New actions use its actually held Porunga hand wish and one public raw3 order.",
            DeclaredNewAssistance = "None. No direct state writes; the public hand wish changes cards and spends its existing wish.",
            DirectStateEdited = false, InventoryInjected = false, StatsEdited = false, RandomStateEdited = false,
            ExtraClockTicks = 0, PostRoundRetainedGlobalUsed = false, SourceFidelityQualified = false,
            OriginalCpuExecuted = false, CampaignComplete = false
        });
        if (charged)
        {
            var fields = packet.EnumerateObject().ToDictionary(property => property.Name, property => property.Value);
            fields.Add("Charged", JsonSerializer.SerializeToElement(true));
            fields.Add("PublicPowerCard", publicPowerCard!.Value);
            fields["Provenance"] = JsonSerializer.SerializeToElement(
                "Retained assisted SS transformation component and its already-used ChiChi card. New actions publicly spend the held Porunga hand wish and held Kami BP card before the raw3 order.");
            fields["DeclaredNewAssistance"] = JsonSerializer.SerializeToElement(
                "None. No direct state writes. Public held items change the hand, spend its wish, increase caster BP and set the charge marker.");
            packet = JsonSerializer.SerializeToElement(fields);
        }
        var packetName = charged ? "ss-goku59-barrage-charged.source-records.json" : "ss-goku59-barrage.source-records.json";
        var packetPath = Write(packetName, JsonSerializer.Serialize(packet, options));
        Check(Hash(File.ReadAllBytes(retainedCheckpoint)) == expectedInputSha, "The retained original remains byte-identical and read-only.");
        var result = JsonSerializer.SerializeToElement(new
        {
            Passed = true, Checks = checks, SavedFutures = futures, PublicOrders = 1, PrimaryRaw3Contacts = primary.Length,
            ActualRoundKiSpent = ki - game.State.Party[0].Ki, MissingNativeOwner = owner is null, ObservedMovieFrames = movie.Frames,
            Packet = packetPath, PacketSha256 = Hash(File.ReadAllBytes(packetPath)), SourceClock4F = sourceClock4F, SourceClock51 = sourceClock51,
            PublicHeldPorungaWish = true, DirectStateEdited = false, RetainedAssistedComponent = true,
            SourceFidelityQualified = false, OriginalCpuExecuted = false, CampaignComplete = false
        });
        if (charged)
        {
            var fields = result.EnumerateObject().ToDictionary(property => property.Name, property => property.Value);
            fields.Add("Charged", JsonSerializer.SerializeToElement(true));
            fields.Add("PublicPowerCard", publicPowerCard!.Value);
            fields.Add("SourcePlayerPalettePulse", JsonSerializer.SerializeToElement(playerPulse));
            fields.Add("SourceEnemyPalettePulse", JsonSerializer.SerializeToElement(enemyPulse));
            result = JsonSerializer.SerializeToElement(fields);
        }
        Write("report.json", JsonSerializer.Serialize(result, options));
        return result;
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
}
