using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

internal static class PcBattleCompletionClockChecks
{
    internal static object Run(PcContent content, string nativeContext, string sourceProof)
    {
        const string packetSha = "7757B7113E625BB5E33A9F6BFD529F9B1E897312595C77BC836339676FAE2A9C";
        const string proofSha = "FC837391E729B92557A6A65D9F848D1455369B22D2BC64AA1E62B913E2340D6C";
        var checks = 0;
        var futures = 0;
        var refusals = 0;
        var boundaries = new List<object>();

        void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidDataException(message);
        }

        static string Sha(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
        var packetBytes = File.ReadAllBytes(nativeContext);
        var proofBytes = File.ReadAllBytes(sourceProof);
        Check(Sha(packetBytes) == packetSha && Sha(proofBytes) == proofSha,
            "The existing public Goku cast and captured source completion remain pinned.");
        using var packetDocument = JsonDocument.Parse(packetBytes);
        using var proofDocument = JsonDocument.Parse(proofBytes);
        var packet = packetDocument.RootElement;
        var proof = proofDocument.RootElement;
        var row = proof.GetProperty("Cases").EnumerateArray().Single();
        var beforePath = packet.GetProperty("NativeCheckpoint").GetString()!;
        var before = File.ReadAllBytes(beforePath);
        Check(Sha(before) == packet.GetProperty("NativeCheckpointSha256").GetString() &&
              proof.GetProperty("Passed").GetBoolean() &&
              proof.GetProperty("NativeContextSha256").GetString() == packetSha,
            "The source witness belongs to the unchanged actual public checkpoint.");
        var movieFrames = row.GetProperty("Frames").GetInt32();
        var finalDrawClock = row.GetProperty("DrawComponents")[movieFrames - 1].GetProperty("SourceClock51").GetInt32();
        var finalServiceClock = row.GetProperty("PaletteTickStates")[movieFrames - 1].GetProperty("SourceClock51").GetInt32();
        Check(movieFrames == 260 && row.GetProperty("SourceClock51").GetInt32() == 750 &&
              finalDrawClock == 1009 && finalServiceClock == Reset(finalDrawClock) && finalServiceClock == 1011,
            "The original final actor service changes0051 from1009 to1011 without changing004F.");

        var game = PcSession.Restore(content, System.Text.Encoding.UTF8.GetString(before));
        var player = packet.GetProperty("PlayerIndex").GetInt32();
        var card = packet.GetProperty("Card").GetInt32();
        var skill = packet.GetProperty("Skill").GetInt32();
        var target = packet.GetProperty("Target").GetInt32();
        Check(game.AvailableSkills(player, card).Contains(skill) &&
              game.BattleOrderTargets(player, card, skill).Contains(target),
            "The retained public order remains legal without changing fighters, cards, resources or RNG.");
        game.CommitRound([new(player, card, skill, target)]);
        var eventIndex = packet.GetProperty("ActualEventIndex").GetInt32();
        while (game.State.Battle!.EventCursor < eventIndex) game.AdvanceEvent();
        Check(game.State.Battle!.SkillVisuals?.GetValueOrDefault(eventIndex) is { Scene: 22, Action: 1 },
            "The actual public zero-damage cast owns its qualified native shockwave.");
        var resolved = game.Save();

        // All copies retain the real public cast. Only the explicitly named
        // clock-only components below change the resettable0051 offset.
        VerifyHostBoundary(750, 1, sourceWitness: true);
        VerifyHostBoundary(750, 2, sourceWitness: false);
        foreach (var finalClock in new[] { 0x00F9, 0x00FD, 0x00FF, 0xFFFD, 0xFFFF })
            VerifyHostBoundary((finalClock - movieFrames + 1) & 65535, 1, sourceWitness: false);
        VerifyHeadlessOnly();
        VerifyUnqualifiedContinuation();
        Check(Sha(File.ReadAllBytes(nativeContext)) == packetSha && Sha(File.ReadAllBytes(sourceProof)) == proofSha &&
              Sha(File.ReadAllBytes(beforePath)) == packet.GetProperty("NativeCheckpointSha256").GetString(),
            "Original fixtures and source arrays remain read-only.");
        return new
        {
            Passed = true, Checks = checks, SavedFutures = futures, MalformedRefusals = refusals,
            NativeContextSha256 = packetSha, SourceProofSha256 = proofSha,
            ActualPublicCasts = 1, SourceFrames = movieFrames, Boundaries = boundaries,
            DirectRosterItemCardStatOrRngEdits = false, ClockOnlyOffsetComponents = 5,
            HeaderTicksAdded = 0, ExtraElapsedTicksAdded = 0, RetainedAssistedComponent = true,
            FullSourcePicturesRenderedAgain = 0, NewSourceFilms = 0, CampaignComplete = false
        };

        void Step(PcSession session, Action<PcSession> action)
        {
            var save = session.Save();
            var restored = PcSession.Restore(content, save);
            Check(restored.Save() == save, "The saved boundary is canonical.");
            action(session);
            action(restored);
            Check(restored.Save() == session.Save(), "The same public input resumes the exact saved future.");
            futures++;
        }

        void Reject(PcSession session, Action<JsonNode> edit)
        {
            var node = JsonNode.Parse(session.Save())!;
            edit(node);
            var rejected = false;
            try { _ = PcSession.Restore(content, node.ToJsonString()); }
            catch (InvalidDataException) { rejected = true; }
            Check(rejected, "A completion marker outside a qualified final picture is refused.");
            refusals++;
        }

        PcSession Begin(int initial51)
        {
            var session = PcSession.Restore(content, resolved);
            session.State.FrameCounterOffset = unchecked((ushort)(initial51 - session.State.Ticks));
            session.BeginBattlePresentation();
            Check(session.State.Battle!.Presentation is { Frame: 0, Frames: 260, CompletionClockResetApplied: false } &&
                  session.FrameCounter == initial51 && !session.Save().Contains("CompletionClockResetApplied", StringComparison.Ordinal),
                "A new presentation omits the default completion marker and retains its input clocks.");
            Reject(session, node => node["Battle"]!["Presentation"]!["CompletionClockResetApplied"] = true);
            return session;
        }

        void VerifyHostBoundary(int initial51, int clockSteps, bool sourceWitness)
        {
            var session = Begin(initial51);
            var control = PcSession.Restore(content, resolved);
            control.State.FrameCounterOffset = session.State.FrameCounterOffset;
            var entryTicks = session.State.Ticks;
            for (var frame = 0; frame < movieFrames - 1; frame++)
            {
                session.TickBattleClock();
                session.TickBattlePresentation();
                control.TickBattleClock();
            }
            var presentation = session.State.Battle!.Presentation!;
            var last51 = (initial51 + movieFrames - 1) & 65535;
            var releaseClip = presentation.SkillClip!.Value;
            var savedPalettePhase = presentation.PalettePhase;
            var savedEffectPalettePhase = presentation.EffectPalettePhase;
            Check(presentation.Frame == movieFrames - 1 && !presentation.CompletionClockResetApplied &&
                  session.FrameCounter == last51,
                "Clock-before-picture stepping reaches the final source picture before applying completion.");
            if (sourceWitness) Check(last51 == finalDrawClock, "The host boundary reaches the captured original drawing clock.");
            var lastSave = session.Save();
            Check(PcSession.Restore(content, lastSave).Save() == lastSave,
                "An old-style last-picture save with the omitted marker remains supported.");
            Step(session, current => current.TickBattleClock());
            control.TickBattleClock();
            var expected51 = (Reset(last51) + 1) & 65535;
            Check(session.State.Battle!.Presentation!.CompletionClockResetApplied && session.FrameCounter == expected51,
                "The final actor reset executes once before the host's next elapsed-clock increment.");
            Check(presentation.PalettePhase == savedPalettePhase && presentation.EffectPalettePhase == savedEffectPalettePhase,
                "The already selected movie's geometry and colour phases remain immutable during completion.");
            Check(session.State.ChaseField!.Counter == Reset(last51),
                "The existing map24 clock mirror records the same reset transition.");
            for (var clock = 1; clock < clockSteps; clock++)
            {
                Step(session, current => current.TickBattleClock());
                control.TickBattleClock();
                expected51 = (expected51 + 1) & 65535;
                Check(session.FrameCounter == expected51, "Additional host debt ticks do not repeat the completion reset.");
            }
            var appliedSave = session.Save();
            Check(PcSession.Restore(content, appliedSave).Save() == appliedSave,
                "A save between the reset and event retirement preserves the applied transition.");
            Step(session, current => current.TickBattlePresentation());
            VerifyRelease(session, releaseClip);
            control.AdvanceEvent();
            Check(!session.BattlePresentationActive && session.FrameCounter == expected51 &&
                  session.State.Ticks == entryTicks + movieFrames - 1 + clockSteps && Domain(session) == Domain(control),
                "Picture retirement preserves the applied clock and performs the original event continuation once.");
            Check(PcSession.Restore(content, session.Save()).Save() == session.Save(), "The completed event save is canonical.");
            boundaries.Add(new { Initial51 = initial51, FinalDraw51 = last51, Reset51 = Reset(last51),
                HostClockStepsAtFinalPicture = clockSteps, Completed51 = expected51, SourceWitness = sourceWitness });
        }

        void VerifyHeadlessOnly()
        {
            var session = Begin(750);
            var control = PcSession.Restore(content, resolved);
            var ticks = session.State.Ticks;
            var releaseClip = session.State.Battle!.Presentation!.SkillClip!.Value;
            for (var frame = 0; frame < movieFrames - 1; frame++) session.TickBattlePresentation();
            Check(session.FrameCounter == 750 && !session.State.Battle!.Presentation!.CompletionClockResetApplied,
                "Picture-only callers do not invent elapsed clock ticks while consuming pictures.");
            Step(session, current => current.TickBattlePresentation());
            VerifyRelease(session, releaseClip);
            control.AdvanceEvent();
            Check(session.State.Ticks == ticks && session.FrameCounter == Reset(750) && Domain(session) == Domain(control),
                "Headless completion applies the source semantic reset without adding elapsed time.");
        }

        void VerifyRelease(PcSession session, int clip)
        {
            var motion = content.Data.BattleArtwork!.Skills!.Clips[clip].Motion;
            var sample = checked((int)((long)movieFrames * PcAudioBank.SampleRate / 60));
            Check(PcMotionAudioReleaseData.HasAudibleRelease(motion) &&
                  PcMotionAudioReleaseData.Release(motion).NonzeroEnd > sample,
                "The actual shockwave phrase has a measured audible tail after its260 pictures.");
            Check(session.State.MotionAudioRelease is { } release && release.Clip == clip && release.Frame == movieFrames &&
                  session.MotionAudioReleaseCue == PcBattleAudioPlayback.Key(motion) && session.MotionAudioReleasePosition == sample,
                "Real movie retirement promotes the unchanged finite phrase at its exact original sample boundary.");
            var save = session.Save();
            var restored = PcSession.Restore(content, save);
            Check(restored.Save() == save && restored.MotionAudioReleaseCue == session.MotionAudioReleaseCue &&
                  restored.MotionAudioReleasePosition == sample,
                "The separately asserted audible-release owner resumes canonically without being dropped or restarted.");
        }

        void VerifyUnqualifiedContinuation()
        {
            var session = PcSession.Restore(content, resolved);
            session.AdvanceEvent();
            session.BeginBattlePresentation();
            var battle = session.State.Battle!;
            Check(battle.SkillVisuals?.GetValueOrDefault(battle.EventCursor) is { Scene: 7 },
                "The real following physical continuation supplies an existing owner outside this qualified reset scope.");
            while (battle.Presentation!.Frame < battle.Presentation.Frames - 1) session.TickBattlePresentation();
            Reject(session, node => node["Battle"]!["Presentation"]!["CompletionClockResetApplied"] = true);
            var clock = session.FrameCounter;
            Step(session, current => current.TickBattleClock());
            Check(session.FrameCounter == unchecked((ushort)(clock + 1)) && !battle.Presentation!.CompletionClockResetApplied,
                "Unqualified owners retain their previous elapsed-clock behavior.");
            Step(session, current => current.TickBattlePresentation());
            Check(session.FrameCounter == unchecked((ushort)(clock + 1)), "Unqualified retirement receives no new reset.");
        }
    }

    private static int Reset(int clock) => (clock & 0xFFF9) | 2;

    private static string Domain(PcSession session)
    {
        var state = JsonNode.Parse(session.Save())!.AsObject();
        state.Remove("FrameCounterOffset");
        state.Remove("Ticks");
        // VerifyRelease separately checks the exact finite sound owner. The
        // public AdvanceEvent control intentionally skips presentation audio.
        state.Remove("MotionAudioRelease");
        // Map24 also retains the resettable clock in its historical field row.
        state["ChaseField"]!.AsObject().Remove("Counter");
        return state.ToJsonString();
    }
}
