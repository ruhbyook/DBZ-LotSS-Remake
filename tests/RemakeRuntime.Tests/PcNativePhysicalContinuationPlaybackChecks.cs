using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeRuntime.Tests;

public static class PcNativePhysicalContinuationPlaybackChecks
{
    private const string FixtureSha = "182600FA99C1780D4237C5BEFFE29F40F794F95B61E4D31B868D804C66CDD0A2";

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

    public static object Run(PcContent content, PcContent parent, string retained, string outputDirectory)
        => Run(content, parent, retained, outputDirectory, null);

    public static object Run(PcContent content, PcContent parent, string retained, string outputDirectory, PcAudioBank? audio)
    {
        if (Directory.Exists(outputDirectory)) throw new IOException("Use a fresh continuation proof directory.");
        var checks = 0;
        var futures = 0;
        var pictures = 0;
        var zoomTicks = 0;
        var counterTicks = 0;
        var nestedExits = 0;
        var samples = new List<object>();
        var audioSamples = new List<object>();
        var observedHistories = new Dictionary<PcNativeEffectAudioHistory, int>(ReferenceEqualityComparer.Instance);
        var auxiliaryCommands = new List<int>();
        var pcmFrames = 0;
        var nonzeroPcmFrames = 0;
        var audioRestoreChecks = 0;
        void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidDataException(message);
            checks++;
        }
        var bytes = File.ReadAllBytes(retained);
        Check(Convert.ToHexString(SHA256.HashData(bytes)) == FixtureSha,
            "Use the original public follow13294/counter13283 final-battle predecessor.");
        Check(content.NativeBattleGraphics is not null && parent.NativeBattleGraphics is null,
            "Compare the native implementation with a module-absent gameplay control.");
        if (audio is not null)
        {
            var control128 = content.Data.NativeEffectAudio?.Commands.SingleOrDefault(command => command.Command == 128);
            Check(control128 is { Reset: false, AcknowledgeFrames: 1, Parts.Length: 0 } &&
                control128.Stops.SequenceEqual(new[] { new PcNativeEffectAudioStop(6, 17), new PcNativeEffectAudioStop(7, 3) }),
                "Command128 retains the independently observed selective voice6/7 stops and acknowledgement.");
            Check(content.Data.NativeEffectAudio?.Commands.SingleOrDefault(command => command.Command == 17) is not null,
                "The fresh catalogue includes the independently observed ordinary-bank threshold17 definition.");
        }
        Directory.CreateDirectory(outputDirectory);
        PcSession Prepare(PcContent data)
        {
            var game = PcSession.Restore(data, Encoding.UTF8.GetString(bytes));
            game.State.TestAssisted = true;
            // Exactly the established PcContinuationChecks kind0/seed3 setup.
            foreach (var fighter in game.State.Party)
            {
                fighter.Hp = fighter.MaxHp = 60000;
                fighter.Ki = fighter.MaxKi = 1000;
                fighter.Bp = 100;
                fighter.BodyFlags = 192;
            }
            var enemy = game.State.Battle!.Enemies.Single();
            enemy.Hp = enemy.MaxHp = 60000;
            enemy.Ki = 0;
            enemy.Bp = 5000;
            enemy.Level = 1;
            enemy.Attack = 1;
            enemy.Defense = 8;
            enemy.Style = 0;
            game.State.Hand[0] = new(8, 8, 0);
            game.State.AttackRandom = 3;
            return game;
        }
        var game = Prepare(content);
        var control = Prepare(parent);
        var player = game.State.Party.FindIndex(fighter => (fighter.RosterIdentity ?? fighter.Curve) == 0);
        PcOrder[] orders = [new(player, 0, 0, 0)];
        Check(game.AvailableSkills(player, 0).Contains(0) && game.BattleOrderTargets(player, 0, 0).Contains(0),
            "The established component still accepts the actual public physical order.");
        game.CommitRound(orders);
        control.CommitRound(orders);
        Check(Domain(game) == Domain(control), "Native capture preserves the whole actual round and RNG.");
        var battle = game.State.Battle!;
        var followups = battle.Events.Count(value => value.Kind == PcBattleEventKind.FollowUp);
        var counters = battle.Events.Count(value => value.Kind == PcBattleEventKind.Counterattack);
        Check(followups > 0 && counters > 0, "The unchanged original fixture reaches followup and counter decisions.");
        Check(battle.NativeSkills?.Values.Count(request => request.PhysicalEntry is not null) == followups + counters,
            "Every actual continuation has its own typed precontact entry.");
        File.WriteAllText(Path.Combine(outputDirectory, "round-pending.pcsave.json"), game.Save());

