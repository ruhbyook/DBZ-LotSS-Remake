using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeRuntime.Tests;

public sealed record PcNativeBodySwitchPlaybackInput(string RetainedBefore, string InputSha256, PcOrder[] Orders)
{
    public bool DrainRetainedEvents { get; init; }
}

public static class PcNativeBodySwitchPlaybackChecks
{
    public static object RunConfigured(PcContent content, PcContent parent, PcAudioBank audio,
        string inputConfig, string outputDirectory)
    {
        var input = JsonSerializer.Deserialize<PcNativeBodySwitchPlaybackInput>(File.ReadAllText(inputConfig))
            ?? throw new InvalidDataException("Missing Body Switch public input.");
        if (Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(input.RetainedBefore))) != input.InputSha256)
            throw new InvalidDataException("Body Switch retained predecessor differs from its pinned input.");
        return Run(content,parent,audio,input.RetainedBefore,input.Orders,outputDirectory,input.DrainRetainedEvents);
    }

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

    public static object Run(PcContent content, PcContent parent, PcAudioBank audio,
        string retainedBefore, PcOrder[] orders, string outputDirectory, bool drainRetainedEvents = false)
    {
        if (Directory.Exists(outputDirectory)) throw new IOException("Choose a fresh Body Switch check directory.");
        Directory.CreateDirectory(outputDirectory);
        var checks = 0;
        var futures = 0;
        var pictures = 0;
        var observed = new List<object>();
        void Check(bool condition, string why)
        {
            if (!condition) throw new InvalidDataException(why);
            checks++;
        }
        void Tick(PcSession game)
        {
            if (game.State.Phase == PcPhase.Battle) game.TickBattleClock();
            game.TickMotionAudioRelease();
            game.TickBattlePresentation();
        }
        var input = File.ReadAllBytes(retainedBefore);
        var inputSha = Convert.ToHexString(SHA256.HashData(input));
        PcSession Restore(PcContent data)
        {
            var node = JsonNode.Parse(input)!.AsObject();
            node["Content"] = data.Identity;
            return PcSession.Restore(data,node.ToJsonString());
        }
        var game = Restore(content);
        var control = Restore(parent);
        var inheritedTicks = 0;
        if (drainRetainedEvents)
        {
            // These are already-resolved retained events. Reach their normal
            // public planning boundary before submitting the new legal order.
            while (game.State.Battle is { } retained && retained.EventCursor < retained.Events.Count)
            {
                if (game.BattlePresentationActive)
                {
                    Check(control.BattlePresentationActive && inheritedTicks++ < 2400,
                        "Both retained presentations reach their existing finite planning boundary.");
                    Tick(game);
                    Tick(control);
                }
                else
                {
                    game.AdvanceEvent();
                    control.AdvanceEvent();
                }
                Check(Domain(game) == Domain(control),
                    "Finishing the retained result preserves both original gameplay domains.");
            }
        }
        Check(content.NativeBattleGraphics is not null && parent.NativeBattleGraphics is null &&
            Domain(game) == Domain(control) && orders.All(order =>
                game.AvailableSkills(order.Player,order.Card).Contains(order.Skill) &&
                game.BattleOrderTargets(order.Player,order.Card,order.Skill).Contains(order.Target) &&
                control.AvailableSkills(order.Player,order.Card).Contains(order.Skill) &&
                control.BattleOrderTargets(order.Player,order.Card,order.Skill).Contains(order.Target)),
            "Both native and module-absent parent accept the unchanged retained public orders.");
        var savedBefore = game.Save();
        game.CommitRound(orders);
        control.CommitRound(orders);
        var savedRound = PcSession.Restore(content,savedBefore);
        savedRound.CommitRound(orders);
        Check(game.Save() == savedRound.Save() && Domain(game) == Domain(control),
            "Actual Body Change keeps its whole-round inventory, costs, stats, status, story and random outcome.");
        var battle = game.State.Battle!;
        Check(battle.Events.Any(value => value.Kind is PcBattleEventKind.BodySwitch or PcBattleEventKind.Frog),
            "The retained legal round really emits a Body Switch/Frog event.");
        File.WriteAllText(Path.Combine(outputDirectory,"resolved.pcsave.json"),game.Save());
        foreach (var pair in battle.NativeSkills ?? [])
            if (pair.Value.BodySwitch is not null)
                File.WriteAllText(Path.Combine(outputDirectory,$"event-{pair.Key}.request.json"),JsonSerializer.Serialize(pair.Value));
        while (battle.EventCursor < battle.Events.Count)
        {
            var eventIndex = battle.EventCursor;
            var value = battle.Events[eventIndex];
            var switching = value.Kind is PcBattleEventKind.BodySwitch or PcBattleEventKind.Frog;
            var request = battle.NativeSkills?.GetValueOrDefault(eventIndex);
            var transition = request?.BodySwitch;
            if (switching) Check(transition is not null, "Actual early-return Body Change captures its typed prepass and pair.");
            game.BeginBattlePresentation();
            var ticks = 0;
            var effectObserved = false;
            while (game.BattlePresentationActive && ticks++ < 2400)
            {
                if (game.NativeSelectionGate is { }) game.ConfirmNativeSelection();
                var presentation = battle.Presentation!;
                if (switching && presentation.NativeHeader is null && !effectObserved)
                {
                    effectObserved = true;
                    var retainedTrack = battle.SkillVisuals?.GetValueOrDefault(eventIndex);
                    Check(presentation.NativeSkill is not null || retainedTrack?.Scene == 5 &&
                        presentation.SkillClip is not null && presentation.NativeGraphics?.Exit is not null,
                        "Body Switch uses shared native graphics or retains Scene5 with a complete native continuation: " + game.NativeGraphicsUnavailableReason);
                    Check(request!.Action == 46 && request.Effect == 0x4D &&
                        transition!.Outcome == (value.Kind == PcBattleEventKind.Frog ? 128 : value.Missed ? 0 : 1),
                        "The real outcome binds4D and its distinct frog/miss/success prepass, without a fabricated5A mapping.");
                    var entry = presentation.NativeGraphics?.Entry
                        ?? throw new InvalidDataException("Body Switch lost its actual ordinary graphics entry.");
                    var memory = entry.Memory;
                    Check(memory[0xB7] == 0x4D && memory[0xB6] == 2 && memory[0x1541] == 2 &&
                        memory[0x15F1] == transition!.Outcome &&
                        ((memory[0x1EE] & 0x80) != 0) == request.Environment.PreviousKaioken,
                        "Body Switch finishes the ordinary894A header/tier5 with its prepass and earlier1EE state, before47.");
                    File.WriteAllText(Path.Combine(outputDirectory,$"event-{eventIndex}.active.pcsave.json"),game.Save());
                }
                if (switching && (ticks is 1 or 3 || presentation.NativeHeader is null &&
                    (presentation.Frame is 0 or 1 || presentation.Frame == presentation.Frames / 2 ||
                     presentation.Frame == presentation.Frames - 1)))
                {
                    var saved = game.Save();
                    var hud = JsonSerializer.Serialize(game.BattleHud);
                    var rgba = PcBattleRenderer.Render(game,includeTerrain:true);
                    var restored = PcSession.Restore(content,saved);
                    Check(game.Save() == saved && restored.Save() == saved &&
                        JsonSerializer.Serialize(restored.BattleHud) == hud &&
                        PcBattleRenderer.Render(restored,includeTerrain:true).AsSpan().SequenceEqual(rgba),
                        "Historical prepared lanes and private47 graphics restore with the same displayed form and resources.");
                    var leftMixer = new PcAudioMixer(audio) { Volume = 1 };
                    var rightMixer = new PcAudioMixer(audio) { Volume = 1 };
                    new PcBattleAudioPlayback(audio,leftMixer).Synchronize(game);
                    new PcBattleAudioPlayback(audio,rightMixer).Synchronize(restored);
                    var left = new short[128];
                    var right = new short[128];
                    leftMixer.Mix(left);
                    rightMixer.Mix(right);
                    Check(left.AsSpan().SequenceEqual(right) && game.Save() == saved && restored.Save() == saved,
                        "The actual saved body-change cue/components seek without repeating the swap or inventory consumption.");
                    Tick(game);
                    Tick(restored);
                    Check(game.Save() == restored.Save(), "The real saved Body Switch has one exact next host-step future.");
                    futures++;
                    pictures++;
                }
                else Tick(game);
                if (control.State.Phase == PcPhase.Battle) control.TickBattleClock();
                control.TickMotionAudioRelease();
                if (battle.EventCursor != eventIndex) break;
                Check(Domain(game) == Domain(control), "Native header and private swap never replay live mechanics/RNG.");
            }
            Check(ticks < 2400, "The actual native/retained presentation reaches its finite completion.");
            control.AdvanceEvent();
            if (switching)
            {
                Check(effectObserved && battle.NativeGraphicsResidency is not null &&
                    battle.NativeGraphicsResidencyUnavailable is null && Domain(game) == Domain(control),
                    "The source body change and real post-action journal commit an owned resident exit.");
                if (transition!.Outcome == 1)
                    Check(battle.NativeGraphicsResidency!.Memory[0xC36] == 0 &&
                        battle.NativeGraphicsResidency.Memory[0x1EE] == 0,
                        "Private47 clears shared active/previous charge state at its actual swap boundary.");
                Check(PcSession.Restore(content,game.Save()).Save() == game.Save(),
                    "The completed body exchange retains canonical captured history.");
                observed.Add(new { Event = eventIndex, value.Kind, value.EnemyActor,
                    Outcome = transition!.Outcome, transition.Repeated,
                    BeforePlayer = transition.WorkingPlayer.CardId, BeforeEnemy = transition.WorkingEnemy.CardId,
                    AfterPlayer = transition.PlayerAfter.CardId, AfterEnemy = transition.EnemyAfter.CardId });
            }
        }
        Check(Domain(game) == Domain(control) && battle.Hud is null &&
            PcSession.Restore(content,game.Save()).Save() == game.Save(),
            "The retired historical body pair remains canonical after HUD release.");
        control.State.Ticks = game.State.Ticks;
        control.State.FrameCounterOffset = game.State.FrameCounterOffset;
        var next = game.State.Phase != PcPhase.Battle || game.State.Battle is null ? null :
                   (from player in game.PlanningPlayers
                    from card in Enumerable.Range(0,game.State.Hand.Count)
                    where game.AvailableSkills(player,card).Contains(0)
                    from target in game.BattleOrderTargets(player,card,0)
                    select new PcOrder(player,card,0,target)).FirstOrDefault();
        if (next is not null)
        {
            var before = game.Save();
            game.CommitRound([next]);
            control.CommitRound([next]);
            var restored = PcSession.Restore(content,before);
            restored.CommitRound([next]);
            Check(Domain(game) == Domain(control) && game.Save() == restored.Save(),
                "The actual resulting forms can execute the same next legal ordinary round.");
            futures++;
        }
        Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(retainedBefore))) == inputSha,
            "The retained source fixture remains unchanged.");
        return new { Passed = true, Checks = checks, SavedFutures = futures, PublicPictures = pictures,
            Cases = observed, InputSha256 = inputSha, NextLegalRound = next is not null,
            RetainedPresentationTicks = inheritedTicks, DrainRetainedEvents = drainRetainedEvents,
            AdditionalStatsCardsRngOrInventoryEdits = false, ContentIdentityRebindOnly = true,
            InheritedAssistance = game.State.TestAssisted, CampaignAccepted = false };
    }
}
