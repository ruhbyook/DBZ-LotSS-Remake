using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

internal static class PcTimeFreezePlaybackChecks
{
    internal static object Run(PcContent content, string publicationPath, string parentContent,
        string fixture66, string fixture80, string audioPath, string parentAudioPath, string clockReceipt)
    {
        const int clipIndex = 5459, movieFrames = 173, pcmFrames = 98666, nonzeroEnd = 53700;
        const string cue = "battle-motion-5309E8C35EDA786085AE214BC5C69872562189D9F0B152AE4FBE593A77CD51C7";
        var checks = 0;
        var futures = 0;
        var refused = 0;
        var renders = 0;
        var pcmChecks = 0;
        var cases = new List<object>();

        void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidDataException(message);
        }

        using var publication = JsonDocument.Parse(File.ReadAllBytes(publicationPath));
        var report = publication.RootElement;
        const string suffix = ".time-freeze-tracks.json";
        Check(publicationPath.EndsWith(suffix, StringComparison.Ordinal), "Use the original Time Freeze publication sidecar.");
        var publishedContent = publicationPath[..^suffix.Length];
        var parentSha = FileHash(parentContent);
        Check(report.GetProperty("Passed").GetBoolean() && report.GetProperty("ParentSha256").GetString() == parentSha &&
              report.GetProperty("ContentSha256").GetString() == FileHash(publishedContent) &&
              report.GetProperty("Recipients").EnumerateArray().Select(x => x.GetInt32()).SequenceEqual(new[] { 66, 80 }) &&
              report.GetProperty("NativeClip").GetInt32() == clipIndex && report.GetProperty("Frames").GetInt32() == movieFrames &&
              report.GetProperty("NewTracks").GetInt32() == 1 && report.GetProperty("NewClips").GetInt32() == 0 &&
              report.GetProperty("NewImages").GetInt32() == 0 && report.GetProperty("NewCueKeys").GetInt32() == 0 &&
              report.GetProperty("ExistingTrackPrefixUnchanged").GetBoolean() && report.GetProperty("AllImageAnimationAudioEntriesUnchanged").GetBoolean(),
            "One shared Time Freeze track published over the qualified unused clip.");
        Check(FileHash(report.GetProperty("ComponentReport").GetString()!) == report.GetProperty("ComponentReportSha256").GetString(),
            "Publication retains its exact component receipt.");
        using var parent = new PcContent(parentContent);
        using (var archive = ZipFile.OpenRead(publishedContent))
        {
            using var entry = archive.GetEntry("game.json")!.Open();
            Check(Convert.ToHexString(SHA256.HashData(entry)) == content.Identity, "Loaded native game matches the published archive.");
        }

        var bank = content.Data.BattleArtwork!.Skills!;
        var oldBank = parent.Data.BattleArtwork!.Skills!;
        Check(oldBank.Tracks.SequenceEqual(bank.Tracks.Take(oldBank.Tracks.Length)) && bank.Tracks.Length == oldBank.Tracks.Length + 1 &&
              bank.Clips.Length == oldBank.Clips.Length && content.Data.Images.Count == parent.Data.Images.Count &&
              bank.BinaryBank!.Sha256 == oldBank.BinaryBank!.Sha256 && content.Data.ImageMasks!.Sha256 == parent.Data.ImageMasks!.Sha256 &&
              content.Data.PreviousContentIdentities.Contains(parent.Identity),
            "Existing tracks, animation payload, masks, and save ancestry retained.");
        Check(bank.Tracks[^1] is { Scene: 21, Actor: 37, Action: 34, Enemy: true, Target: null, Flags: 1, Air: false, Result: 1, Context: 0, Clip: clipIndex },
            "The one published selector keeps actual Guldo, enemy side, and target-independent clip lookup.");
        var clip = bank.Clips[clipIndex];
        Check(clip.Motion.Frames.Length == movieFrames && clip.Motion.Cues.SequenceEqual(new[] { new PcMotionCue(8, 24) }) &&
              PcBattleAudioPlayback.Key(clip.Motion) == cue, "Exact picture clock and sole frame-8 command-24 cue.");

