using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeRuntime.Tests;

public static class PcNativeMoonSupportChecks
{
    private const string MoonSha = "0E73FCEF3692AD7CC84CF85280A2009F837A23386ECB13C25F2CD63D20AC44DF";
    private const string NappaSha = "0F363DFAA153F41B54E2330CF2282AB9123FC67B047D60B93C7773673B3D4D75";
    private static string Sha(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));

    private static string Domain(PcSession game)
    {
        var node = JsonNode.Parse(game.Save())!.AsObject();
        foreach (var field in new[] { "Content", "Ticks", "FrameCounterOffset", "MotionAudioRelease",
            "NativeFiniteAudioReleases", "NativeEffectAudioHistory" }) node.Remove(field);
        if (node["Battle"] is JsonObject battle)
            foreach (var field in new[] { "NativeSkills", "NativeActionCompletions", "Presentation",
                "NativeGraphicsResidency", "NativeGraphicsResidencyUnavailable", "EventCursor", "Hud" }) battle.Remove(field);
        return node.ToJsonString();
    }

    public static object Run(PcContent content, PcContent parent, PcAudioBank audio,
        string moonPendingPath, string nappaBeforePath, string destination)
    {
        if (Directory.Exists(destination)) throw new IOException("Choose a fresh Moon support proof directory.");
        Directory.CreateDirectory(destination);
        var checks = 0;
        var futures = 0;
        var pictures = 0;
        var pcmSeeks = 0;
        var headerTicks = 0;
        var supportFrames = 0;
        var cues = Array.Empty<PcMotionCue>();
        void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidDataException(message);
        }
        var moon = File.ReadAllBytes(moonPendingPath);
        var nappa = File.ReadAllBytes(nappaBeforePath);
        Check(Sha(moon) == MoonSha && Sha(nappa) == NappaSha,
            "Use the unchanged retained public Moon pending and Nappa components.");
        Check(content.NativeBattleGraphics is not null && parent.NativeBattleGraphics is null,
            "Use native graphics and the module-absent gameplay control.");
        string Rebind(byte[] bytes, PcContent target)
        {
            var node = JsonNode.Parse(bytes)!.AsObject();
            node["Content"] = target.Identity;
            return node.ToJsonString();
        }
        var fixture = JsonSerializer.Deserialize<PcSave>(nappa)!;
        var game = PcSession.Restore(content, Rebind(moon, content));
        var control = PcSession.Restore(parent, Rebind(moon, parent));
        foreach (var owner in new[] { game, control })
        {
            Check(owner.State.TestAssisted && owner.State.Story is null && owner.State.Party[0].Id == 9 &&
                owner.State.Battle!.MoonPending && owner.State.Inventory.Count(item => item.Id == 20) == 1,
                "The real predecessor retains untransformed Gohan and its second held Moon.");
            // Public Run cancels the earlier queued support. Its real retained
            // random stream supplies the escape roll. No seed is assigned.
            Check(owner.CanAttemptRun && owner.TryRun() && owner.State.Phase == PcPhase.Field &&
                owner.State.Party[0].Id == 9, "The public predecessor exits before its queued transformation.");
            owner.State.Map = fixture.Map;
            owner.State.X = fixture.X;
            owner.State.Y = fixture.Y;
            owner.State.Flying = fixture.Flying;
            owner.State.WorldPlayerGroup = fixture.WorldPlayerGroup;
            owner.BeginBattle(20);
            var enemy = owner.State.Battle!.Enemies.Single();
            var reference = fixture.Battle!.Enemies.Single();
            Check(enemy.Id == 14 && reference.Id == 14, "The actual encounter creates Nappa.");
            // Reuse the declared enemy resource/card/AI assistance from14669.
            // Party records, held cards, stock and both random streams remain
            // the actual Moon predecessor's public Run successors.
            enemy.Hp = reference.Hp;
            enemy.MaxHp = reference.MaxHp;
            enemy.Bp = reference.Bp;
            enemy.Ki = reference.Ki;
            enemy.MaxKi = reference.MaxKi;
            enemy.Attack = reference.Attack;
            enemy.Defense = reference.Defense;
            enemy.Style = reference.Style;
            enemy.Status = reference.Status;
            enemy.ActionCursor = reference.ActionCursor;
        }
        Check(Domain(game) == Domain(control), "Both declared components share the same complete gameplay state.");
        File.WriteAllText(Path.Combine(destination, "before-item.pcsave.json"), game.Save());
        foreach (var owner in new[] { game, control })
        {
            var slot = owner.State.Inventory.FindIndex(item => item.Id == 20);
            var before = owner.Save();
            var copy = PcSession.Restore(owner.Content, before);
            var ticks = owner.State.Ticks;
            var attack = owner.State.AttackRandom;
            var defense = owner.State.DefenseRandom;
            var count = owner.State.Inventory.Count;
            owner.UseBattleItem(slot, -1);
            copy.UseBattleItem(slot, -1);
            Check(owner.Save() == copy.Save() && owner.State.Battle!.MoonPending &&
                owner.State.Inventory.Count == count - 1 && owner.State.Party[0].Id == 9 &&
                owner.State.Ticks == ticks && owner.State.AttackRandom == attack && owner.State.DefenseRandom == defense,
                "Actual item confirmation consumes one held Moon and preserves its canonical pending future.");
            futures++;
        }
        PcOrder[] orders = [new(1, 0, 0, 0)];
        Check(orders.All(order => game.AvailableSkills(order.Player, order.Card).Contains(order.Skill) &&
            game.BattleOrderTargets(order.Player, order.Card, order.Skill).Contains(order.Target)),
            "The retained Piccolo card provides its actual legal physical order.");
        var beforeRound = game.Save();
        game.CommitRound(orders);
        control.CommitRound(orders);
        var replay = PcSession.Restore(content, beforeRound);
        replay.CommitRound(orders);
        Check(replay.Save() == game.Save() && Domain(game) == Domain(control),
            "Moon native capture preserves the whole real round and its saved mechanical future.");
        futures++;
        var battle = game.State.Battle!;
        var moonEvent = battle.Events.FindIndex(value => value.Kind == PcBattleEventKind.Transformation);
        Check(moonEvent >= 0 && battle.Events.Count(value => value.Kind == PcBattleEventKind.Transformation) == 1 &&
            battle.Events[moonEvent] is { Actor: 0, EnemyActor: false, Target: 0, Action: 0, Damage: 0 } &&
            game.State.Party[0].Id == 16 && battle.NativeSkills?.GetValueOrDefault(moonEvent) is
                { Action: 0, Effect: 0x5A, MoonSupport: not null, OwnsGraphicsEntry: true },
            "The actual support is a self-targeted transformation with typed item5A graphics.");
        var transformed = game.State.Party[0].ToRecord(game.Data);
        File.WriteAllText(Path.Combine(destination, "round-pending.pcsave.json"), game.Save());
        void Tick(PcSession owner)
        {
            if (owner.NativeSelectionGate is { Kind: EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation })
                owner.ConfirmNativeSelection();
            owner.TickBattleClock();
            owner.TickMotionAudioRelease();
            owner.TickBattlePresentation();
        }
        void Sample()
        {
            var saved = game.Save();
            var pixels = PcBattleRenderer.Render(game, includeTerrain: true);
            var copy = PcSession.Restore(content, saved);
            Check(copy.Save() == saved && game.Save() == saved &&
                PcBattleRenderer.Render(copy, includeTerrain: true).AsSpan().SequenceEqual(pixels),
                "Moon header/effect images and historical roles restore without rendering mutations.");
            var mixer = new PcAudioMixer(audio) { Volume = 1 };
            var restoredMixer = new PcAudioMixer(audio) { Volume = 1 };
            new PcBattleAudioPlayback(audio, mixer).Synchronize(game);
            new PcBattleAudioPlayback(audio, restoredMixer).Synchronize(copy);
            var actual = new short[128];
            var restored = new short[128];
            mixer.Mix(actual);
            restoredMixer.Mix(restored);
            Check(actual.AsSpan().SequenceEqual(restored), "Saved Moon native PCM resumes at its exact current offset.");
            pcmSeeks++;
            pictures++;
            Tick(game);
            Tick(copy);
            Check(copy.Save() == game.Save(), "A saved Moon picture has the same next real host tick.");
            futures++;
        }
        while (battle.EventCursor < battle.Events.Count)
        {
            var index = battle.EventCursor;
            game.BeginBattlePresentation();
            var steps = 0;
            while (battle.Presentation is { } presentation && presentation.Event == index)
            {
                Check(++steps <= 20000, "The real support entry and result caption finish within the focused public budget.");
                var support = index == moonEvent;
                if (support && presentation.NativeHeader is not null)
                {
                    headerTicks++;
                    if (steps == 1) { Sample(); continue; }
                }
                if (support && presentation.NativeHeader is null)
                {
                    if (presentation.NativeSkill is null || presentation.NativeGraphics is null)
                        File.WriteAllText(Path.Combine(destination, "unavailable-entry.pcsave.json"), game.Save());
                    Check(presentation.NativeSkill is not null && presentation.NativeGraphics is not null &&
                        game.NativeGraphicsUnavailableReason is null,
                        "Moon uses its owned native immediate entry and actual result tail. " +
                        game.NativeGraphicsUnavailableReason + " Resident: " + battle.NativeGraphicsResidencyUnavailable +
                        " Shadow: " + presentation.NativeGraphics?.UnavailableReason);
                    supportFrames = presentation.Frames;
                    var playback = presentation.NativeSkill!;
                    if (playback.ReleaseClip is { } releaseClip)
                        cues = game.Data.BattleArtwork!.Skills!.Clips[releaseClip].Motion.Cues;
                    else if (playback.Audio is { } finiteAudio)
                        cues = game.Data.NativeFiniteAudio!.Resolve(finiteAudio).Cues;
                    else if (playback.ComponentAudioRun is { } run)
                        cues = game.State.NativeEffectAudioHistory!.Runs[run].Cues;
                    else
                        throw new InvalidDataException("Moon's native sound requests have no saved audio owner.");
                    if (presentation.Frame is 0 or 1 or 203 or 204 or 208 or 346 or 347 ||
                        presentation.Frame == presentation.Frames - 1) { Sample(); continue; }
                }
                Tick(game);
            }
            if (index == moonEvent)
            {
                Check(battle.NativeGraphicsResidency is { } resident && battle.NativeGraphicsResidencyUnavailable is null,
                    "Natural support completion commits its actual private graphics exit.");
                var memory = battle.NativeGraphicsResidency!.Memory;
                Check(memory[0xB01] == transformed.CardId && memory[0x1401] == transformed.CardId &&
                    memory[0x14C5] == 0 && memory[0x14C6] == 0 && memory[0x71B] == 0,
                    "The support exit retains its actual form, fixed source opponent role and completed result caption.");
            }
        }
        Check(supportFrames > 0 && cues.Any(cue => cue.Command == 27) && cues.Any(cue => cue.Command == 155),
            "The real actor transformation and result emit both retained source sound requests.");
        while (control.State.Battle!.EventCursor < control.State.Battle.Events.Count) control.AdvanceEvent();
        Check(Domain(game) == Domain(control) && PcSession.Restore(content, game.Save()).Save() == game.Save(),
            "Retired support history preserves mechanics and canonical saves.");
        var nextPlayer = game.PlanningPlayers.First();
        var nextTarget = game.BattleOrderTargets(nextPlayer, 0, 0).First();
        PcOrder[] next = [new(nextPlayer, 0, 0, nextTarget)];
        control.State.Ticks = game.State.Ticks;
        control.State.FrameCounterOffset = game.State.FrameCounterOffset;
        var nextBefore = game.Save();
        game.CommitRound(next);
        control.CommitRound(next);
        var nextCopy = PcSession.Restore(content, nextBefore);
        nextCopy.CommitRound(next);
        Check(nextCopy.Save() == game.Save() && Domain(game) == Domain(control),
            "The actual next legal order retains gameplay and saved continuation after giant support.");
        futures++;
        Check(Sha(File.ReadAllBytes(moonPendingPath)) == MoonSha && Sha(File.ReadAllBytes(nappaBeforePath)) == NappaSha,
            "Both retained input files remain unchanged.");
        return new { Passed = true, Checks = checks, SavedFutures = futures, Pictures = pictures,
            PcmSeeks = pcmSeeks, HeaderTicks = headerTicks, SupportFrames = supportFrames, Cues = cues,
            Assistance = new { EarnedCampaign = false, ExistingMoonComponent = true,
                PublicRunWithRetainedRandom = true, NappaVenueResourcesCardsAiFrom14669 = true,
                PartyCardStockRandomAssigned = false, GameplayReplayedByGraphics = false },
            InputMoonSha256 = MoonSha, InputNappaSha256 = NappaSha };
    }
}