        void Tick(PcSession owner)
        {
            if (owner.NativeSelectionGate is { Kind: EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation })
                owner.ConfirmNativeSelection();
            owner.TickBattleClock();
            owner.TickMotionAudioRelease();
            owner.TickBattlePresentation();
        }
        void ObserveAudio(string stage, bool auxiliary)
        {
            if (audio is null || game.State.NativeEffectAudioHistory is not { } history) return;
            var seen = observedHistories.GetValueOrDefault(history);
            foreach (var run in history.Runs.Skip(seen))
            {
                if (!auxiliary || run.MovieFrames != 1 || run.Cues.Length != 1 || run.Cues[0].Frame != 0) continue;
                var command = run.Cues[0].Command;
                auxiliaryCommands.Add(command);
                Check(run.Definitions.SingleOrDefault(definition => definition.Command == command) is { } selected &&
                    PcNativeEffectAudioData.Equal(selected, content.Data.NativeEffectAudio!.Commands.Single(
                        definition => definition.Command == command)) && run.EmitParts,
                    "Fresh cut-in requests bind the packaged reset or sound definition exactly.");
                audioSamples.Add(new { Stage = stage, Event = battle.EventCursor,
                    Command = command, HistoryFrame = history.Frame, run.StartFrame,
                    ConvertedDefinitionPresent = run.Definitions.Any(definition => definition.Command == command),
                    run.EmitParts, Definitions = run.Definitions.Select(definition => new
                    { definition.Command, definition.Reset, definition.AcknowledgeFrames,
                        definition.Stops, definition.Parts }).ToArray() });
            }
            observedHistories[history] = history.Runs.Count;
        }
        void CheckAudio(PcSession owner, string label)
        {
            if (audio is null) return;
            var saved = owner.Save();
            var history = owner.State.NativeEffectAudioHistory;
            var header = owner.State.Battle?.Presentation?.NativeHeader is not null;
            if (history is null)
            {
                if (header)
                {
                    var emptyMixer = new PcAudioMixer(audio) { Volume = 1 };
                    var emptyPlayback = new PcBattleAudioPlayback(audio, emptyMixer);
                    emptyPlayback.Synchronize(owner);
                    Check(emptyPlayback.NativeAudioStatus == "Silent" && emptyMixer.NativeEffectPosition is null,
                        "An expired cut-in queue has no fabricated component samples.");
                }
                Check(owner.Save() == saved, "Silent audio synchronization preserves the saved cut-in.");
                return;
            }
            history.Validate(content.Data.NativeEffectAudio);
            var plan = history.Plan();
            var expected = PcNativeGroupedSkillPlaybackChecks.ComponentSamples(audio, history, 32, null, 0);
            var direct = new PcNativeEffectAudioPlayer(audio, plan, PcNativeEffectAudioPlan.SampleAt(history.Frame));
            var actual = new short[expected.Length];
            for (var frame = 0; frame < actual.Length / 2; frame++)
            {
                direct.Read(out var left, out var right);
                actual[frame * 2] = (short)Math.Clamp(left, short.MinValue, short.MaxValue);
                actual[frame * 2 + 1] = (short)Math.Clamp(right, short.MinValue, short.MaxValue);
                direct.Advance(1);
            }
            Check(actual.AsSpan().SequenceEqual(expected),
                "The saved cut-in/return component queue seeks directly into its converted PCM and loop offsets.");
            if (header)
            {
                var mixer = new PcAudioMixer(audio) { Volume = 1 };
                var playback = new PcBattleAudioPlayback(audio, mixer);
                playback.Synchronize(owner);
                Check(playback.NativeAudioStatus == (plan.MissingCommands.Count == 0
                    ? "AvailableHeaderComponents" : "PartialHeaderComponents"),
                    "Cut-in availability reports the actual converted and missing requests.");
                var mixed = new short[expected.Length];
                mixer.Mix(mixed);
                Check(mixed.AsSpan().SequenceEqual(expected),
                    "The real header mixer resumes exactly the saved component schedule.");
            }
            pcmFrames += expected.Length / 2;
            nonzeroPcmFrames += Enumerable.Range(0, expected.Length / 2)
                .Count(frame => expected[frame * 2] != 0 || expected[frame * 2 + 1] != 0);
            audioRestoreChecks++;
            audioSamples.Add(new { Label = label, HistoryFrame = history.Frame,
                Position = PcNativeEffectAudioPlan.SampleAt(history.Frame), HeaderRouting = header,
                MissingCommands = plan.MissingCommands.ToArray(), Segments = plan.Segments.Count,
                PcmSha256 = Convert.ToHexString(SHA256.HashData(
                    System.Runtime.InteropServices.MemoryMarshal.AsBytes<short>(actual.AsSpan()))) });
            Check(owner.Save() == saved, "Audio seek, routing and mixing preserve the saved graphics and source queue.");
        }
        void Sample(string label)
        {
            var saved = game.Save();
            var pixels = PcBattleRenderer.Render(game, includeTerrain: true);
            Check(game.Save() == saved, "Previewing the owned physical entry leaves its saved state unchanged.");
            var restored = PcSession.Restore(content, saved);
            Check(restored.Save() == saved && PcBattleRenderer.Render(restored, includeTerrain: true)
                .AsSpan().SequenceEqual(pixels), "Cut-in/counter pictures restore from the same owned graphics.");
            CheckAudio(restored, label);
            Tick(restored);
            var other = PcSession.Restore(content, saved);
            Tick(other);
            Check(restored.Save() == other.Save(), "The saved physical entry has one exact next source step.");
            futures++;
            pictures++;
            File.WriteAllText(Path.Combine(outputDirectory, label + ".pcsave.json"), saved);
            samples.Add(new { Label = label, Event = battle.EventCursor,
                ArenaSha256 = Convert.ToHexString(SHA256.HashData(pixels)) });
        }
        while (battle.EventCursor < battle.Events.Count)
        {
            var index = battle.EventCursor;
            var request = battle.NativeSkills?.GetValueOrDefault(index);
            var nested = request?.PhysicalEntry is not null;
            ObserveAudio("BeforeEvent", auxiliary: false);
            game.BeginBattlePresentation();
            ObserveAudio("ZoomEntry", auxiliary: battle.Presentation?.NativeHeader?.SharedZoom is not null);
            var steps = 0;
            var sawEffect = false;
            while (battle.Presentation is { } presentation)
            {
                Check(++steps < 20000, "The real source continuation reaches its natural exit.");
                if (presentation.NativeHeader is { } header)
                {
                    if (header.SharedZoom is { } zoom)
                    {
                        zoomTicks++;
                        if (audio is not null)
                            Check(header.Current.Memory[0x1303] == 2, "The real shared cut-in selects converted ordinary sound program2.");
                        Check(game.NativeSelectionGate is null, "The shared cut-in owns a passive source clock.");
                        if (zoom.Frames is 0 or 1 or 40 or 80) Sample($"event-{index}-zoom-{zoom.Frames}");
                    }
                    else if (request?.PhysicalEntry?.Kind == EffectPhysicalContinuationKind.Counter)
                    {
                        counterTicks++;
                        if (header.Steps is 0 or 1 or 10) Sample($"event-{index}-counter-{header.Steps}");
                    }
                }
                else if (nested && !sawEffect)
                {
                    Check(presentation.NativeSkill is not null || presentation.NativeGraphics?.Exit is not null,
                        "The continuation effect owns its native exit while static artwork retains priority.");
                    Sample($"event-{index}-effect-entry");
                    sawEffect = true;
                }
                var zoomBefore = presentation.NativeHeader?.SharedZoom;
                var thresholdBefore = presentation.NativeHeader?.Current.Memory[0x133D];
                Tick(game);
                if (zoomBefore is not null)
                {
                    var after = battle.Presentation?.NativeHeader;
                    ObserveAudio(after?.SharedZoom is null ? "ZoomReturn" : "ZoomTick", auxiliary: true);
                    if (audio is not null && thresholdBefore == 0 && after?.SharedZoom is not null &&
                        after.Current.Memory[0x133D] == 1)
                        Sample($"event-{index}-zoom-threshold-{after.SharedZoom.Frames}");
                }
                else ObserveAudio("HeaderOrEffect", auxiliary: false);
            }
            while (control.State.Battle!.EventCursor < battle.EventCursor) control.AdvanceEvent();
            Check(Domain(game) == Domain(control), "Physical source rendering preserves all gameplay outcomes and RNG.");
            if (nested)
            {
                Check(battle.NativeGraphicsResidency is not null && battle.NativeGraphicsResidencyUnavailable is null,
                    "The actual nested return leaves the next action its completed native residency.");
                nestedExits++;
            }
            var retired = game.Save();
            Check(PcSession.Restore(content, retired).Save() == retired,
                "The retired nested journal and post-action roster remain canonical.");
        }
        Check(zoomTicks > 0 && counterTicks > 0 && nestedExits == followups + counters,
            "The public round exercises the real cut-in, counter entry and every captured continuation exit.");
        if (audio is not null)
        {
            Check(auxiliaryCommands.SequenceEqual(new[] { 128, 17, 128 }),
                "The actual ordinary-bank cut-in emits entry reset128, one threshold17 and return reset128 in source order.");
        }
        Check(battle.Hud is null && Domain(game) == Domain(control), "The full actual round retires cleanly.");
        File.WriteAllText(Path.Combine(outputDirectory, "completed-round.pcsave.json"), game.Save());
        var next = (from fighter in Enumerable.Range(0, game.State.Party.Count)
                    from card in Enumerable.Range(0, game.State.Hand.Count)
                    where game.AvailableSkills(fighter, card).Contains(0)
                    from target in game.BattleOrderTargets(fighter, card, 0)
                    select new PcOrder(fighter, card, 0, target)).FirstOrDefault();
        Check(next is not null && control.AvailableSkills(next.Player, next.Card).Contains(next.Skill) &&
            control.BattleOrderTargets(next.Player, next.Card, next.Skill).Contains(next.Target),
            "Both copies accept the next real legal physical order.");
        control.State.Ticks = game.State.Ticks;
        control.State.FrameCounterOffset = game.State.FrameCounterOffset;
        var beforeNext = game.Save();
        game.CommitRound([next!]);
        control.CommitRound([next!]);
        Check(Domain(game) == Domain(control), "The next public round retains exact resources, outcomes and RNG.");
        var repeated = PcSession.Restore(content, beforeNext);
        repeated.CommitRound([next!]);
        Check(repeated.Save() == game.Save(), "The completed graphics journal has an exact next-round saved future.");
        futures++;
        File.WriteAllText(Path.Combine(outputDirectory, "samples.json"), JsonSerializer.Serialize(samples));
        File.WriteAllText(Path.Combine(outputDirectory, "audio-samples.json"), JsonSerializer.Serialize(audioSamples));
        return new { Passed = true, Checks = checks, SavedFutures = futures, PublicPictures = pictures,
            ActualFollowUps = followups, ActualCounters = counters, SharedZoomTicks = zoomTicks,
            CounterEntryTicks = counterTicks, NaturallyCompletedNestedExits = nestedExits, PublicRounds = 2,
            NativeContextSha256 = FixtureSha, AudioBankProvided = audio is not null,
            ActualAuxiliarySoundCommands = auxiliaryCommands, SavedComponentPcmFrames = pcmFrames,
            NonzeroComponentPcmFrames = nonzeroPcmFrames, SavedAudioRestoreChecks = audioRestoreChecks,
            Assistance = "Existing follow13294 kind0 seed3 stat/card/random component setup, reproduced in both copies. One public physical order. EarnedCampaign=false." };
    }
}
