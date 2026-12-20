using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeRuntime.Tests;

public static class PcNativeGroupedSkillPlaybackChecks
{
    private const string FixtureSha = "0F363DFAA153F41B54E2330CF2282AB9123FC67B047D60B93C7773673B3D4D75";

    private static string Sha(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));

    private static string Domain(PcSession game)
    {
        var json = JsonNode.Parse(game.Save())!.AsObject();
        json.Remove("Content");
        json.Remove("MotionAudioRelease");
        json.Remove("NativeFiniteAudioReleases");
        json.Remove("NativeEffectAudioHistory");
        if (json["Battle"] is JsonObject battle)
        {
            battle.Remove("NativeSkills");
            battle.Remove("Presentation");
        }
        return json.ToJsonString();
    }

    internal static short[] ComponentSamples(PcAudioBank bank, PcNativeEffectAudioHistory history,
        int frames, string? finiteCue, int finitePosition)
    {
        var plan = history.Plan();
        var output = new short[frames * 2];
        var start = PcNativeEffectAudioPlan.SampleAt(history.Frame);
        for (var frame = 0; frame < frames; frame++)
        {
            var sample = start + frame;
            var left = 0;
            var right = 0;
            foreach (var segment in plan.Segments)
            {
                if (sample < segment.StartSample || segment.EndSample is { } end && sample >= end) continue;
                var age = sample - segment.StartSample;
                var clip = bank.Clip(segment.Part.Cue);
                if (clip.LoopStart is { } loop && age >= clip.LoopEnd!.Value)
                    age = loop + (age - loop) % (clip.LoopEnd.Value - loop);
                if (age >= clip.Frames) continue;
                var index = checked((int)age * 2);
                left += clip.Samples[index];
                right += clip.Samples[index + 1];
            }
            if (finiteCue is not null)
            {
                var clip = bank.Clip(finiteCue);
                var index = finitePosition + frame;
                if (index < clip.Frames)
                {
                    left += clip.Samples[index * 2];
                    right += clip.Samples[index * 2 + 1];
                }
            }
            output[frame * 2] = (short)Math.Clamp(left, short.MinValue, short.MaxValue);
            output[frame * 2 + 1] = (short)Math.Clamp(right, short.MinValue, short.MaxValue);
        }
        return output;
    }

    public static object Run(PcContent content, PcContent parent, PcAudioBank audio,
        string retainedFixture, string freshPrefix)
    {
        var checks = 0;
        var pictures = 0;
        var futures = 0;
        var nativeContacts = new List<object>();
        var staticContacts = 0;
        var pcmFrames = 0;
        var nonzeroPcmFrames = 0;
        var componentHistoryChecks = 0;
        var staticRoutingChecks = 0;
        var componentExpiryChecks = 0;
        void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidDataException(message);
            checks++;
        }
        void SaveArtifact(string suffix, string json)
        {
            var path = Path.GetFullPath(freshPrefix + suffix);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using var stream = new FileStream(path, FileMode.CreateNew, FileAccess.Write);
            stream.Write(Encoding.UTF8.GetBytes(json));
        }
        void Tick(PcSession session)
        {
            var history = session.State.NativeEffectAudioHistory;
            var before = history?.Frame;
            var runs = history is null ? null : JsonSerializer.Serialize(history.Runs);
            var end = history?.Plan().EndSample;
            session.TickBattleClock();
            session.TickMotionAudioRelease();
            session.TickBattlePresentation();
            if (before is null) return;
            if (session.State.NativeEffectAudioHistory is { } after)
                Check(ReferenceEquals(history, after) && after.Frame == before + 1 &&
                    JsonSerializer.Serialize(after.Runs) == runs,
                    "Each host step ages only the component clock and retains its captured requests.");
            else
            {
                Check(end is { } expectedEnd && PcNativeEffectAudioPlan.SampleAt(before.Value + 1) >= expectedEnd,
                    "Component history retires only after its final finite sample.");
                componentExpiryChecks++;
            }
            componentHistoryChecks++;
        }
        void CheckComponentHistory(PcSession session)
        {
            var history = session.State.NativeEffectAudioHistory
                ?? throw new InvalidDataException("The actual component schedule is missing.");
            history.Validate(content.Data.NativeEffectAudio);
            Check(history.Plan().MissingCommands.Count == 0 && history.Runs.Any(run => run.EmitParts),
                "Saved component history resolves every captured command from the converted bank.");
            componentHistoryChecks++;
        }
        void ComparePcm(PcSession session, PcAudioMixer mixer, string? finiteCue = null, int finitePosition = 0)
        {
            var history = session.State.NativeEffectAudioHistory
                ?? throw new InvalidDataException("Missing saved component audio clock.");
            var output = new short[128];
            var expected = ComponentSamples(audio, history, output.Length / 2, finiteCue, finitePosition);
            mixer.Mix(output);
            Check(output.AsSpan().SequenceEqual(expected),
                "Public PCM resumes from saved component offsets and source loop/interruption metadata.");
            pcmFrames += output.Length / 2;
            nonzeroPcmFrames += Enumerable.Range(0, output.Length / 2)
                .Count(index => output[index * 2] != 0 || output[index * 2 + 1] != 0);
        }

        var fixture = File.ReadAllBytes(retainedFixture);
        Check(Sha(fixture) == FixtureSha, "Use the immutable assisted two-player Nappa predecessor.");
        Check(content.NativeBattleGraphics is not null && parent.NativeBattleGraphics is null,
            "The current archive supplies a native module and the control archive has no module.");
        var game = PcSession.Restore(content, Encoding.UTF8.GetString(fixture));
        var control = PcSession.Restore(parent, Encoding.UTF8.GetString(fixture));
        Check(Domain(game) == Domain(control) && game.State.TestAssisted &&
            game.State is { Map: 5, Flying: false, Phase: PcPhase.Battle, Story: null } &&
            game.State.Party.Select(fighter => fighter.Id).SequenceEqual(new[] { 9, 1 }) &&
            game.State.Battle is { Encounter: 20, Enemies: [{ Id: 14, Hp: 60000, Ki: 65 }] } &&
            game.State.Party[0].Bp == 100,
            "Both public sessions restore the same retained assisted component.");
        var previousPower = game.State.Party[0].Bp;
        game.State.Party[0].Bp = 60000;
        control.State.Party[0].Bp = 60000;
        Check(Domain(game) == Domain(control), "Both copies receive only the declared Gohan battle-power preparation.");
        var orders = new[] { new PcOrder(1, 0, 0, 0), new PcOrder(0, 1, 0, 0) };
        foreach (var session in new[] { game, control })
            Check(orders.All(order => session.AvailableSkills(order.Player, order.Card).Contains(order.Skill) &&
                session.BattleOrderTargets(order.Player, order.Card, order.Skill).Contains(order.Target)),
                "Both unchanged physical cards are legal public orders and keep both fighters participating.");
        var before = game.Save();
        SaveArtifact(".before.pcsave.json", before);
        var inventory = JsonSerializer.Serialize(game.State.Inventory);
        game.CommitRound(orders);
        control.CommitRound(orders);
        SaveArtifact(".round.pcsave.json", game.Save());
        SaveArtifact(".events.json", JsonSerializer.Serialize(game.State.Battle!.Events,
            new JsonSerializerOptions { WriteIndented = true }));
        Check(Domain(game) == Domain(control) && JsonSerializer.Serialize(game.State.Inventory) == inventory,
            "Public round mechanics, HP, Ki, inventory and both random states match the module-absent control.");
        var replay = PcSession.Restore(content, before);
        replay.CommitRound(orders);
        Check(replay.Save() == game.Save(), "The declared preparation and public round have an exact restored future.");
        futures++;
        var battle = game.State.Battle!;
        var grouped = battle.NativeSkills?.Where(pair => pair.Value.Group is not null &&
            pair.Value.Action == 28 && pair.Value.EnemyAttacks).ToArray() ?? [];
        SaveArtifact(".contacts.json", JsonSerializer.Serialize(grouped,
            new JsonSerializerOptions { WriteIndented = true }));
        Check(grouped.Length >= 2 && grouped.Any(pair => pair.Value.Result.Hits != 3 || pair.Value.Result.Rank != 2),
            "This real public round must reach a grouped outcome outside H3/R2. Inspect the retained events/round artifacts if AI chooses another action.");
        Check(battle.Enemies[0].Ki == 57 && battle.Enemies[0].Hp > 0,
            "The surviving Nappa pays the grouped move's eight Ki exactly once.");
        var headerIndex = grouped[0].Value.Group!.HeaderEvent;
        Check(grouped.All(pair => pair.Value.Group!.HeaderEvent == headerIndex),
            "The captured first/rest contacts share one actual public header.");
        var activeSave = (string?)null;
        var headerChecked = false;
        while (battle.EventCursor < battle.Events.Count)
        {
            var eventIndex = battle.EventCursor;
            var value = battle.Events[eventIndex];
            if (value.Kind != PcBattleEventKind.GroupAttack &&
                !grouped.Any(pair => pair.Key == eventIndex))
            {
                game.AdvanceEvent();
                control.AdvanceEvent();
                continue;
            }
            game.BeginBattlePresentation();
            var oldProbe = PcSession.Restore(parent, control.Save());
            oldProbe.BeginBattlePresentation();
            var presentation = battle.Presentation!;
            var oldPresentation = oldProbe.State.Battle!.Presentation!;
            if (eventIndex == headerIndex)
            {
                Check(value.Kind == PcBattleEventKind.GroupAttack && presentation.Frames == 42 &&
                    oldPresentation.Frames == 42 && presentation.NativeSkill is null,
                    "The existing separate group header retains its 42-frame owner.");
                headerChecked = true;
                control.BeginBattlePresentation();
                while (battle.Presentation?.Event == eventIndex)
                {
                    Tick(game);
                    Tick(control);
                }
                Check(Domain(game) == Domain(control), "The existing presentation finishes with identical clocks and gameplay.");
                continue;
            }
            var request = battle.NativeSkills![eventIndex];
            if (presentation.NativeSkill is null)
            {
                Check(presentation.SkillClip is not null && presentation.SkillClip == oldPresentation.SkillClip &&
                    presentation.Frames == oldPresentation.Frames && oldPresentation.NativeSkill is null,
                    "Existing qualified static group tracks retain priority over the general native program.");
                staticContacts++;
                if (game.State.NativeEffectAudioHistory is { } history)
                {
                    CheckComponentHistory(game);
                    var routing = history.Runs.Last();
                    Check(!routing.EmitParts && routing.MovieFrames == presentation.Frames &&
                        routing.Cues.SequenceEqual(content.Data.BattleArtwork!.Skills!.Clips[presentation.SkillClip!.Value].Motion.Cues),
                        "The later exact static owner contributes routing only and retains its original phrase PCM.");
                    var saved = game.Save();
                    var restored = PcSession.Restore(content, saved);
                    Check(restored.Save() == saved, "The native-to-static sound continuation restores canonically.");
                    var mixer = new PcAudioMixer(audio) { Volume = 1 };
                    var playback = new PcBattleAudioPlayback(audio, mixer);
                    playback.Synchronize(restored);
                    var cue = PcBattleAudioPlayback.Key(content.Data.BattleArtwork.Skills.Clips[presentation.SkillClip.Value].Motion);
                    Check(playback.ActiveCue == cue, "The exact later static PCM remains preferred.");
                    ComparePcm(restored, mixer, cue);
                    staticRoutingChecks++;
                    futures++;
                }
                control.BeginBattlePresentation();
                while (battle.Presentation?.Event == eventIndex)
                {
                    Tick(game);
                    Tick(control);
                }
                Check(Domain(game) == Domain(control), "The existing presentation finishes with identical clocks and gameplay.");
                continue;
            }
            Check(oldPresentation.NativeSkill is null && oldPresentation.SkillClip is null &&
                presentation.SkillClip is null && presentation.MotionClip is null &&
                presentation.NativeSkill.RequestSha256 == request.Identity() &&
                request.Group is not null && game.NativeGraphicsUnavailableReason is null,
                "Production BeginBattlePresentation selects the new grouped program for the previously unowned result.");
            var checkpoint = presentation.NativeSkill;
            Check(checkpoint.EntryClock4F == unchecked((ushort)game.State.Ticks) &&
                checkpoint.EntryClock51 == game.FrameCounter &&
                request.Result.Flow == request.Group!.SourceFlow(request.Result.RepeatCount),
                "The native contact owns its physical group coordinates and both live entry clocks.");
            var prepared = PcNativeSelectedSkillMovie.Prepare(content.NativeBattleGraphics!, request,
                checkpoint.EntryClock4F, checkpoint.EntryClock51, 1800);
            Check(prepared.Movie is not null, "The saved precontact request independently prepares.");
            var movie = prepared.Movie!;
            Check(movie.Frames == presentation.Frames && movie.CueKey == checkpoint.CueKey,
                "Public native playback retains its finite source movie clock and cue identity.");
            if (activeSave is null)
            {
                activeSave = Path.GetFullPath(freshPrefix + ".active-native.pcsave.json");
                SaveArtifact(".active-native.pcsave.json", game.Save());
            }
            Check(request.Group!.Ordinal == 0 && request.Group.Count == 2 && request.Player == 0 &&
                request.Result.Hits == 2 && request.Result.Rank == 1 &&
                checkpoint.CueKey == "battle-motion-F23BD2922197FA2C5AFB92BC3C3EDECA907A008FB6562EFF2BA34BCB55BC7393" &&
                checkpoint.ComponentAudioRun is not null && checkpoint.Audio is null && checkpoint.ReleaseClip is null,
                "The actual unforced H2/R1 grouped contact selects converted components for its missing finite phrase.");
            CheckComponentHistory(game);
            var runIndex = checkpoint.ComponentAudioRun!.Value;
            var capturedRun = game.State.NativeEffectAudioHistory!.Runs[runIndex];
            Check(capturedRun.EmitParts && capturedRun.MovieFrames == movie.Frames &&
                capturedRun.Cues.SequenceEqual(movie.Cues),
                "The saved sound owner contains this actual native movie's exact ordered requests.");
            const string audioStatus = "AvailableComponents";
            var samples = new[] { 0, 10, Math.Min(movie.Frames - 1, movie.Cues.First().Frame + 2),
                movie.Frames / 2, movie.Frames - 1 }.ToHashSet();
            for (var frame = 0; frame < movie.Frames; frame++)
            {
                Check(battle.Presentation?.Frame == frame, "Native grouped pictures advance once per host step.");
                PcSession? future = null;
                if (samples.Contains(frame))
                {
                    var saved = game.Save();
                    var pixels = PcBattleRenderer.Render(game, includeTerrain: true);
                    Check(pixels.AsSpan().SequenceEqual(movie.Render(frame)) && game.Save() == saved,
                        "Public rendering uses the captured native program without changing the session.");
                    var restored = PcSession.Restore(content, saved);
                    Check(restored.Save() == saved &&
                        PcBattleRenderer.Render(restored, includeTerrain: true).AsSpan().SequenceEqual(pixels),
                        "Grouped native pictures and physical identities survive canonical save/restore.");
                    var mixer = new PcAudioMixer(audio) { Volume = 1 };
                    var playback = new PcBattleAudioPlayback(audio, mixer);
                    playback.Synchronize(restored);
                    CheckComponentHistory(restored);
                    var history = restored.State.NativeEffectAudioHistory!;
                    var selectedRun = history.Runs[runIndex];
                    Check(history.Frame - selectedRun.StartFrame == frame &&
                        playback.NativeAudioStatus == audioStatus && playback.ActiveCue == checkpoint.CueKey &&
                        playback.SamplePosition == PcNativeEffectAudioPlan.SampleAt(history.Frame) -
                            PcNativeEffectAudioPlan.SampleAt(selectedRun.StartFrame),
                        "Actual component playback retains its movie association and independent saved sound clock.");
                    ComparePcm(restored, mixer);
                    Tick(restored);
                    future = restored;
                    pictures++;
                }
                if (frame == movie.Frames - 1)
                {
                    var reset51 = (control.FrameCounter & 0xFFF9) | 2;
                    control.State.FrameCounterOffset = unchecked((ushort)(reset51 - control.State.Ticks));
                }
                Tick(game);
                control.TickBattleClock();
                control.TickMotionAudioRelease();
                if (frame == movie.Frames - 1) control.AdvanceEvent();
                if (future is not null)
                {
                    Check(future.Save() == game.Save(), "A restored native group frame has the same next host step.");
                    futures++;
                }
                Check(Domain(game) == Domain(control),
                    "Native playback preserves gameplay and the independently matched completion clock.");
            }
            nativeContacts.Add(new
            {
                Event = eventIndex, request.Group, request.Player, request.Enemy, request.Result,
                movie.Frames, movie.CueKey, AudioStatus = audioStatus, checkpoint.ReleaseClip,
                checkpoint.ComponentAudioRun, CapturedSoundRequests = capturedRun.Cues.Length,
                checkpoint.EntryClock4F, checkpoint.EntryClock51
            });
        }
        Check(headerChecked && nativeContacts.Count > 0 && battle.Hud is null &&
            Domain(game) == Domain(control) && PcSession.Restore(content, game.Save()).Save() == game.Save(),
            "The group header, new outcome and retired historical requests finish canonically.");
        for (var age = 0; (game.MotionAudioReleaseCue is not null ||
            game.State.NativeFiniteAudioReleases is not null || game.State.NativeEffectAudioHistory is not null) && age < 600; age++)
        {
            game.TickBattleClock();
            game.TickMotionAudioRelease();
            control.TickBattleClock();
            control.TickMotionAudioRelease();
        }
        Check(game.MotionAudioReleaseCue is null && game.State.NativeFiniteAudioReleases is null &&
            game.State.NativeEffectAudioHistory is null && Domain(game) == Domain(control) &&
            staticRoutingChecks == 1 && componentExpiryChecks > 0 && nonzeroPcmFrames > 0,
            "Actual component PCM is audible, crosses into the next exact owner and expires without changing the round outcome.");
        var next = (from player in game.PlanningPlayers
                    from card in Enumerable.Range(0, game.State.Hand.Count)
                    where game.AvailableSkills(player, card).Contains(0)
                    from target in game.BattleOrderTargets(player, card, 0)
                    select new PcOrder(player, card, 0, target)).FirstOrDefault();
        Check(next is not null && control.AvailableSkills(next.Player, next.Card).Contains(next.Skill) &&
            control.BattleOrderTargets(next.Player, next.Card, next.Skill).Contains(next.Target),
            "Both public sessions accept the same next legal order.");
        var nextBefore = game.Save();
        game.CommitRound(new[] { next! });
        control.CommitRound(new[] { next! });
        var nextCopy = PcSession.Restore(content, nextBefore);
        nextCopy.CommitRound(new[] { next! });
        Check(Domain(game) == Domain(control) && nextCopy.Save() == game.Save(),
            "The next public round retains mechanics, resources, random states and its saved future.");
        futures++;
        Check(Sha(File.ReadAllBytes(retainedFixture)) == FixtureSha, "The retained fixture remains unchanged.");
        return new
        {
            Passed = true, Checks = checks, PublicRounds = 2, PublicPictures = pictures, SavedFutures = futures,
            NativeContacts = nativeContacts, StaticContacts = staticContacts, HeaderFrames = 42,
            ComparedPcmFrames = pcmFrames, NonzeroPcmFrames = nonzeroPcmFrames,
            ComponentHistoryChecks = componentHistoryChecks, StaticRoutingChecks = staticRoutingChecks,
            ComponentExpiryChecks = componentExpiryChecks,
            ActiveNativeSave = activeSave, NativeContextSha256 = FixtureSha,
            ModuleSha256 = content.Data.NativeBattleGraphics!.Sha256,
            Assistance = new
            {
                EarnedCampaign = false, RetainedAssistedComponent = true,
                InheritedPartyAndEnemyHp = 60000, InheritedBattlePower = 100,
                AdditionalBattlePowerPlayer = 0, AdditionalBattlePowerBefore = previousPower,
                AdditionalBattlePowerAfter = 60000, NewCardEdits = false, NewRandomEdits = false,
                NewRosterEdits = false, ForcedResults = false, ForcedEncounter = false
            }
        };
    }
}
