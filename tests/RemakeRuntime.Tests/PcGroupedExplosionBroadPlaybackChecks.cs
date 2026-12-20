using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeRuntime;

internal static class PcGroupedExplosionBroadPlaybackChecks
{
    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
    private static string Json(object? value) => JsonSerializer.Serialize(value);

    private static string Domain(PcSession game)
    {
        var state = JsonNode.Parse(game.Save())!.AsObject();
        state.Remove("Content");
        state.Remove("MotionAudioRelease");
        if (state["Battle"] is JsonObject battle)
        {
            battle.Remove("Presentation");
            if (battle["SkillVisuals"] is JsonObject visuals)
            {
                foreach (var key in visuals.Where(item => item.Value?["Scene"]?.GetValue<int>() == 23).Select(item => item.Key).ToArray())
                    visuals.Remove(key);
                if (visuals.Count == 0) battle.Remove("SkillVisuals");
            }
        }
        return state.ToJsonString();
    }

    internal static object Run(string configuration)
    {
        using var document = JsonDocument.Parse(File.ReadAllBytes(configuration));
        var config = document.RootElement;
        var checks = 0;
        var futures = 0;
        var rasters = 0;
        var pcmChecks = 0;
        var resets = 0;
        void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidDataException(message);
        }
        string Pinned(string key)
        {
            var pin = config.GetProperty(key);
            var path = Path.GetFullPath(pin.GetProperty("Path").GetString()!);
            using var stream = File.OpenRead(path);
            Check(Convert.ToHexString(SHA256.HashData(stream)).Equals(pin.GetProperty("Sha256").GetString(), StringComparison.OrdinalIgnoreCase),
                "Immutable broad-reuse input: " + key);
            return path;
        }
        using var content = new PcContent(Pinned("Content"));
        using var parent = new PcContent(Pinned("ParentContent"));
        var audio = new PcAudioBank(Pinned("Audio"));
        var contextPath = Pinned("NativeContext");
        using var packetDocument = JsonDocument.Parse(File.ReadAllBytes(contextPath));
        var packet = packetDocument.RootElement;
        Check(Hash(File.ReadAllBytes(contextPath)) == "264AE537AF43A7ED5C5BFEB314E1142CB465363CBB3DBB17CDD2EA678F213DDA",
            "The original two-party Nappa component remains immutable.");
        using var reuseDocument = JsonDocument.Parse(File.ReadAllBytes(Pinned("SourceReuseProof")));
        Check(reuseDocument.RootElement.GetProperty("Passed").GetBoolean(), "Independent normal-body reuse source proof passed.");
        var output = Path.GetFullPath(config.GetProperty("OutputDirectory").GetString()!);
        if (Directory.Exists(output) || File.Exists(output)) throw new IOException("Preserve earlier broad-reuse outputs.");
        Directory.CreateDirectory(output);
        var beforePath = packet.GetProperty("NativeCheckpoint").GetString()!;
        var beforeBytes = File.ReadAllBytes(beforePath);
        Check(Hash(beforeBytes) == packet.GetProperty("NativeCheckpointSha256").GetString(), "Retained actual predecessor hash.");
        Check(parent.Data.BattleArtwork!.Skills!.Tracks.All(track => track.Scene != 23),
            "Parent14639 supplies the same mechanics with no grouped movie lookup.");
        var bank = content.Data.BattleArtwork!.Skills!;
        var palettes = bank.PaletteAnimations!;
        var cases = new List<object>();
        var sourcePackets = new List<string>();
        var contentRebinds = 0;

