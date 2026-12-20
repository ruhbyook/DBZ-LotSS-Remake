using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

internal static class PcSuperSaiyanBarragePulseChecks
{
    // Configuration pins NativeContext, SourceProof, NativeProof and Audio.
    internal static object Run(PcContent content, string configuration)
    {
        using var configDocument = JsonDocument.Parse(File.ReadAllBytes(configuration));
        var config = configDocument.RootElement;
        var checks = 0;
        var futures = 0;
        var renders = 0;
        var pcm = 0;
        var refusals = 0;
        var prefixFrames = 0;
        var legacyFrames = 0;
        void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidDataException(message);
        }
        byte[] Pin(JsonElement pin)
        {
            var bytes = File.ReadAllBytes(pin.GetProperty("Path").GetString()!);
            Check(Hash(bytes).Equals(pin.GetProperty("Sha256").GetString(), StringComparison.OrdinalIgnoreCase), "Exact retained proof input.");
            return bytes;
        }
        void Step(PcSession game, Action<PcSession> action)
        {
            var before = game.Save();
            var loaded = PcSession.Restore(content, before);
            Check(loaded.Save() == before, "Canonical public predecessor.");
            action(game);
            action(loaded);
            Check(game.Save() == loaded.Save(), "Exact saved public continuation.");
            Check(PcSession.Restore(content, game.Save()).Save() == game.Save(), "Canonical public successor.");
            futures++;
        }
        void Reject(PcSession game, string label, Action<PcSave> edit)
        {
            var altered = JsonSerializer.Deserialize<PcSave>(game.Save())!;
            edit(altered);
            var rejected = false;
            try { _ = PcSession.Restore(content, JsonSerializer.Serialize(altered)); }
            catch (InvalidDataException) { rejected = true; }
            Check(rejected, "Malformed owner refused " + label);
            refusals++;
        }

        var packetBytes = Pin(config.GetProperty("NativeContext"));
        using var packetDocument = JsonDocument.Parse(packetBytes);
        var packet = packetDocument.RootElement;
        var sourceBytes = Pin(config.GetProperty("SourceProof"));
        using var sourceDocument = JsonDocument.Parse(sourceBytes);
        var source = sourceDocument.RootElement;
        using var nativeDocument = JsonDocument.Parse(Pin(config.GetProperty("NativeProof")));
        var native = nativeDocument.RootElement;
        Check(Hash(packetBytes) == "D344DBAC4B3937709DFCF3136B463012B8A757AC8960E96C80F481931F64C8AD" &&
              packet.GetProperty("Charged").GetBoolean(), "Exact actual charged fixture branch.");
        Check(packet.GetProperty("Actor").GetInt32() == 59 && packet.GetProperty("Action").GetInt32() == 3 &&
              packet.GetProperty("PlayerIndex").GetInt32() == 0 && packet.GetProperty("SelectedEnemyIdentity").GetInt32() == 56 &&
              packet.GetProperty("Map").GetInt32() == 24 && packet.GetProperty("MapFlags").GetInt32() == 1 &&
              !packet.GetProperty("Air").GetBoolean() && packet.GetProperty("SourcePlayerPalettePulse").GetInt32() == 3 &&
              packet.GetProperty("SourceEnemyPalettePulse").GetInt32() == 0 && !packet.GetProperty("DirectStateEdited").GetBoolean(),
            "Actual held-Kami Super Saiyan chosen raw3 context.");
        Check(source.GetProperty("Passed").GetBoolean() && !source.GetProperty("OriginalCpuExecuted").GetBoolean() &&
              source.GetProperty("NativeLibraryCalls").GetInt32() == 0 &&
              source.GetProperty("NativeContextSha256").GetString() == Hash(packetBytes) &&
              native.GetProperty("Passed").GetBoolean() && native.GetProperty("NativeContextSha256").GetString() == Hash(packetBytes) &&
              native.GetProperty("SourceProofSha256").GetString() == Hash(sourceBytes), "Exact independent source and native reuse evidence.");
        var observed = packet.GetProperty("ActualLocalResult");
        var hits = observed.GetProperty("Hits").GetInt32();
        var rank = observed.GetProperty("Rank").GetInt32();
        var modifier = observed.GetProperty("Modifier").GetInt32();
        var sourceRow = source.GetProperty("Cases").EnumerateArray().Single(row => row.GetProperty("Hits").GetInt32() == hits &&
            row.GetProperty("Rank").GetInt32() == rank && row.GetProperty("Modifier").GetInt32() == modifier);
        var frameHashes = sourceRow.GetProperty("FrameHashes").Deserialize<string[]>()!;
        Check(hits == 2 && rank == 3 && modifier == 4 && frameHashes.Length == 652,
            "Actual charged source retains h2/r3/m4 and all652 pictures.");
        Check(native.GetProperty("StrictNativeSourceFrames").GetInt32() == frameHashes.Length &&
              native.GetProperty("IsolatedBodyRgbaComparisons").GetInt32() == frameHashes.Length * 2 &&
              native.GetProperty("SourcePoseOffsetComparisons").GetInt32() == frameHashes.Length * 2,
            "Every actual source frame has qualified native body and pose binding.");