        using var clock = JsonDocument.Parse(File.ReadAllBytes(clockReceipt));
        var measured = clock.RootElement;
        Check(measured.GetProperty("Passed").GetBoolean() && measured.GetProperty("Key").GetString() == cue &&
              measured.GetProperty("AudioPackSha256").GetString()!.Equals(FileHash(audioPath), StringComparison.OrdinalIgnoreCase) &&
              measured.GetProperty("PcmFrames").GetInt32() == pcmFrames && measured.GetProperty("NonzeroEnd").GetInt32() == nonzeroEnd &&
              measured.GetProperty("AudibleTailSamples").GetInt32() == 0 && measured.GetProperty("TotalPostMovieSamples").GetInt32() == 6400,
            "Exact measured finite phrase and silent padding.");
        var audio = new PcAudioBank(audioPath);
        var oldAudio = new PcAudioBank(parentAudioPath);
        PcTimeFreezeAudio.ValidateBank(content.Data, audio);
        PcTimeFreezeAudio.ValidateBank(parent.Data, oldAudio);
        var oldBankRefused = false;
        try { PcTimeFreezeAudio.ValidateBank(content.Data, oldAudio); }
        catch (InvalidDataException) { oldBankRefused = true; }
        Check(oldBankRefused && !oldAudio.Contains(cue), "The marked owner requires its measured new phrase.");
        var phrase = audio.Clip(cue);
        var pcm = new byte[phrase.Samples.Length * 2];
        for (var i = 0; i < phrase.Samples.Length; i++)
            BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(i * 2), phrase.Samples[i]);
        Check(Hash(pcm).Equals(measured.GetProperty("ClipSha256").GetString(), StringComparison.OrdinalIgnoreCase) &&
              phrase.Frames == pcmFrames && phrase.LoopStart is null &&
              !PcMotionAudioReleaseData.HasAudibleRelease(clip.Motion), "Packaged PCM is the exact measured source phrase.");

        RunCase(66, 0, 5, 437333, fixture66, "83D90FDB3B7A8C717C4AB1A2126545DC598F1789CF00F4B6830BAB2E4C95086F",
            "F51C7477F18F6417DF02611701D68E865E5BE13F980DAD5B05023BB2323FA47A");
        RunCase(80, 1, 2, 291618, fixture80, "E9C528E0E48958F6EB7E36D9CEE07EBF37BA8D6D39DDF336B3B8F8961D4FF343",
            "251888BE80ACD36466E45E1DD780F9A5AC1241AD46DD4D218A0D77885B773B22");
        return new { Passed = true, Checks = checks, PublicCastCases = 2, RepresentativePublicFrames = renders,
            RetainedFullSourceFrames = 346, PcmComparisons = pcmChecks, SavedFutures = futures, MalformedRefusals = refused,
            NativeClip = clipIndex, Cases = cases, OriginalCpuExecuted = false, EarnedCampaignCheckpoint = false };

        void RunCase(int identity, int playerIndex, int attack, int rawDamage, string packetPath, string packetSha, string sourceSha)
        {
            using var packet = JsonDocument.Parse(File.ReadAllBytes(packetPath));
            var fixture = packet.RootElement;
            Check(FileHash(packetPath) == packetSha && fixture.GetProperty("AssistedNativeComponent").GetBoolean(),
                "Retained declared assisted public battle fixture for " + identity);
            JsonDocument Receipt(string role, string? requiredSha = null)
            {
                var input = report.GetProperty("Inputs").EnumerateArray().Single(x => x.GetProperty("Role").GetString() == role);
                var bytes = File.ReadAllBytes(input.GetProperty("Path").GetString()!);
                Check(Hash(bytes) == input.GetProperty("Sha256").GetString() && (requiredSha is null || Hash(bytes) == requiredSha),
                    "Retained exact publication input " + role);
                return JsonDocument.Parse(bytes);
            }
            using var source = Receipt("Source" + identity, sourceSha);
            using var native = Receipt("Native" + identity, identity == 66 ? "8A48984D6F0F15122DB36934A92197EED118FA78D8A474BE91AC79D40F72C3F7" : null);
            var n = native.RootElement;
            Check(n.GetProperty("Passed").GetBoolean() && n.GetProperty("StrictNativeSourceFrames").GetInt32() == movieFrames &&
                  n.GetProperty("NativeClip").GetInt32() == clipIndex && n.GetProperty("IsolatedBodyRgbaComparisons").GetInt32() == 346 &&
                  (identity == 66 || n.GetProperty("ActualRecipient").GetInt32() == 80 && n.GetProperty("ContentSha256").GetString() == parentSha),
                "Full source/native proof retained for actual recipient " + identity);
            var sourceRoot = source.RootElement;
            var row = sourceRoot.GetProperty("Cases").EnumerateArray().Single(x => x.GetProperty("Damage24").GetInt32() == rawDamage);
            Check(sourceRoot.GetProperty("Passed").GetBoolean() && sourceRoot.GetProperty("NativeContextSha256").GetString() == packetSha &&
                  row.GetProperty("Target").GetInt32() == identity && row.GetProperty("PlayerIndex").GetInt32() == playerIndex &&
                  row.GetProperty("Frames").GetInt32() == movieFrames && row.GetProperty("FrameHashes").GetArrayLength() == movieFrames &&
                  fixture.GetProperty("SelectedActorRecord").GetProperty("CardAttack").GetInt32() == attack,
                "Observed public input selects the correct independent source body and motion.");

            var beforePath = fixture.GetProperty("NativeCheckpoint").GetString()!;
            var afterPath = fixture.GetProperty("AfterCheckpoint").GetString()!;
            var beforeSha = fixture.GetProperty("NativeCheckpointSha256").GetString()!;
            var afterSha = fixture.GetProperty("AfterCheckpointSha256").GetString()!;
            Check(FileHash(beforePath) == beforeSha && FileHash(afterPath) == afterSha, "Unedited actual native before/after snapshots.");
            var before = File.ReadAllText(beforePath);
            var game = PcSession.Restore(content, before);
            var control = PcSession.Restore(parent, before);
            var retainedAfter = PcSession.Restore(parent, File.ReadAllText(afterPath));
            var eventIndex = fixture.GetProperty("ActualEventIndex").GetInt32();
            Check(eventIndex == 0, "Actual Time Freeze is the first contact in the retained public round.");

            string Domain(PcSession session)
            {
                var node = JsonNode.Parse(session.Save())!.AsObject();
                node.Remove("Content");
                if (node["Battle"] is JsonObject battleNode && battleNode["SkillVisuals"] is JsonObject visuals &&
                    visuals[eventIndex.ToString()] is JsonObject visual && visual["Scene"]?.GetValue<int>() == 21)
                {
                    visuals.Remove(eventIndex.ToString());
                    if (visuals.Count == 0) battleNode.Remove("SkillVisuals");
                }
                return node.ToJsonString();
            }

            void Step(Action<PcSession> input)
            {
                var save = game.Save();
                var copy = PcSession.Restore(content, save);
                Check(copy.Save() == save, "Canonical saved predecessor.");
                input(game);
                input(copy);
                Check(copy.Save() == game.Save() && PcSession.Restore(content, game.Save()).Save() == game.Save(), "Exact canonical public future.");
                futures++;
            }

            void Reject(string label, Action<PcSave> edit)
            {
                var changed = JsonSerializer.Deserialize<PcSave>(game.Save())!;
                edit(changed);
                var rejected = false;
                try { _ = PcSession.Restore(content, JsonSerializer.Serialize(changed)); }
                catch (InvalidDataException) { rejected = true; }
                Check(rejected, "Malformed Time Freeze save refused: " + label);
                refused++;
            }

            PcOrder[] orders = [new(playerIndex, 0, 0, 1)];
            control.CommitRound(orders);
            Step(x => x.CommitRound(orders));
            Check(Domain(game) == Domain(control) && Domain(control) == Domain(retainedAfter),
                "Public casts preserve the resolved status, Ki, HP, events, HUD, cards, RNG, and resources.");
            var battle = game.State.Battle!;
            var contact = battle.Events[eventIndex];
            Check(contact is { EnemyActor: true, Actor: 1, Action: 34, Kind: PcBattleEventKind.TimeFreeze, Damage: 0, Missed: false, Ko: false } &&
                  contact.Target == playerIndex && battle.Enemies[1] is { Id: 37, FormationSlot: 2, Ki: 260 } &&
                  battle.Events.Count == 2 && battle.Events[1] is { EnemyActor: false, Kind: PcBattleEventKind.StatusSkipped } && battle.Events[1].Actor == playerIndex,
                "Actual Guldo spends 10 Ki and the selected fighter's public order is skipped.");
            Check(battle.SkillVisuals is { Count: 1 } && battle.SkillVisuals[eventIndex] is
                  { Scene: 21, Action: 34, Result: 1, Context: 0, EnemyIdentity: 37, Flags: 1, Air: false } visual && visual.PlayerIdentity == identity,
                "Actual public contact records one shared owner and historical display identities.");
            var savedVisual = battle.SkillVisuals![eventIndex];
            Reject("pending historical HUD missing", s => s.Battle!.Hud = null);
            control.BeginBattlePresentation();
            Check(control.State.Battle!.Presentation is { SkillClip: null, Frames: 42, EnemyAttacks: true }, "Unused parent reproduces the original generic presentation.");
            var hud = JsonSerializer.Serialize(game.BattleHud);
            Check(game.BattleHud.Enemies[1].Ki == 270 && game.BattleHud.Party[playerIndex].Id == identity, "Pre-contact HUD displays original Ki and actual recipient.");
            Step(x => x.BeginBattlePresentation());
            Check(battle.Presentation is { SkillClip: clipIndex, MotionClip: null, Frames: movieFrames, EnemyIdentity: 37, EnemyAttacks: true } movie && movie.PlayerIdentity == identity,
                "Actual public playback selects the shared 173-frame clip.");
            Reject("wrong target history", s => s.Battle!.Hud!.Frames[eventIndex].Party[playerIndex] = s.Battle.Hud.Frames[eventIndex].Party[playerIndex] with { Id = 0 });
            Reject("unavailable historical target", s => s.Battle!.Hud!.Frames[eventIndex].Party[playerIndex] = s.Battle.Hud.Frames[eventIndex].Party[playerIndex] with { Hp = 0 });
            Reject("wrong enemy slot", s => s.Battle!.Events[eventIndex] = contact with { Actor = 0 });
            Reject("wrong event side", s => s.Battle!.Events[eventIndex] = contact with { EnemyActor = false });
            Reject("wrong visual selector", s => s.Battle!.SkillVisuals![eventIndex] = savedVisual with { Context = 1 });
            Reject("wrong presentation role", s => s.Battle!.Presentation!.EnemyAttacks = false);
            Reject("wrong clip", s => s.Battle!.Presentation!.SkillClip = clipIndex - 1);
            Reject("past picture clock", s => s.Battle!.Presentation!.Frame = movieFrames);
            Reject("active history missing", s => s.Battle!.Hud = null);
            Reject("invented audible release", s => s.MotionAudioRelease = new() { Clip = clipIndex, Frame = movieFrames });

            var sampleFrames = new HashSet<int> { 0, 8, 9, 109, 113, 172 };
            var lastMixer = new PcAudioMixer(audio) { Volume = 1 };
            var lastPlayback = new PcBattleAudioPlayback(audio, lastMixer);
            for (var frame = 0; frame < movieFrames; frame++)
            {
                Check(battle.Presentation!.Frame == frame && JsonSerializer.Serialize(game.BattleHud) == hud, "Exact picture clock and fixed pre-contact HUD.");
                if (!sampleFrames.Contains(frame))
                {
                    game.TickBattlePresentation();
                    continue;
                }

                var save = game.Save();
                Check(Hash(PcBattleRenderer.Render(game)) == row.GetProperty("FrameHashes")[frame].GetString() && game.Save() == save,
                    "Public renderer matches source and is read-only at frame " + frame);
                renders++;
                var restored = PcSession.Restore(content, save);
                var mixer = new PcAudioMixer(audio) { Volume = 1 };
                var playback = new PcBattleAudioPlayback(audio, mixer);
                playback.Synchronize(restored);
                playback.Synchronize(restored);
                var start = frame * PcAudioBank.SampleRate / 60;
                Check(restored.Save() == save && playback.ActiveCue == cue && mixer.EffectVoices == 1 && mixer.EffectPosition(cue) == start,
                    "Restored picture starts exactly one finite voice at the saved sample.");
                var block = new short[128];
                mixer.Mix(block);
                Check(block.AsSpan().SequenceEqual(phrase.Samples.AsSpan(start * 2, block.Length)), "Exact source PCM at saved frame " + frame);
                pcmChecks++;
                if (frame == movieFrames - 1)
                {
                    lastPlayback.Synchronize(game);
                    var end = movieFrames * PcAudioBank.SampleRate / 60;
                    var lastBlock = new short[(end - start) * 2];
                    lastMixer.Mix(lastBlock);
                    Check(lastBlock.AsSpan().SequenceEqual(phrase.Samples.AsSpan(start * 2, lastBlock.Length)), "Exact last picture's PCM slice.");
                    pcmChecks++;
                }
                Step(x => x.TickBattlePresentation());
            }

            Check(!game.BattlePresentationActive && battle.EventCursor == 1 && game.BattleHud.Enemies[1].Ki == 260 &&
                  battle.Events[battle.EventCursor].Kind == PcBattleEventKind.StatusSkipped && game.State.MotionAudioRelease is null,
                "Picture completion exposes the 10 Ki debit and skipped order without an audible release owner.");
            lastPlayback.Synchronize(game);
            var padding = new short[6400 * 2];
            lastMixer.Mix(padding);
            Check(padding.All(x => x == 0) && lastMixer.EffectVoices == 0, "All 6400 quiet samples expire naturally.");
            pcmChecks++;
            var endedMixer = new PcAudioMixer(audio) { Volume = 1 };
            new PcBattleAudioPlayback(audio, endedMixer).Synchronize(PcSession.Restore(content, game.Save()));
            Check(endedMixer.EffectVoices == 0, "Restoring the completed picture starts no new voice.");

            Step(x => x.BeginBattlePresentation());
            Check(battle.Presentation is { SkillClip: null, Frames: 42, EnemyAttacks: false }, "The real skipped-order event retains its own public presentation.");
            while (battle.Presentation!.Frame < battle.Presentation.Frames - 1) game.TickBattlePresentation();
            Step(x => x.TickBattlePresentation());
            while (control.BattlePresentationActive) control.TickBattlePresentation();
            control.AdvanceEvent();
            Check(battle.Hud is null && battle.EventCursor == battle.Events.Count && battle.SkillVisuals!.ContainsKey(eventIndex) && Domain(game) == Domain(control),
                "Natural event drain retires the HUD and preserves the consumed owner and exact gameplay.");
            Step(x => x.TickBattleClock());
            control.TickBattleClock();
            Check(Domain(game) == Domain(control) && !game.Save().Contains("MotionAudioRelease", StringComparison.Ordinal),
                "Retired owner restores and advances the ordinary battle clock canonically.");
            Check(FileHash(packetPath) == packetSha && FileHash(beforePath) == beforeSha && FileHash(afterPath) == afterSha, "Actual fixture files remain unchanged.");
            cases.Add(new { Recipient = identity, PlayerIndex = playerIndex, GuldoAttack = attack, RawDamage = rawDamage,
                AppliedDamage = 0, KiDebit = 10, StatusSkipped = true, Frames = movieFrames,
                RepresentativeFrames = sampleFrames.Order().ToArray(), RetiredHudCanonical = true, AudibleRelease = false });
        }
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));

    private static string FileHash(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }
}
