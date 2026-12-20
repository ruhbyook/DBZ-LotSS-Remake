using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Power;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;

internal static partial class PcOrdinaryBarrageBindingChecks
{
    internal static object RunPsychoBody(PcContent content, byte[] rom, string contentPath, string sourcePath,
        string publicationPath, string inspectionPath, string parentPath, string packetPath, string outputDirectory)
    {
        const string sourcePin = "CD437FFCD0744A05326A0A39F912C493D23667AF773528D51205EED818DD903D";
        const string inspectionPin = "8C24BD56B18BDBE38633230137820E914310712E0B9DEE8B64D29603C01C7E05";
        var checks = 0;
        var pictures = 0;
        var bodies = 0;
        var offsets = 0;
        var futures = 0;
        var publicPictures = 0;
        void Check(bool value, string reason)
        {
            checks++;
            if (!value) throw new InvalidDataException(reason);
        }
        var sourceBytes = File.ReadAllBytes(sourcePath);
        var inspectionBytes = File.ReadAllBytes(inspectionPath);
        Check(Sha(rom) == "F5226E5174E8EEE85FF4700A99BE8E35759F41419C97295C73DD33B3CD16010C",
            "The independent pose-offset cartridge pin changed.");
        var original = new OriginalEffectData(rom);
        Check(Sha(sourceBytes) == sourcePin && Sha(inspectionBytes) == inspectionPin,
            "The independent body proof or retained atlas inspection changed.");
        using var sourceDocument = JsonDocument.Parse(sourceBytes);
        using var inspectionDocument = JsonDocument.Parse(inspectionBytes);
        using var publicationDocument = JsonDocument.Parse(File.ReadAllBytes(publicationPath));
        var source = sourceDocument.RootElement;
        var publication = publicationDocument.RootElement;
        Check(source.GetProperty("Passed").GetBoolean() &&
            source.GetProperty("Format").GetString() == "lotss-selected-psycho-beam-body-source-1" &&
            source.GetProperty("SourceCases").GetInt32() == 2 &&
            source.GetProperty("DeterministicRepeats").GetInt32() == 2 &&
            source.GetProperty("ScopePostCalculationBodyIdentityOnly").GetBoolean() &&
            !source.GetProperty("ActualNativeCastClaimed").GetBoolean(), "Body projections retain their declared source-only scope.");
        using (var archive = File.OpenRead(contentPath))
            Check(publication.GetProperty("Passed").GetBoolean() &&
                publication.GetProperty("ContentSha256").GetString() == Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(archive)),
                "The supplied indexed publication does not own this archive.");
        foreach (var reuse in source.GetProperty("ReuseComparisons").EnumerateArray())
            Check(reuse.GetProperty("Passed").GetBoolean() && reuse.GetProperty("FullFrameCoverage").GetBoolean() &&
                reuse.GetProperty("DifferentNonbodyFrames").GetArrayLength() == 0 &&
                reuse.GetProperty("DifferentCasterFrames").GetArrayLength() == 0,
                "The projected recipient changed shared nonbody or caster presentation.");
        var skills = content.Data.BattleArtwork!.Skills!;
        var paletteData = skills.PaletteAnimations ?? throw new InvalidDataException("Missing indexed Psycho clips.");
        var bindings = publication.GetProperty("Contexts").EnumerateArray().ToArray();
        var cases = source.GetProperty("Cases").EnumerateArray().ToArray();
        var evidence = new List<object>();
        foreach (var row in cases)
        {
            var hits = row.GetProperty("Hits").GetInt32();
            var target = row.GetProperty("Target").GetInt32();
            var index = bindings.Single(value => value.GetProperty("Hits").GetInt32() == hits).GetProperty("NativeClip").GetInt32();
            var clip = skills.Clips[index];
            var clock4F = row.GetProperty("SourceClock4F").GetInt32();
            var clock51 = row.GetProperty("SourceClock51").GetInt32();
            Check(row.GetProperty("Actor").GetInt32() == 56 && row.GetProperty("Action").GetInt32() == 49 &&
                ((hits == 0 && target == 66) || (hits == 1 && target == 80)) &&
                clock4F == 22746 && clock51 == 750 && row.GetProperty("VisualBodyProjection").GetBoolean() &&
                row.GetProperty("BodyIdentityChangedAfterOriginalCalculation").GetBoolean() &&
                row.GetProperty("NumericWorkingRecordsUnchanged").GetBoolean() &&
                row.GetProperty("OriginalImmediateResultMatchesNativeTrace").GetBoolean() &&
                row.GetProperty("OriginalImmediateCalculationCount").GetInt32() == 1,
                "Source body projection changed its actual calculation, identity or clocks.");
            Check(PcPsychoBeamContext.NormalRecipient(content.Data, target) &&
                PcOrdinaryBarrageContext.BodyImages(content.Data, clip, target, 56), "Projected body has no qualified native atlas.");
            var hashes = row.GetProperty("FrameHashes").EnumerateArray().Select(value => value.GetString()!).ToArray();
            var motion = row.GetProperty("MotionFields").Deserialize<PcMotionFrame[]>()!;
            var cues = row.GetProperty("Sounds").Deserialize<PcMotionCue[]>()!;
            Check(hashes.Length == clip.Motion.Frames.Length && motion.Length == hashes.Length &&
                clip.Motion.Cues.SequenceEqual(cues), "Projected source movie or cue clock changed.");
            for (var frame = 0; frame < hashes.Length; frame++)
            {
                var view = paletteData.Frame(index, clock51 & 255, frame, clock4F & 7);
                var visual = clip.Visuals.Frames[frame];
                if (view.Frame.Body is { } body)
                    visual = visual with { LeftColumns = body.LeftColumns, RightColumns = body.RightColumns };
                Check(view.Motion == motion[frame], "Projected native motion differs at " + target + "/" + frame);
                Check(Sha(PcResolvedSkillRenderer.Render(content, clip, frame, target, 56, 0,
                    true, 0, 0, clock4F & 7, view)) == hashes[frame], "Projected full native source pixels differ at " + target + "/" + frame);
                pictures++;
                var components = row.GetProperty("DrawComponents")[frame].GetProperty("Components");
                for (var side = 0; side < 2; side++)
                {
                    var lane = side * 2;
                    var identity = side == 0 ? target : 56;
                    var span = components.GetProperty("ActorSpans").EnumerateArray().Single(value => value.GetProperty("Lane").GetInt32() == lane);
                    Check(span.GetProperty("Identity").GetInt32() == identity, "Source body lane identity changed.");
                    var isolated = components.GetProperty("BodyOnly").EnumerateArray().Single(value => value.GetProperty("Lane").GetInt32() == lane);
                    Check(Sha(Body(content, view.Motion, visual, identity, side)) == isolated.GetProperty("Sha256").GetString(),
                        "Native isolated body pixels differ at " + target + "/" + frame + "/" + side);
                    bodies++;
                    var pose = side == 0 ? view.Motion.LeftPose : view.Motion.RightPose;
                    var flags = side == 0 ? view.Motion.LeftFlags : view.Motion.RightFlags;
                    Check(content.Data.BattleArtwork.Poses!.Offset(identity, pose, (flags & 64) != 0) ==
                        Offset(original, identity, pose, (flags & 64) != 0),
                        "Native body source pose offset differs at " + target + "/" + frame + "/" + side);
                    offsets++;
                }
            }
            evidence.Add(new { Target = target, Hits = hits, NativeClip = index, Frames = hashes.Length });
        }

