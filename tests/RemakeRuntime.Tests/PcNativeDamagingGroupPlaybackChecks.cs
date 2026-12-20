using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeRuntime.Tests;

public static class PcNativeDamagingGroupPlaybackChecks
{
    private const string LaunchSha = "7C9E3E92C73044472D2D1EA7957D7DE73DFD17F111E699F14130EEC28CEA99BC";
    private const string ScatterSha = "4E9743C6DA0A68685D72C101441399A84C83B2EF0295F7CA865280AF005DDB99";

    private static string Sha(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));

    private static string Domain(PcSession game)
    {
        var root = JsonNode.Parse(game.Save())!.AsObject();
        foreach (var field in new[] { "Content", "MotionAudioRelease", "NativeFiniteAudioReleases", "NativeEffectAudioHistory" })
            root.Remove(field);
        if (root["Battle"] is JsonObject battle)
            foreach (var field in new[] { "NativeSkills", "NativeActionCompletions", "Presentation",
                "NativeGraphicsResidency", "NativeGraphicsResidencyUnavailable" }) battle.Remove(field);
        return root.ToJsonString();
    }

    public static object Run(PcContent content, PcContent parent, string launchFixture,
        string scatterFixture, string freshPrefix)
    {
        var checks = 0;
        var futures = 0;
        var pictures = 0;
        var audio = new List<object>();
        var contacts = new List<object>();
        string? activeSave = null;
        void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidDataException(message);
            checks++;
        }
        void Artifact(string suffix, string text)
        {
            var path = Path.GetFullPath(freshPrefix + suffix);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
            stream.Write(Encoding.UTF8.GetBytes(text));
        }
        static void Tick(PcSession game)
        {
            if (game.NativeSelectionGate is not null) game.ConfirmNativeSelection();
            game.TickBattleClock();
            game.TickMotionAudioRelease();
            game.TickBattlePresentation();
        }
        static void ResetControlCompletionClock(PcSession control)
        {
            var reset = (control.FrameCounter & 0xFFF9) | 2;
            control.State.FrameCounterOffset = unchecked((ushort)(reset - control.State.Ticks));
        }

        var bytes = File.ReadAllBytes(launchFixture);
        Check(Sha(bytes) == LaunchSha, "Use the retained public Launch-enabled Piccolo predecessor.");
        Check(content.NativeBattleGraphics is not null && parent.NativeBattleGraphics is null,
            "The current archive supplies the native module and the control archive has no module.");
        var game = PcSession.Restore(content, Encoding.UTF8.GetString(bytes));
        var control = PcSession.Restore(parent, Encoding.UTF8.GetString(bytes));
        Check(game.State.TestAssisted && game.State.Party is [{ Id: 1, Hp: 50000, Ki: 200 }] &&
            game.State.Battle is { Encounter: 18, Round: 1 } &&
            game.State.Battle.Enemies.Select(enemy => enemy.FormationSlot).SequenceEqual(new[] { 4, 0, 2 }) &&
            (game.State.Party[0].ToRecord(game.Data).SlotFlags & 16) != 0 && Domain(game) == Domain(control),
            "Both copies retain the actual already-used Launch marker and three physical enemy formations.");

        // The retained component used a Ki card with Attack8. Attack5 selects
        // Piccolo's ordinary middle-card beam. This is the only new assistance.
        var previousCard = game.State.Hand[0];
        game.State.Hand[0] = new(5, previousCard.Defense, 5);
        control.State.Hand[0] = game.State.Hand[0];
        var slot = game.SupportedSkills(1).Where(candidate => candidate != 0 &&
            game.Data.ResolveAction(1, candidate, 5).ActionId == 7).Select(candidate => (int?)candidate).FirstOrDefault();
        Check(slot is not null && game.AvailableSkills(0, 0).Contains(slot.Value) &&
            game.BattleOrderTargets(0, 0, slot.Value).Contains(PcSession.AllBattleTargets) &&
            control.BattleOrderTargets(0, 0, slot.Value).Contains(PcSession.AllBattleTargets),
            "The public menu offers raw7 to every opponent through the retained Launch effect.");
        var order = new PcOrder(0, 0, slot!.Value, PcSession.AllBattleTargets);
        var before = game.Save();
        var inventory = JsonSerializer.Serialize(game.State.Inventory);
        var ki = game.State.Party[0].Ki;
        var cost = game.SkillCost(0, 0, slot.Value);
        Artifact(".before.pcsave.json", before);
        game.CommitRound([order]);
        control.CommitRound([order]);
        Artifact(".round.pcsave.json", game.Save());
        Artifact(".events.json", JsonSerializer.Serialize(game.State.Battle!.Events));
        Check(Domain(game) == Domain(control) && game.State.Party[0].Ki == ki - cost &&
            JsonSerializer.Serialize(game.State.Inventory) == inventory,
            "The public AOE pays Ki once and preserves all mechanics, stock, cards and random states.");
        var copy = PcSession.Restore(content, before);
        copy.CommitRound([order]);
        Check(copy.Save() == game.Save(), "The real public grouped round has an exact restored future.");
        futures++;

        var battle = game.State.Battle!;
        var header = battle.Events.FindIndex(value => value.Kind == PcBattleEventKind.GroupAttack &&
            !value.EnemyActor && value.Actor == 0 && value.Action == 7);
        var actual = battle.Events.Select((value, index) => (Value: value, Index: index)).Where(row =>
            row.Value.Kind == PcBattleEventKind.Damage && !row.Value.EnemyActor && row.Value.Actor == 0 &&
            row.Value.Action == 7).ToArray();
        Check(header >= 0 && actual.Length == 3 && actual.Select(row =>
            battle.Enemies[row.Value.Target].FormationSlot).SequenceEqual(new[] { 0, 2, 4 }),
            "One legal cast visits all three eligible opponents in source formation order.");
        Check(actual.All(row => battle.NativeSkills?.GetValueOrDefault(row.Index) is { Group: not null } request &&
            request.Action == 7 && request.Group.HeaderEvent == header && request.Group.Count == 3 &&
            request.Result.Flow == request.Group.SourceFlow(request.Action, request.Result.RepeatCount)),
            "Every actual damage contact captures its original grouped entry and source attack-scale flow.");
        Check(actual.Select(row => battle.NativeSkills![row.Index].Group!.Ordinal).SequenceEqual(new[] { 0, 1, 2 }),
            "Captured first/rest coordinates retain the public resolver's contact ordinal.");

        var headerChecked = false;
        while (battle.EventCursor < battle.Events.Count)
        {
            var index = battle.EventCursor;
            if (index != header && !actual.Any(row => row.Index == index))
            {
                game.AdvanceEvent();
                control.AdvanceEvent();
                continue;
            }
            game.BeginBattlePresentation();
            if (index == header)
            {
                control.BeginBattlePresentation();
                Check(battle.Presentation is { Event: var at, Frames: 42, NativeSkill: null } && at == header &&
                    control.State.Battle!.Presentation?.Frames == 42,
                    "Ordinary grouped Ki keeps the existing separate 42-frame header.");
                while (battle.Presentation?.Event == index)
                {
                    Tick(game);
                    Tick(control);
                }
                Check(Domain(game) == Domain(control), "The existing header preserves both live clocks and gameplay.");
                headerChecked = true;
                continue;
            }
            var request = battle.NativeSkills![index];
            var presentation = battle.Presentation!;
            Check(presentation.NativeSkill is { } && presentation.SkillClip is null && presentation.MotionClip is null &&
                presentation.NativeGraphics is { } && game.NativeGraphicsUnavailableReason is null,
                "Production dispatch selects the general native grouped program for this unowned ordinary beam.");
            var checkpoint = presentation.NativeSkill!;
            var savedEntry = presentation.NativeGraphics!.Entry;
            var entry = new DbzLotss.RemakeCore.Content.Effects.EffectBattleGraphicsResidency(
                savedEntry.Memory, savedEntry.Vram, savedEntry.Cgram, savedEntry.Oam,
                savedEntry.VramControl, savedEntry.VramAddress, savedEntry.HdmaEnable,
                savedEntry.OamPorts, savedEntry.Screens, savedEntry.Tiles);
            var prepared = PcNativeSelectedSkillMovie.PrepareInitialized(content.NativeBattleGraphics!, request, entry, 1800);
            Check(prepared.Movie is { } && prepared.Movie.Frames == presentation.Frames &&
                checkpoint.RequestSha256 == request.Identity(),
                "The initialized source group entry prepares independently with its captured actual result.");
            var movie = prepared.Movie!;
            if (activeSave is null)
            {
                activeSave = Path.GetFullPath(freshPrefix + ".active-native.pcsave.json");
                Artifact(".active-native.pcsave.json", game.Save());
            }
            var samples = new[] { 0, Math.Min(10, movie.Frames - 1), movie.Frames / 2, movie.Frames - 1 }.ToHashSet();
            for (var frame = 0; frame < movie.Frames; frame++)
            {
                Check(battle.Presentation?.Frame == frame, "The current group contact advances once per host step.");
                PcSession? restored = null;
                if (samples.Contains(frame))
                {
                    var saved = game.Save();
                    var pixels = PcBattleRenderer.Render(game, includeTerrain: true);
                    Check(pixels.AsSpan().SequenceEqual(movie.Render(frame)) && game.Save() == saved,
                        "Public rendering uses the native body/arena program without mutating gameplay.");
                    restored = PcSession.Restore(content, saved);
                    Check(restored.Save() == saved && PcBattleRenderer.Render(restored, includeTerrain: true).AsSpan().SequenceEqual(pixels),
                        "First/rest native pictures and private graphics continuity survive save/restore.");
                    Tick(restored);
                    pictures++;
                }
                if (frame == movie.Frames - 1) ResetControlCompletionClock(control);
                Tick(game);
                control.TickBattleClock();
                control.TickMotionAudioRelease();
                if (frame == movie.Frames - 1) control.AdvanceEvent();
                if (restored is not null)
                {
                    Check(restored.Save() == game.Save(), "Restoring a sampled grouped frame preserves the next host step.");
                    futures++;
                }
                Check(Domain(game) == Domain(control),
                    "Native pictures preserve the entire world domain and independently matched completion clock.");
            }
            audio.Add(new { Event = index, checkpoint.CueKey, checkpoint.ReleaseClip, checkpoint.ComponentAudioRun,
                MissingCommands = game.State.NativeEffectAudioHistory?.Plan().MissingCommands.ToArray() ?? [] });
            contacts.Add(new { Event = index, request.Action, request.Group, request.Player, request.Enemy, request.Result,
                movie.Frames, checkpoint.EntryClock4F, checkpoint.EntryClock51 });
        }
        Check(headerChecked && contacts.Count == 3 && battle.Hud is null && Domain(game) == Domain(control),
            "All targets finish naturally and retire their historical HUD without losing the round.");
        Check(PcSession.Restore(content, game.Save()).Save() == game.Save(),
            "Consumed grouped requests restore canonically after the HUD is retired.");
        var next = (from player in game.PlanningPlayers
                    from card in Enumerable.Range(0, game.State.Hand.Count)
                    where game.AvailableSkills(player, card).Contains(0)
                    from target in game.BattleOrderTargets(player, card, 0)
                    select new PcOrder(player, card, 0, target)).FirstOrDefault();
        Check(next is not null && control.BattleOrderTargets(next.Player, next.Card, next.Skill).Contains(next.Target),
            "Both sessions offer the same next legal public order.");
        var nextBefore = game.Save();
        game.CommitRound([next!]);
        control.CommitRound([next!]);
        var nextCopy = PcSession.Restore(content, nextBefore);
        nextCopy.CommitRound([next!]);
        Check(Domain(game) == Domain(control) && nextCopy.Save() == game.Save(),
            "The next legal round keeps resources, random states and exact saved continuation.");
        futures++;
        Artifact(".next-round.pcsave.json", game.Save());

        // Existing Scene18 owns its qualified Scatter first contact, including
        // its header. Verify its priority on the retained original public order.
        var scatterBytes = File.ReadAllBytes(scatterFixture);
        Check(Sha(scatterBytes) == ScatterSha, "Use the retained qualified public Scatter fixture.");
        using var scatter = JsonDocument.Parse(scatterBytes);
        var scatterBefore = File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(scatterFixture))!, "before.pcsave.json"));
        Check(Sha(scatterBefore) == scatter.RootElement.GetProperty("BeforeSha256").GetString(),
            "The retained Scatter predecessor has its original exact hash.");
        var staticGame = PcSession.Restore(content, Encoding.UTF8.GetString(scatterBefore));
        staticGame.CommitRound(scatter.RootElement.GetProperty("Orders").Deserialize<PcOrder[]>()!);
        var staticBattle = staticGame.State.Battle!;
        var staticHeader = staticBattle.Events.FindIndex(value => value.Kind == PcBattleEventKind.GroupAttack && value.Action == 18);
        Check(staticHeader >= 0, "The retained public order still creates its real Scatter group.");
        while (staticBattle.EventCursor < staticHeader) staticGame.AdvanceEvent();
        staticGame.BeginBattlePresentation();
        Check(staticBattle.Presentation?.Event == staticHeader + 1 && staticBattle.Presentation.SkillClip is { } clip &&
            content.Data.BattleArtwork!.Skills!.Tracks.Any(track => track.Scene == 18 && track.Clip == clip) &&
            staticBattle.Presentation.NativeSkill is null,
            "Scene18 still skips its owned header and keeps exact static priority over generalized group capture.");
        Check(Sha(File.ReadAllBytes(launchFixture)) == LaunchSha && Sha(File.ReadAllBytes(scatterFixture)) == ScatterSha,
            "Both retained fixtures remain immutable.");
        return new
        {
            Passed = true, Checks = checks, SavedFutures = futures, PublicPictures = pictures,
            PublicRounds = 2, HeaderFrames = 42, NativeContacts = contacts, AudioDiagnostics = audio,
            ExistingScene18Priority = true, ActiveNativeSave = activeSave,
            Assistance = new { InheritedLaunchComponent = true, EarnedCampaign = false,
                AdditionalHandAttackBefore = previousCard.Attack, AdditionalHandAttackAfter = 5,
                NewRosterEdits = false, NewItemEdits = false, NewStatEdits = false,
                NewRandomEdits = false, ForcedResult = false, ForcedEncounter = false }
        };
    }
}
