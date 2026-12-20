using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeRuntime;

internal static class PcSyougekihaFixtureChecks
{
    internal static object Run(PcContent content, string retainedBattleCheckpoint, string destination)
    {
        if (Directory.Exists(destination)) throw new IOException("Choose a fresh Syougekiha fixture folder.");
        var inputBytes = File.ReadAllBytes(retainedBattleCheckpoint);
        static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
        const string retainedSha = "8EB8E0DAC28996EB4180273A4C2C87F6A234488B1A37E6C1043AB5A78DBBE3C5";
        if (Hash(inputBytes) != retainedSha)
            throw new InvalidDataException("Expected the retained final-Frieza planning checkpoint.");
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
            Check(PcSession.Restore(content, save).Save() == save, "Syougekiha fixture restores canonically.");
        }

        void Step(PcSession session, Action<PcSession> action)
        {
            var before = session.Save();
            var restored = PcSession.Restore(content, before);
            Check(restored.Save() == before, "Exact public Syougekiha predecessor.");
            action(session);
            action(restored);
            Check(session.Save() == restored.Save(), "Exact public Syougekiha saved future.");
            Canonical(session);
            futures++;
        }

        var game = PcSession.Restore(content, System.Text.Encoding.UTF8.GetString(inputBytes));
        var battle = game.State.Battle;
        Check(game.State is { Map: 24, Phase: PcPhase.Battle, Flying: false, RoomDoor: null, Dialogue: null } &&
            game.State.Story?.FinalFrieza is { Phase: PcFinalFriezaPhase.Battle } &&
            battle is { Encounter: 86, EventCursor: 0, Events.Count: 0, Presentation: null } &&
            game.State.Party[0] is { Id: 57, Curve: 0, Level: 47, Hp: 745, Ki: 44, Bp: 222988 } &&
            battle.Enemies is [{ Id: 56, Hp: 1995 }],
            "Actual retained Goku57 versus final Frieza56 planning owner and original resources.");
        Canonical(game);
        var original = game.Save();
        var originalPath = Path.Combine(destination, "before-held-card.pcsave.json");
        File.WriteAllText(originalPath, original);
        var inventory = game.State.Inventory.ToArray();
        var hand = game.State.Hand.ToArray();
        var itemSlot = Array.FindIndex(inventory, item => item.Id == 12);
        Check(itemSlot >= 0 && game.ItemTargetsHand(itemSlot), "Retained inventory actually holds the Ki-style hand card.");
        var card = game.HandItemTargets(itemSlot)
            .OrderByDescending(index => hand[index].Defense)
            .ThenByDescending(index => hand[index].Attack)
            .ThenBy(index => index)
            .First();
        Check(card == 1 && hand[card] is { Attack: 6, Defense: 4, Style: 6 },
            "Choose the strongest existing defense card, retaining its actual attack and defense.");
        Step(game, session => Check(session.UseHandItem(itemSlot, card) == 12, "Publicly consume the actually held Ki-style card."));
        Check(game.State.Inventory.SequenceEqual(inventory.Where((_, index) => index != itemSlot)) &&
            game.State.Hand.SequenceEqual(hand.Select((value, index) => index == card ? value with { Style = 5 } : value)),
            "One held stock entry is removed and only the chosen hand style changes.");
        string HandItemDomain(string save)
        {
            var root = JsonNode.Parse(save)!.AsObject();
            root.Remove("Hand");
            root.Remove("Inventory");
            return root.ToJsonString();
        }
        Check(HandItemDomain(original) == HandItemDomain(game.Save()),
            "Public hand item changes no fighter, position, story, RNG, clock or other domain state.");
        var resolved = game.Data.ResolveAction(57, 1, game.State.Hand[card].Attack);
        Check(resolved is { ActionId: 1, KiCost: 2 } && game.AvailableSkills(0, card).Contains(1) &&
            game.BattleOrderTargets(0, card, 1).Contains(0) &&
            !game.BattleOrderTargets(0, card, 1).Contains(PcSession.AllBattleTargets),
            "Goku's public slot1 offers chosen-only raw1 Syougekiha for its original two Ki.");

