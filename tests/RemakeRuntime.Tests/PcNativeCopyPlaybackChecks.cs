using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeRuntime.Tests;

public static class PcNativeCopyPlaybackChecks
{
    private static string Sha(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));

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

    private static string Rebind(byte[] bytes, PcContent content)
    {
        var node = JsonNode.Parse(bytes)!.AsObject();
        node["Content"] = content.Identity;
        return node.ToJsonString();
    }

    public static object Run(PcContent content, PcContent parent, PcAudioBank audio,
        string fixtureManifest, string outputDirectory)
    {
        if (Directory.Exists(outputDirectory)) throw new IOException("Choose a fresh Copy playback folder.");
        Directory.CreateDirectory(outputDirectory);
        var checks = 0;
        var futures = 0;
        var pictures = 0;
        var pcmComparisons = 0;
        var refusals = 0;
        var observed = new List<object>();
        void Check(bool value, string message)
        {
            if (!value) throw new InvalidDataException(message);
            checks++;
        }
        void Tick(PcSession game)
        {
            game.TickBattleClock();
            game.TickMotionAudioRelease();
            game.TickBattlePresentation();
        }
        void Reject(PcSession game, Action<JsonObject> change)
        {
            var node = JsonNode.Parse(game.Save())!.AsObject();
            change(node);
            try { _ = PcSession.Restore(content, node.ToJsonString()); }
            catch (InvalidDataException) { refusals++; return; }
            throw new InvalidDataException("Invalid captured Copy history was accepted.");
        }
        void Picture(PcSession game)
        {
            var before = game.Save();
            var hud = JsonSerializer.Serialize(game.BattleHud);
            var pixels = PcBattleRenderer.Render(game, includeTerrain: true);
            var caption = game.NativeBattleCaption();
            Check(game.Save() == before && JsonSerializer.Serialize(game.BattleHud) == hud,
                "Copy picture/caption/HUD reads leave the real battle and source queue unchanged.");
            var restored = PcSession.Restore(content, before);
            Check(restored.Save() == before && PcBattleRenderer.Render(restored, includeTerrain: true)
                .AsSpan().SequenceEqual(pixels) && JsonSerializer.Serialize(restored.BattleHud) == hud &&
                ((caption is null && restored.NativeBattleCaption() is null) || caption is not null &&
                 restored.NativeBattleCaption() is { } other && caption.AsSpan().SequenceEqual(other)),
                "Copy restores the exact same-frame body, caption and display fields.");
            var firstMixer = new PcAudioMixer(audio) { Volume = 1 };
            var restoredMixer = new PcAudioMixer(audio) { Volume = 1 };
            new PcBattleAudioPlayback(audio, firstMixer).Synchronize(game);
            new PcBattleAudioPlayback(audio, restoredMixer).Synchronize(restored);
            var firstPcm = new short[128];
            var restoredPcm = new short[128];
            firstMixer.Mix(firstPcm);
            restoredMixer.Mix(restoredPcm);
            Check(firstPcm.AsSpan().SequenceEqual(restoredPcm), "Copy sound seeks identically after restore.");
            Check(game.Save() == before && restored.Save() == before, "Copy sound seeking is read-only.");
            pcmComparisons += firstPcm.Length / 2;
            Tick(game);
            Tick(restored);
            Check(game.Save() == restored.Save(), "A saved Copy picture has the exact next host-tick future.");
            futures++;
            pictures++;
        }

        Check(content.NativeBattleGraphics is not null && parent.NativeBattleGraphics is null,
            "Compare the new native module against an otherwise retained module-absent gameplay parent.");
        PcNativeEffectAudioData.ValidateBank(content.Data, audio);
        var manifestBytes = File.ReadAllBytes(fixtureManifest);
        using var document = JsonDocument.Parse(manifestBytes);
        var fixtures = document.RootElement.EnumerateArray().ToArray();
        foreach (var self in new[] { false, true })
        {
            var prefix = self ? "self5-chosen28-latch1" : "ally1-chosen5-latch1";
            var fixture = fixtures.Single(row => row.GetProperty("Name").GetString() == prefix);
            var beforePath = fixture.GetProperty("BeforeSave").GetString()!;
            var bytes = File.ReadAllBytes(beforePath);
            Check(Sha(bytes) == fixture.GetProperty("BeforeSha256").GetString(),
                "Use the exact retained public double-BodyChange acquisition predecessor.");
            var game = PcSession.Restore(content, Rebind(bytes, content));
            var control = PcSession.Restore(parent, Rebind(bytes, parent));
            Check(Domain(game) == Domain(control) && game.State.TestAssisted,
                "Both loaders preserve the retained assisted acquisition domain.");
            var chosenTarget = 2;
            var menu = game.AvailableSkills(0, 0).ToArray();
            var targets = game.BattleOrderTargets(0, 0, 1).ToArray();
            var action = game.Data.ResolveAction(game.State.Party[0].Id, 1, game.State.Hand[0].Attack);
            var setup = new { Actor = game.State.Party[0].Id, game.State.Party[0].Ki,
                Card = game.State.Hand[0], Menu = menu, Targets = targets,
                action.ActionId, action.KiCost, ChosenTarget = chosenTarget,
                EnemyIds = game.State.Battle!.Enemies.Select(enemy => enemy.Id).ToArray() };
            File.WriteAllText(Path.Combine(outputDirectory, prefix + ".setup.json"), JsonSerializer.Serialize(setup));
            Check(game.State.Party[0].Id == 5 && game.State.Party[0].Ki == 10 &&
                action.ActionId == 64 && action.KiCost == 10 && menu.Contains(1),
                "The actual acquired Imite publicly owns affordable Copy: " + JsonSerializer.Serialize(setup));
            // Two real Body Changes leave BOTH slots0/1 as49. Slot2 retains
            // Imite5 and supplies the legal non-Scene19 opposing lane.
            Check(setup.EnemyIds.SequenceEqual(new[] { 49, 49, 5, 28, 28 }) &&
                game.State.Battle.Enemies[chosenTarget].Id == 5 && targets.Contains(chosenTarget) &&
                control.AvailableSkills(0, 0).Contains(1) &&
                control.BattleOrderTargets(0, 0, 1).Contains(chosenTarget),
                "Both public menus accept the real remaining Imite at physical slot2: " + JsonSerializer.Serialize(setup));
            // Only the legal chosen opponent changes. All retained source/target
            // stats, cards, inventory, queued status, RNG and both clocks remain intact.
            var order = new PcOrder(0, 0, 1, chosenTarget);
            var original = game.Save();
            game.CommitRound([order]);
            control.CommitRound([order]);
            var reloadedBefore = PcSession.Restore(content, original);
            reloadedBefore.CommitRound([order]);
            Check(game.Save() == reloadedBefore.Save() && Domain(game) == Domain(control),
                "Copy has exactly the parent resources, target history, RNG and whole-round outcome.");
            var battle = game.State.Battle!;
            var eventIndex = battle.Events.FindIndex(value => value.Kind == PcBattleEventKind.Copy && !value.EnemyActor);
            Check(eventIndex >= 0 && battle.NativeSkills?.GetValueOrDefault(eventIndex) is { Copy: { } },
                "The public Copy event retains its actual precontact records and observed post-copy actor.");
            var request = battle.NativeSkills![eventIndex];
            var copy = request.Copy!;
            File.WriteAllText(Path.Combine(outputDirectory, prefix + ".request.json"), JsonSerializer.Serialize(request));
            File.WriteAllText(Path.Combine(outputDirectory, prefix + ".after.pcsave.json"), game.Save());
            Check(copy.SourceIndex == fixture.GetProperty("ExpectedSourceIndex").GetInt32() &&
                copy.ActorAfter.CardId == game.State.Party[0].Id && game.State.Party[0].Ki == 0 &&
                battle.Events[eventIndex].Target == chosenTarget && request.Enemies.Single(row => row.Index == chosenTarget).Record.CardId == 5,
                "The friendly physical source and opposing chosen lane keep their distinct real roles.");
            // Retain the old qualified Scene19 route separately. No old movie
            // is rerendered here; it must still win lookup after its real header.
            var staticControl = PcSession.Restore(content, Rebind(bytes, content));
            staticControl.CommitRound([new PcOrder(0, 0, 1, fixture.GetProperty("SelectedEnemy").GetInt32())]);
            var staticBattle = staticControl.State.Battle!;
            while (staticBattle.Events[staticBattle.EventCursor].Kind != PcBattleEventKind.Copy)
                staticControl.AdvanceEvent();
            var visual = staticBattle.SkillVisuals?.GetValueOrDefault(staticBattle.EventCursor);
            Check(visual?.Scene == PcCopyPresentationContext.Scene, "The old qualified Copy track stays recorded.");
            staticControl.BeginBattlePresentation();
            for (var header = 0; staticBattle.Presentation?.NativeHeader is not null && header < 1800; header++)
            {
                if (staticControl.NativeSelectionGate is { }) staticControl.ConfirmNativeSelection();
                Tick(staticControl);
            }
            Check(staticBattle.Presentation is { SkillClip: not null, NativeSkill: null },
                "The existing qualified Scene19 presentation retains priority over the new native movie.");
            var key = eventIndex.ToString();
            Reject(game, node => node["Battle"]!["NativeSkills"]![key]!["Copy"]!["SourceIndex"] = 8);
            Reject(game, node => node["Battle"]!["NativeSkills"]![key]!["Copy"]!["ActorAfter"]!["CardId"] = 49);
            Reject(game, node => node["Battle"]!["NativeSkills"]![key]!.AsObject().Remove("Copy"));
            while (battle.EventCursor < eventIndex) { game.AdvanceEvent(); control.AdvanceEvent(); }
            game.BeginBattlePresentation();
            var headerSteps = 0;
            while (battle.Presentation?.NativeHeader is not null && headerSteps++ < 1800)
            {
                if (game.NativeSelectionGate is { }) game.ConfirmNativeSelection();
                if (headerSteps is 1 or 3) Picture(game); else Tick(game);
                control.TickBattleClock();
                control.TickMotionAudioRelease();
            }
            File.WriteAllText(Path.Combine(outputDirectory, prefix + ".entry.pcsave.json"), game.Save());
            Check(battle.Presentation is { NativeSkill: not null, SkillClip: null, MotionClip: null },
                "The legal non-Scene19 Copy choice uses its real immediate native entry: " + game.NativeGraphicsUnavailableReason);
            var movie = battle.Presentation!.NativeSkill!;
            var frames = movie.Frames;
            var morphFrame = -1;
            var beforeHud = battle.Hud!.Frames[eventIndex].Party[0];
            for (var frame = 0; frame < frames; frame++)
            {
                var display = game.BattleHud.Party[0];
                if (display.Id == copy.ActorAfter.CardId && display.Hp == copy.ActorAfter.CurrentHp &&
                    display.Bp == copy.ActorAfter.BaseBattlePower && morphFrame < 0) morphFrame = frame;
                Check(display.Ki == beforeHud.Ki && game.State.Party[0].Ki == 0 && Domain(game) == Domain(control),
                    "The morph displays private HP/BP/body while resolved Ki and whole-round resources stay separate.");
                if (frame is 0 or 108 or 228 or 229 || frame == frames - 1) Picture(game); else Tick(game);
                control.TickBattleClock();
                control.TickMotionAudioRelease();
            }
            control.AdvanceEvent();
            Check(morphFrame > 0 && battle.NativeGraphicsResidency is not null &&
                battle.NativeGraphicsResidencyUnavailable is null && Domain(game) == Domain(control),
                "The actual3D morph and journal completion preserve the private resident artwork for continuation.");
            while (battle.EventCursor < battle.Events.Count) { game.AdvanceEvent(); control.AdvanceEvent(); }
            Check(PcSession.Restore(content, game.Save()).Save() == game.Save() && battle.Hud is null,
                "Retired Copy history restores canonically after its historical HUD is released.");
            // Match the graphics-only elapsed/reset clocks before the next real
            // round. Source RNG and all resources already match exactly.
            control.State.Ticks = game.State.Ticks;
            control.State.FrameCounterOffset = game.State.FrameCounterOffset;
            var next = (from player in game.PlanningPlayers
                        from card in Enumerable.Range(0, game.State.Hand.Count)
                        where game.AvailableSkills(player, card).Contains(0)
                        from target in game.BattleOrderTargets(player, card, 0)
                        select new PcOrder(player, card, 0, target)).FirstOrDefault();
            Check(next is not null, "The actual copied roster retains a legal next combat order.");
            var nextSave = game.Save();
            game.CommitRound([next!]);
            control.CommitRound([next!]);
            var savedNext = PcSession.Restore(content, nextSave);
            savedNext.CommitRound([next!]);
            Check(Domain(game) == Domain(control) && savedNext.Save() == game.Save(),
                "The next ordinary public round preserves original resources and random futures.");
            futures++;
            observed.Add(new { Name = prefix, Source = copy.SourceIndex, Copied = copy.ActorAfter.CardId, ChosenTarget = chosenTarget,
                Frames = frames, MorphFrame = morphFrame, movie.CueKey, HeaderSteps = headerSteps,
                Entry4F = movie.EntryClock4F, Entry51 = movie.EntryClock51 });
            Check(Sha(File.ReadAllBytes(beforePath)) == fixture.GetProperty("BeforeSha256").GetString(),
                "The retained acquired-Imite fixture remains byte-for-byte unchanged.");
        }
        return new { Passed = true, Checks = checks, SavedFutures = futures, PublicPictures = pictures,
            ComparedPcmFrames = pcmComparisons, MalformedHistoriesRejected = refusals, Cases = observed,
            FixtureManifestSha256 = Sha(manifestBytes), ModuleSha256 = content.Data.NativeBattleGraphics!.Sha256,
            Assistance = "Retained assisted actual repeated BodyChange/reorder Imite acquisition; only legal chosen foe2 (the actual remaining Imite) changed. Content identity rebound for the unchanged gameplay parent. No new HP/card/roster/RNG/status edits.",
            CampaignAccepted = false, SourceCpuExecuted = false };
    }
}
