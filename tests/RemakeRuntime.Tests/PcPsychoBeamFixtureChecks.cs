using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeRuntime;

internal static class PcPsychoBeamFixtureChecks
{
    internal static object Run(PcContent content, string retainedCheckpoint,
        string destination, int maximumPublicRounds = 8, bool assistEnemyCardStyle = false)
    {
        if (Directory.Exists(destination) || File.Exists(destination))
            throw new IOException("Choose a fresh Psycho Beam fixture destination.");
        if (maximumPublicRounds is < 1 or > 8)
            throw new ArgumentOutOfRangeException(nameof(maximumPublicRounds));
        var checks = 0;
        var futures = 0;
        void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidDataException(message);
        }
        static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
        static string TextHash(string value) => Hash(Encoding.UTF8.GetBytes(value));
        var original = File.ReadAllBytes(retainedCheckpoint);
        var originalHash = Hash(original);
        var game = PcSession.Restore(content, Encoding.UTF8.GetString(original));
        Check(game.State is { Phase: PcPhase.Battle, Map: 24, RoomDoor: null, Flying: false, Dialogue: null,
            Story.FinalFrieza.Phase: PcFinalFriezaPhase.Battle,
            Battle: { Encounter: 86, Enemies.Count: 1 } } && game.State.Battle.Enemies[0].Id == 56,
            "Actual final Frieza battle86 on the retained Namek map.");
        Check(content.Data.BattleArtwork!.MapFlags[24] == 1 &&
            content.Data.Map(24).TerrainAt(game.State.X, game.State.Y) == 0 &&
            (game.ScriptedBattleBackground ?? content.Data.BattleArtwork.BackgroundIndex(24, 0)) == 0,
            "Actual retained grounded terrain and source arena0 remain unchanged.");
        Check((game.State.Battle!.EnemyOnceFlags & 128) != 0,
            "The retained public one-time Super Saiyan power response is already spent.");
        Directory.CreateDirectory(destination);
        var attempts = new List<object>();
        var assistance = new List<object>();
        for (var round = 0; round < maximumPublicRounds; round++)
        {
            if (game.State is not { Phase: PcPhase.Battle, Dialogue: null, Battle: { } battle }) break;
            for (var count = 0; battle.EventCursor < battle.Events.Count; count++)
            {
                Check(count < 60 && battle.Presentation is null, "Finite public event drain before the next legal planning boundary.");
                game.AdvanceEvent();
            }
            if (game.State.Phase != PcPhase.Battle || game.State.Story?.FinalFrieza?.Phase != PcFinalFriezaPhase.Battle) break;
            if (assistEnemyCardStyle)
            {
                // Explicit developer component assistance. Only the accepted
                // enemy card STYLE changes. No selector, action, result, stat,
                // Ki, stock, random state or clock is assigned.
                var previous = battle.Enemies[0].Style;
                game.State.TestAssisted = true;
                battle.Enemies[0].Style = 5;
                assistance.Add(new { PublicRound = round, Field = "Battle.Enemies[0].Style", Before = previous, After = 5 });
            }
            var player = game.PlanningPlayers.FirstOrDefault(index =>
                (game.State.Party[index].RosterIdentity ?? game.State.Party[index].Curve) == 0, -1);
            if (player < 0) break;
            var card = Enumerable.Range(0, game.State.Hand.Count)
                .Where(index => game.AvailableSkills(player, index).Contains(0) &&
                    game.BattleOrderTargets(player, index, 0).Contains(0))
                .OrderByDescending(index => game.State.Hand[index].Defense)
                .ThenBy(index => index).FirstOrDefault(-1);
            if (card < 0) break;
            var orders = new[] { new PcOrder(player, card, 0, 0) };
            var before = game.Save();
            var beforePath = Path.GetFullPath(Path.Combine(destination, $"round{round}.before.pcsave.json"));
            File.WriteAllText(beforePath, before, new UTF8Encoding(false));
            var plain = PcSession.Restore(content, before);
            var copied = PcSession.Restore(content, before);
            var traces = game.CommitRoundWithPsychoBeamTrace(orders);
            plain.CommitRound(orders);
            var repeatedTraces = copied.CommitRoundWithPsychoBeamTrace(orders);
            Check(game.Save() == plain.Save() && game.Save() == copied.Save() && traces.SequenceEqual(repeatedTraces),
                "Plain, traced and restored public rounds preserve identical complete gameplay and immutable observations.");
            Check(PcSession.Restore(content, game.Save()).Save() == game.Save(), "Canonical actual public successor.");
            futures++;
            var after = game.Save();
            var afterPath = Path.GetFullPath(Path.Combine(destination, $"round{round}.after.pcsave.json"));
            File.WriteAllText(afterPath, after, new UTF8Encoding(false));
            attempts.Add(new
            {
                PublicRound = round, Orders = orders, Before = beforePath, BeforeSha256 = TextHash(before),
                After = afterPath, AfterSha256 = TextHash(after), Events = game.State.Battle?.Events,
                ActualPsychoBeamContacts = traces.Count
            });
            var observed = traces.FirstOrDefault(trace => trace.EnemyCast && !trace.Grouped &&
                trace.Action == 49 && JsonSerializer.Deserialize<BattleRecord>(trace.ActorBeforeJson)!.CardId == 56);
            if (observed is null) continue;
            var party = JsonSerializer.Deserialize<BattleRecord[]>(observed.PartyBeforeJson)!;
            var enemies = JsonSerializer.Deserialize<BattleRecord[]>(observed.EnemiesBeforeJson)!;
            var actor = JsonSerializer.Deserialize<BattleRecord>(observed.ActorBeforeJson)!;
            var target = JsonSerializer.Deserialize<BattleRecord>(observed.TargetBeforeJson)!;
            Check(actor.ActionId == 49 && actor.Mode == 5 && observed.Event is
                { EnemyActor: true, Action: 49, Kind: PcBattleEventKind.PsychoBeam } &&
                actor.CardId == 56 && target.CardId == party[observed.PlayerIndex].CardId,
                "The source packet records a real accepted ordinary enemy Psycho Beam.");
            var terrain = content.Data.Map(observed.Map).TerrainAt(game.State.X, game.State.Y);
            var background = game.ScriptedBattleBackground ??
                content.Data.BattleArtwork!.BackgroundIndex(observed.Map, terrain);
            var normalized = new
            {
                Party = party.Select((record, index) => new { Index = index, Record = record }),
                Enemies = enemies.Select((record, index) => new
                    { Index = index, Formation = game.State.Battle!.Enemies[index].FormationSlot, Record = record }),
                SelectedPlayerIndex = observed.PlayerIndex, SelectedEnemyIndex = observed.EnemyIndex,
                Actor = 56, Action = 49, Recipient = (int)target.CardId,
                observed.Map, observed.Flags, observed.Air, Encounter = 86,
                Terrain = terrain, BackgroundIndex = background,
                SourceSide14C2 = 1, SourceFlow14C7 = observed.DerivedSourceFlow14C7,
                SourceClock4F = (int)observed.SourceClock4F, SourceClock51 = (int)observed.SourceClock51,
                observed.SourcePreviousKaioken, SourceRepeatCount = observed.RepeatCount,
                observed.RawHits, observed.RawRank, observed.RawDamage,
                observed.NativeModifier, observed.EffectiveModifier, observed.Latch, observed.Staged,
                EffectEntryAfterHeader = true,
                SourceRecipe = "ordinary-selected-phase2-after-header-1"
            };
            var packet = new
            {
                Format = "lotss-native-psycho-beam-context-1",
                ContentIdentity = content.Identity, RetainedCheckpoint = Path.GetFullPath(retainedCheckpoint),
                RetainedCheckpointSha256 = originalHash,
                NativeCheckpoint = beforePath, NativeCheckpointSha256 = TextHash(before),
                AfterCheckpoint = afterPath, AfterCheckpointSha256 = TextHash(after),
                ActualTrace = observed, ActualTraces = traces,
                ActualLocalResult = new
                {
                    Hits = observed.RawHits, Rank = observed.RawRank, Damage24 = observed.RawDamage,
                    Modifier = observed.EffectiveModifier, observed.NativeModifier, observed.Latch, observed.Staged
                },
                SelectedActorRecord = actor, SelectedTargetRecord = target,
                NormalizedContext = normalized, Orders = orders, ActualEvents = game.State.Battle!.Events,
                PriorPublicRounds = attempts.Take(attempts.Count - 1),
                PreStatusPreKiRecords = true, EnemyCast = true, Grouped = false,
                SourceFlowQualification = "05:844E reset; B7AC excludes49; 865D nonzero action OR40; repeated-target message OR80 only when count>1.",
                SourceClockBoundary = "CapturedNativePrimaryContactBeforeStatusApplication",
                HeaderWaitExecuted = false, HeaderClockTicksAdded = 0,
                DeclaredEnemyCardStyleAssistance = assistance,
                AdditionalStatsStockRngOrClockEdits = false,
                AssistedNativeComponent = true, EarnedCampaignCheckpoint = false,
                OriginalCpuExecuted = false, GameWindowOpened = false, AudioDeviceOpened = false
            };
            var packetPath = Path.GetFullPath(Path.Combine(destination, "psycho-beam.source-records.json"));
            File.WriteAllText(packetPath, JsonSerializer.Serialize(packet, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
            var profiles = new[]
            {
                new { Hits = observed.RawHits, Rank = observed.RawRank, Modifier = observed.EffectiveModifier,
                    Latch = (int)observed.Latch, Damage24 = observed.RawDamage }
            };
            var profilesPath = Path.GetFullPath(Path.Combine(destination, "actual-profiles.json"));
            File.WriteAllText(profilesPath, JsonSerializer.Serialize(profiles, new JsonSerializerOptions { WriteIndented = true }), new UTF8Encoding(false));
            Check(Hash(File.ReadAllBytes(retainedCheckpoint)) == originalHash, "Retained input remains immutable.");
            return new
            {
                Passed = true, Checks = checks, SavedFutures = futures, PublicRounds = round + 1,
                ActualContacts = traces.Count, Packet = packetPath, PacketSha256 = Hash(File.ReadAllBytes(packetPath)),
                Profiles = profilesPath, DeclaredEnemyCardStyleAssistance = assistance,
                AdditionalStatsStockRngOrClockEdits = false, EarnedCampaignCheckpoint = false
            };
        }
        var diagnostic = Path.GetFullPath(Path.Combine(destination, "no-psycho-beam.json"));
        File.WriteAllText(diagnostic, JsonSerializer.Serialize(new
        {
            Attempts = attempts, DeclaredEnemyCardStyleAssistance = assistance,
            ActualFinalState = JsonSerializer.Deserialize<JsonElement>(game.Save())
        }, new JsonSerializerOptions { WriteIndented = true }));
        Check(Hash(File.ReadAllBytes(retainedCheckpoint)) == originalHash, "Retained input remains immutable after bounded negative fixture.");
        return new
        {
            Passed = false, Reason = "No actual legal Psycho Beam contact in the bounded public continuation.",
            Checks = checks, SavedFutures = futures, Diagnostic = diagnostic,
            DeclaredEnemyCardStyleAssistance = assistance, EarnedCampaignCheckpoint = false
        };
    }
}