        var before = game.Save();
        var beforePath = Path.Combine(destination, "goku57-syougekiha.before.pcsave.json");
        File.WriteAllText(beforePath, before);
        using var beforeDocument = JsonDocument.Parse(before);
        var previousKaioken = game.State.Party.Any(fighter => fighter.Kaioken is { PreviousActive: true });
        var plain = PcSession.Restore(content, before);
        var restored = PcSession.Restore(content, before);
        Check(plain.Save() == before && restored.Save() == before, "Exact pre-cast native copies.");
        var beforeKi = game.State.Party[0].Ki;
        var beforeHand = game.State.Hand.ToArray();
        var economy = JsonSerializer.Serialize(new { game.State.Inventory, game.State.Zeni, game.State.StoredParty });
        PcOrder[] orders = [new(0, card, 1, 0)];
        plain.CommitRound(orders);
        var contacts = game.CommitRoundWithKiTrace(orders);
        var replay = restored.CommitRoundWithKiTrace(orders);
        var after = game.Save();
        var afterPath = Path.Combine(destination, "goku57-syougekiha.after.pcsave.json");
        File.WriteAllText(afterPath, after);
        var diagnosticPath = Path.Combine(destination, "actual-contact-diagnostic.json");
        File.WriteAllText(diagnosticPath, JsonSerializer.Serialize(new
        {
            Contacts = contacts,
            RestoredContacts = replay,
            game.State.Phase,
            game.State.Party,
            Battle = game.State.Battle,
            PlainEqualsTraced = plain.Save() == after,
            RestoredEqualsTraced = restored.Save() == after,
            Card = card,
            Resolved = resolved
        }, new JsonSerializerOptions { WriteIndented = true }));
        Check(after == plain.Save() && after == restored.Save() && contacts.SequenceEqual(replay),
            "Plain, traced and restored-traced public rounds have byte-identical full gameplay and observations.");
        Canonical(game);
        futures++;
        Check(contacts.Count == 1,
            "Actual raw1 must execute once. Preserve the exact public result diagnostic if initiative/status blocks it: " + diagnosticPath);
        var contact = contacts[0];
        battle = game.State.Battle!;
        var eventIndex = contact.EventIndex;
        var observed = battle.Events[eventIndex];
        Check(contact is { Actor: 0, Target: 0, CasterIdentity: 57, TargetIdentity: 56, EnemyFormation: 0,
            Map: 24, Air: false, Action: 1, FlowFlags: 0 } &&
            observed is { Actor: 0, Target: 0, EnemyActor: false, Action: 1, Kind: PcBattleEventKind.Damage },
            "Observation belongs to the actual chosen Goku57/Frieza56 primary Syougekiha event.");
        Check(contact.RawHits is >= 0 and <= 4 && contact.Rank is >= 0 and <= 4 &&
            contact.Modifier == (contact.RawHits == 0 ? 1 : 0) && contact.RawDamage is >= 0 and <= 0xFFFFFF &&
            contact.Damage == observed.Damage && contact.Missed == observed.Missed && contact.Ko == observed.Ko,
            "Retain actual full rank, hit count, miss/setup modifier, raw24-bit damage and emitted HP delta.");
        Check(game.State.Party[0].Ki == beforeKi - 2 &&
            game.State.Hand.Take(beforeHand.Length - 1).SequenceEqual(beforeHand.Where((_, index) => index != card)) &&
            economy == JsonSerializer.Serialize(new { game.State.Inventory, game.State.Zeni, game.State.StoredParty }),
            "Public cast spends exactly two Ki and one compact hand card, preserving stock and stored fighters.");
        var players = JsonSerializer.Deserialize<BattleRecord[]>(contact.PlayerRecordsJson!)!;
        var enemies = JsonSerializer.Deserialize<BattleRecord[]>(contact.EnemyRecordsJson!)!;
        var actor = players[contact.Actor];
        var target = enemies[contact.Target];
        Check(actor.CardId == 57 && target.CardId == 56 && actor.ActionId == 1 &&
            actor.CardAttack == beforeHand[card].Attack && actor.CardDefense == beforeHand[card].Defense && actor.Mode == 5 &&
            actor.ActionMetadata == resolved.Metadata && actor.ActionScale == resolved.Scale && actor.CurrentKi == beforeKi,
            "Source uses exact selected pre-contact/pre-Ki working records, including public card values and side data.");
        Check(target.CurrentHp - observed.Damage == battle.Hud!.Frames[eventIndex + 1].Enemies[0].Hp,
            "Primary contact HP delta matches its own HUD successor before any later follow-up.");

