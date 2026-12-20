using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

internal static class PcSyougekihaPlaybackChecks
{
    internal static object Run(PcContent content, string configuration)
    {
        using var configurationDocument = JsonDocument.Parse(File.ReadAllBytes(configuration));
        var config = configurationDocument.RootElement;
        var checks = 0;
        var futures = 0;
        var renders = 0;
        var pcmChecks = 0;
        var refusals = 0;
        var publicCases = new List<object>();

        void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidDataException(message);
        }

        byte[] Pin(JsonElement pin)
        {
            var bytes = File.ReadAllBytes(pin.GetProperty("Path").GetString()!);
            Check(Sha(bytes).Equals(pin.GetProperty("Sha256").GetString(), StringComparison.OrdinalIgnoreCase), "Exact input " + pin.GetProperty("Path").GetString());
            return bytes;
        }

        string FilePin(JsonElement pin)
        {
            var path = pin.GetProperty("Path").GetString()!;
            using var stream = File.OpenRead(path);
            Check(Convert.ToHexString(SHA256.HashData(stream)).Equals(pin.GetProperty("Sha256").GetString(), StringComparison.OrdinalIgnoreCase), "Exact archive " + path);
            return path;
        }

        using var publicationDocument = JsonDocument.Parse(Pin(config.GetProperty("Publication")));
        var publication = publicationDocument.RootElement;
        using var inputsDocument = JsonDocument.Parse(Pin(config.GetProperty("PublicationInputs")));
        var inputs = inputsDocument.RootElement;
        var indexed = new PcIndexedSkillPlaybackEvidence(content, config, Check);
        var clockMatrices = new List<object>();
        var publishedPath = FilePin(config.GetProperty("Content"));
        var parentPath = FilePin(config.GetProperty("ParentContent"));
        Check(publication.GetProperty("Passed").GetBoolean() && publication.GetProperty("NewTracks").GetInt32() == 100 &&
              publication.GetProperty("ContentSha256").GetString()!.Equals(config.GetProperty("Content").GetProperty("Sha256").GetString(), StringComparison.OrdinalIgnoreCase) &&
              publication.GetProperty("ParentSha256").GetString()!.Equals(config.GetProperty("ParentContent").GetProperty("Sha256").GetString(), StringComparison.OrdinalIgnoreCase) &&
              publication.GetProperty("InputManifestSha256").GetString()!.Equals(config.GetProperty("PublicationInputs").GetProperty("Sha256").GetString(), StringComparison.OrdinalIgnoreCase) &&
              publication.GetProperty("NewClips").GetInt32() == 4 && publication.GetProperty("NewImages").GetInt32() == 0 &&
              publication.GetProperty("FramesRerendered").GetInt32() == 0 &&
              publication.GetProperty("PictureArraysReusedExactly").GetBoolean() && publication.GetProperty("ExistingTracksUnchanged").GetBoolean() &&
              publication.GetProperty("Existing17PriorityPreserved").GetBoolean() && publication.GetProperty("AllImageEntriesUnchanged").GetBoolean() &&
              publication.GetProperty("OldAnimationPayloadPreserved").GetBoolean(), "Exactly100 source-class/parity selectors retain existing media and owner priority.");
        using (var archive = ZipFile.OpenRead(publishedPath))
        using (var stream = archive.GetEntry("game.json")!.Open())
            Check(content.Data.PreviousContentIdentities.Contains(Convert.ToHexString(SHA256.HashData(stream))), "Indexed content retains the exact original published game ancestry.");

