using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeRuntime.Tests;

public static class PcNativeDefenseBoostPlaybackChecks
{
    private static string Domain(PcSession game)
    {
        var node = JsonNode.Parse(game.Save())!.AsObject();
        foreach (var field in new[] { "Content", "Ticks", "FrameCounterOffset", "MotionAudioRelease",
            "NativeFiniteAudioReleases", "NativeEffectAudioHistory" }) node.Remove(field);
        if (node["Battle"] is JsonObject battle)
            foreach (var field in new[] { "NativeSkills", "NativeActionCompletions", "Presentation",
                "NativeGraphicsResidency", "NativeGraphicsResidencyUnavailable" }) battle.Remove(field);
        return node.ToJsonString();
    }

    private static string Rebind(string save, PcContent content)
    {
        var node = JsonNode.Parse(save)!.AsObject();
        node["Content"] = content.Identity;
        return node.ToJsonString();
    }

    public static object Run(PcContent content, PcContent parent, PcAudioBank audio, string outputDirectory)
    {
        if (Directory.Exists(outputDirectory)) throw new IOException("Choose a fresh defense-boost output folder.");
        Directory.CreateDirectory(outputDirectory);
        var checks = 0;
        var futures = 0;
        var pictures = 0;
        var pcmFrames = 0;
        var refusals = 0;
        var acquisitionRounds = 0;
        var observations = new List<object>();
        void Check(bool value, string message)
        {
            checks++;
            if (!value) throw new InvalidDataException(message);
        }
        void Tick(PcSession game)
        {
            game.TickBattleClock();
            game.TickMotionAudioRelease();
            game.TickBattlePresentation();
        }
        void Picture(PcSession game)
        {
            var save = game.Save();
            var hud = JsonSerializer.Serialize(game.BattleHud);
            var image = PcBattleRenderer.Render(game, includeTerrain: true);
            var caption = game.NativeBattleCaption();
            Check(game.Save() == save && JsonSerializer.Serialize(game.BattleHud) == hud,
                "Defense boost rendering and portrait observations leave gameplay and queues unchanged.");
            var loaded = PcSession.Restore(content, save);
            Check(loaded.Save() == save && PcBattleRenderer.Render(loaded, includeTerrain: true).AsSpan().SequenceEqual(image) &&
                JsonSerializer.Serialize(loaded.BattleHud) == hud &&
                (caption is null ? loaded.NativeBattleCaption() is null : loaded.NativeBattleCaption() is { } other && caption.AsSpan().SequenceEqual(other)),
                "Defense boost restores the same arena, caption and source portrait.");
            var mixer = new PcAudioMixer(audio) { Volume = 1 };
            var secondMixer = new PcAudioMixer(audio) { Volume = 1 };
            new PcBattleAudioPlayback(audio, mixer).Synchronize(game);
            new PcBattleAudioPlayback(audio, secondMixer).Synchronize(loaded);
            var pcm = new short[128];
            var secondPcm = new short[128];
            mixer.Mix(pcm);
            secondMixer.Mix(secondPcm);
            Check(pcm.AsSpan().SequenceEqual(secondPcm) && game.Save() == save && loaded.Save() == save,
                "Defense boost's saved finite/component sound seeks without changing resolved resources.");
            Tick(game);
            Tick(loaded);
            Check(game.Save() == loaded.Save(), "Defense boost has the exact saved next host tick.");
            futures++;
            pictures++;
            pcmFrames += pcm.Length / 2;
        }
        void Reject(PcSession game, Action<JsonObject> mutation)
        {
            var node = JsonNode.Parse(game.Save())!.AsObject();
            mutation(node);
            try { _ = PcSession.Restore(content, node.ToJsonString()); }
            catch (InvalidDataException) { refusals++; return; }
            throw new InvalidDataException("Malformed defense-boost prepass history was accepted.");
        }
        void Drain(PcSession game)
        {
            while (game.State.Battle is { } battle && battle.EventCursor < battle.Events.Count)
                game.AdvanceEvent();
        }
        PcSession Regional(PcContent owner, bool capture)
        {
            var game = PcSession.New(owner, skipOpening: true);
            game.State.TestAssisted = true;
            game.State.Map = 24;
            game.State.X = 432;
            game.State.Y = 184;
            game.State.WorldPlayerGroup = 2;
            game.State.Party = capture
                ? [PcFighter.Create(owner.Data, 49, 7, 36), PcFighter.Create(owner.Data, 9, 1, 20)]
                : [PcFighter.Create(owner.Data, 9, 1, 40)];
            var map = owner.Data.Map(24);
            var cameraX = Math.Clamp(432 - 128, 0, map.Width - 256) >> 8;
            var cameraY = Math.Clamp(184 - 120, 0, map.Height - 224) >> 8;
            Check(map.TerrainAt(432, 184) == 0 && map.Regions.Any(region => region.Groups.Contains(76) &&
                cameraX >= region.MinX && cameraX < ((region.MaxX + 1) & 255) &&
                cameraY >= region.MinY && cameraY < ((region.MaxY + 1) & 255)),
                "The component stands on real map24 ground in regional Lu2 encounter76's camera region.");
            game.BeginBattle(76);
            Check(game.State.Battle!.Enemies.Select(enemy => enemy.Id).SequenceEqual(new[] { 48, 39, 39, 39, 39 }),
                "Regional76 retains its actual Gur1/Lu2 enemy bodies and physical formations.");
            return game;
        }
        PcSession Enemy(ushort seed)
        {
            var game = Regional(parent, false);
            game.State.Party[0].Hp = game.State.Party[0].MaxHp = 60000;
            game.State.Party[0].Bp = 1;
            var battle = game.State.Battle!;
            foreach (var enemy in battle.Enemies)
            {
                enemy.Hp = enemy.MaxHp = 60000;
                enemy.Ki = 0;
                enemy.Bp = 5000;
                enemy.Status = 129;
                enemy.Style = 0;
                enemy.Attack = 1;
                enemy.Defense = 8;
                enemy.BattleRage = 0;
                enemy.BattleDefense = 40;
            }
            var actor = battle.Enemies[2];
            actor.Status = 0;
            actor.Ki = 6;
            actor.Style = 5;
            actor.Attack = actor.Defense = 8;
            battle.Enemies[4].BattleDefense = 250;
            game.State.Hand[0] = new(1, 8, 0);
            game.State.AttackRandom = seed;
            return game;
        }
        PcSession Acquired()
        {
            var game = Regional(parent, true);
            void Prepare(int captain)
            {
                foreach (var player in game.State.Party)
                {
                    player.Hp = player.MaxHp = 60000;
                    player.Ki = player.MaxKi = 300;
                    player.Bp = 1;
                    player.Status = 129;
                }
                game.State.Party[captain].Status = 0;
                game.State.Party[captain].Bp = 0x700000;
                foreach (var enemy in game.State.Battle!.Enemies)
                {
                    enemy.Hp = enemy.MaxHp = 60000;
                    enemy.Ki = enemy.MaxKi = 300;
                    enemy.Bp = 1;
                    enemy.Status = 129;
                    enemy.Attack = enemy.Defense = 1;
                    enemy.Style = 0;
                }
                game.State.Hand[0] = new(8, 8, 5);
            }
            Prepare(0);
            game.CommitRound([new(0, 0, 4, 0)]);
            acquisitionRounds++;
            Drain(game);
            game.ReorderParty([1, 0]);
            Prepare(1);
            game.CommitRound([new(1, 0, 4, 1)]);
            acquisitionRounds++;
            Drain(game);
            Check(game.State.Party[0] is { Id: 39, BodyChangeOrigin: 9 },
                "Two actual public Body Changes and a public reorder acquire Lu2 from the regional enemies.");
            foreach (var player in game.State.Party) player.Status = 129;
            var actor = game.State.Party[0];
            actor.Status = 0;
            actor.Bp = 5000;
            actor.BattleRage = 3;
            actor.Ki = 6;
            foreach (var enemy in game.State.Battle!.Enemies)
            {
                enemy.Status = 129;
                enemy.Ki = 0;
                enemy.Bp = 5000;
                enemy.Attack = 1;
                enemy.Defense = 8;
                enemy.Style = 0;
                enemy.BattleRage = 0;
                enemy.Level = actor.Level + 20;
                enemy.BattleDefense = 40;
            }
            game.State.Hand[0] = new(8, 8, 5);
            game.State.AttackRandom = 1;
            return game;
        }