        var visual = battle.SkillVisuals?.GetValueOrDefault(eventIndex);
        while (battle.EventCursor < eventIndex) Step(game, session => session.AdvanceEvent());
        var sourceClock4F = unchecked((ushort)game.State.Ticks);
        var sourceClock51 = game.FrameCounter;
        Step(game, session => session.BeginBattlePresentation());
        var movie = battle.Presentation!;
        Check(visual is null && movie is { SkillClip: null, MotionClip: null, Frames: 42,
            PlayerIdentity: 57, EnemyIdentity: 56, EnemyAttacks: false },
            "Current later-story Syougekiha has no native skill owner and uses the actual42-frame fallback.");
        var beforeRender = game.Save();
        var rendered = PcBattleRenderer.Render(game, includeTerrain: true);
        Check(rendered.Length == PcBattleRenderer.Width * PcBattleRenderer.Height * 4 && game.Save() == beforeRender,
            "Current missing-owner presentation renders without changing the native state.");
        Check(unchecked((ushort)game.State.Ticks) == sourceClock4F && game.FrameCounter == sourceClock51,
            "Advancing prior events and beginning/rendering the event add no fabricated source clock ticks.");
        var presentationPath = Path.Combine(destination, "goku57-syougekiha.presentation.pcsave.json");
        File.WriteAllText(presentationPath, game.Save());
        var art = content.Data.BattleArtwork!;
        var map = content.Data.Map(game.State.Map);
        var terrain = map.TerrainAt(game.State.X, game.State.Y);
        var background = game.ScriptedBattleBackground ?? art.BackgroundIndex(game.State.Map, terrain);
        var profile = new { Hits = contact.RawHits, contact.Rank, contact.Modifier, contact.RawDamage, contact.Latch, contact.Staged };
        var profilesPath = Path.Combine(destination, "actual-profiles.json");
        File.WriteAllText(profilesPath, JsonSerializer.Serialize(new[] { profile }, new JsonSerializerOptions { WriteIndented = true }));
        var normalized = new
        {
            Party = players.Select((record, index) => new { Index = index, Record = record }),
            Enemies = enemies.Select((record, index) => new { Index = index, Formation = battle.Enemies[index].FormationSlot, Record = record }),
            PlayerIndex = contact.Actor,
            SelectedEnemyIndex = contact.Target,
            Map = game.State.Map,
            Flags = art.MapFlags[game.State.Map],
            Air = game.State.Flying,
            Encounter = battle.Encounter,
            Terrain = terrain,
            BackgroundIndex = background,
            SelectionFinish = true,
            SourceFlow14C7 = contact.FlowFlags,
            SourceClock4F = (int)sourceClock4F,
            SourceClock51 = (int)sourceClock51,
            SourcePreviousKaioken = previousKaioken,
            contact.RawDamage,
            contact.Latch,
            contact.Staged
        };
        var packet = new
        {
            Format = "lotss-native-selected-syougekiha-context-1",
            ContentIdentity = content.Identity,
            RetainedCheckpoint = Path.GetFullPath(retainedBattleCheckpoint),
            RetainedCheckpointSha256 = retainedSha,
            NativeCheckpoint = beforePath,
            NativeCheckpointSha256 = Hash(File.ReadAllBytes(beforePath)),
            AfterCheckpoint = afterPath,
            AfterCheckpointSha256 = Hash(File.ReadAllBytes(afterPath)),
            PresentationCheckpoint = presentationPath,
            PresentationCheckpointSha256 = Hash(File.ReadAllBytes(presentationPath)),
            Map = game.State.Map,
            MapFlags = art.MapFlags[game.State.Map],
            game.State.X,
            game.State.Y,
            Terrain = terrain,
            BackgroundIndex = background,
            ScriptedBattleBackground = game.ScriptedBattleBackground,
            VenueSha256 = Hash(content.Pixels(art.Backgrounds[background])),
            Encounter = battle.Encounter,
            Air = game.State.Flying,
            Actor = 57,
            Action = 1,
            Effect = 0x20,
            Skill = 1,
            Card = card,
            Target = 0,
            PlayerIndex = contact.Actor,
            SelectedEnemyIndex = contact.Target,
            SelectedEnemyIdentity = 56,
            Resolved = resolved,
            Hand = beforeDocument.RootElement.GetProperty("Hand"),
            Players = players,
            Enemies = enemies,
            SelectedActorRecord = actor,
            SelectedTargetRecord = target,
            SelectedActorFamily = art.Poses!.Families[57],
            SelectedTargetFamily = art.Poses.Families[56],
            SelectedActorAttributes = art.LargeActors[57],
            SelectedTargetAttributes = art.LargeActors[56],
            SourceSelectionFinish = true,
            SourceClock4F = (int)sourceClock4F,
            SourceClock51 = (int)sourceClock51,
            SourcePreviousKaioken = previousKaioken,
            SourceClockQualification = "Native elapsed Ticks supplies004F. Native FrameCounter supplies independent/resettable0051. No clock ticks were added for capture.",
            SourceFlow14C7 = contact.FlowFlags,
            SourceFlowQualification = "Actual event-scoped AttackScaleSetup(raw1,initial0) leaves ordinary chosen flow0; this move does not apply Barrage OR02.",
            NormalizedContext = normalized,
            Formations = battle.Enemies.Select(enemy => enemy.FormationSlot).ToArray(),
            ActualEvents = battle.Events,
            ActualEventIndex = eventIndex,
            ActualTrace = contact,
            ActualLocalResult = profile,
            ActualVisual = visual,
            ObservedMovie = new { movie.SkillClip, movie.MotionClip, movie.Frames, movie.PlayerIdentity, movie.EnemyIdentity },
            PublicHandItem = new
            {
                Item = 12,
                OriginalSlot = itemSlot,
                TargetCard = card,
                OriginalCard = hand[card],
                SelectedCard = beforeHand[card],
                PreItemCheckpoint = originalPath,
                PreItemCheckpointSha256 = Hash(File.ReadAllBytes(originalPath))
            },
            Profiles = profilesPath,
            ProfilesSha256 = Hash(File.ReadAllBytes(profilesPath)),
            RetainedAssistedComponent = true,
            DeclaredNewAssistance = "None. One actually held item12 changes only one original hand style through the public API. All existing fighter stats, roster, stock, positions, random state and clocks are retained.",
            DirectStateEdited = false,
            InventoryInjected = false,
            StatsEdited = false,
            RandomStateEdited = false,
            ExtraClockTicks = 0,
            PostRoundRetainedGlobalUsed = false,
            SourceFidelityQualified = false,
            OriginalCpuExecuted = false,
            CampaignComplete = false
        };
        var packetPath = Path.Combine(destination, "goku57-syougekiha.source-records.json");
        File.WriteAllText(packetPath, JsonSerializer.Serialize(packet, new JsonSerializerOptions { WriteIndented = true }));
        Check(Hash(File.ReadAllBytes(retainedBattleCheckpoint)) == retainedSha,
            "Original retained checkpoint remains byte-identical and read-only.");
        var result = new
        {
            Passed = true,
            Checks = checks,
            SavedFutures = futures,
            PublicHandItemUses = 1,
            PublicCasts = 1,
            PlainControlCasts = 1,
            RestoredTraceCasts = 1,
            Packet = packetPath,
            PacketSha256 = Hash(File.ReadAllBytes(packetPath)),
            Profiles = profilesPath,
            ProfilesSha256 = Hash(File.ReadAllBytes(profilesPath)),
            RetainedCheckpointSha256 = retainedSha,
            ActualContact = contact,
            SourceClock4F = (int)sourceClock4F,
            SourceClock51 = (int)sourceClock51,
            MissingNativeOwner = visual is null,
            ObservedMovieFrames = movie.Frames,
            PerEventWorkingRecordsObserved = true,
            OrdinaryAndTracedDomainEqual = true,
            NewDirectStateEdits = false,
            StockInjected = false,
            StatsEdited = false,
            RandomStateEdited = false,
            ExtraClockTicks = 0,
            RetainedAssistedComponent = true,
            SourceFidelityQualified = false,
            OriginalCpuExecuted = false,
            CampaignComplete = false
        };
        File.WriteAllText(Path.Combine(destination, "report.json"), JsonSerializer.Serialize(result, new JsonSerializerOptions { WriteIndented = true }));
        return result;
    }
}