        var beforePath = packet.GetProperty("NativeCheckpoint").GetString()!;
        var afterPath = packet.GetProperty("AfterCheckpoint").GetString()!;
        var beforeBytes = File.ReadAllBytes(beforePath);
        var afterBytes = File.ReadAllBytes(afterPath);
        Check(Hash(beforeBytes) == packet.GetProperty("NativeCheckpointSha256").GetString() &&
              Hash(afterBytes) == packet.GetProperty("AfterCheckpointSha256").GetString(), "Immutable actual before/after cast states.");
        var before = System.Text.Encoding.UTF8.GetString(beforeBytes);
        var after = System.Text.Encoding.UTF8.GetString(afterBytes);
        var initial = PcSession.Restore(content, before);
        Check(initial.State is { Map: 24, Flying: false, Phase: PcPhase.Battle, Battle.Encounter: 86 } &&
              initial.State.Party[0].Id == 59 && initial.State.Party[0].ToRecord(content.Data).FavoriteCardStyle == 6,
            "Retained assisted final-battle body has its real favorite6.");
        var wish = packet.GetProperty("PublicHandWish");
        var wishPath = wish.GetProperty("BeforeCheckpoint").GetString()!;
        var wishBytes = File.ReadAllBytes(wishPath);
        Check(Hash(wishBytes) == wish.GetProperty("BeforeCheckpointSha256").GetString(), "Retained public wish predecessor.");
        var supplied = PcSession.Restore(content, System.Text.Encoding.UTF8.GetString(wishBytes));
        var slot = wish.GetProperty("OriginalSlot").GetInt32();
        Check(wish.GetProperty("Item").GetInt32() == 15 && supplied.CanUsePorungaWish(slot, PcPorungaWish.Hand), "Actually held Porunga permits the real hand wish.");
        Step(supplied, session => session.UsePorunga(slot, PcPorungaWish.Hand));
        var bp = packet.GetProperty("PublicPowerCard");
        var bpPath = bp.GetProperty("BeforeCheckpoint").GetString()!;
        var bpBytes = File.ReadAllBytes(bpPath);
        Check(Hash(bpBytes) == bp.GetProperty("BeforeCheckpointSha256").GetString() && supplied.Save() == PcSession.Restore(content, System.Text.Encoding.UTF8.GetString(bpBytes)).Save(),
            "Public hand wish reaches the exact held-Kami predecessor.");
        var bpSlot = bp.GetProperty("OriginalSlot").GetInt32();
        Check(bp.GetProperty("Item").GetInt32() == 6 && supplied.State.Inventory[bpSlot].Id == 6 && supplied.BattleItemTargets(bpSlot).Contains(0),
            "The retained inventory actually holds the eligible Kami card.");
        Step(supplied, session => Check(session.UseBattleItem(bpSlot, 0).Item == 6, "Publicly use the actually held Kami card."));
        Check(supplied.Save() == initial.Save(), "Actual public hand wish and Kami use reach the exact charged pre-cast state.");
        var orders = new[] { new PcOrder(0, 0, 2, 0) };
        Check(initial.State.Hand[0] is { Attack: 8, Defense: 8, Style: 5 } && initial.AvailableSkills(0, 0).Contains(2) &&
              initial.Data.ResolveAction(59, 2, 8).ActionId == 3 && initial.BattleOrderTargets(0, 0, 2).Contains(0), "Real hand and public raw3 order remain legal.");
        var plain = PcSession.Restore(content, initial.Save());
        plain.CommitRound(orders);
        var contacts = initial.CommitRoundWithKiTrace(orders);
        Check(initial.Save() == plain.Save() && contacts.Any(contact => contact.CasterIdentity == 59 && contact.Action == 3 &&
              contact.EventIndex == packet.GetProperty("ActualEventIndex").GetInt32() && contact.RawHits == hits && contact.Rank == rank &&
              contact.Modifier == modifier && contact.RawDamage == observed.GetProperty("RawDamage").GetInt32()), "Public cast retains exact local result and plain/traced equality.");
        var retained = PcSession.Restore(content, after);
        Check(Domain(initial) == Domain(retained), "Whole-round damage, follow-ups, resources, cards and RNG preserve the immutable outcome.");
        var battle = initial.State.Battle!;
        var eventIndex = packet.GetProperty("ActualEventIndex").GetInt32();
        Check(battle.Events[eventIndex] is { Actor: 0, Target: 0, Action: 3, EnemyActor: false, Kind: PcBattleEventKind.Damage }, "Exact actual charged primary contact.");
        if (battle.SkillVisuals?.GetValueOrDefault(eventIndex) is not { Scene: 20 } visual)
            return new { Passed = false, Stage = "Favorite6BarragePulseOwner", Checks = checks, SavedFutures = futures,
                Actor = 59, Target = 56, Action = 3, Favorite = 6, Hits = hits, Rank = rank, Modifier = modifier,
                NativeContextSha256 = Hash(packetBytes), WholeRoundOutcomePreserved = true,
                RuntimeSha256 = Hash(File.ReadAllBytes(typeof(PcSession).Assembly.Location)), CampaignComplete = false };