        var bank = content.Data.BattleArtwork!.Skills!;
        using (var archive = ZipFile.OpenRead(parentPath))
        using (var stream = archive.GetEntry("game.json")!.Open())
        using (var oldDocument = JsonDocument.Parse(stream))
        {
            var oldBank = oldDocument.RootElement.GetProperty("BattleArtwork").GetProperty("Skills");
            var oldTracks = oldBank.GetProperty("Tracks").Deserialize<PcSkillTrack[]>()!;
            Check(oldTracks.SequenceEqual(bank.Tracks.Take(oldTracks.Length)) && bank.Tracks.Length == oldTracks.Length + 100,
                "All prior registered tracks retain their exact prefix without loading another content bank.");
        }
        PcSyougekihaContext.Validate(content.Data);
        var canonical = publication.GetProperty("CanonicalProfiles").EnumerateArray().ToArray();
        var tracks = bank.Tracks.Where(track => track.Scene == PcSyougekihaContext.Scene).ToArray();
        Check(canonical.Length == 100 && tracks.Length == 100, "Both palettes and entry parities have the complete25-key result domain.");
        foreach (var entry in canonical)
        {
            var palette = entry.GetProperty("Palette").GetInt32();
            var parity = entry.GetProperty("EntryParity").GetInt32();
            var hits = entry.GetProperty("RawHits").GetInt32();
            var rank = entry.GetProperty("RawRank").GetInt32();
            var modifier = entry.GetProperty("Modifier").GetInt32();
            var context = PcSyougekihaContext.Create(hits, rank, modifier, palette, parity);
            var result = PcSyougekihaContext.Result(hits, rank);
            var clip = entry.GetProperty("Clip").GetInt32();
            var track = tracks.Single(track => track.Context == context);
            Check(entry.GetProperty("Context").GetInt32() == context && entry.GetProperty("Result").GetInt32() == result &&
                  track is { Actor: 0, Action: 1, Enemy: false, Air: false, Flags: 1, Target: null } &&
                  track.Result == result && track.Clip == clip && PcBattleAudioPlayback.Key(bank.Clips[clip].Motion) == entry.GetProperty("FiniteCue").GetString(),
                "Every published raw selector, source class and entry parity selects its exact qualified clip.");
            if (rank == 4)
            {
                var companion = tracks.Single(track => track.Context == PcSyougekihaContext.Create(hits, 3, modifier, palette, parity));
                Check(companion.Clip == clip && companion.Result == result, "Rawrank4 retains its source-qualified rank3 companion including misskind0.");
            }
        }
        foreach (var variant in publication.GetProperty("CueOnlyVariantClips").EnumerateArray())
        {
            var even = bank.Clips[variant.GetProperty("BaseClip").GetInt32()];
            var odd = bank.Clips[variant.GetProperty("OddClip").GetInt32()];
            Check(even.Motion.Frames.SequenceEqual(odd.Motion.Frames) &&
                  JsonSerializer.Serialize(even.Effects) == JsonSerializer.Serialize(odd.Effects) &&
                  JsonSerializer.Serialize(even.Visuals) == JsonSerializer.Serialize(odd.Visuals), "Odd variants share every existing picture component and geometry frame.");
        }
        foreach (var sourceClass in inputs.GetProperty("Classes").EnumerateArray())
        {
            using var parity = JsonDocument.Parse(Pin(sourceClass.GetProperty("SourceParityProof")));
            Check(parity.RootElement.GetProperty("Passed").GetBoolean() &&
                  !parity.RootElement.GetProperty("OriginalCpuExecuted").GetBoolean() && parity.RootElement.GetProperty("NativeLibraryCalls").GetInt32() == 0,
                "Each source class retains its independently qualified opposite-entry-clock evidence.");
        }
        var audioPath = FilePin(config.GetProperty("Audio"));
        var audio = new PcAudioBank(audioPath);
        PcSyougekihaAudio.ValidateBank(content.Data, audio);
        var cases = config.GetProperty("Cases").EnumerateArray().ToArray();
        Check(cases.Select(item => item.GetProperty("Actor").GetInt32()).Order().SequenceEqual(new[] { 57, 59, 80 }),
            "Only the three actual retained later-story public casts are claimed.");
        foreach (var item in cases) RunCase(item);
        return new { Passed = true, Checks = checks, SavedFutures = futures, RepresentativePublicFrames = renders,
            PcmSeekComparisons = pcmChecks, MalformedRefusals = refusals, CanonicalSelectors = tracks.Length,
            ClockPairComponentChecks = clockMatrices, SourceEffectEntryAfterHeader = true, EffectPaletteClock = "source0051", GeometryAndBodyClock = "source004F",
            PublicCases = publicCases, PublicCastFixtures = 3, PresentationEntryParities = 2,
            PriorMovieCatalogueRerendered = false, NewlyRenderedSourceFrames = 0, NewWaveformsMeasured = 0,
            RetainedQualifiedAudio = true, DirectStateEdits = false, RetainedAssistedComponents = true,
            OriginalCpuExecuted = false, CampaignComplete = false };

