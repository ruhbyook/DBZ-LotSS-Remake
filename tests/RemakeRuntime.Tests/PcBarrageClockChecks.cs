using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

internal static class PcBarrageClockChecks
{
    internal static object Run(PcContent content, string configuration, bool baseline = false)
    {
        static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes));
        using var configurationDocument = JsonDocument.Parse(File.ReadAllBytes(configuration));
        var config = configurationDocument.RootElement;
        var checks = 0;
        var futures = 0;
        var rows = new List<object>();
        var mismatches = new List<object>();
        var renders = 0;
        void Check(bool yes, string why)
        {
            checks++;
            if (!yes) throw new InvalidOperationException(why);
        }
        byte[] Pin(string name)
        {
            var bytes = File.ReadAllBytes(config.GetProperty(name).GetString()!);
            Check(Hash(bytes) == config.GetProperty(name + "Sha256").GetString(), "Exact clock proof pin " + name);
            return bytes;
        }
        var packetBytes = Pin("NativeContext");
        using var packet = JsonDocument.Parse(packetBytes);
        var input = packet.RootElement;
        var sourceBytes = Pin("SourceProof");
        using var source = JsonDocument.Parse(sourceBytes);
        var proof = source.RootElement;
        using var native = JsonDocument.Parse(Pin("NativePulseProof"));
        using var micro = JsonDocument.Parse(Pin("PaletteMicroProof"));
        _ = Pin("ClockPrimaryReceipt");
        Check(proof.GetProperty("Passed").GetBoolean() && proof.GetProperty("NativeContextSha256").GetString() == Hash(packetBytes) &&
            proof.GetProperty("NativeLibraryCalls").GetInt32() == 0 && !proof.GetProperty("OriginalCpuExecuted").GetBoolean(), "Pinned actual source clock/palette proof");
        Check(native.RootElement.GetProperty("Passed").GetBoolean() && native.RootElement.GetProperty("StrictNativeSourceFrames").GetInt32() == 543 &&
            native.RootElement.GetProperty("SourceProofSha256").GetString() == Hash(sourceBytes) && native.RootElement.GetProperty("NativeContextSha256").GetString() == Hash(packetBytes) &&
            native.RootElement.GetProperty("NativeClip").GetInt32() == 5460 && native.RootElement.GetProperty("PalettePhase").GetInt32() == 4,
            "Exact existing phase4 full native movie proof");
        Check(micro.RootElement.GetProperty("Passed").GetBoolean() && micro.RootElement.GetProperty("InitialPhases").GetInt32() == 8 &&
            micro.RootElement.GetProperty("ColourComparisons").GetInt32() == 25165824, "Independent source helper covers all eight initial phases");
        var checkpoint = input.GetProperty("NativeCheckpoint").GetString()!; var checkpointBytes = File.ReadAllBytes(checkpoint);
        Check(Hash(checkpointBytes) == input.GetProperty("NativeCheckpointSha256").GetString(), "Immutable actual charged before-cast checkpoint");
        var game = PcSession.Restore(content, System.Text.Encoding.UTF8.GetString(checkpointBytes));
        Check(game.State is { Map: 22, Phase: PcPhase.Battle, Battle.Encounter: 68 } && game.State.Party is { Count: 1 } && game.State.Party[0] is { Id: 61, Ki: 143, Bp: 285000, PowerCard: 6 } &&
            game.State.FrameCounterOffset.GetValueOrDefault() == 0 && (ushort)game.State.Ticks == 19636 && game.FrameCounter == 19636, "Original control has identical4F/51 counters before any clock-only variance");
        string Domain(PcSession session, bool elapsed = false)
        {
            var node = JsonNode.Parse(session.Save())!.AsObject();
            node.Remove("FrameCounterOffset");
            if (elapsed) node.Remove("Ticks");
            if (node["Battle"] is JsonObject battle)
            {
                battle.Remove("Presentation");
                battle.Remove("Hud");
                battle["EventCursor"] = 0;
            }
            return node.ToJsonString();
        }
        void Canonical(PcSession session)
        {
            var save = session.Save();
            Check(PcSession.Restore(content, save).Save() == save, "Canonical clock/active-phase save");
        }
        void Future(PcSession session, Action<PcSession> action)
        {
            var saved = session.Save();
            var loaded = PcSession.Restore(content, saved);
            Check(loaded.Save() == saved, "Exact clock predecessor");
            action(session);
            action(loaded);
            Check(session.Save() == loaded.Save(), "Exact clock saved future");
            Canonical(session);
            futures++;
        }
        var plain = PcSession.Restore(content, game.Save());
        PcOrder[] orders = [new(0, 0, 1, 1)];
        plain.CommitRound(orders);
        var contacts = game.CommitRoundWithKiTrace(orders);
        Check(game.Save() == plain.Save() && contacts.Count == 1 && contacts[0] is { Actor: 0, Target: 1, Action: 7, RawHits: 1, Rank: 2, Modifier: 1, RawDamage: 635, Latch: 144 }, "One original actual charged cast, identical to ordinary resolution");
        var eventIndex = contacts[0].EventIndex;
        while (game.State.Battle!.EventCursor < eventIndex) game.AdvanceEvent();
        Canonical(game);
        var pending = game.Save();
        Check(game.State.Battle!.SkillVisuals![eventIndex] is { Scene: 20, Action: 7, PlayerPalettePulse: 3, EnemyPalettePulse: 0 }, "Same actual pending charged native owner");
        var clip = content.Data.BattleArtwork!.Skills!.Clips[5460]; var sourceRow = proof.GetProperty("Cases").EnumerateArray().Single();
        var components = sourceRow.GetProperty("DrawComponents").EnumerateArray().ToArray(); var hashes = sourceRow.GetProperty("FrameHashes").EnumerateArray().Select(h => h.GetString()).ToArray();
        bool Visible(int frame) => components[frame].GetProperty("Components").GetProperty("BodyOnly").EnumerateArray().Single(b => b.GetProperty("Lane").GetInt32() == 0).GetProperty("OpaquePixels").GetInt32() > 0;
        var arena = input.GetProperty("BackgroundIndex").GetInt32();
        var original = PcSession.Restore(content, pending); Future(original, s => s.BeginBattlePresentation());
        Check(original.State.Battle!.Presentation is { SkillClip: 5460, PalettePhase: 4 }, "Unedited offset0 control retains the established source phase4");
        object? menuWitness = null;
        if (config.TryGetProperty("FieldCheckpoint", out var fieldPath) && fieldPath.ValueKind == JsonValueKind.String)
        {
            var bytes = Pin("FieldCheckpoint"); var field = PcSession.Restore(content, System.Text.Encoding.UTF8.GetString(bytes)); var before = field.Save(); var ticks = field.State.Ticks; var clock51 = field.FrameCounter;
            Check(field.CanOpenFieldItems, "Retained real field ancestor exposes its public menu clock"); field.BeginFieldMenuClock();
            Check(field.State.Ticks == ticks && (field.FrameCounter & 255) == 1, "Public field menu resets51 without changing source4F");
            var node = JsonNode.Parse(field.Save())!.AsObject(); node["FrameCounterOffset"] = JsonNode.Parse(before)!["FrameCounterOffset"]?.DeepClone();
            Check(node.ToJsonString() == before, "Field-menu witness changes only the resettable-clock offset");
            menuWitness = new
            {
                InputSha256 = Hash(bytes),
                Clock4FBefore = (ushort)ticks,
                Clock4FAfter = (ushort)field.State.Ticks,
                Clock51Before = clock51,
                Clock51After = field.FrameCounter,
                SourcePalettePhase = (int)(ticks & 7),
                ResettablePhase = field.FrameCounter & 7,
                NoBattleReplayed = true
            };
            Check(Hash(File.ReadAllBytes(fieldPath.GetString()!)) == Hash(bytes), "Real field ancestor remains unchanged");
        }
        var stop = false;
        for (var elapsedPhase = 0; elapsedPhase < 8 && !stop; elapsedPhase++)
        {
            var timed = PcSession.Restore(content, pending); var resourceDomain = Domain(timed, true); var publicTicks = 0;
            while ((timed.State.Ticks & 7) != elapsedPhase) { Check(++publicTicks <= 7, "At most seven public ticks align source4F"); timed.TickBattleClock(); }
            Check(Domain(timed, true) == resourceDomain, "Public elapsed-clock alignment changes only ticks");
            for (var resetPhase = 0; resetPhase < 8; resetPhase++)
            {
                var node = JsonNode.Parse(timed.Save())!.AsObject(); var delta = (resetPhase - (timed.FrameCounter & 7) + 8) & 7;
                var offset = unchecked((ushort)(timed.State.FrameCounterOffset.GetValueOrDefault() + delta)); node["FrameCounterOffset"] = offset;
                var session = PcSession.Restore(content, node.ToJsonString()); Canonical(session);
                Check(session.State.Ticks == timed.State.Ticks && (session.FrameCounter & 7) == resetPhase && Domain(session) == Domain(timed), "Declared51-only clone preserves every HP/Ki/card/order/status/RNG field");
                var source4F = unchecked((ushort)session.State.Ticks); var reset51 = session.FrameCounter; var expectedPhase = source4F & 7;
                session.BeginBattlePresentation(); var observed = session.State.Battle!.Presentation!.PalettePhase;
                var capture = new { Clock4F = source4F, Clock51 = reset51, ElapsedPhase = expectedPhase, ResettablePhase = resetPhase, CapturedPalettePhase = observed, FrameCounterOffset = offset, PublicElapsedTicks = publicTicks }; rows.Add(capture);
                if (observed != expectedPhase)
                {
                    Check(observed == resetPhase, "Unexpected failure is not the qualified old resettable-clock capture");
                    mismatches.Add(capture);
                    stop = true;
                    break;
                }
                Canonical(session);
                var firstBright = (4 - expectedPhase + 8) & 7;
                var visible = Enumerable.Range(0, 543).First(f => Visible(f) && PcActorPalettePulse.IsBright(expectedPhase, f));
                var checkpoints = new[] { 0, Math.Max(0, firstBright - 1), firstBright, visible }.Distinct().Order().ToArray();
                for (var frame = 0; frame <= checkpoints[^1]; frame++)
                {
                    if (checkpoints.Contains(frame))
                    {
                        var saved = session.Save(); var pixels = PcBattleRenderer.Render(session); renders++;
                        var expectedPixels = PcResolvedSkillRenderer.Render(content, clip, frame, 61, 38, arena, true, 3, 0, expectedPhase);
                        Check(pixels.SequenceEqual(expectedPixels) && session.Save() == saved, "Public pulse projection uses the source4F initial phase");
                        if (expectedPhase == 4) Check(Hash(pixels) == hashes[frame], "Existing independent actual phase4 frame remains byte-identical");
                        var active = JsonNode.Parse(saved)!.AsObject(); active["FrameCounterOffset"] = unchecked((ushort)(offset + 3));
                        var loaded = PcSession.Restore(content, active.ToJsonString()); var activeSave = loaded.Save();
                        Check(loaded.State.Battle!.Presentation!.PalettePhase == expectedPhase && PcBattleRenderer.Render(loaded).SequenceEqual(pixels) &&
                            PcSession.Restore(content, activeSave).Save() == activeSave, "Existing active saved phase survives a later51 offset change without rebinding");
                        Future(session, s => s.TickBattlePresentation());
                    }
                    else session.TickBattlePresentation();
                    Check(Domain(session) == Domain(timed), "Clock regression movie changes no resolved gameplay");
                }
            }
        }
        Check(Hash(File.ReadAllBytes(checkpoint)) == Hash(checkpointBytes) && Hash(File.ReadAllBytes(config.GetProperty("NativeContext").GetString()!)) == Hash(packetBytes), "Immutable source fixture and parent input remain unchanged");
        var passed = mismatches.Count == 0;
        Check(!baseline || !passed, "Baseline mode requires the precise old wrong-clock witness");
        return new
        {
            Passed = passed,
            Baseline = baseline,
            ExpectedNegativeCaptured = baseline && !passed,
            Checks = checks,
            SavedFutures = futures,
            ClockPairsObserved = rows.Count,
            ClockPairs = rows,
            WrongClockCaptures = mismatches,
            PublicMenuWitness = menuWitness,
            ActualChargedResolutions = 1,
            PlainControlResolutions = 1,
            ClockOnlyOffsetCloneAssistance = true,
            HpKiCardsRngEdited = false,
            VisibleOrBoundaryFramesRendered = renders,
            WholeMovieCatalogRerendered = false,
            ExistingPhase4SourceProofRetained = true,
            ActiveSavedPhasePreserved = passed,
            SourceClock4F = "unchecked ushort State.Ticks",
            ResettableClock51 = "PcSession.FrameCounter",
            CardTransferImplementationChanged = false,
            OriginalCpuExecuted = false,
            CampaignComplete = false
        };
    }
}
