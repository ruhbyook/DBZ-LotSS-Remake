using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeRuntime;

internal static class PcPsychoBeamPlaybackChecks
{
    internal static object Run(string configuration)
    {
        using var configurationDocument = JsonDocument.Parse(File.ReadAllBytes(configuration));
        var config = configurationDocument.RootElement;
        var checks = 0;
        var futures = 0;
        var pictures = 0;
        var pcmChecks = 0;
        var refusals = 0;
        var clockForks = 0;
        void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidDataException(message);
        }
        static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
        static string FileHash(string path)
        {
            using var stream = File.OpenRead(path);
            return Convert.ToHexString(SHA256.HashData(stream));
        }
        string Pin(string name)
        {
            var input = config.GetProperty(name);
            var path = input.GetProperty("Path").GetString()!;
            Check(FileHash(path).Equals(input.GetProperty("Sha256").GetString(), StringComparison.OrdinalIgnoreCase),
                "Pinned public Psycho input " + name);
            return path;
        }
        var contentPath = Pin("Content");
        var parentPath = Pin("ParentContent");
        var publicationPath = Pin("Publication");
        var packetPath = Pin("NativeContext");
        var sourcePath = Pin("SourceProof");
        var audioPath = Pin("Audio");
        var audioExportPath = Pin("AudioExport");
        var output = Path.GetFullPath(config.GetProperty("OutputDirectory").GetString()!);
        if (Directory.Exists(output) || File.Exists(output)) throw new IOException("Choose fresh public Psycho evidence output.");
        Check(FileHash(parentPath) == "05F04DEA9750EF2A93B354A2CE5FFC1F9F794DC6460B545E34BC58A555DA800A" &&
            FileHash(packetPath) == "38E26599B3746DF61637E5BD92CD97E36D1DE678D2FB661AD447446C85303D7D" &&
            FileHash(sourcePath) == "7A08A14E1EB47630DD18A0DDDD4D79D8A7C7AC8CA77DBC97F8B4F5E2056A07AC",
            "Exact unused parent, actual public round and independent miss/hit source.");
        using var content = new PcContent(contentPath);
        using var parent = new PcContent(parentPath);
        using var publicationDocument = JsonDocument.Parse(File.ReadAllBytes(publicationPath));
        using var packetDocument = JsonDocument.Parse(File.ReadAllBytes(packetPath));
        using var sourceDocument = JsonDocument.Parse(File.ReadAllBytes(sourcePath));
        using var audioDocument = JsonDocument.Parse(File.ReadAllBytes(audioExportPath));
        var publication = publicationDocument.RootElement;
        var packet = packetDocument.RootElement;
        var source = sourceDocument.RootElement;
        var audioExport = audioDocument.RootElement;
        Check(publication.GetProperty("Passed").GetBoolean() &&
            publication.GetProperty("ContentSha256").GetString() == FileHash(contentPath) &&
            publication.GetProperty("ParentSha256").GetString() == FileHash(parentPath) &&
            publication.GetProperty("NewTracks").GetInt32() == 2 &&
            publication.GetProperty("NewClips").GetInt32() == 0 &&
            publication.GetProperty("ExistingOwnerTracksPreserved").GetBoolean(),
            "Exactly two additive indexed Psycho selectors over retained clips.");
        Check(audioExport.GetProperty("Passed").GetBoolean() &&
            audioExport.GetProperty("PackSha256").GetString()!.Equals(FileHash(audioPath), StringComparison.OrdinalIgnoreCase),
            "The packaged phrase bank matches the offline source export.");
        var beforePath = packet.GetProperty("NativeCheckpoint").GetString()!;
        var afterPath = packet.GetProperty("AfterCheckpoint").GetString()!;
        Check(FileHash(beforePath) == packet.GetProperty("NativeCheckpointSha256").GetString() &&
            FileHash(afterPath) == packet.GetProperty("AfterCheckpointSha256").GetString(), "Actual public checkpoint pins.");
        var before = File.ReadAllText(beforePath);
        var after = File.ReadAllText(afterPath);
        var originalOrders = packet.GetProperty("Orders").Deserialize<PcOrder[]>()!;
        var bank = content.Data.BattleArtwork!.Skills!;
        var audio = new PcAudioBank(audioPath);
        PcPsychoBeamAudio.ValidateBank(content.Data, audio);
        var bindings = publication.GetProperty("Contexts").EnumerateArray().ToArray();
        Directory.CreateDirectory(output);
        var branches = new List<object>();
        var played = new List<object>();