        Check(content.NativeBattleGraphics is not null && parent.NativeBattleGraphics is null,
            "Use the native graphics module and its retained gameplay-only parent.");
        PcNativeEffectAudioData.ValidateBank(content.Data, audio);
        foreach (var name in new[] { "enemy-selected", "enemy-disjoint", "captured-player" })
        {
            var predecessor = name == "captured-player" ? Acquired() : Enemy((ushort)(name == "enemy-selected" ? 6 : 0));
            var original = predecessor.Save();
            File.WriteAllText(Path.Combine(outputDirectory, name + ".before.pcsave.json"), original);
            var game = PcSession.Restore(content, Rebind(original, content));
            var control = PcSession.Restore(parent, original);
            var order = new PcOrder(0, 0, name == "captured-player" ? 2 : 0, 0);
            if (name == "captured-player")
                Check(game.AvailableSkills(0, 0).Contains(2) && game.SkillCost(0, 0, 2) == 6 &&
                    game.BattleOrderTargets(0, 0, 2).Contains(0) && game.Data.ResolveAction(39, 2, 8).ActionId == 37,
                    "The real captured Lu2 menu accepts its affordable raw37 slot2 order.");
            var before = game.Save();
            game.CommitRound([order]);
            control.CommitRound([order]);
            var loadedBefore = PcSession.Restore(content, before);
            loadedBefore.CommitRound([order]);
            Check(game.Save() == loadedBefore.Save() && Domain(game) == Domain(control),
                "The native capture preserves all original round mechanics, resources, card shifts and both RNG streams.");
            futures++;
            var battle = game.State.Battle!;
            var index = battle.Events.FindIndex(value => value.Kind == PcBattleEventKind.DefenseBoost);
            Check(index >= 0 && battle.NativeSkills?.GetValueOrDefault(index) is { DefenseBoost: not null },
                "The actual defense event owns precontact working records and its observed random enemy recipient.");
            var request = battle.NativeSkills![index];
            var transition = request.DefenseBoost!;
            File.WriteAllText(Path.Combine(outputDirectory, name + ".request.json"), JsonSerializer.Serialize(request));
            File.WriteAllText(Path.Combine(outputDirectory, name + ".after.pcsave.json"), game.Save());
            Check(transition.RecipientIndex == (name == "enemy-selected" ? 2 : 4) &&
                transition.AttackSeed == (name == "enemy-selected" ? 6402 : name == "enemy-disjoint" ? 2652 : 652) &&
                battle.Events[index].Target == transition.RecipientIndex &&
                (request.EnemyAttacks ? battle.Enemies[request.Enemy] : game.State.Party[request.Player]).Ki == 0,
                "Source-qualified public casts retain selected/disjoint recipients and debit six Ki once.");
            var key = index.ToString();
            Reject(game, node => node["Battle"]!["NativeSkills"]![key]!.AsObject().Remove("DefenseBoost"));
            Reject(game, node => node["Battle"]!["NativeSkills"]![key]!["DefenseBoost"]!["AfterPrepassDefenseScale"] = 1);
            Reject(game, node => node["Battle"]!["NativeSkills"]![key]!["DefenseBoost"]!["RecipientIndex"] = 8);
            Check(PcSession.Restore(content, game.Save()).Save() == game.Save(), "Pending defense boost history restores canonically.");
            while (battle.EventCursor < index) { game.AdvanceEvent(); control.AdvanceEvent(); }
            game.BeginBattlePresentation();
            var headerSteps = 0;
            while (battle.Presentation?.NativeHeader is not null && headerSteps++ < 1800)
            {
                if (game.NativeSelectionGate is not null) game.ConfirmNativeSelection();
                if (headerSteps is 1 or 3) Picture(game); else Tick(game);
            }
            File.WriteAllText(Path.Combine(outputDirectory, name + ".entry.pcsave.json"), game.Save());
            Check(battle.Presentation is { NativeSkill: not null, NativeGraphics: not null },
                "The legal raw37 action enters the source44 immediate movie. " + game.NativeGraphicsUnavailableReason);
            var presentation = battle.Presentation!;
            var movie = presentation.NativeSkill!;
            var memory = new EffectVmMemory(presentation.NativeGraphics!.Entry.Memory);
            var selected = request.Enemies.Single(row => row.Index == request.Enemy);
            Check(memory.ReadByte(0xB7) == 0x44 && memory.ReadWord(0x2F) == transition.AttackSeed &&
                memory.ReadByte(0xE17 + transition.Formation * 32) == transition.AfterPrepassDefenseScale &&
                memory.ReadByte(0x1457) == selected.Record.DefenseScale &&
                memory.ReadByte(0x14D5) == transition.Identity &&
                memory.ReadByte(0x14D6) == (transition.Formation == selected.Formation ? 1 : 0) &&
                memory.ReadByte(0x1420) == transition.Identity && memory.ReadByte(0x153B) == 0 &&
                memory.ReadByte(0xB6) == (request.EnemyAttacks ? 4 : 3),
                "Private A34A entry binds the actual enemy recipient, old selected working defense, alias bit, portrait and source side.");
            Check(movie.Frames is > 0 and <= 1800 && presentation.PlayerIdentity == request.Party.Single(row => row.Index == request.Player).Record.CardId &&
                presentation.EnemyIdentity == selected.Record.CardId,
                "The native movie keeps the true working lanes separately from the random displayed recipient.");
            var audioPlayback = new PcBattleAudioPlayback(audio, new PcAudioMixer(audio));
            audioPlayback.Synchronize(game);
            Check(audioPlayback.NativeAudioStatus is "Available" or "AvailableComponents" or "Silent",
                "The actual Lu2 cue schedule has playable finite/component audio. " + audioPlayback.NativeAudioStatus);
            var domain = Domain(game);
            var beforeHud = battle.Hud!.Frames[index].Party[request.Player];
            var marks = new[] { 0, 1, movie.Frames / 2, movie.Frames - 1 }.Distinct().ToHashSet();
            for (var frame = 0; frame < movie.Frames; frame++)
            {
                if (marks.Contains(frame))
                {
                    var displayed = game.BattleHud.Party[request.Player];
                    Check(displayed.Hp == beforeHud.Hp && displayed.Ki == beforeHud.Ki && displayed.Bp == beforeHud.Bp &&
                        Domain(game) == domain, "The private recipient portrait leaves working HUD resources and real resolved state intact.");
                    Picture(game);
                }
                else Tick(game);
            }
            control.AdvanceEvent();
            var finalMemory = new EffectVmMemory(battle.NativeGraphicsResidency!.Memory);
            Check(finalMemory.ReadWord(0x14E4) == 0x50 && finalMemory.ReadByte(0x71B) == 0 &&
                finalMemory.ReadWord(0x726) == 0,
                "Source result50 finishes through its real timed FD caption without a confirmation input.");
            Check(Domain(game) == Domain(control) && battle.NativeGraphicsResidency is not null &&
                battle.NativeGraphicsResidencyUnavailable is null,
                "Natural completion applies the actual action journal once and preserves the normal continuation.");
            Drain(game);
            Drain(control);
            Check(PcSession.Restore(content, game.Save()).Save() == game.Save() && battle.Hud is null,
                "Retired defense history loads after the historical HUD has been released.");
            control.State.Ticks = game.State.Ticks;
            control.State.FrameCounterOffset = game.State.FrameCounterOffset;
            var next = (from player in game.PlanningPlayers
                        from card in Enumerable.Range(0, game.State.Hand.Count)
                        where game.AvailableSkills(player, card).Contains(0)
                        from target in game.BattleOrderTargets(player, card, 0)
                        select new PcOrder(player, card, 0, target)).FirstOrDefault();
            Check(next is not null, "The actual post-boost battle retains a legal normal combat order.");
            var nextSave = game.Save();
            game.CommitRound([next!]);
            control.CommitRound([next!]);
            var restoredNext = PcSession.Restore(content, nextSave);
            restoredNext.CommitRound([next!]);
            Check(Domain(game) == Domain(control) && game.Save() == restoredNext.Save(),
                "A following public normal round retains original damage, resources and saved RNG future.");
            futures++;
            observations.Add(new { Name = name, transition.RecipientIndex, transition.Formation,
                transition.Identity, transition.BeforeDefenseScale, transition.AfterPrepassDefenseScale,
                transition.AttackSeed, movie.Frames, movie.CueKey, HeaderSteps = headerSteps,
                EntryClock4F = movie.EntryClock4F, EntryClock51 = movie.EntryClock51 });
        }
        return new { Passed = true, Checks = checks, SavedFutures = futures, PublicPictures = pictures,
            ComparedPcmFrames = pcmFrames, MalformedHistoriesRejected = refusals, ActualCaptureRounds = acquisitionRounds,
            Cases = observations, ModuleSha256 = content.Data.NativeBattleGraphics!.Sha256,
            Assistance = "Inherited14268 component setup uses declared HP/BP/status/card/priority/seed preparation and real regional76 bodies. Ground coordinate432,184 replaces the old water seed. Captured player uses two real parent public Body Changes and reorder. Content identity rebind and clock-only parent comparison preserve the gameplay domain. No seeded recipient/result override or live mechanics replay.",
            CampaignAccepted = false, SourceCpuExecuted = false };
    }
}