        var images = content.Data.Images.Select(image => image.Id).ToHashSet(StringComparer.Ordinal);
        int[] requiredPoses = [0, 5, 10, 11];
        var admitted = new List<int>();
        var metadata = new List<object>();
        var inspectionRows = inspectionDocument.RootElement.GetProperty("Rows").EnumerateArray()
            .ToDictionary(value => value.GetProperty("Identity").GetInt32());
        for (var identity = 0; identity < 106; identity++)
        {
            var attribute = CardBattlePower.GetOriginalCardAttribute((byte)identity);
            var missing = requiredPoses.Where(pose => !images.Contains($"actors/{identity}/{pose}")).ToArray();
            var expected = identity != 83 && (attribute & 128) == 0 &&
                (content.Data.BattleArtwork.LargeActors[identity] & 128) == 0 && missing.Length == 0;
            Check(PcPsychoBeamContext.NormalRecipient(content.Data, identity) == expected, "Native normal recipient predicate differs at " + identity);
            if (inspectionRows.TryGetValue(identity, out var inspected))
                Check(inspected.GetProperty("SourceCardAttribute").GetInt32() == attribute &&
                    inspected.GetProperty("Family").GetInt32() == content.Data.BattleArtwork.Poses!.Families[identity] &&
                    inspected.GetProperty("NormalClassAtlasCandidate").GetBoolean() == expected,
                    "Retained independent body metadata differs at " + identity);
            if (expected) admitted.Add(identity);
            metadata.Add(new { Identity = identity, SourceAttribute = attribute,
                Family = content.Data.BattleArtwork.Poses!.Families[identity], MissingRequiredPoses = missing, Admitted = expected });
        }
        int[] requiredParty = [0, 1, 9, 10, 11, 12, 13, 57, 58, 59, 61, 66, 80];
        Check(admitted.Count == 86 && requiredParty.All(admitted.Contains) &&
            !PcPsychoBeamContext.NormalRecipient(content.Data, 83) && !PcPsychoBeamContext.NormalRecipient(content.Data, 97) &&
            !PcPsychoBeamContext.NormalRecipient(content.Data, -1) && !PcPsychoBeamContext.NormalRecipient(content.Data, 106),
            "Normal body metadata admission or explicit unsupported identities changed.");