        string Domain(PcSession game)
        {
            var state = JsonNode.Parse(game.Save())!.AsObject();
            state.Remove("Content");
            state.Remove("MotionAudioRelease");
            if (state["Battle"] is JsonObject battle)
            {
                battle.Remove("Presentation");
                if (battle["SkillVisuals"] is JsonObject visuals)
                {
                    foreach (var key in visuals.Where(item => item.Value?["Scene"]?.GetValue<int>() == 21 &&
                        item.Value?["Action"]?.GetValue<int>() == 49).Select(item => item.Key).ToArray()) visuals.Remove(key);
                    if (visuals.Count == 0) battle.Remove("SkillVisuals");
                }
            }
            return state.ToJsonString();
        }
        void Save(PcSession game, string label) => File.WriteAllText(Path.Combine(output, label + ".pcsave.json"),
            game.Save(), new UTF8Encoding(false));
        void Step(PcSession game, Action<PcSession> input)
        {
            var saved = game.Save();
            var restored = PcSession.Restore(content, saved);
            Check(restored.Save() == saved, "Canonical public predecessor.");
            input(game);
            input(restored);
            Check(game.Save() == restored.Save() && PcSession.Restore(content, game.Save()).Save() == game.Save(),
                "Exact saved public future.");
            futures++;
        }
        void Reject(PcSession game, string label, Action<PcSave> edit)
        {
            var changed = JsonSerializer.Deserialize<PcSave>(game.Save())!;
            edit(changed);
            var rejected = false;
            try { _ = PcSession.Restore(content, JsonSerializer.Serialize(changed)); }
            catch (InvalidDataException) { rejected = true; }
            Check(rejected, "Malformed Psycho save refused " + label);
            refusals++;
        }

        (PcSession Game, PcSession Control, PcPsychoBeamContactTrace? Trace) Cast(string label, PcOrder[] orders, bool exactActual)
        {
            var game = PcSession.Restore(content, before);
            var control = PcSession.Restore(parent, before);
            Save(game, label + "-before");
            IReadOnlyList<PcPsychoBeamContactTrace> traces = [];
            Step(game, owner =>
            {
                var observed = owner.CommitRoundWithPsychoBeamTrace(orders);
                if (ReferenceEquals(owner, game)) traces = observed;
            });
            control.CommitRound(orders);
            Check(Domain(game) == Domain(control), "Whole public gameplay matches the unused parent after the real round.");
            if (exactActual)
                Check(Domain(control) == Domain(PcSession.Restore(parent, after)), "The exact recorded public round remains unchanged.");
            Save(game, label + "-after");
            var trace = traces.FirstOrDefault(item => item is { EnemyCast: true, Grouped: false, Action: 49 } &&
                JsonSerializer.Deserialize<BattleRecord>(item.TargetBeforeJson)!.CardId == 59);
            branches.Add(new { Label = label, Orders = orders, ExactRetainedRound = exactActual,
                game.State.Phase, Observations = traces, WholeParentStateEqual = true,
                DeclaredIndependentLegalOrderBranch = !exactActual });
            return (game, control, trace);
        }