        void RunCase(JsonElement item)
        {
            var identity = item.GetProperty("Actor").GetInt32();
            var packetBytes = Pin(item.GetProperty("NativeContext"));
            using var packetDocument = JsonDocument.Parse(packetBytes);
            var packet = packetDocument.RootElement;
            using var sourceDocument = JsonDocument.Parse(Pin(item.GetProperty("SourceProof")));
            var source = sourceDocument.RootElement;
            using var nativeDocument = JsonDocument.Parse(Pin(item.GetProperty("NativeProof")));
            var native = nativeDocument.RootElement;
            var expectedPacketSha = identity switch
            {
                57 => "7757B7113E625BB5E33A9F6BFD529F9B1E897312595C77BC836339676FAE2A9C",
                80 => "3BA7BDFB345140949DCBFFAB79424E801CA41D84CB8531AE6C2F2FAB3580389F",
                59 => "7CACD1B1113C9663AE4EC495F1A6D857372541C2A1749F7394597760273392AB",
                _ => throw new InvalidDataException("Unexpected actor.")
            };
            Check(Sha(packetBytes) == expectedPacketSha && packet.GetProperty("Actor").GetInt32() == identity &&
                  source.GetProperty("Passed").GetBoolean() && source.GetProperty("NativeContextSha256").GetString() == expectedPacketSha &&
                  source.GetProperty("NativeLibraryCalls").GetInt32() == 0 && !source.GetProperty("OriginalCpuExecuted").GetBoolean() &&
                  native.GetProperty("Passed").GetBoolean() && native.GetProperty("NativeContextSha256").GetString() == expectedPacketSha &&
                  native.GetProperty("SourceProofSha256").GetString()!.Equals(item.GetProperty("SourceProof").GetProperty("Sha256").GetString(), StringComparison.OrdinalIgnoreCase),
                "Exact actual cast and its independent source/native body qualification.");
            var observed = packet.GetProperty("ActualLocalResult");
            var hits = observed.GetProperty("Hits").GetInt32();
            var rank = observed.GetProperty("Rank").GetInt32();
            var modifier = observed.GetProperty("Modifier").GetInt32();
            var sourceRow = source.GetProperty("Cases").EnumerateArray().Single(row => row.GetProperty("Hits").GetInt32() == hits &&
                row.GetProperty("Rank").GetInt32() == rank && row.GetProperty("Modifier").GetInt32() == modifier);
            var sourceFrames = sourceRow.GetProperty("FrameHashes").Deserialize<string[]>()!;
            var evenClip = native.GetProperty("NativeClip").GetInt32();
            Check(native.GetProperty("ActualSourceFrames").GetInt32() == sourceFrames.Length &&
                  native.GetProperty("StrictNativeSourceFrames").GetInt32() >= sourceFrames.Length &&
                  native.GetProperty("IsolatedBodyRgbaComparisons").GetInt32() == native.GetProperty("StrictNativeSourceFrames").GetInt32() * 2 &&
                  native.GetProperty("SourcePoseOffsetComparisons").GetInt32() == native.GetProperty("StrictNativeSourceFrames").GetInt32() * 2,
                "Every actual source frame retains its complete native isolated-body and pose-offset comparison.");
            var beforePath = packet.GetProperty("NativeCheckpoint").GetString()!;
            var afterPath = packet.GetProperty("AfterCheckpoint").GetString()!;
            var before = File.ReadAllText(beforePath);
            var after = File.ReadAllText(afterPath);
            Check(Sha(File.ReadAllBytes(beforePath)) == packet.GetProperty("NativeCheckpointSha256").GetString() &&
                  Sha(File.ReadAllBytes(afterPath)) == packet.GetProperty("AfterCheckpointSha256").GetString(), "Immutable actual before/after cast states.");
            var expected = JsonSerializer.Deserialize<PcSave>(after)!;
            var initial = PcSession.Restore(content, before);
            var handItem = packet.GetProperty("PublicHandItem");
            if (handItem.ValueKind != JsonValueKind.Null)
            {
                var preItem = handItem.GetProperty("PreItemCheckpoint").GetString()!;
                var preBytes = File.ReadAllBytes(preItem);
                Check(Sha(preBytes) == handItem.GetProperty("PreItemCheckpointSha256").GetString(), "Actual pre-held-item ancestry.");
                var held = PcSession.Restore(content, System.Text.Encoding.UTF8.GetString(preBytes));
                Check(held.UseHandItem(handItem.GetProperty("OriginalSlot").GetInt32(), handItem.GetProperty("TargetCard").GetInt32()) == 12 &&
                      held.Save() == initial.Save(), "The actually held public item reaches the exact retained pre-cast hand.");
            }
            var player = packet.GetProperty("PlayerIndex").GetInt32();
            var card = packet.GetProperty("Card").GetInt32();
            var skill = packet.GetProperty("Skill").GetInt32();
            var eventIndex = packet.GetProperty("ActualEventIndex").GetInt32();
            var palette = content.Data.BattleArtwork.Motion!.Visuals!.PaletteStyles[identity];
            var baseContext = PcSyougekihaContext.Create(hits, rank, modifier, palette);
            var result = PcSyougekihaContext.Result(hits, rank);
            var resolved = PcSession.Restore(content, initial.Save());
            var plain = PcSession.Restore(content, initial.Save());
            PcOrder[] orders = [new(player, card, skill, 0)];
            Check(initial.AvailableSkills(player, card).Contains(skill) && initial.BattleOrderTargets(player, card, skill).Contains(0), "The unchanged chosen public order remains legal.");
            plain.CommitRound(orders);
            var observations = resolved.CommitRoundWithKiTrace(orders);
            Check(resolved.Save() == plain.Save() && observations.Any(contact => contact.EventIndex == eventIndex &&
                  contact.CasterIdentity == identity && contact.Action == 1 && contact.RawHits == hits && contact.Rank == rank &&
                  contact.Modifier == modifier && contact.RawDamage == observed.GetProperty("RawDamage").GetInt32() &&
                  contact.Latch == observed.GetProperty("Latch").GetInt32() && contact.Staged == observed.GetProperty("Staged").GetInt32()),
                "Ordinary and observed public input preserve the exact actual event-scoped result.");
            var retainedAfter = PcSession.Restore(content, after);
            Check(Domain(resolved) == Domain(retainedAfter), "Whole-round HP, Ki, cards, resources, follow-ups, story and RNG equal the immutable original result.");
            var resolvedSave = resolved.Save();
            for (var parity = 0; parity < 2; parity++) PlayParity(parity);
            Check(Sha(File.ReadAllBytes(beforePath)) == packet.GetProperty("NativeCheckpointSha256").GetString() &&
                  Sha(File.ReadAllBytes(afterPath)) == packet.GetProperty("AfterCheckpointSha256").GetString(), "Original fixtures remain read-only.");

            void PlayParity(int parity)
            {
                var game = PcSession.Restore(content, resolvedSave);
                var control = PcSession.Restore(content, resolvedSave);
                void Canonical()
                {
                    var save = game.Save();
                    Check(PcSession.Restore(content, save).Save() == save, "Canonical active or retired raw1 save.");
                }
                void Step(Action<PcSession> action)
                {
                    var save = game.Save();
                    var loaded = PcSession.Restore(content, save);
                    Check(loaded.Save() == save, "Exact saved raw1 predecessor.");
                    action(game); action(loaded);
                    Check(game.Save() == loaded.Save(), "Exact saved raw1 future.");
                    Canonical(); futures++;
                }
                void Reject(string label, Action<PcSave> edit)
                {
                    var altered = JsonSerializer.Deserialize<PcSave>(game.Save())!;
                    edit(altered);
                    var rejected = false;
                    try { _ = PcSession.Restore(content, JsonSerializer.Serialize(altered)); }
                    catch (InvalidDataException) { rejected = true; }
                    Check(rejected, "Malformed saved raw1 owner refused " + label); refusals++;
                }
                while (game.State.Battle!.EventCursor < eventIndex) Step(session => session.AdvanceEvent());
                while (control.State.Battle!.EventCursor < eventIndex) control.AdvanceEvent();
                var elapsedTicks = 0;
                if ((game.State.Ticks & 1) != parity)
                {
                    Step(session => session.TickBattleClock()); control.TickBattleClock(); elapsedTicks++;
                }
                Check(elapsedTicks <= 1 && (game.State.Ticks & 1) == parity && Domain(game) == Domain(control), "Only a genuine public elapsed-clock tick selects the alternate entry parity.");
                var battle = game.State.Battle!;
                var pending = battle.SkillVisuals![eventIndex];
                Check(pending is { Scene: 22, Action: 1, PlayerPalettePulse: 0, EnemyPalettePulse: 0 } &&
                      pending.PlayerIdentity == identity && pending.EnemyIdentity == 56 && pending.Context == baseContext,
                    "Pending recorder retains raw result and class with unselected presentation parity0.");
                Reject("pending odd parity", state => state.Battle!.SkillVisuals![eventIndex] = pending with { Context = baseContext | 8192 });
                Reject("unknown context bit14", state => state.Battle!.SkillVisuals![eventIndex] = pending with { Context = baseContext | 16384 });
                Reject("pending history missing", state => state.Battle!.Hud = null);
                var hud = JsonSerializer.Serialize(game.BattleHud);
                Check(hud == JsonSerializer.Serialize(expected.Battle!.Hud!.Frames[eventIndex]), "Public display retains exact pre-contact historical HP, Ki and identities.");
                var clock4F = unchecked((ushort)game.State.Ticks);
                var clock51 = game.FrameCounter;
                var phase4F = (int)(game.State.Ticks & 7);
                var phase51 = clock51 & 255;
                var correctedRow = indexed.SourceCase(identity, 1, hits, rank, modifier, phase4F, phase51, expectedPacketSha);
                var correctedFrames = correctedRow.GetProperty("FrameHashes").Deserialize<string[]>()!;
                if (parity == 0)
                    clockMatrices.Add(PcSkillPaletteClockPairChecks.Run(content, game.Save(), eventIndex, evenClip, 0));
                Step(session => session.BeginBattlePresentation());
                var context = PcSyougekihaContext.WithEntryParity(baseContext, parity);
                var selectedClip = bank.Find(identity, 1, false, false, 1, result, context, 22);
                Check(selectedClip is not null && battle.SkillVisuals![eventIndex].Context == context &&
                      battle.Presentation is { EnemyAttacks: false, MotionClip: null } movie &&
                      movie.PalettePhase == phase4F && movie.EffectPalettePhase == phase51 &&
                      movie.SkillClip == selectedClip && movie.PlayerIdentity == identity && movie.EnemyIdentity == 56 && movie.Frames == sourceFrames.Length,
                    "Begin captures source4F parity once and selects the exact saved historical body and finite clip.");
                PcIndexedSkillPlaybackEvidence.VerifyCapturedPhases(game, Check);
                if (parity == 0) Check(selectedClip == evenClip, "Original even entry selects its independently qualified native clip.");
                var clip = bank.Clips[selectedClip!.Value];
                var cue = PcBattleAudioPlayback.Key(clip.Motion);
                var phrase = audio.Clip(cue);
                var release = PcMotionAudioReleaseData.Release(clip.Motion);
                Check(phrase.Frames == release.PcmFrames && phrase.LoopStart is null &&
                      phrase.Samples.Skip(release.NonzeroEnd * 2).All(sample => sample == 0), "Exact qualified finite PCM clock and silent padding remain packaged.");
                var sourceMotion = sourceRow.GetProperty("MotionFields").Deserialize<PcMotionFrame[]>()!;
                var selectedMotion = bank.PaletteAnimations!.Clips.Single(item => item.Clip == selectedClip).Phases.Single(item => item.Phase == phase4F).Motion;
                Check(selectedMotion.SequenceEqual(correctedRow.GetProperty("MotionFields").Deserialize<PcMotionFrame[]>()!),
                    "The captured entry phase retains the corrected qualified geometry clock.");
                Check(clip.Motion.Frames.SequenceEqual(sourceMotion), "The retained legacy base geometry remains unchanged.");
                var activeVisual = battle.SkillVisuals[eventIndex];
                Reject("active history missing", state => state.Battle!.Hud = null);
                Reject("wrong historical actor", state => state.Battle!.Hud!.Frames[eventIndex].Party[player] = state.Battle.Hud.Frames[eventIndex].Party[player] with { Id = 61 });
                Reject("wrong historical target", state => state.Battle!.Hud!.Frames[eventIndex].Enemies[0] = state.Battle.Hud.Frames[eventIndex].Enemies[0] with { Id = 38 });
                Reject("wrong action", state => state.Battle!.SkillVisuals![eventIndex] = activeVisual with { Action = 3 });
                Reject("missing geometry phase", state => state.Battle!.Presentation!.PalettePhase = null);
                Reject("negative geometry phase", state => state.Battle!.Presentation!.PalettePhase = -1);
                Reject("geometry phase8", state => state.Battle!.Presentation!.PalettePhase = 8);
                Reject("negative effect phase", state => state.Battle!.Presentation!.EffectPalettePhase = -1);
                Reject("effect phase256", state => state.Battle!.Presentation!.EffectPalettePhase = 256);
                Reject("orphan effect phase", state => state.Battle!.Presentation!.SkillClip = null);
                Reject("cue and geometry parity mismatch", state => state.Battle!.Presentation!.PalettePhase = phase4F ^ 1);
                Reject("wrong clip", state => state.Battle!.Presentation!.SkillClip = -1);
                Reject("wrong side", state => state.Battle!.Presentation!.EnemyAttacks = true);
                var selectedKey = battle.SkillVisuals[eventIndex].Context;
                var offsetControl = PcSession.Restore(content, game.Save());
                offsetControl.TickBattleClock();
                Check(offsetControl.State.Battle!.SkillVisuals![eventIndex].Context == selectedKey &&
                      offsetControl.State.Battle.Presentation!.SkillClip == selectedClip &&
                      PcSession.Restore(content, offsetControl.Save()).Save() == offsetControl.Save() &&
                      Sha(PcBattleRenderer.Render(offsetControl)) == correctedFrames[0],
                    "A later opposite clock value preserves the already captured saved context and clip.");
                var samples = Enumerable.Range(0, 16).Concat(new[] { sourceFrames.Length / 2, sourceFrames.Length - 1 }).ToHashSet();
                foreach (var cueEvent in clip.Motion.Cues) if ((uint)cueEvent.Frame < sourceFrames.Length) samples.Add(cueEvent.Frame);
                for (var frame = 0; frame < sourceFrames.Length; frame++)
                {
                    Check(battle.Presentation!.Frame == frame && JsonSerializer.Serialize(game.BattleHud) == hud, "Fixed historical display and exact public picture position.");
                    if (samples.Contains(frame))
                    {
                        var save = game.Save();
                        PcIndexedSkillPlaybackEvidence.VerifyPicture(game, correctedRow, frame, Check);
                        PcIndexedSkillPlaybackEvidence.VerifyLegacy(game, frame, Check);
                        Check(Sha(PcBattleRenderer.Render(game)) == correctedFrames[frame] && game.Save() == save, "Representative public picture equals qualified source without state changes.");
                        renders++;
                        var loaded = PcSession.Restore(content, save);
                        var mixer = new PcAudioMixer(audio) { Volume = 1 };
                        var playback = new PcBattleAudioPlayback(audio, mixer);
                        playback.Synchronize(loaded); playback.Synchronize(loaded);
                        var sample = checked((int)((long)frame * PcAudioBank.SampleRate / 60));
                        Check(loaded.Save() == save && playback.ActiveCue == cue && mixer.EffectVoices == 1 && mixer.EffectPosition(cue) == sample,
                            "Saved even/odd entry resumes one exact finite voice at the original picture sample.");
                        var block = new short[Math.Min(128, phrase.Samples.Length - sample * 2)];
                        mixer.Mix(block);
                        Check(block.AsSpan().SequenceEqual(phrase.Samples.AsSpan(sample * 2, block.Length)), "Saved PCM seek equals the retained qualified waveform.");
                        pcmChecks++;
                        Step(session => session.TickBattlePresentation());
                    }
                    else game.TickBattlePresentation();
                }
                Check(!game.BattlePresentationActive && battle.EventCursor == eventIndex + 1 &&
                      unchecked((ushort)game.State.Ticks) == clock4F && game.FrameCounter == ((clock51 & 0xFFF9) | 2),
                    "Natural picture completion advances one event with unchanged4F and the exact source0051 reset.");
                Check((game.State.MotionAudioRelease is not null) == PcMotionAudioReleaseData.HasAudibleRelease(clip.Motion),
                    "Sound release follows the exact measured finite phrase.");
                PcBattleCompletionClockControl.Apply(control);
                var releaseTicks = 0;
                while (game.State.MotionAudioRelease is not null)
                {
                    Check(++releaseTicks <= 159, "The saved sound release retains its qualified finite bound.");
                    if (releaseTicks == 1)
                    {
                        var loaded = PcSession.Restore(content, game.Save());
                        var mixer = new PcAudioMixer(audio) { Volume = 1 };
                        var playback = new PcBattleAudioPlayback(audio, mixer); playback.Synchronize(loaded);
                        var sample = loaded.MotionAudioReleasePosition!.Value;
                        Check(mixer.EffectPosition(cue) == sample, "Restored audible tail resumes at its saved absolute PCM position.");
                        var block = new short[Math.Min(128, phrase.Samples.Length - sample * 2)]; mixer.Mix(block);
                        Check(block.AsSpan().SequenceEqual(phrase.Samples.AsSpan(sample * 2, block.Length)), "Restored finite tail retains its source waveform."); pcmChecks++;
                    }
                    Step(session => { session.TickBattleClock(); session.TickMotionAudioRelease(); }); control.TickBattleClock();
                }
                while (battle.EventCursor < battle.Events.Count) Step(session => session.AdvanceEvent());
                while (control.State.Battle!.EventCursor < control.State.Battle.Events.Count) control.AdvanceEvent();
                Check(battle.Hud is null && battle.SkillVisuals.ContainsKey(eventIndex) && Domain(game) == Domain(control),
                    "Real remaining events retire HUD canonically and preserve every original round outcome.");
                Canonical();
                var next = (from nextPlayer in game.PlanningPlayers
                            from nextCard in Enumerable.Range(0, game.State.Hand.Count)
                            where game.AvailableSkills(nextPlayer, nextCard).Contains(0)
                            from target in game.BattleOrderTargets(nextPlayer, nextCard, 0)
                            select new PcOrder(nextPlayer, nextCard, 0, target)).First();
                Check(game.State.Party[next.Player].Hp > 0 && (identity != 57 || next.Player != player), "The next real public order belongs to a living eligible fighter.");
                Step(session => session.CommitRound([next])); control.CommitRound([next]);
                Check(Domain(game) == Domain(control), "The next legal combat input preserves story, resource, card and random-state behavior.");
                publicCases.Add(new { Actor = identity, EntryParity = parity, Context = context, NativeClip = selectedClip,
                    Frames = sourceFrames.Length, SourceClock4F = clock4F, SourceClock51 = clock51, PalettePhase = phase4F, EffectPalettePhase = phase51,
                    PrefixSavedFrames = 16, PublicClockTicks = elapsedTicks,
                    Cue = cue, PcmFrames = phrase.Frames, ReleaseTicks = releaseTicks, NextPlayer = next.Player,
                    HistoricalCasterHp = expected.Battle!.Hud!.Frames[eventIndex].Party[player].Hp,
                    ResolvedCasterHp = expected.Party[player].Hp, ResolvedCasterKi = expected.Party[player].Ki });
            }
        }
    }

    private static string Domain(PcSession session)
    {
        var root = JsonNode.Parse(session.Save())!.AsObject();
        root.Remove("Content"); root.Remove("MotionAudioRelease");
        if (root["Battle"] is JsonObject battle && battle["SkillVisuals"] is JsonObject visuals)
        {
            var added = visuals.Where(pair => pair.Value?["Scene"]?.GetValue<int>() == 22).Select(pair => pair.Key).ToArray();
            foreach (var key in added) visuals.Remove(key);
            if (visuals.Count == 0) battle.Remove("SkillVisuals");
        }
        return root.ToJsonString();
    }

    private static string Sha(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
}
