using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

internal static class PcGroupedExplosionPlaybackChecks
{
    private const string ContextPin = "264AE537AF43A7ED5C5BFEB314E1142CB465363CBB3DBB17CDD2EA678F213DDA";
    private const string SourcePin = "1FDDEEA09578038A1DD49644E11A3DF8E3A0471144BD7B50687842AE0C8BEB00";
    private const string FirstCue = "battle-motion-98B0FE65B85492587D2B2852D7C401AB7C42D1A33F098C6FE94018A7ED6017FB";
    private const string RestCue = "battle-motion-FA4A121C0DB52AE9E248B96EB3F49AF7F774325FD76961B2204E317101453A3F";

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
    private static string Json(object? value) => JsonSerializer.Serialize(value);
    private static string Domain(PcSession game)
    {
        var state = JsonNode.Parse(game.Save())!.AsObject();
        state.Remove("Content");
        // This optional state owns only the finite post-picture SFX voice.
        // Its exact identity, offset, promotion and expiry are checked below.
        state.Remove("MotionAudioRelease");
        if (state["Battle"] is JsonObject battle)
        {
            // The control deliberately skips the new long movie while its
            // clocks advance identically. Presentation metadata is visual.
            battle.Remove("Presentation");
            if (battle["SkillVisuals"] is JsonObject visuals)
            {
                foreach (var key in visuals.Where(entry => entry.Value?["Scene"]?.GetValue<int>() == 23)
                    .Select(entry => entry.Key).ToArray())
                    visuals.Remove(key);
                if (visuals.Count == 0) battle.Remove("SkillVisuals");
            }
        }
        return state.ToJsonString();
    }

    internal static object Run(string configuration)
    {
        using var configurationDocument = JsonDocument.Parse(File.ReadAllBytes(configuration));
        var config = configurationDocument.RootElement;
        var installedSaveDirectory = config.TryGetProperty("InstalledSaveDirectory", out var installedPath)
            ? Path.GetFullPath(installedPath.GetString()!) : null;
        var installedSaves = new List<string>();
        if (installedSaveDirectory is not null)
        {
            if (Directory.Exists(installedSaveDirectory) || File.Exists(installedSaveDirectory))
                throw new IOException("Preserve earlier installed-save fixtures.");
            Directory.CreateDirectory(installedSaveDirectory);
        }
        void ExportInstalledSave(PcSession owner, string name)
        {
            if (installedSaveDirectory is null) return;
            var path = Path.Combine(installedSaveDirectory, name + ".pcsave.json");
            File.WriteAllText(path, owner.Save(), new UTF8Encoding(false));
            installedSaves.Add(path);
        }