        PcFighter Fighter(int id)
        {
            var curve = id switch { 0 => 0, 1 => 2, 9 => 1, _ => id - 7 };
            var fighter = PcFighter.Create(content.Data, id, curve, id is 0 or 9 ? 9 : 8);
            fighter.Hp = fighter.MaxHp = 60000;
            fighter.Ki = fighter.MaxKi = 65;
            fighter.Bp = 100;
            fighter.BattlePowerBackup = 100;
            return fighter;
        }
        PcSession ParentControl(PcSession game)
        {
            var state = JsonNode.Parse(game.Save())!.AsObject();
            if (state["Content"]!.GetValue<string>() != parent.Identity)
            {
                state["Content"] = parent.Identity;
                contentRebinds++;
            }
            return PcSession.Restore(parent, state.ToJsonString());
        }
        void Future(PcSession game, Action<PcSession> action)
        {
            var saved = game.Save();
            var copy = PcSession.Restore(content, saved);
            Check(copy.Save() == saved, "Canonical broad-reuse predecessor.");
            action(game);
            action(copy);
            Check(game.Save() == copy.Save() && PcSession.Restore(content, game.Save()).Save() == game.Save(),
                "Exact broad-reuse saved future.");
            futures++;
        }
        void SavedPcm(PcSession game)
        {
            var saved = game.Save();
            var copy = PcSession.Restore(content, saved);
            var mixer = new PcAudioMixer(audio) { Volume = 1 };
            new PcBattleAudioPlayback(audio, mixer).Synchronize(copy);
            var voices = new List<(string Cue, int Position)>();
            if (copy.MotionAudioReleaseCue is { } release)
                voices.Add((release, copy.MotionAudioReleasePosition!.Value));
            if (copy.State.Battle?.Presentation is { SkillClip: { } clip } presentation)
                voices.Add((PcBattleAudioPlayback.Key(bank.Clips[clip].Motion), presentation.Frame * PcAudioBank.SampleRate / 60));
            var samples = new short[128];
            mixer.Mix(samples);
            for (var sample = 0; sample < samples.Length; sample++)
            {
                var expected = 0;
                foreach (var voice in voices)
                {
                    var pcm = audio.Clip(voice.Cue).Samples;
                    var at = voice.Position * 2 + sample;
                    if (at < pcm.Length) expected += pcm[at];
                }
                Check(samples[sample] == (short)Math.Clamp(expected, short.MinValue, short.MaxValue),
                    "Saved finite PCM seeks the current contact and any first-contact tail.");
            }
            Check(game.Save() == saved, "Saved PCM sampling is read-only.");
            pcmChecks++;
        }
        void MirrorReset(PcSession control)
        {
            var clock = (control.FrameCounter & 0xFF00) | ((control.FrameCounter & 0xF9) | 2);
            control.State.FrameCounterOffset = unchecked((ushort)(clock - control.State.Ticks));
        }
        void Tick(PcSession game)
        {
            if (game.State.Phase == PcPhase.Battle) game.TickBattleClock();
            game.TickMotionAudioRelease();
            game.TickBattlePresentation();
        }