        void Play(string label, PcSession game, PcSession control, PcPsychoBeamContactTrace trace, bool positive)
        {
            var eventIndex = trace.EventIndex;
            var battle = game.State.Battle!;
            var expectedResult = positive ? 3 : 0;
            var binding = bindings.Single(row => row.GetProperty("Hits").GetInt32() == (positive ? 1 : 0));
            var clipIndex = binding.GetProperty("NativeClip").GetInt32();
            var clip = bank.Clips[clipIndex];
            var sourceCase = source.GetProperty("Cases").EnumerateArray().Single(row => row.GetProperty("Hits").GetInt32() == (positive ? 1 : 0));
            var length = positive ? 389 : 354;
            var cue = PcBattleAudioPlayback.Key(clip.Motion);
            var phrase = audio.Clip(cue);
            var exported = audioExport.GetProperty("SourceMotionAudio").EnumerateArray()
                .Single(row => row.GetProperty("Id").GetString() == cue);
            var expectedPcm = positive ? 213866 : 195200;
            var expectedNonzero = positive ? 112095 : 169158;
            var lastNonzero = Enumerable.Range(0, phrase.Frames).Last(frame =>
                phrase.Samples[frame * 2] != 0 || phrase.Samples[frame * 2 + 1] != 0) + 1;
            Check(clip.Motion.Frames.Length == length && phrase.Frames == expectedPcm && lastNonzero == expectedNonzero &&
                phrase.LoopStart is null && exported.GetProperty("AnimationFrames").GetInt32() == length &&
                exported.GetProperty("RenderedFrames").GetInt32() == expectedPcm &&
                exported.GetProperty("Cues").Deserialize<PcMotionCue[]>()!.SequenceEqual(clip.Motion.Cues) &&
                expectedNonzero <= length * PcAudioBank.SampleRate / 60 &&
                phrase.Samples.AsSpan((length * PcAudioBank.SampleRate / 60) * 2).ToArray().All(sample => sample == 0),
                "Exact measured source phrase with quiet post-movie padding.");
            Check(trace.RawHits is >= 0 and <= 4 && trace.RawRank is >= 1 and <= 4 &&
                (trace.RawHits > 0) == positive && trace.SourceClock4F == 22746 && trace.SourceClock51 == 750 &&
                trace.DerivedSourceFlow14C7 is 0x40 or 0xC0,
                "Actual accepted result stays in the qualified shared outcome/flow class.");
            for (var count = 0; battle.EventCursor < eventIndex; count++)
            {
                Check(count < 16, "Finite public advance to the actual Psycho contact.");
                Step(game, owner => owner.AdvanceEvent());
                control.AdvanceEvent();
            }
            var value = battle.Events[eventIndex];
            var visual = battle.SkillVisuals![eventIndex];
            Check(value is { EnemyActor: true, Action: 49, Kind: PcBattleEventKind.PsychoBeam, Damage: 0 } &&
                value.Missed != positive && visual is
                { Scene: 21, Action: 49, Context: 0, PlayerIdentity: 59, EnemyIdentity: 56 } && visual.Result == expectedResult,
                "One source-class owner binds the actual saved HUD identities.");
            Reject(game, "pending history missing", save => save.Battle!.Hud = null);
            Step(game, owner => owner.BeginBattlePresentation());
            var movie = battle.Presentation!;
            Check(movie.SkillClip == clipIndex && movie.Frames == length && movie.PlayerIdentity == 59 &&
                movie.EnemyIdentity == 56 && movie.EnemyAttacks && movie.PalettePhase == 2 && movie.EffectPalettePhase == 238,
                "Public Begin captures independent4F/51 phases for the exact clip.");
            Save(game, label + "-active");
            Reject(game, "both phases missing", save => { save.Battle!.Presentation!.PalettePhase = null; save.Battle.Presentation.EffectPalettePhase = null; });
            Reject(game, "motion phase missing", save => save.Battle!.Presentation!.PalettePhase = null);
            Reject(game, "color phase missing", save => save.Battle!.Presentation!.EffectPalettePhase = null);
            Reject(game, "motion phase outside range", save => save.Battle!.Presentation!.PalettePhase = 8);
            Reject(game, "color phase outside range", save => save.Battle!.Presentation!.EffectPalettePhase = 256);
            Reject(game, "wrong context", save => save.Battle!.SkillVisuals![eventIndex] = visual with { Context = 1 });
            Reject(game, "wrong clip", save => save.Battle!.Presentation!.SkillClip = bindings.Single(row => row.GetProperty("Hits").GetInt32() == (positive ? 0 : 1)).GetProperty("NativeClip").GetInt32());
            Reject(game, "invented reset marker", save => save.Battle!.Presentation!.CompletionClockResetApplied = true);
            var clockFork = PcSession.Restore(content, game.Save());
            var fixedPixels = PcBattleRenderer.Render(clockFork);
            clockFork.TickBattleClock();
            Check(clockFork.State.Battle!.Presentation!.PalettePhase == 2 && clockFork.State.Battle.Presentation.EffectPalettePhase == 238 &&
                fixedPixels.AsSpan().SequenceEqual(PcBattleRenderer.Render(clockFork)) &&
                PcSession.Restore(content, clockFork.Save()).Save() == clockFork.Save(),
                "Active phase ownership stays immutable when both live clocks advance.");
            clockForks++;

            var selectedFrames = Enumerable.Range(0, 16).Concat(clip.Motion.Cues.SelectMany(item => new[] { item.Frame, item.Frame + 1 }))
                .Append(length - 1).Where(frame => frame < length).ToHashSet();
            PcAudioMixer? finalMixer = null;
            PcBattleAudioPlayback? finalPlayback = null;
            for (var frame = 0; frame < length; frame++)
            {
                Check(battle.Presentation!.Frame == frame, "Native movie advances one picture per tick.");
                if (selectedFrames.Contains(frame))
                {
                    var saved = game.Save();
                    Check(Hash(PcBattleRenderer.Render(game)) == sourceCase.GetProperty("FrameHashes")[frame].GetString() && game.Save() == saved,
                        "Public indexed rendering equals the shared independent source frame.");
                    pictures++;
                    var restored = PcSession.Restore(content, saved);
                    Check(restored.Save() == saved && restored.State.Battle!.Presentation!.PalettePhase == 2 &&
                        restored.State.Battle.Presentation.EffectPalettePhase == 238, "Active save retains both source phases.");
                    var mixer = new PcAudioMixer(audio) { Volume = 1 };
                    var playback = new PcBattleAudioPlayback(audio, mixer);
                    playback.Synchronize(restored);
                    playback.Synchronize(restored);
                    var start = frame * PcAudioBank.SampleRate / 60;
                    Check(mixer.EffectVoices == 1 && playback.ActiveCue == cue && mixer.EffectPosition(cue) == start,
                        "A restored active movie starts exactly one voice at its saved PCM position.");
                    var block = new short[128];
                    mixer.Mix(block);
                    Check(block.AsSpan().SequenceEqual(phrase.Samples.AsSpan(start * 2, block.Length)), "Restored source PCM seek.");
                    pcmChecks++;
                    if (frame == length - 1)
                    {
                        finalMixer = new PcAudioMixer(audio) { Volume = 1 };
                        finalPlayback = new PcBattleAudioPlayback(audio, finalMixer);
                        finalPlayback.Synchronize(game);
                        var lastBlock = new short[(length * PcAudioBank.SampleRate / 60 - start) * 2];
                        finalMixer.Mix(lastBlock);
                        Check(lastBlock.AsSpan().SequenceEqual(phrase.Samples.AsSpan(start * 2, lastBlock.Length)), "Final picture source PCM slice.");
                        var scheduled = PcSession.Restore(content, saved);
                        var prior51 = scheduled.FrameCounter;
                        scheduled.TickBattleClock();
                        Check(scheduled.FrameCounter == (((prior51 & 0xFFF9) | 2) + 1) &&
                            scheduled.State.Battle!.Presentation!.CompletionClockResetApplied,
                            "Host clock-before-picture applies CA7D before its increment.");
                        var once = scheduled.FrameCounter;
                        scheduled.TickBattlePresentation();
                        Check(scheduled.FrameCounter == once && PcSession.Restore(content, scheduled.Save()).Save() == scheduled.Save(),
                            "Final picture does not apply the source reset twice.");
                        clockForks++;
                    }
                    Save(game, label + "-frame-" + frame);
                    Step(game, owner => owner.TickBattlePresentation());
                }
                else game.TickBattlePresentation();
            }
            Check(!game.BattlePresentationActive && battle.EventCursor == eventIndex + 1 &&
                game.State.Ticks == 22746 && game.FrameCounter == ((750 & 0xFFF9) | 2) &&
                game.State.MotionAudioRelease is null, "Picture-only completion resets source51 once and owns no audible release.");
            finalPlayback!.Synchronize(game);
            var padding = new short[6400 * 2];
            finalMixer!.Mix(padding);
            Check(padding.All(sample => sample == 0) && finalMixer.EffectVoices == 0, "Source quiet padding ends naturally.");
            pcmChecks++;
            PcBattleCompletionClockControl.Apply(control);
            var drain = 0;
            while (battle.EventCursor < battle.Events.Count)
            {
                Check(++drain < 32, "Finite remaining-event drain.");
                Step(game, owner => owner.AdvanceEvent());
            }
            while (control.State.Battle!.EventCursor < control.State.Battle.Events.Count) control.AdvanceEvent();
            Check(battle.Hud is null && battle.SkillVisuals!.ContainsKey(eventIndex) && Domain(game) == Domain(control),
                "Retired history preserves the entire resolved parent outcome after the declared reset.");
            Save(game, label + "-retired");
            if (game.State.Phase == PcPhase.Battle)
            {
                var next = (from player in game.PlanningPlayers from card in Enumerable.Range(0, game.State.Hand.Count)
                    where game.AvailableSkills(player, card).Contains(0) from target in game.BattleOrderTargets(player, card, 0)
                    select new PcOrder(player, card, 0, target)).First();
                Step(game, owner => owner.CommitRound([next]));
                control.CommitRound([next]);
                Check(Domain(game) == Domain(control), "Next legal public order preserves gameplay, resources, RNG and story.");
            }
            played.Add(new { Label = label, PositiveActualContact = positive, trace.RawHits, trace.RawRank, trace.RawDamage,
                trace.RepeatCount, trace.DerivedSourceFlow14C7, EventIndex = eventIndex, NativeClip = clipIndex, Frames = length,
                RepresentativeFrames = selectedFrames.Order().ToArray(), BodyPhase4F = 2, EffectPhase51 = 238,
                NoAudibleRelease = true, SharedSourceClassReused = positive });
        }

