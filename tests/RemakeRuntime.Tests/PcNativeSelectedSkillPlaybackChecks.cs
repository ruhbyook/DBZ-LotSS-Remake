using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeRuntime.Tests;

public static class PcNativeSelectedSkillPlaybackChecks
{
    private const string FixtureSha = "0F363DFAA153F41B54E2330CF2282AB9123FC67B047D60B93C7773673B3D4D75";

    private static string Sha(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));

    private static string Domain(PcSession session)
    {
        var state = JsonNode.Parse(session.Save())!.AsObject();
        state.Remove("Content");
        // Release identity/offset/expiry is checked independently below.
        state.Remove("MotionAudioRelease");
        if (state["Battle"] is JsonObject battle)
        {
            battle.Remove("NativeSkills");
            battle.Remove("Presentation");
        }
        return state.ToJsonString();
    }

    public static object Run(PcContent content, PcContent parent, PcAudioBank audio,
        string retainedFixture, string backendProof, string? activeSavePath = null)
    {
        if (activeSavePath is not null && File.Exists(activeSavePath))
            throw new IOException("Preserve the earlier active native save.");
        var checks = 0;
        var pictures = 0;
        var futures = 0;
        var pcmChecks = 0;
        var prefixEventsSkipped = 0;
        void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidDataException(message);
            checks++;
        }
        var bytes = File.ReadAllBytes(retainedFixture);
        Check(Sha(bytes) == FixtureSha, "Use the retained assisted Nappa predecessor unchanged.");
        var proofBytes = File.ReadAllBytes(backendProof);
        using var proofDocument = JsonDocument.Parse(proofBytes);
        var proof = proofDocument.RootElement;
        Check(proof.GetProperty("Passed").GetBoolean() &&
            proof.GetProperty("NativeInitializerUsed").GetBoolean() &&
            !proof.GetProperty("SourceRamOrVideoSeedUsed").GetBoolean() &&
            proof.GetProperty("Cases").GetArrayLength() == 3,
            "The separate full-film backend qualification must pass first.");
        Check(content.NativeBattleGraphics is not null && content.Data.NativeBattleGraphics is not null &&
            parent.NativeBattleGraphics is null && parent.Data.NativeBattleGraphics is null &&
            proof.GetProperty("ModuleSha256").GetString() == content.Data.NativeBattleGraphics.Sha256,
            "Compare the qualified module with a module-absent predecessor.");

        var json = Encoding.UTF8.GetString(bytes);
        var game = PcSession.Restore(content, json);
        var control = PcSession.Restore(parent, json);
        Check(Domain(game) == Domain(control) && game.State.TestAssisted &&
            game.State is { Map: 5, Flying: false, Story: null, Phase: PcPhase.Battle,
                Battle: { Encounter: 20, EventCursor: 0, Presentation: null } } &&
            game.State.Party.Select(fighter => fighter.Id).SequenceEqual(new[] { 9, 1 }) &&
            game.State.Party.All(fighter => fighter.Hp == 60000 && fighter.MaxHp == 60000 && fighter.Ki == 65) &&
            game.State.Battle.Enemies is [{ Id: 14, Hp: 60000 }],
            "Restore the same declared assisted two-player Nappa component through the normal loader.");
        var originalCard = game.State.Hand[0];
        Check(originalCard == control.State.Hand[0] && originalCard is { Attack: 1, Defense: 8, Style: 0 },
            "The only new assistance starts from the exact retained card.");
        game.State.Hand[0] = originalCard with { Attack = 5, Style = 5 };
        control.State.Hand[0] = originalCard with { Attack = 5, Style = 5 };
        Check(Domain(game) == Domain(control), "Both copies receive the identical declared card preparation.");
        var slots = game.AvailableSkills(1, 0)
            .Where(slot => game.Data.ResolveAction(1, slot, game.State.Hand[0].Attack).ActionId == 7).ToArray();
        Check(slots.Length == 1 && game.BattleOrderTargets(1, 0, slots[0]).Contains(0) &&
            game.AvailableSkills(0, 1).Contains(0) && game.BattleOrderTargets(0, 1, 0).Contains(0),
            "Piccolo's selected raw7 and Gohan's physical order are public legal choices.");
        var orders = new[] { new PcOrder(1, 0, slots[0], 0), new PcOrder(0, 1, 0, 0) };
        Check(orders.All(order => control.AvailableSkills(order.Player, order.Card).Contains(order.Skill) &&
            control.BattleOrderTargets(order.Player, order.Card, order.Skill).Contains(order.Target)),
            "The module-absent predecessor accepts exactly the same orders.");
        var beforeRound = game.Save();
        var initialKi = game.State.Party[1].Ki;
        var stock = JsonSerializer.Serialize(game.State.Inventory);
        game.CommitRound(orders);
        control.CommitRound(orders);
        Check(Domain(game) == Domain(control) && initialKi - game.State.Party[1].Ki == 4 &&
            JsonSerializer.Serialize(game.State.Inventory) == stock,
            "The new renderer preserves whole-round damage, resources, statuses and both RNG states.");
        var repeated = PcSession.Restore(content, beforeRound);
        repeated.CommitRound(orders);
        Check(repeated.Save() == game.Save(), "The public order has an exact restored future.");
        futures++;
        var battle = game.State.Battle!;
        var eventIndices = battle.Events.Select((value, index) => (value, index))
            .Where(row => row.value.Kind == PcBattleEventKind.Damage && !row.value.EnemyActor &&
                row.value.Actor == 1 && row.value.Target == 0 && row.value.Action == 7)
            .Select(row => row.index).ToArray();
        Check(eventIndices.Length == 1 && battle.NativeSkills?.ContainsKey(eventIndices[0]) == true &&
            control.State.Battle!.NativeSkills is null,
            "The actual selected Piccolo contact retains one native request in its physical party slot.");
        var selectedEvent = eventIndices[0];
        while (battle.EventCursor < selectedEvent)
        {
            game.AdvanceEvent();
            control.AdvanceEvent();
            prefixEventsSkipped++;
        }
        Check(Domain(game) == Domain(control) && game.MotionAudioReleaseCue is null,
            "Skipping earlier already-owned events preserves the exact target predecessor.");
        var oldProbe = PcSession.Restore(parent, control.Save());
        oldProbe.BeginBattlePresentation();
        Check(oldProbe.State.Battle!.Presentation is
            { Frames: 42, SkillClip: null, MotionClip: null, PoseTimeline: false, NativeSkill: null },
            "This real later-Earth raw7 entry previously used the42-picture generic presentation.");

        var entry4F = unchecked((ushort)game.State.Ticks);
        var entry51 = game.FrameCounter;
        game.BeginBattlePresentation();
        var presentation = battle.Presentation!;
        Check(presentation.NativeSkill is not null && presentation.SkillClip is null &&
            presentation.MotionClip is null && !presentation.PoseTimeline &&
            presentation.Frames is > 42 and <= 1800 && presentation.PlayerIdentity == 1 &&
            presentation.EnemyIdentity == 14 && !presentation.EnemyAttacks &&
            game.NativeGraphicsUnavailableReason is null && game.NativeGraphicsRequiredText is null,
            "Normal BeginBattlePresentation selects the finite native program ahead of the old fallback.");
        var checkpoint = presentation.NativeSkill!;
        var request = battle.NativeSkills![selectedEvent];
        Check(checkpoint.EntryClock4F == entry4F && checkpoint.EntryClock51 == entry51 &&
            checkpoint.ModuleSha256 == content.Data.NativeBattleGraphics!.Sha256 &&
            checkpoint.RequestSha256 == request.Identity() && request.Player == 1 && request.Enemy == 0 &&
            request.Action == 7 && request.Effect == 38 && request.Result.Flow == 0x42,
            "The public movie binds immutable precontact input, actual entry clocks and ordinary source flow.");
        var build = PcNativeSelectedSkillMovie.Prepare(content.NativeBattleGraphics!, request,
            entry4F, entry51, 1800);
        Check(build.Movie is not null, "The captured public request independently prepares.");
        var movie = build.Movie!;
        Check(movie.Frames == presentation.Frames && movie.CueKey == checkpoint.CueKey &&
            movie.AudioAvailability(audio, checkpoint.ReleaseClip.HasValue) == "Available" &&
            checkpoint.CueKey is not null && audio.Contains(checkpoint.CueKey),
            "The native picture clock owns an existing complete finite sound phrase.");
        string? activeSaveSha = null;
        if (activeSavePath is not null)
        {
            activeSavePath = Path.GetFullPath(activeSavePath);
            Directory.CreateDirectory(Path.GetDirectoryName(activeSavePath)!);
            var activeBytes = Encoding.UTF8.GetBytes(game.Save());
            using var output = new FileStream(activeSavePath, FileMode.CreateNew, FileAccess.Write);
            output.Write(activeBytes);
            activeSaveSha = Sha(activeBytes);
        }
        var samples = Enumerable.Range(0, 16).Concat(movie.Cues.SelectMany(cue => new[] { cue.Frame, cue.Frame + 1 }))
            .Concat(new[] { movie.Frames / 2, movie.Frames - 2, movie.Frames - 1 })
            .Where(frame => frame >= 0 && frame < movie.Frames).ToHashSet();

        void Tick(PcSession owner)
        {
            owner.TickBattleClock();
            owner.TickMotionAudioRelease();
            owner.TickBattlePresentation();
        }
        void SavedPcm(PcSession owner)
        {
            var saved = owner.Save();
            var restored = PcSession.Restore(content, saved);
            var mixer = new PcAudioMixer(audio) { Volume = 1 };
            var playback = new PcBattleAudioPlayback(audio, mixer);
            playback.Synchronize(restored);
            var active = restored.State.Battle?.Presentation;
            var voices = new List<(string Cue, int Position)>();
            if (active?.NativeSkill?.CueKey is { } cue)
            {
                Check(playback.NativeAudioStatus == "Available" && playback.ActiveCue == cue &&
                    playback.SamplePosition == active.Frame * PcAudioBank.SampleRate / 60,
                    "Saved native audio routes to the exact finite phrase offset.");
                voices.Add((cue, active.Frame * PcAudioBank.SampleRate / 60));
            }
            if (restored.MotionAudioReleaseCue is { } release)
                voices.Add((release, restored.MotionAudioReleasePosition!.Value));
            var mixed = new short[128];
            mixer.Mix(mixed);
            for (var sample = 0; sample < mixed.Length; sample++)
            {
                var expected = 0;
                foreach (var voice in voices)
                {
                    var clip = audio.Clip(voice.Cue);
                    var position = voice.Position * 2 + sample;
                    if (position < clip.Samples.Length) expected += clip.Samples[position];
                }
                Check(mixed[sample] == (short)Math.Clamp(expected, short.MinValue, short.MaxValue),
                    "Saved native and release PCM equals the packaged stereo samples.");
            }
            Check(owner.Save() == saved, "Headless saved audio seeking is read-only.");
            pcmChecks++;
        }
        for (var frame = 0; frame < movie.Frames; frame++)
        {
            PcSession? restoredFuture = null;
            Check(battle.Presentation is { } active && active.Frame == frame,
                "The public native movie advances one picture per host step.");
            if (samples.Contains(frame))
            {
                var saved = game.Save();
                var hud = JsonSerializer.Serialize(game.BattleHud);
                var pixels = PcBattleRenderer.Render(game, includeTerrain: true);
                Check(pixels.AsSpan().SequenceEqual(movie.Render(frame)) && game.Save() == saved &&
                    JsonSerializer.Serialize(game.BattleHud) == hud,
                    "Normal public rendering equals the captured native movie without changing gameplay or HUD.");
                var restored = PcSession.Restore(content, saved);
                Check(restored.Save() == saved &&
                    PcBattleRenderer.Render(restored, includeTerrain: true).AsSpan().SequenceEqual(pixels),
                    "Saved native pictures restore both source clocks and identities canonically.");
                pictures++;
                SavedPcm(game);
                if (frame is 0 or 10 || frame == movie.Frames / 2 || frame == movie.Frames - 1)
                {
                    restoredFuture = restored;
                    Tick(restoredFuture);
                }
            }
            if (frame == movie.Frames - 1)
            {
                // The control skips the native film. Mirror just sourceCA7D
                // before its matching host tick, preserving elapsed time.
                var clock = (control.FrameCounter & 0xFF00) | ((control.FrameCounter & 0xF9) | 2);
                control.State.FrameCounterOffset = unchecked((ushort)(clock - control.State.Ticks));
            }
            Tick(game);
            if (restoredFuture is not null)
            {
                Check(game.Save() == restoredFuture.Save(), "The live native host step equals its restored future.");
                futures++;
            }
            control.TickBattleClock();
            control.TickMotionAudioRelease();
            if (frame == movie.Frames - 1) control.AdvanceEvent();
            Check(Domain(game) == Domain(control), "Every native picture preserves gameplay and the independently matched world clocks.");
        }
        Check(battle.Presentation is null && battle.EventCursor == selectedEvent + 1 &&
            game.FrameCounter == control.FrameCounter, "Natural native completion advances once and resets51 once.");
        var releaseFrames = 0;
        if (game.MotionAudioReleaseCue is { } releasedCue)
        {
            Check(releasedCue == checkpoint.CueKey && checkpoint.ReleaseClip is not null &&
                game.MotionAudioReleasePosition == movie.Frames * PcAudioBank.SampleRate / 60,
                "A finite post-picture voice retains its qualified saved release association and offset.");
            SavedPcm(game);
            var releaseSave = game.Save();
            var releaseCopy = PcSession.Restore(content, releaseSave);
            game.TickBattleClock();
            game.TickMotionAudioRelease();
            releaseCopy.TickBattleClock();
            releaseCopy.TickMotionAudioRelease();
            control.TickBattleClock();
            control.TickMotionAudioRelease();
            Check(game.Save() == releaseCopy.Save(), "The saved release advances exactly once per unpaused world step.");
            futures++;
            releaseFrames++;
        }
        while (game.MotionAudioReleaseCue is not null && releaseFrames < 600)
        {
            game.TickBattleClock();
            game.TickMotionAudioRelease();
            control.TickBattleClock();
            control.TickMotionAudioRelease();
            releaseFrames++;
        }
        Check(game.MotionAudioReleaseCue is null && Domain(game) == Domain(control),
            "The finite release expires without extra event, resource or RNG changes.");
        while (battle.EventCursor < battle.Events.Count)
        {
            game.AdvanceEvent();
            control.AdvanceEvent();
        }
        Check(battle.Hud is null && Domain(game) == Domain(control) &&
            PcSession.Restore(content, game.Save()).Save() == game.Save(),
            "Consumed native requests remain canonical after historical HUD retirement.");
        var next = (from player in game.PlanningPlayers
                    from card in Enumerable.Range(0, game.State.Hand.Count)
                    where game.AvailableSkills(player, card).Contains(0)
                    from target in game.BattleOrderTargets(player, card, 0)
                    select new PcOrder(player, card, 0, target)).FirstOrDefault();
        Check(next is not null && control.AvailableSkills(next.Player, next.Card).Contains(next.Skill) &&
            control.BattleOrderTargets(next.Player, next.Card, next.Skill).Contains(next.Target),
            "Both public sessions accept the same next legal physical order.");
        var nextSaved = game.Save();
        game.CommitRound(new[] { next! });
        control.CommitRound(new[] { next! });
        var nextRestored = PcSession.Restore(content, nextSaved);
        nextRestored.CommitRound(new[] { next! });
        Check(Domain(game) == Domain(control) && game.Save() == nextRestored.Save(),
            "The next public round preserves original resources, damage, RNG and its restored future.");
        futures++;
        Check(Sha(File.ReadAllBytes(retainedFixture)) == FixtureSha, "The retained native fixture remains unchanged.");
        return new
        {
            Passed = true, Checks = checks, PublicRounds = 2, SavedFutures = futures,
            PublicPictures = pictures, SavedPcmSeeks = pcmChecks, PrefixEventsSkipped = prefixEventsSkipped,
            NativeFrames = movie.Frames, OldGenericFrames = 42, selectedEvent,
            Player = 1, Actor = 1, Target = 14, Action = 7, EntryClock4F = entry4F, EntryClock51 = entry51,
            CueKey = checkpoint.CueKey, checkpoint.ReleaseClip, ReleaseFrames = releaseFrames,
            NativeContextSha256 = FixtureSha, BackendProofSha256 = Sha(proofBytes), checkpoint.ModuleSha256,
            ActiveNativeSave = activeSavePath, ActiveNativeSaveSha256 = activeSaveSha,
            Assistance = new
            {
                EarnedCampaign = false, RetainedAssistedComponent = true,
                InheritedPartyAndEnemyHp = 60000, InheritedBattlePower = 100,
                AdditionalCardIndex = 0, BeforeCard = originalCard,
                AfterCard = originalCard with { Attack = 5, Style = 5 },
                NewRosterEdits = false, NewStatEdits = false, NewItemEdits = false,
                NewRandomEdits = false, NewPositionEdits = false, ForcedEncounter = false
            }
        };
    }
}