        void Case(string name, int[] identities, int[] assigned, int[]? knockedOut = null, bool interrupt = false, bool ordinary = false)
        {
            var game = PcSession.Restore(content, Encoding.UTF8.GetString(beforeBytes));
            game.State.TestAssisted = true;
            game.State.Party = identities.Select(Fighter).ToList();
            if (knockedOut is not null)
                foreach (var index in knockedOut) game.State.Party[index].Hp = 0;
            if (interrupt) game.State.Party[0].Hp = 1;
            game.State.Hand = Enumerable.Repeat(new PcCard(1, 8, 0), 5).ToList();
            var control = ParentControl(game);
            Check(Domain(game) == Domain(control), "Parent differs only by explicitly declared content identity: " + name);
            var orders = assigned.Select((player, card) => new PcOrder(player, card, 0, 0)).ToArray();
            foreach (var order in orders)
                Check(game.AvailableSkills(order.Player, order.Card).Contains(0) && game.BattleOrderTargets(order.Player, order.Card, 0).Contains(0),
                    "Every assigned physical order is publicly offered: " + name);
            var predecessor = game.Save();
            var stock = Json(game.State.Inventory);
            var clone = PcSession.Restore(content, predecessor);
            var observations = game.CommitRoundWithGroupedExplosionTrace(orders);
            var replay = clone.CommitRoundWithGroupedExplosionTrace(orders);
            control.CommitRound(orders);
            Check(game.Save() == clone.Save() && observations.SequenceEqual(replay) && Domain(game) == Domain(control),
                "Actual orders, HP/Ki/cards, progression and RNG equal the saved and parent controls: " + name);
            Check(PcSession.Restore(content, game.Save()).Save() == game.Save(), "Canonical resolved broad group: " + name);
            futures++;
            var battle = game.State.Battle!;
            var visuals = battle.SkillVisuals?.Where(item => item.Value.Scene == 23)
                .ToDictionary(item => item.Key, item => item.Value) ?? [];
            Check(battle.Events.SequenceEqual(control.State.Battle!.Events) && Json(game.State.Inventory) == stock,
                "Group contact history and stock remain identical: " + name);
            if (ordinary)
            {
                Check(observations.Count == 0 && visuals.Count == 0 &&
                    battle.Events.Any(value => value.EnemyActor && value.Action == 28) &&
                    !battle.Events.Any(value => value.Kind == PcBattleEventKind.GroupAttack),
                    "One eligible target follows ordinary action28 instead of the grouped lookup.");
            }
            else
            {
                Check(observations.Count == (interrupt ? 1 : assigned.Length) &&
                    observations.All(contact => contact.GroupCount == assigned.Length) &&
                    observations.Select(contact => contact.GroupOrdinal).SequenceEqual(Enumerable.Range(0, observations.Count)) &&
                    observations.Select(contact => contact.PlayerIndex).SequenceEqual(assigned.Take(observations.Count)),
                    "Actual group retains count, ordinal and sparse physical target slots: " + name);
                Check(battle.Enemies[0].Ki == 57, "Nappa spends the original eight Ki once: " + name);
                foreach (var contact in observations)
                {
                    var owns = contact is { RawHits: 3, RawRank: 2, EffectiveModifier: 0 };
                    Check(visuals.TryGetValue(contact.EventIndex, out var visual) == owns,
                        "Only actual H3/R2 contacts acquire the shared owner: " + name);
                    if (!owns) continue;
                    var target = identities[contact.PlayerIndex];
                    Check(visual!.PlayerIdentity == target && visual.EnemyIdentity == 14 &&
                        visual.Context == PcGroupedExplosionContext.Create(3, 2, 0, contact.GroupOrdinal, contact.GroupCount, contact.PlayerIndex),
                        "The saved owner retains its actual body and unnormalized transaction: " + name);
                }
            }
            if (interrupt)
                Check(game.State.Phase == PcPhase.Defeat && game.State.Party[1].Hp > 0 && observations[0].Event is { Ko: true },
                    "Required Gohan KO interrupts the real group with Count2 and one emitted contact.");
            if (name == "normal-five")
                Check(observations.Any(contact => contact is { RawHits: 3, RawRank: 2, EffectiveModifier: 0 } &&
                    identities[contact.PlayerIndex] is 0 or 10),
                    "The actual five-order round exercises a newly reused Goku or Krillin owner.");

            var resolvedPath = Path.Combine(output, name + ".resolved.pcsave.json");
            File.WriteAllText(resolvedPath, game.Save(), new UTF8Encoding(false));
            var sourceRows = observations.Select(contact =>
            {
                var players = JsonSerializer.Deserialize<BattleRecord[]>(contact.PartyBeforeJson)!;
                var enemies = JsonSerializer.Deserialize<BattleRecord[]>(contact.EnemiesBeforeJson)!;
                return new
                {
                    ActualTrace = contact, ActualLocalResult = new { Hits = contact.RawHits, Rank = contact.RawRank, Damage24 = contact.RawDamage,
                        Modifier = contact.EffectiveModifier, contact.NativeModifier, contact.Latch, contact.Staged },
                    SelectedActorRecord = enemies[contact.EnemyIndex], SelectedTargetRecord = players[contact.PlayerIndex],
                    NormalizedContext = new
                    {
                        Party = players.Select((record, index) => new { Index = index, Record = record }),
                        Enemies = enemies.Select((record, index) => new { Index = index, Formation = battle.Enemies[index].FormationSlot, Record = record }),
                        SelectedPlayerIndex = contact.PlayerIndex, SelectedEnemyIndex = contact.EnemyIndex,
                        Actor = 14, Action = 28, Recipient = identities[contact.PlayerIndex], contact.Map, contact.Flags, contact.Air,
                        Encounter = 20, Terrain = 0, BackgroundIndex = 7, contact.GroupOrdinal, contact.GroupCount,
                        contact.RawHits, contact.RawRank, contact.RawDamage, contact.EffectiveModifier, contact.Latch, contact.Staged,
                        contact.SourceClock4F, contact.SourceClock51, contact.SourcePreviousKaioken,
                        EnemyCast = true, SourceSide14C2 = 1, SourceFlow14C7 = contact.GroupOrdinal == 0 ? 0x44 : 0x54
                    }
                };
            }).ToArray();
            var sourcePath = Path.Combine(output, name + ".source-records.json");
            var sourceBefore = Path.Combine(output, name + ".before.pcsave.json");
            File.WriteAllText(sourceBefore, predecessor, new UTF8Encoding(false));
            File.WriteAllText(sourcePath, Json(new { Format = "lotss-native-grouped-explosion-context-1", ContentIdentity = content.Identity,
                NativeCheckpoint = sourceBefore, NativeCheckpointSha256 = Hash(File.ReadAllBytes(sourceBefore)),
                AfterCheckpoint = resolvedPath, AfterCheckpointSha256 = Hash(File.ReadAllBytes(resolvedPath)),
                Actor = 14, Action = 28, Effect = 59, EnemyCast = true, GroupedContacts = sourceRows, ActualEvents = battle.Events,
                AssistedNativeComponent = true, EarnedCampaignCheckpoint = false }), new UTF8Encoding(false));
            sourcePackets.Add(sourcePath);

            while (battle.EventCursor < battle.Events.Count)
            {
                var eventIndex = battle.EventCursor;
                if (!visuals.TryGetValue(eventIndex, out var visual))
                {
                    if (battle.Events[eventIndex].Kind != PcBattleEventKind.GroupAttack)
                    {
                        Future(game, owner => owner.AdvanceEvent());
                        control.AdvanceEvent();
                        continue;
                    }
                    Future(game, owner => owner.BeginBattlePresentation());
                    control.BeginBattlePresentation();
                    Check(battle.Presentation is { Frames: 42, SkillClip: null }, "The generic group caption remains unchanged.");
                    for (var frame = 0; frame < 42; frame++) { Tick(game); Tick(control); }
                    Check(Domain(game) == Domain(control), "The shared caption preserves clocks and history.");
                    continue;
                }
                var entry4F = game.State.Ticks & 7;
                var entry51 = game.FrameCounter & 255;
                Future(game, owner => owner.BeginBattlePresentation());
                var presentation = battle.Presentation!;
                var first = PcGroupedExplosionContext.First(visual.Context);
                Check(presentation.SkillClip is { } && presentation.PlayerIdentity == identities[battle.Events[eventIndex].Target] &&
                    presentation.EnemyIdentity == 14 && presentation.PalettePhase == entry4F && presentation.EffectPalettePhase == entry51 &&
                    presentation.Frames == (first ? 461 : 125), "Public binding uses the actual historical body, role and both entry clocks.");
                var clip = bank.Clips[presentation.SkillClip!.Value];
                for (var frame = 0; frame < presentation.Frames; frame++)
                {
                    if (frame == 0 || frame == presentation.Frames - 1 || !first && frame == 104)
                    {
                        var save = game.Save();
                        var hud = Json(game.BattleHud);
                        var copy = PcSession.Restore(content, save);
                        var pixels = PcBattleRenderer.Render(game, includeTerrain: true);
                        Check(copy.Save() == save && PcBattleRenderer.Render(copy, includeTerrain: true).SequenceEqual(pixels) &&
                            game.Save() == save && Json(game.BattleHud) == hud,
                            "Representative actual-body picture and fixed historical HUD survive restoration read-only.");
                        rasters++;
                        SavedPcm(game);
                    }
                    var last = frame == presentation.Frames - 1;
                    if (last) MirrorReset(control);
                    if (frame == 0 || last) Future(game, Tick); else Tick(game);
                    if (control.State.Phase == PcPhase.Battle) control.TickBattleClock();
                    control.TickMotionAudioRelease();
                    if (last) { control.AdvanceEvent(); resets++; }
                    if (frame == 0 || last || !first && frame == 104)
                        Check(Domain(game) == Domain(control), "Only qualified movies add source completion resets; all gameplay stays exact.");
                    if (!first && frame == 104) Check(game.State.MotionAudioRelease is null, "First finite tail expires within the first continuation.");
                }
                Check(first ? game.State.MotionAudioRelease is { Frame: 461 } : game.State.MotionAudioRelease is null,
                    "Only the first contact promotes an audible release.");
            }
            Check(battle.Hud is null && PcSession.Restore(content, game.Save()).Save() == game.Save(),
                "Consumed raw transaction coordinates remain canonical after historical HUD retirement.");
            Check(Domain(game) == Domain(control), "Every completed public case retains the exact parent gameplay domain.");
            if (interrupt)
            {
                for (var tick = 0; tick < 105; tick++)
                {
                    if (tick is 0 or 104) Future(game, owner => owner.TickMotionAudioRelease());
                    else game.TickMotionAudioRelease();
                }
                Check(game.State.MotionAudioRelease is null, "An interrupted group retains and naturally retires the first finite tail.");
            }
            var nextRound = false;
            if (!ordinary && !interrupt && name == "normal-five")
            {
                var player = game.PlanningPlayers.First();
                var target = game.BattleOrderTargets(player, 0, 0).First();
                PcOrder[] next = [new(player, 0, 0, target)];
                Future(game, owner => owner.CommitRound(next));
                control.CommitRound(next);
                Check(Domain(game) == Domain(control), "A next legal round keeps the exact parent RNG/resource continuation.");
                nextRound = true;
            }
            cases.Add(new { Name = name, Party = identities, AssignedPhysicalSlots = assigned, KnockedOutPhysicalSlots = knockedOut,
                Interrupt = interrupt, OrdinarySingleTarget = ordinary, ActualContacts = observations.Count, QualifiedMovies = visuals.Count,
                ActualProfiles = observations.Select(contact => new { contact.PlayerIndex, contact.GroupOrdinal, contact.GroupCount,
                    contact.RawHits, contact.RawRank, contact.EffectiveModifier, contact.RawDamage }),
                Phase = game.State.Phase.ToString(), NextLegalRound = nextRound, Resolved = resolvedPath, SourcePacket = sourcePath,
                DeclaredAssistance = "Retained14669 assisted anchor; rebuild the listed ordinary Earth party with source curves/levels, HP/maxHP60000, Ki/maxKi65, BP/backup100; five physical cards1/8/style0. Declared holes and HP1 interruption only. Preserve Nappa, stock, RNG, clocks and position. Parent control changes Content identity only; its skipped movie completion clock is mirrored explicitly." });
        }

        Case("swapped-two", [1, 9], [0, 1]);
        Case("normal-three", [0, 10, 11], [0, 1, 2]);
        Case("normal-four", [0, 10, 11, 12], [0, 1, 2, 3]);
        Case("normal-five", [0, 10, 11, 12, 13], [0, 1, 2, 3, 4]);
        Case("sparse-seven-five-orders", [0, 1, 10, 11, 9, 12, 13], [0, 2, 3, 5, 6], [1]);
        Case("single-eligible-ordinary", [0, 10], [0], ordinary: true);
        Case("required-gohan-interruption", [9, 1], [0, 1], interrupt: true);
        Check(Hash(File.ReadAllBytes(beforePath)) == Hash(beforeBytes), "The retained original input remains unchanged.");
        return new { Passed = true, Checks = checks, SavedFutures = futures, RepresentativePublicRasters = rasters,
            SavedPcmChecks = pcmChecks, CompletionClockResets = resets, ContentIdentityRebindsForParent = contentRebinds,
            Cases = cases, SourcePackets = sourcePackets, AssistedNativeComponents = true, EarnedCampaignCheckpoint = false,
            FullSourceMoviesRerendered = 0, NewGameplaySourceExecution = false };
    }
}