        var actual = Cast("recorded-miss", originalOrders, true);
        Check(actual.Trace is { RawHits: 0, RawRank: 2, RawDamage: 3, Latch: 47 }, "Recorded actual miss remains exact.");
        Play("recorded-miss", actual.Game, actual.Control, actual.Trace!, false);
        var planning = PcSession.Restore(content, before);
        var playerIndex = originalOrders[0].Player;
        var positiveFound = false;
        var candidates = (from card in Enumerable.Range(0, planning.State.Hand.Count)
                          where planning.AvailableSkills(playerIndex, card).Contains(0)
                          from target in planning.BattleOrderTargets(playerIndex, card, 0)
                          orderby planning.State.Hand[card].Defense, planning.State.Hand[card].Attack, card, target
                          select new PcOrder(playerIndex, card, 0, target)).Take(5).ToArray();
        foreach (var order in candidates)
        {
            var label = "legal-card-" + order.Card + "-target-" + order.Target;
            var candidate = Cast(label, [order], false);
            if (candidate.Trace is not { RawHits: > 0 } observed) continue;
            Play("positive-card-" + order.Card + "-target-" + order.Target,
                candidate.Game, candidate.Control, observed, true);
            positiveFound = true;
            break;
        }
        Check(FileHash(beforePath) == packet.GetProperty("NativeCheckpointSha256").GetString() &&
            FileHash(afterPath) == packet.GetProperty("AfterCheckpointSha256").GetString(), "Retained public inputs remain immutable.");
        return new
        {
            Passed = positiveFound, Stage = positiveFound ? "PublicPsychoPlayback" : "PositivePublicPsychoNotObserved",
            Checks = checks, SavedFutures = futures, RepresentativeFrames = pictures, PcmSeekComparisons = pcmChecks,
            MalformedRefusals = refusals, IndependentClockForks = clockForks, PublicCases = played, LegalBranches = branches,
            PositiveAcceptedPublicContact = positiveFound, ActualGameplayDirectStatsStockRngOrClockEdits = false,
            DeclaredSkippedMovieControlClockReset = true, DeclaredLegalOrderBranches = true,
            ActualPlayerFilesTouched = false, GameWindowOpened = false, AudioDeviceOpened = false,
            OriginalCpuExecuted = false, EarnedCampaignCheckpoint = false
        };
    }
}