        var checks = 0;
        var futures = 0;
        var pictures = 0;
        var pcmChecks = 0;
        var refusals = 0;
        var completionResets = 0;
        var releasePromotions = 0;
        var branches = new List<object>();
        void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidDataException(message);
        }
        string PinnedPath(string key)
        {
            var pin = config.GetProperty(key);
            var path = pin.GetProperty("Path").GetString()!;
            using var stream = File.OpenRead(path);
            var actual = Convert.ToHexString(SHA256.HashData(stream));
            Check(actual.Equals(pin.GetProperty("Sha256").GetString(), StringComparison.OrdinalIgnoreCase),
                "Pinned public grouped input changed: " + key);
            return path;
        }
        var contentPath = PinnedPath("Content");
        var parentPath = PinnedPath("ParentContent");
        var contextPath = PinnedPath("NativeContext");
        var sourcePath = PinnedPath("SourceProof");
        var nativePath = PinnedPath("IndexedNativeClockProof");
        var paletteManifestPath = PinnedPath("PaletteManifest");
        var audioPath = PinnedPath("Audio");
        Check(Hash(File.ReadAllBytes(contextPath)) == ContextPin && Hash(File.ReadAllBytes(sourcePath)) == SourcePin,
            "The immutable actual public Nappa round and independent source remain exact.");
        using var packetDocument = JsonDocument.Parse(File.ReadAllBytes(contextPath));
        using var sourceDocument = JsonDocument.Parse(File.ReadAllBytes(sourcePath));
        using var nativeDocument = JsonDocument.Parse(File.ReadAllBytes(nativePath));
        using var paletteDocument = JsonDocument.Parse(File.ReadAllBytes(paletteManifestPath));
        var packet = packetDocument.RootElement;
        var source = sourceDocument.RootElement;
        var native = nativeDocument.RootElement;
        Check(source.GetProperty("Passed").GetBoolean() && native.GetProperty("Passed").GetBoolean() &&
            paletteDocument.RootElement.GetProperty("Passed").GetBoolean(),
            "Source, final indexed native clock comparisons and palette publication must pass first.");
        // The exact native proof is SHA-pinned by configuration. Its separate
        // full raster acceptance covers actual586 plus five clock-pair2930.
        Check(native.GetProperty("StrictNativeSourceFrames").GetInt32() == 3516 &&
            native.GetProperty("ActualContactFrames").GetInt32() == 586 &&
            native.GetProperty("ClockOnlyFrames").GetInt32() == 2930 &&
            native.GetProperty("Cases").GetArrayLength() == 12 &&
            native.GetProperty("ActualSourceSha256").GetString() == SourcePin &&
            native.GetProperty("ClockSourceSha256").GetString() == "FE3637A44D84227C4B7593AE05C0FA9BA063F9A6FB85109BFEC56F35F32FEA4C" &&
            native.GetProperty("ContentSha256").GetString() == config.GetProperty("Content").GetProperty("Sha256").GetString() &&
            paletteDocument.RootElement.GetProperty("ContentSha256").GetString() == config.GetProperty("Content").GetProperty("Sha256").GetString(),
            "The final native archive owns the complete3516-frame independent indexed qualification.");
        using var content = new PcContent(contentPath);
        using var parent = new PcContent(parentPath);
        var audio = new PcAudioBank(audioPath);
        var bank = content.Data.BattleArtwork!.Skills!;
        var palette = bank.PaletteAnimations ?? throw new InvalidDataException("Missing grouped indexed components.");
        Check(parent.Data.BattleArtwork!.Skills!.Tracks.All(track => track.Scene != 23) &&
            bank.Tracks.Count(track => track.Scene == 23) == 2,
            "Two actual first/rest selectors extend the unchanged parent.");
        var beforePath = packet.GetProperty("NativeCheckpoint").GetString()!;
        var afterPath = packet.GetProperty("AfterCheckpoint").GetString()!;
        var beforeBytes = File.ReadAllBytes(beforePath);
        var afterBytes = File.ReadAllBytes(afterPath);
        Check(Hash(beforeBytes) == packet.GetProperty("NativeCheckpointSha256").GetString() &&
            Hash(afterBytes) == packet.GetProperty("AfterCheckpointSha256").GetString(),
            "Actual before/after checkpoints remain immutable.");
        var game = PcSession.Restore(content, Encoding.UTF8.GetString(beforeBytes));
        var control = PcSession.Restore(parent, Encoding.UTF8.GetString(beforeBytes));
        var retainedAfter = PcSession.Restore(parent, Encoding.UTF8.GetString(afterBytes));
        Check(Domain(game) == Domain(control) && game.State is
            { Map: 5, Flying: false, Phase: PcPhase.Battle, Battle: { Encounter: 20, Round: 1, Presentation: null } } &&
            game.State.Party.Select(fighter => fighter.Id).SequenceEqual(new[] { 9, 1 }) &&
            game.State.Battle.Enemies is [{ Id: 14 }],
            "Both archives restore the exact two-body public Nappa predecessor without manual content rebinding.");
        var orders = packet.GetProperty("Orders").Deserialize<PcOrder[]>()!;
        Check(orders.Length == 2 && orders.All(order => game.AvailableSkills(order.Player, order.Card).Contains(order.Skill) &&
            game.BattleOrderTargets(order.Player, order.Card, order.Skill).Contains(order.Target)),
            "The retained public orders remain legal.");
        var initialStock = Json(game.State.Inventory);
        var initialKi = game.State.Battle.Enemies[0].Ki;
        var observed = game.CommitRoundWithGroupedExplosionTrace(orders);
        control.CommitRound(orders);
        Check(observed.Count == 2 && Domain(game) == Domain(control) && Domain(control) == Domain(retainedAfter),
            "New display ownership preserves exact original round resources, damage, statuses, story and RNG.");
        var restoredRound = PcSession.Restore(content, Encoding.UTF8.GetString(beforeBytes));
        var restoredObserved = restoredRound.CommitRoundWithGroupedExplosionTrace(orders);
        Check(restoredRound.Save() == game.Save() && restoredObserved.SequenceEqual(observed),
            "The actual public traced round has an exact saved future.");
        futures++;
        var contacts = packet.GetProperty("GroupedContacts").EnumerateArray().ToArray();
        var battle = game.State.Battle!;
        Check(battle.Events.SequenceEqual(control.State.Battle!.Events) &&
            Json(battle.Events) == Json(packet.GetProperty("ActualEvents")) &&
            battle.Events[0] is { Kind: PcBattleEventKind.GroupAttack, EnemyActor: true, Action: 28 },
            "One actual group header retains the exact public outcome and contact order.");
        Check(initialKi - battle.Enemies[0].Ki == 8 && Json(game.State.Inventory) == initialStock &&
            observed.All(trace => JsonSerializer.Deserialize<DbzLotss.RemakeCore.Battle.BattleRecord>(trace.ActorBeforeJson)!.CurrentKi == initialKi),
            "The group consumes exactly8Ki once after both contacts and leaves stock unchanged.");
        Check(battle.SkillVisuals is not null, "Actual Nappa28 contacts must acquire their qualified native owners.");
        var visualKeys = battle.SkillVisuals!.Where(entry => entry.Value.Scene == 23).Select(entry => entry.Key).Order().ToArray();
        Check(visualKeys.SequenceEqual(new[] { 1, 2 }) && control.State.Battle!.SkillVisuals?.Values.Any(value => value.Scene == 23) != true,
            "Exactly the two actual damage contacts acquire the new source owner.");
        for (var ordinal = 0; ordinal < 2; ordinal++)
        {
            var visual = battle.SkillVisuals[ordinal + 1];
            var trace = observed[ordinal];
            Check(Json(trace) == Json(contacts[ordinal].GetProperty("ActualTrace")) &&
                visual is { Scene: 23, Action: 28, Result: 3, Flags: 0, Air: false, EnemyIdentity: 14 } &&
                visual.PlayerIdentity == (ordinal == 0 ? 9 : 1) &&
                visual.Context == PcGroupedExplosionContext.Create(3, 2, 0, ordinal, 2, ordinal),
                "Actual trace and recipient-specific source owner preserve physical party slots.");
        }
        void RestoreFuture(PcSession owner, Action<PcSession> action)
        {
            var saved = owner.Save();
            var copy = PcSession.Restore(content, saved);
            Check(copy.Save() == saved, "Canonical grouped owner/release checkpoint.");
            action(owner);
            action(copy);
            Check(owner.Save() == copy.Save(), "Exact restored public grouped future.");
            Check(PcSession.Restore(content, owner.Save()).Save() == owner.Save(), "Canonical grouped successor.");
            futures++;
        }
        void Reject(Action<PcSave> edit)
        {
            var edited = JsonSerializer.Deserialize<PcSave>(game.Save())!;
            edit(edited);
            try { _ = PcSession.Restore(content, Json(edited)); }
            catch (InvalidDataException) { refusals++; return; }
            throw new InvalidDataException("Malformed active grouped owner accepted.");
        }
        void ResetSkippedControlClock()
        {
            // Source05:CA7D is absent from the parent's deliberately skipped
            // contact movie. Mirror just that reset before its matching tick.
            var clock = (control.FrameCounter & 0xFF00) | ((control.FrameCounter & 0xF9) | 2);
            control.State.FrameCounterOffset = unchecked((ushort)(clock - control.State.Ticks));
        }
        void TickOwner(PcSession owner)
        {
            owner.TickBattleClock();
            owner.TickMotionAudioRelease();
            owner.TickBattlePresentation();
        }
        // Keep the existing42-picture group caption in both archives.
        RestoreFuture(game, owner => owner.BeginBattlePresentation());
        control.BeginBattlePresentation();
        Check(battle.Presentation is { Event: 0, Frames: 42, SkillClip: null } &&
            control.State.Battle!.Presentation is { Event: 0, Frames: 42, SkillClip: null },
            "The original generic group caption remains42pictures before either contact.");
        for (var frame = 0; frame < 42; frame++)
        {
            if (frame is 0 or 41) RestoreFuture(game, TickOwner);
            else TickOwner(game);
            TickOwner(control);
            Check(Domain(game) == Domain(control), "Both group captions retain identical clocks and event transitions.");
        }
        Check(battle.EventCursor == 1 && battle.Presentation is null,
            "The header advances to the actual first recipient once.");
        var mixer = new PcAudioMixer(audio) { Volume = 1 };
        var playback = new PcBattleAudioPlayback(audio, mixer);
        var voices = new List<(string Cue, int Position)>();
        void MixLive(int sampleFrames)
        {
            var actual = new short[sampleFrames * 2];
            mixer.Mix(actual);
            var expected = new short[actual.Length];
            for (var sample = 0; sample < actual.Length; sample++)
            {
                var sum = 0;
                foreach (var voice in voices)
                {
                    var clip = audio.Clip(voice.Cue);
                    var at = voice.Position * 2 + sample;
                    if (at < clip.Samples.Length) sum += clip.Samples[at];
                }
                expected[sample] = (short)Math.Clamp(sum, short.MinValue, short.MaxValue);
            }
            Check(actual.AsSpan().SequenceEqual(expected), "Live first/rest PCM and overlapping release equal the finite source samples.");
            for (var index = 0; index < voices.Count; index++)
            {
                var voice = voices[index];
                voices[index] = (voice.Cue, Math.Min(audio.Clip(voice.Cue).Frames, voice.Position + sampleFrames));
            }
            pcmChecks++;
        }
        void SavedPcm(PcSession owner)
        {
            var saved = owner.Save();
            var restored = PcSession.Restore(content, saved);
            var restoredMixer = new PcAudioMixer(audio) { Volume = 1 };
            new PcBattleAudioPlayback(audio, restoredMixer).Synchronize(restored);
            var expectedVoices = new List<(string Cue, int Position)>();
            if (restored.MotionAudioReleaseCue is { } releaseCue)
                expectedVoices.Add((releaseCue, restored.MotionAudioReleasePosition!.Value));
            if (restored.State.Battle?.Presentation is { SkillClip: { } clipIndex } presentation)
                expectedVoices.Add((PcBattleAudioPlayback.Key(bank.Clips[clipIndex].Motion),
                    presentation.Frame * PcAudioBank.SampleRate / 60));
            var actual = new short[128];
            restoredMixer.Mix(actual);
            for (var sample = 0; sample < actual.Length; sample++)
            {
                var sum = 0;
                foreach (var voice in expectedVoices)
                {
                    var clip = audio.Clip(voice.Cue);
                    var at = voice.Position * 2 + sample;
                    if (at < clip.Samples.Length) sum += clip.Samples[at];
                }
                Check(actual[sample] == (short)Math.Clamp(sum, short.MinValue, short.MaxValue),
                    "Saved first-tail/rest PCM seeks each exact absolute phrase offset.");
            }
            Check(owner.Save() == saved, "Headless PCM restoration is read-only.");
            pcmChecks++;
        }
        for (var ordinal = 0; ordinal < 2; ordinal++)
        {
            var eventIndex = ordinal + 1;
            var expectedFrames = ordinal == 0 ? 461 : 125;
            var expectedCue = ordinal == 0 ? FirstCue : RestCue;
            var entry4F = game.State.Ticks;
            var entry51 = game.FrameCounter;
            RestoreFuture(game, owner => owner.BeginBattlePresentation());
            var presentation = battle.Presentation!;
            Check(presentation.SkillClip is not null, "Actual grouped contact must select its indexed native clip.");
            var clipIndex = presentation.SkillClip!.Value;
            var clip = bank.Clips[clipIndex];
            var cue = PcBattleAudioPlayback.Key(clip.Motion);
            Check(presentation.Event == eventIndex && presentation.Frames == expectedFrames &&
                presentation.PlayerIdentity == (ordinal == 0 ? 9 : 1) && presentation.EnemyIdentity == 14 &&
                presentation.PalettePhase == (entry4F & 7) && presentation.EffectPalettePhase == (entry51 & 255) &&
                palette.HasClip(clipIndex) && cue == expectedCue,
                "Each live contact captures both independent clocks and the actual source body roles.");
            Check(audio.Clip(cue).Frames == (ordinal == 0 ? 301866 : 73066) &&
                PcMotionAudioReleaseData.Release(clip.Motion).NonzeroEnd == (ordinal == 0 ? 294736 : 52806),
                "Exact measured finite source movie and release clocks.");
            if (ordinal == 0)
            {
                Reject(state => state.Battle!.Presentation!.PalettePhase = null);
                Reject(state => state.Battle!.Presentation!.EffectPalettePhase = null);
                Reject(state => state.Battle!.SkillVisuals![eventIndex] = battle.SkillVisuals![eventIndex] with { PlayerIdentity = 1 });
                Reject(state => state.Battle!.Events[eventIndex] = state.Battle.Events[eventIndex] with { Target = 1 });
            }
            playback.Synchronize(game);
            voices.Add((cue, 0));
            Check(mixer.EffectVoices == (ordinal == 0 ? 1 : 2),
                "The first voice continues once while the rest contact starts its own finite phrase.");
            var samples = ordinal == 0 ? new HashSet<int> { 0, 39, 159, 235, 430, 460 }
                : new HashSet<int> { 0, 5, 52, 94, 104, 105, 124 };
            for (var frame = 0; frame < expectedFrames; frame++)
            {
                Check(battle.Presentation == presentation && presentation.Frame == frame &&
                    presentation.PalettePhase == (entry4F & 7) && presentation.EffectPalettePhase == (entry51 & 255),
                    "The selected source phases remain immutable throughout the live movie.");
                if (samples.Contains(frame))
                {
                    var saved = game.Save();
                    var hud = Json(game.BattleHud);
                    var view = palette.Frame(clipIndex, presentation.EffectPalettePhase!.Value, frame,
                        presentation.PalettePhase!.Value);
                    var expected = PcResolvedSkillRenderer.Render(content, clip, frame,
                        presentation.PlayerIdentity, 14, 7, true, 0, 0, presentation.PalettePhase.Value, view);
                    var rendered = PcBattleRenderer.Render(game, includeTerrain: true);
                    Check(rendered.SequenceEqual(expected) && game.Save() == saved && Json(game.BattleHud) == hud,
                        "Representative public pictures use the qualified indexed native binder without state changes.");
                    var restored = PcSession.Restore(content, saved);
                    Check(restored.Save() == saved && PcBattleRenderer.Render(restored, includeTerrain: true).SequenceEqual(rendered) &&
                        Json(restored.BattleHud) == hud, "Saved representative public picture and live HUD restore exactly.");
                    if (ordinal == 0 && frame == 0) ExportInstalledSave(game, "nappa-first-contact");
                    if (ordinal == 1 && frame == 52) ExportInstalledSave(game, "nappa-rest-with-tail");
                    pictures++;
                    SavedPcm(game);
                }
                playback.Synchronize(game);
                var sampleFrames = (frame + 1) * PcAudioBank.SampleRate / 60 - frame * PcAudioBank.SampleRate / 60;
                MixLive(sampleFrames);
                var last = frame == expectedFrames - 1;
                if (last)
                {
                    var before51 = game.FrameCounter;
                    var before4F = game.State.Ticks;
                    var expected51 = unchecked((ushort)(((before51 & 0xFF00) | ((before51 & 0xF9) | 2)) + 1));
                    ResetSkippedControlClock();
                    RestoreFuture(game, owner => owner.TickBattleClock());
                    control.TickBattleClock();
                    Check(presentation.CompletionClockResetApplied && game.FrameCounter == expected51 &&
                        game.State.Ticks == before4F + 1 && control.FrameCounter == expected51,
                        "Source CA7D resets once before the actual next game tick.");
                    completionResets++;
                    if (ordinal == 0) ExportInstalledSave(game, "nappa-completion-clock");
                    RestoreFuture(game, owner => { owner.TickMotionAudioRelease(); owner.TickBattlePresentation(); });
                    control.TickMotionAudioRelease();
                    control.AdvanceEvent();
                    Check(game.FrameCounter == expected51, "Presentation completion preserves the already applied clock reset.");
                }
                else
                {
                    if (samples.Contains(frame)) RestoreFuture(game, TickOwner);
                    else TickOwner(game);
                    control.TickBattleClock();
                    control.TickMotionAudioRelease();
                }
                Check(Domain(game) == Domain(control), "Movie clocks and presentation-free gameplay stay identical to the skipped-parent control.");
                if (ordinal == 1 && frame == 104)
                    Check(game.State.MotionAudioRelease is null, "The first finite release expires within the125-picture rest contact.");
            }
            var livePosition = mixer.EffectPosition(cue);
            playback.Synchronize(game);
            if (ordinal == 0)
            {
                Check(game.MotionAudioReleaseCue == cue && game.State.MotionAudioRelease is { Frame: 461 } &&
                    game.MotionAudioReleasePosition == 461 * PcAudioBank.SampleRate / 60 &&
                    mixer.EffectPosition(cue) == livePosition && mixer.EffectVoices == 1,
                    "The first movie promotes its audible tail once without restarting or truncating the live voice.");
                Check(audio.Clip(cue).Samples.AsSpan(game.MotionAudioReleasePosition!.Value * 2).IndexOfAnyExcept((short)0) >= 0,
                    "The owned first release contains actual audible source samples.");
                releasePromotions++;
                SavedPcm(game);
            }
            else
                Check(game.MotionAudioReleaseCue is null && !PcMotionAudioReleaseData.HasAudibleRelease(clip.Motion),
                    "The rest phrase has quiet padding and leaves no extra saved audio owner.");
            branches.Add(new
            {
                GroupOrdinal = ordinal, Actor = 14, Target = ordinal == 0 ? 9 : 1,
                Frames = expectedFrames, NativeClip = clipIndex, EntryClock4F = entry4F,
                EntryClock51 = entry51, PalettePhase = presentation.PalettePhase,
                EffectPalettePhase = presentation.EffectPalettePhase, FiniteCue = cue
            });
        }
        Check(releasePromotions == 1 && completionResets == 2 && game.MotionAudioReleaseCue is null,
            "Both actual movies and the sole audible release finish naturally.");
        var finishedState = game.Save();
        var quietSamples = voices.Max(voice => audio.Clip(voice.Cue).Frames - voice.Position);
        Check(quietSamples == 6400, "Only the measured rest phrase quiet padding remains.");
        MixLive(quietSamples);
        Check(mixer.EffectVoices == 0 && game.Save() == finishedState,
            "Natural quiet PCM padding retires without adding game or movie ticks.");
        for (var step = 0; battle.EventCursor < battle.Events.Count; step++)
        {
            Check(step < 40, "Finite unchanged post-group event continuation.");
            RestoreFuture(game, owner => owner.AdvanceEvent());
            control.AdvanceEvent();
            Check(Domain(game) == Domain(control), "Following public events retain identical outcomes.");
        }
        Check(battle.Hud is null && PcSession.Restore(content, game.Save()).Save() == game.Save(),
            "Retired historical grouped owners remain canonical after the live HUD is cleared.");
        Check(game.PlanningPlayers.Count > 0 && game.State.Phase == PcPhase.Battle && Domain(game) == Domain(control),
            "The actual group returns to ordinary battle planning.");
        var nextOrder = (from player in game.PlanningPlayers
                         from card in Enumerable.Range(0, game.State.Hand.Count)
                         where game.AvailableSkills(player, card).Contains(0)
                         from target in game.BattleOrderTargets(player, card, 0)
                         select new PcOrder(player, card, 0, target)).First();
        Check(control.AvailableSkills(nextOrder.Player, nextOrder.Card).Contains(nextOrder.Skill) &&
            control.BattleOrderTargets(nextOrder.Player, nextOrder.Card, nextOrder.Skill).Contains(nextOrder.Target),
            "The same next public physical order is legal in the unchanged parent.");
        RestoreFuture(game, owner => owner.CommitRound([nextOrder]));
        control.CommitRound([nextOrder]);
        Check(Domain(game) == Domain(control), "The next public round preserves exact gameplay and RNG continuation.");
        Check(Hash(File.ReadAllBytes(beforePath)) == Hash(beforeBytes) && Hash(File.ReadAllBytes(afterPath)) == Hash(afterBytes) &&
            Hash(File.ReadAllBytes(contextPath)) == ContextPin, "All retained native inputs remain read-only.");
        return new
        {
            Passed = true, Checks = checks, SavedFutures = futures,
            ActualPublicRounds = 2, ActualGroupedContacts = 2, HeaderFrames = 42,
            RepresentativePublicRasters = pictures, PcmChecks = pcmChecks, WrongOwnerRefusals = refusals,
            CompletionClockResets = completionResets, AudibleReleasePromotions = releasePromotions,
            SingleKiDebit = 8, NextPublicRoundAccepted = true, RetiredHudCanonical = true,
            NativeContextSha256 = ContextPin, SourceProofSha256 = SourcePin,
            QualifiedNativeSourceFrames = 3516, FullSourceRastersRenderedAgain = 0,
            InstalledSaveExports = installedSaves,
            Branches = branches, AssistedNativeComponent = true,
            AdditionalFighterOrCardAssistance = false, ManualContentRebind = false,
            OriginalCpuExecuted = false, AudioDeviceOpened = false, PlayerFilesTouched = false,
            EarnedCampaignCheckpoint = false, CampaignComplete = false
        };
    }
}