        Check(!Directory.Exists(outputDirectory), "Preserve previous ally fixture saves.");
        Directory.CreateDirectory(outputDirectory);
        using var parent = new PcContent(parentPath);
        var packetBytes = File.ReadAllBytes(packetPath);
        Check(Sha(packetBytes) == "38E26599B3746DF61637E5BD92CD97E36D1DE678D2FB661AD447446C85303D7D",
            "The retained native Psycho fixture changed.");
        using var packetDocument = JsonDocument.Parse(packetBytes);
        var packet = packetDocument.RootElement;
        var beforePath = packet.GetProperty("NativeCheckpoint").GetString()!;
        if (!Path.IsPathRooted(beforePath))
            beforePath = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(packetPath)!, "..", "..", beforePath));
        var beforeBytes = File.ReadAllBytes(beforePath);
        Check(Sha(beforeBytes) == packet.GetProperty("NativeCheckpointSha256").GetString(), "The actual native predecessor changed.");
        var branches = new List<object>();
        var publicCases = new List<object>();
        string Domain(PcSession game)
        {
            var state = JsonNode.Parse(game.Save())!.AsObject();
            state.Remove("Content");
            if (state["Battle"]?["SkillVisuals"] is JsonObject visuals)
            {
                foreach (var key in visuals.Where(value => value.Value?["Scene"]?.GetValue<int>() == 21 &&
                    value.Value?["Action"]?.GetValue<int>() == 49).Select(value => value.Key).ToArray()) visuals.Remove(key);
                if (visuals.Count == 0) state["Battle"]!.AsObject().Remove("SkillVisuals");
            }
            return state.ToJsonString();
        }
        void SavePublic(PcSession game, string name) => File.WriteAllText(Path.Combine(outputDirectory, name + ".pcsave.json"), game.Save());
        void StepPublic(PcSession game, Action<PcSession> action)
        {
            var saved = game.Save();
            var restored = PcSession.Restore(content, saved);
            Check(restored.Save() == saved, "Public ally predecessor is canonical.");
            action(game);
            action(restored);
            Check(game.Save() == restored.Save() && PcSession.Restore(content, game.Save()).Save() == game.Save(),
                "Public ally saved future diverged.");
            futures++;
        }
        // This predecessor records Vegeta as away. Healing HP alone must not
        // admit an order or repair the required story/readiness flags.
        var awayPrepared = JsonSerializer.Deserialize<PcSave>(beforeBytes)!;
        var awayIndex = awayPrepared.Party.FindIndex(fighter => fighter.Id == 80);
        Check(awayIndex > 0 && awayPrepared.Party[awayIndex].Hp == 0 &&
            !awayPrepared.Party[awayIndex].BattlePresent, "Retained Vegeta away predecessor changed.");
        awayPrepared.Party[awayIndex].Hp = awayPrepared.Party[awayIndex].MaxHp;
        var away = PcSession.Restore(content, JsonSerializer.Serialize(awayPrepared));
        Check(!away.State.Party[awayIndex].BattlePresent && !away.PlanningPlayers.Contains(awayIndex) &&
            Enumerable.Range(0, away.State.Hand.Count).All(card => away.AvailableSkills(awayIndex, card).Count == 0),
            "HP-only healing incorrectly admitted away Vegeta to normal orders.");
        var awayEvidence = new { Identity = 80, PhysicalPlayerIndex = awayIndex, OriginalHp = 0,
            HealedHp = away.State.Party[awayIndex].Hp, BodyFlags = away.State.Party[awayIndex].BodyFlags,
            BattlePresent = false, PlanningPlayer = false, PublicOrderAttempted = false,
            IndependentHitBodySourceRetained = true, NoReadinessOrStoryFlagsEdited = true };
        foreach (var identity in new[] { 66, 61 })
        {
            var prepared = JsonSerializer.Deserialize<PcSave>(beforeBytes)!;
            Check(prepared.Party[0].Id == 59, "Required final Goku retains his original story slot.");
            var player = prepared.Party.FindIndex(fighter => fighter.Id == identity);
            Check(player > 0, "The actual final party has no requested existing ally.");
            var oldHp = prepared.Party[player].Hp;
            prepared.Party[player].Hp = prepared.Party[player].MaxHp;
            var preparedJson = JsonSerializer.Serialize(prepared);
            var planning = PcSession.Restore(content, preparedJson);
            var candidates = (from card in Enumerable.Range(0, planning.State.Hand.Count)
                              where planning.AvailableSkills(player, card).Contains(0)
                              from target in planning.BattleOrderTargets(player, card, 0)
                              orderby card, target
                              select new PcOrder(player, card, 0, target)).Take(5).ToArray();
            var found = false;
            foreach (var order in candidates)
            {
                var label = "ally-" + identity + "-card-" + order.Card + "-target-" + order.Target;
                var game = PcSession.Restore(content, preparedJson);
                var control = PcSession.Restore(parent, preparedJson);
                SavePublic(game, label + "-before");
                IReadOnlyList<PcPsychoBeamContactTrace> traces = [];
                StepPublic(game, owner =>
                {
                    var observed = owner.CommitRoundWithPsychoBeamTrace([order]);
                    if (ReferenceEquals(owner, game)) traces = observed;
                });
                control.CommitRound([order]);
                Check(Domain(game) == Domain(control), "Actual ally round changed gameplay apart from its added49 display.");
                Check(game.State.Party[0].Id == 59, "The public ally round changed Goku identity.");
                SavePublic(game, label + "-after");
                var trace = traces.FirstOrDefault(value => value is { EnemyCast: true, Grouped: false, Action: 49 } &&
                    JsonSerializer.Deserialize<BattleRecord>(value.TargetBeforeJson)!.CardId == identity);
                branches.Add(new { Ally = identity, Order = order, HpBeforeAssistance = oldHp,
                    HpAfterAssistance = prepared.Party[player].Hp, Assistance = "ExistingAllyHpToExistingMaxHpOnly",
                    game.State.Phase, Observations = traces, WholeParentStateEqual = true });
                if (trace is null) continue;
                var battle = game.State.Battle!;
                var positive = trace.RawHits > 0;
                var binding = bindings.Single(value => value.GetProperty("Hits").GetInt32() == (positive ? 1 : 0));
                var index = binding.GetProperty("NativeClip").GetInt32();
                var clip = skills.Clips[index];
                var sameSource = cases.FirstOrDefault(value => value.GetProperty("Target").GetInt32() == identity &&
                    value.GetProperty("Hits").GetInt32() == (positive ? 1 : 0));
                for (var count = 0; battle.EventCursor < trace.EventIndex; count++)
                {
                    Check(count < 16, "Bounded advance to actual ally Psycho event.");
                    StepPublic(game, owner => owner.AdvanceEvent());
                    control.AdvanceEvent();
                }
                var visual = battle.SkillVisuals![trace.EventIndex];
                Check(visual is { Scene: 21, Action: 49, EnemyIdentity: 56 } && visual.PlayerIdentity == identity &&
                    visual.Result == (positive ? 3 : 0), "Actual ally owner has no exact historical identity.");
                StepPublic(game, owner => owner.BeginBattlePresentation());
                var movie = battle.Presentation!;
                Check(movie.SkillClip == index && movie.PlayerIdentity == identity && movie.EnemyIdentity == 56 &&
                    movie.PalettePhase.HasValue && movie.EffectPalettePhase.HasValue,
                    "Actual ally Begin did not bind both clocks and physical recipient.");
                SavePublic(game, label + "-active");
                var phase4F = movie.PalettePhase!.Value;
                var phase51 = movie.EffectPalettePhase!.Value;
                var samples = new HashSet<int> { 0, 15, 275, movie.Frames - 1 };
                for (var frame = 0; frame < movie.Frames; frame++)
                {
                    Check(battle.Presentation!.Frame == frame, "Finite actual ally movie progression.");
                    if (samples.Contains(frame))
                    {
                        var saved = game.Save();
                        var restored = PcSession.Restore(content, saved);
                        var view = paletteData.Frame(index, phase51, frame, phase4F);
                        var expected = PcResolvedSkillRenderer.Render(content, clip, frame, identity, 56, 0,
                            true, 0, 0, phase4F, view);
                        Check(restored.Save() == saved && Sha(PcBattleRenderer.Render(restored)) == Sha(expected),
                            "Actual public ally renderer or restored body binding differs from the qualified shared renderer.");
                        if (sameSource.ValueKind != JsonValueKind.Undefined && phase4F == 2 && phase51 == 238)
                            Check(Sha(expected) == sameSource.GetProperty("FrameHashes")[frame].GetString(),
                                "Actual ally picture differs from its independent same-outcome body source.");
                        publicPictures++;
                        SavePublic(game, label + "-frame-" + frame);
                        StepPublic(game, owner => owner.TickBattlePresentation());
                    }
                    else game.TickBattlePresentation();
                }
                PcBattleCompletionClockControl.Apply(control);
                for (var count = 0; battle.EventCursor < battle.Events.Count; count++)
                {
                    Check(count < 32, "Bounded remaining ally event drain.");
                    StepPublic(game, owner => owner.AdvanceEvent());
                }
                while (control.State.Battle!.EventCursor < control.State.Battle.Events.Count) control.AdvanceEvent();
                Check(Domain(game) == Domain(control), "Public ally completion altered resolved gameplay or source reset.");
                SavePublic(game, label + "-retired");
                var nextOrderAccepted = false;
                if (game.State.Phase == PcPhase.Battle)
                {
                    var next = (from available in game.PlanningPlayers
                                from card in Enumerable.Range(0, game.State.Hand.Count)
                                where game.AvailableSkills(available, card).Contains(0)
                                from target in game.BattleOrderTargets(available, card, 0)
                                select new PcOrder(available, card, 0, target)).FirstOrDefault();
                    if (next is not null)
                    {
                        StepPublic(game, owner => owner.CommitRound([next]));
                        control.CommitRound([next]);
                        Check(Domain(game) == Domain(control), "Next legal ally order changed gameplay.");
                        nextOrderAccepted = true;
                    }
                }
                publicCases.Add(new { Ally = identity, PhysicalPlayerIndex = player, trace.EventIndex,
                    trace.RawHits, trace.RawRank, trace.RawDamage, NativeClip = index, BodyPhase = phase4F,
                    EffectPhase = phase51, IndependentSameOutcomeBodySource = sameSource.ValueKind != JsonValueKind.Undefined,
                    WholeParentStateEqual = true, NextLegalOrderAccepted = nextOrderAccepted });
                found = true;
                break;
            }
            Check(found, "No actual public Psycho targeted existing ally " + identity + " in the bounded held-order branches.");
        }
        Check(pictures == 743 && bodies == 1486 && offsets == 1486, "Body qualification omitted source frames.");
        return new { Passed = true, Checks = checks, StrictNativeSourceFrames = pictures,
            IsolatedBodyRgbaComparisons = bodies, SourcePoseOffsetComparisons = offsets,
            SavedFutures = futures, PublicAllyRepresentativeFrames = publicPictures,
            BodyProjectionCases = evidence, MetadataIdentities = metadata, AdmittedIdentities = admitted,
            RetainedInspectionIdentities = inspectionRows.Count, AdditionalMetadataIdentity = 105,
            ExplicitNegativeIdentities = new[] { 83, 97 }, SourceProofSha256 = sourcePin,
            AtlasInspectionSha256 = inspectionPin, NewImages = 0, NewClips = 0,
            DeclaredExistingAllyHealing = true, InvalidGokuIdentityCloneUsed = false,
            AcceptedPublicAllyCases = publicCases.Count, ActualNativeRoundBranches = branches.Count,
            PublicAllyCases = publicCases, LegalBranches = branches,
            PreservedPreviousNegatives = new[] { "14758-invalid-final-Goku-identity-clone", "14762-Vegeta-away-has-no-legal-order" },
            ExistingVegetaReadinessNegative = awayEvidence,
            EarnedCampaignCredit = false, OriginalCpuExecuted = false };
    }
}