        var palette = content.Data.BattleArtwork!.Motion!.Visuals!.PaletteStyles[59];
        var context = PcOrdinaryBarrageContext.Create(hits, rank, modifier, palette);
        var result = PcOrdinaryBarrageContext.Result(hits, rank);
        Check(visual is { Action: 3, Flags: 1, Air: false, PlayerIdentity: 59, EnemyIdentity: 56, PlayerPalettePulse: 3, EnemyPalettePulse: 0 } &&
              visual.Context == context && context == 282 &&
              visual.Result == result,
            "Shared raw3 retains its actual identities and qualified phase2 source profile.");
        while (battle.EventCursor < eventIndex) Step(initial, session => session.AdvanceEvent());
        Reject(initial, "pending historical HUD", state => state.Battle!.Hud = null);
        var hud = JsonSerializer.Serialize(initial.BattleHud);
        var clock4F = initial.State.Ticks;
        var clock51 = initial.FrameCounter;
        var effectPhase = (int)(clock51 & 255);
        var phase4F = (int)(clock4F & 7);
        var clipIndex = native.GetProperty("NativeClip").GetInt32();
        var pendingClockSave = initial.Save();
        var clockPairs = PcSkillPaletteClockPairChecks.Run(content, pendingClockSave, eventIndex, clipIndex, 3);
        Check(initial.Save() == pendingClockSave, "Declared clock-only component clones preserve the live pending session.");
        Step(initial, session => session.BeginBattlePresentation());
        Check(battle.Presentation is { MotionClip: null, PlayerIdentity: 59, EnemyIdentity: 56 } movie &&
              movie.PalettePhase == phase4F && movie.EffectPalettePhase == effectPhase && movie.SkillClip == clipIndex && movie.Frames == frameHashes.Length, "Public event starts the existing qualified component clip.");
        var clip = content.Data.BattleArtwork.Skills!.Clips[clipIndex];
        Check(content.Data.BattleArtwork.Skills.PaletteAnimations?.HasClip(clipIndex) == true &&
              effectPhase == (packet.GetProperty("SourceClock51").GetInt32() & 255),
            "Begin captures the qualified source0051 background/effect phase independently of body pulses.");
        Reject(initial, "negative effect palette phase", state => state.Battle!.Presentation!.EffectPalettePhase = -1);
        Reject(initial, "effect palette phase256", state => state.Battle!.Presentation!.EffectPalettePhase = 256);
        Reject(initial, "orphan effect palette phase", state => state.Battle!.Presentation!.SkillClip = null);
        var indexedPalettes = content.Data.BattleArtwork.Skills.PaletteAnimations!;
        var unmarkedClip = Enumerable.Range(0, content.Data.BattleArtwork.Skills.Clips.Length).First(index => !indexedPalettes.HasClip(index));
        Reject(initial, "unmarked effect palette clip", state => state.Battle!.Presentation!.SkillClip = unmarkedClip);
        var selectedMotion = indexedPalettes.Clips.Single(item => item.Clip == clipIndex).Phases.Single(item => item.Phase == phase4F).Motion;
        Check(selectedMotion.SequenceEqual(sourceRow.GetProperty("MotionFields").Deserialize<PcMotionFrame[]>()!) &&
              clip.Motion.Cues.SequenceEqual(sourceRow.GetProperty("Sounds").Deserialize<PcMotionCue[]>()!), "Selected source004F motion and existing sound clock equal the actual independent source.");
        Reject(initial, "invalid pulse kind", state => state.Battle!.SkillVisuals![eventIndex] = visual with { PlayerPalettePulse = 4 });
        Reject(initial, "missing pulse phase", state => state.Battle!.Presentation!.PalettePhase = null);
        Reject(initial, "invalid pulse phase", state => state.Battle!.Presentation!.PalettePhase = 8);
        Reject(initial, "negative pulse phase", state => state.Battle!.Presentation!.PalettePhase = -1);
        Reject(initial, "wrong body", state => state.Battle!.SkillVisuals![eventIndex] = visual with { PlayerIdentity = 57 });
        Reject(initial, "wrong clip", state => state.Battle!.Presentation!.SkillClip = -1);
        var audioPin = config.GetProperty("Audio");
        var audioPath = audioPin.GetProperty("Path").GetString()!;
        using (var stream = File.OpenRead(audioPath))
            Check(Convert.ToHexString(SHA256.HashData(stream)).Equals(audioPin.GetProperty("Sha256").GetString(), StringComparison.OrdinalIgnoreCase), "Exact retained finite audio bank.");
        var audio = new PcAudioBank(audioPath);
        PcOrdinaryBarrageAudio.ValidateBank(content.Data, audio);
        var cue = PcBattleAudioPlayback.Key(clip.Motion);
        var phrase = audio.Clip(cue);
        var phase = phase4F;
        var movedClock = PcSession.Restore(content, initial.Save());
        movedClock.TickBattleClock();
        var movedSave = movedClock.Save();
        Check(movedClock.State.Ticks == clock4F + 1 && movedClock.FrameCounter == unchecked((ushort)(clock51 + 1)) &&
              movedClock.State.Battle!.Presentation!.EffectPalettePhase == effectPhase && movedClock.State.Battle.Presentation.PalettePhase == phase &&
              PcSession.Restore(content, movedSave).Save() == movedSave && Hash(PcBattleRenderer.Render(movedClock)) == frameHashes[0],
            "Later elapsed-clock ticks preserve the saved starting phase and exact source picture.");
        var paletteWords = 0;
        var draws = sourceRow.GetProperty("DrawComponents");
        var basePalettes = Convert.FromBase64String(draws[0].GetProperty("Components").GetProperty("PaletteState").GetProperty("BasePalettes").GetString()!);
        Check(basePalettes.Length == 64, "Two exact source body base palettes.");
        var sampleFrames = clip.Motion.Cues.Select(item => item.Frame).Concat(Enumerable.Range(0, 16)).Concat(new[] { 588, 589, 590 })
            .Append(frameHashes.Length / 2).Append(frameHashes.Length - 1).ToHashSet();
        var arena = packet.GetProperty("BackgroundIndex").GetInt32();
        for (var frame = 0; frame < frameHashes.Length; frame++)
        {
            Check(battle.Presentation!.Frame == frame && battle.Presentation.EffectPalettePhase == effectPhase && battle.Presentation.PalettePhase == phase4F && JsonSerializer.Serialize(initial.BattleHud) == hud, "Exact picture position and historical display.");
            var paletteState = draws[frame].GetProperty("Components").GetProperty("PaletteState");
            var rawBase = Convert.FromBase64String(paletteState.GetProperty("BasePalettes").GetString()!);
            var working = Convert.FromBase64String(paletteState.GetProperty("WorkingPalettes").GetString()!);
            var cgram = Convert.FromBase64String(paletteState.GetProperty("Cgram").GetString()!);
            Check(rawBase.AsSpan().SequenceEqual(basePalettes) && working.Length == 64 && cgram.Length == 512 &&
                  paletteState.GetProperty("Clock4F").GetInt32() == ((clock4F + frame) & 65535) &&
                  working.AsSpan().SequenceEqual(cgram.AsSpan(0x120, 64)), "Exact source body-palette upload and independent elapsed clock.");
            for (var side = 0; side < 2; side++)
            for (var colour = 0; colour < 16; colour++)
            {
                var at = side * 32 + colour * 2;
                var baseColour = BinaryPrimitives.ReadUInt16LittleEndian(rawBase.AsSpan(at, 2));
                var expectedColour = PcActorPalettePulse.Color(baseColour, (byte)(side == 0 ? 3 : 0), phase, frame);
                Check(baseColour < 0x8000 && BinaryPrimitives.ReadUInt16LittleEndian(working.AsSpan(at, 2)) == expectedColour &&
                      BinaryPrimitives.ReadUInt16LittleEndian(cgram.AsSpan(0x120 + at, 2)) == expectedColour, "Native RGB555 pulse equals each independent source palette word.");
                paletteWords++;
            }
            if (sampleFrames.Contains(frame))
            {
                var save = initial.Save();
                Check(Hash(PcBattleRenderer.Render(initial)) == frameHashes[frame] && initial.Save() == save, "Representative native picture equals qualified source.");
                renders++;
                if (frame <= 15) prefixFrames++;
                var loaded = PcSession.Restore(content, save);
                Check(loaded.State.Battle!.SkillVisuals![eventIndex].Context == context &&
                      loaded.State.Battle.Presentation!.PalettePhase == initial.State.Battle!.Presentation!.PalettePhase &&
                      loaded.State.Battle.Presentation.EffectPalettePhase == effectPhase &&
                      Hash(PcBattleRenderer.Render(loaded)) == frameHashes[frame],
                    "Saved picture retains the phase2 profile, palette phase and exact source pixels.");
                // Missing optional colour phase retains the earlier active-save picture.
                var legacyState = JsonSerializer.Deserialize<PcSave>(save)!;
                legacyState.Battle!.Presentation!.EffectPalettePhase = null;
                var legacy = PcSession.Restore(content, JsonSerializer.Serialize(legacyState));
                var legacySave = legacy.Save();
                var legacyPixels = PcResolvedSkillRenderer.Render(content, clip, frame, 59, 56, arena, true, 3, 0, phase);
                Check(legacy.State.Battle!.Presentation!.EffectPalettePhase is null && legacy.State.Battle.Presentation.PalettePhase == phase &&
                      PcSession.Restore(content, legacySave).Save() == legacySave &&
                      PcBattleRenderer.Render(legacy).AsSpan().SequenceEqual(legacyPixels) && initial.Save() == save,
                    "An older null-phase save remains canonical and uses the unchanged ten-argument renderer.");
                legacyFrames++;
                var mixer = new PcAudioMixer(audio) { Volume = 1 };
                var playback = new PcBattleAudioPlayback(audio, mixer);
                playback.Synchronize(loaded); playback.Synchronize(loaded);
                var sample = checked((int)((long)frame * PcAudioBank.SampleRate / 60));
                var block = new short[Math.Min(128, phrase.Samples.Length - sample * 2)];
                mixer.Mix(block);
                Check(playback.ActiveCue == cue && mixer.EffectVoices == 1 && block.AsSpan().SequenceEqual(phrase.Samples.AsSpan(sample * 2, block.Length)), "Saved picture seeks one exact existing finite PCM voice.");
                pcm++;
                Step(initial, session => session.TickBattlePresentation());
            }
            else initial.TickBattlePresentation();
        }
        Check(prefixFrames == 16, "Every actual phase2 prefix frame0..15 was source-compared and saved.");
        Check(!initial.BattlePresentationActive && battle.EventCursor == eventIndex + 1 && initial.State.Ticks == clock4F && initial.FrameCounter == ((clock51 & 0xFFF9) | 2),
            "Movie completion consumes one event with unchanged elapsed clock and the exact source0051 reset.");
        var control = PcSession.Restore(content, after);
        PcBattleCompletionClockControl.Apply(control);
        var releaseTicks = 0;
        while (initial.State.MotionAudioRelease is not null)
        {
            Check(++releaseTicks <= 159, "Existing finite sound release terminates within its qualified bound.");
            Step(initial, session => { session.TickBattleClock(); session.TickMotionAudioRelease(); });
            control.TickBattleClock();
        }
        var drain = 0;
        while (battle.EventCursor < battle.Events.Count)
        {
            Check(++drain <= 200, "Bounded actual remaining-event continuation.");
            Step(initial, session => session.AdvanceEvent());
        }
        while (control.State.Battle!.EventCursor < control.State.Battle.Events.Count) control.AdvanceEvent();
        Check(battle.Hud is null && Domain(initial) == Domain(control), "Retired HUD and entire resolved outcome stay canonical.");
        var next = (from player in initial.PlanningPlayers
                    from card in Enumerable.Range(0, initial.State.Hand.Count)
                    where initial.AvailableSkills(player, card).Contains(0)
                    from target in initial.BattleOrderTargets(player, card, 0)
                    select new PcOrder(player, card, 0, target)).First();
        Step(initial, session => session.CommitRound([next]));
        control.CommitRound([next]);
        Check(Domain(initial) == Domain(control), "The next legal public order retains resources, RNG and story behavior.");
        Check(Hash(File.ReadAllBytes(beforePath)) == Hash(beforeBytes) && Hash(File.ReadAllBytes(afterPath)) == Hash(afterBytes) &&
              Hash(File.ReadAllBytes(wishPath)) == Hash(wishBytes), "All retained input files remain byte-identical.");
        return new { Passed = true, Checks = checks, SavedFutures = futures, RepresentativeFrames = renders, PcmSeekComparisons = pcm,
            ClockPairComponentChecks = clockPairs,
            PrefixSavedFrames = prefixFrames, LegacyNullPhaseFrames = legacyFrames, PhaseTwoSourceEntry = true,
            EffectPalettePhase = effectPhase, EffectPaletteClock = "source0051", BodyPaletteClock = "source004F",
            EntryClock4F = clock4F, EntryClock51 = clock51, MotionPhase = phase4F, MotionClock = "source004F",
            MalformedRefusals = refusals, Actor = 59, Target = 56, Action = 3, Hits = hits, Rank = rank, Modifier = modifier,
            Context = context, NativeClip = clipIndex, Frames = frameHashes.Length, Cue = cue, ReleaseTicks = releaseTicks,
            PublicHandWish = true, PublicKamiCard = true, PalettePhase = phase, SourcePaletteWordsCompared = paletteWords,
            PublicOrders = 2, RetainedAssistedComponent = true, AdditionalStateEdits = false,
            OriginalCpuExecuted = false, CampaignComplete = false };
    }

    private static string Domain(PcSession session)
    {
        var root = JsonNode.Parse(session.Save())!.AsObject();
        root.Remove("Content"); root.Remove("MotionAudioRelease");
        if (root["Battle"] is JsonObject battle && battle["SkillVisuals"] is JsonObject visuals)
        {
            foreach (var key in visuals.Where(pair => pair.Value?["Scene"]?.GetValue<int>() == 20).Select(pair => pair.Key).ToArray()) visuals.Remove(key);
            if (visuals.Count == 0) battle.Remove("SkillVisuals");
        }
        return root.ToJsonString();
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
}
