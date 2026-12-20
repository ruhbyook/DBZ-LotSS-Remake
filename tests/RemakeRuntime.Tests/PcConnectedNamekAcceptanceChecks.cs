using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

// One connected player-input branch. This intentionally does not call the
// historical component suites, their source sweeps, stat edits or seed probes.
internal static class PcConnectedNamekAcceptanceChecks
{
    private sealed class Progress
    {
        public Progress() { }
        public string SourceSha256 { get; set; } = "";
        public string Content { get; set; } = "";
        public string? NativeStartPath { get; set; }
        public string? NativeStartSha256 { get; set; }
        public string? InheritedReportPath { get; set; }
        public string? InheritedReportSha256 { get; set; }
        public string Latest { get; set; } = "";
        public int Leg { get; set; }
        public int Inputs { get; set; }
        public int Moves { get; set; }
        public int StoryTicks { get; set; }
        public int BattleRounds { get; set; }
        public int BattleClockFrames { get; set; }
        public int PresentationFrames { get; set; }
        public int Futures { get; set; }
        public int ItemsUsed { get; set; }
        public int TestFinalHpHeals { get; set; }
        public int DendeHeals { get; set; }
        public int ShenronHeals { get; set; }
        public int ChiChiKiCards { get; set; }
        public int PorungaHandWishes { get; set; }
        public int PorungaEnemyHpWishes { get; set; }
        public int PorungaChargeSpent { get; set; }
        public int PiccoloOnlyBeamRounds { get; set; }
        public int RequiredGohanWaitRounds { get; set; }
        public int PatrolWaypoint { get; set; }
        public int PatrolMovementFrames { get; set; }
        public int FieldReleaseFrames { get; set; }
        public int FollowingRequestDispatches { get; set; }
        public int RunAttempts { get; set; }
        public int Checkpoints { get; set; }
        public int RenderContexts { get; set; }
        public string LastKey { get; set; } = "";
        public Dictionary<string, int> RoundCounts { get; set; } = [];
        public List<string> Handoffs { get; set; } = [];
    }
    internal static object Run(PcContent content, string legacy6473Path, string report, string? nativeCheckpoint = null, bool testFinalHealing = false)
    {
        // A hash-pinned native continuation needs its native prefix, not the
        // obsolete desktop parent bytes. The original import path still proves
        // its exact source bytes; native-only resumes report that check absent.
        var nativeOnly = legacy6473Path == "-" && nativeCheckpoint is not null;
        var sourceBytes = nativeOnly ? null : File.ReadAllBytes(legacy6473Path);
        var sourceHash = nativeOnly ? "232df975e9650e402782ccb546abb7943da34ba8fda319735e5fd4c4f9c0277e" :
            Convert.ToHexString(SHA256.HashData(sourceBytes!)).ToLowerInvariant();
        if (sourceHash != "232df975e9650e402782ccb546abb7943da34ba8fda319735e5fd4c4f9c0277e")
            throw new InvalidDataException("Connected route requires the qualified retained6473 checkpoint, without changing its ancestry.");
        nativeCheckpoint = nativeCheckpoint is null ? null : Path.GetFullPath(nativeCheckpoint);
        var nativeBytes = nativeCheckpoint is null ? null : File.ReadAllBytes(nativeCheckpoint);
        var nativeHash = nativeBytes is null ? null : Convert.ToHexString(SHA256.HashData(nativeBytes)).ToLowerInvariant();
        var rawNative = nativeBytes is null ? null : JsonSerializer.Deserialize<PcSave>(Encoding.UTF8.GetString(nativeBytes));
        var followingNativePrefix = rawNative is { Map: 24, Phase: PcPhase.Field, Story: null, Battle: null, Dialogue: null,
            RoomDoor: null, PendingFieldScript: 63, Flying: false, ChaseField.FollowingRequested: true };
        // Only the audited live13896 checkpoint before its fourth real round,
        // not the later Defeat or an inferred/reconstructed third-form state.
        var thirdBattleNativePrefix = nativeHash == "160106c73c4f780aa554c7d327045cb445c77e81b826dc52c37d3db7682af686" &&
            rawNative is { Map: 24, Phase: PcPhase.Battle, RoomDoor: null, PendingFieldScript: null, Dialogue: null,
                Story.ThirdFrieza.Phase: PcThirdFriezaPhase.ThirdBattle, Battle: { Encounter: 85, Round: 4, EventCursor: 0, Events.Count: 8 } };
        //13964 is an actual living command boundary, not its controller's
        // unsupported no-Ki-card stop reinterpreted as a game defeat or win.
        var porungaNativePrefix = nativeHash == "3c15c506ce0e107e2c879bf1f1e35611fa26ede5c6a94a0916c0fdb497c30421" &&
            rawNative is { Map: 24, Phase: PcPhase.Battle, RoomDoor: null, PendingFieldScript: null, Dialogue: null,
                Story.ThirdFrieza.Phase: PcThirdFriezaPhase.ThirdBattle, Battle: { Encounter: 85, Round: 11, EventCursor: 5, Events.Count: 5 } };
        // Closest retained live14145 predecessor: its last physical scene is
        // still active. ServiceOne must finish it before items become legal.
        var finalRecoveryNativePrefix = nativeHash == "81dfcc67aea91dc6c29be2336657e2691cc465eff9460147264269c089ef37f0" &&
            rawNative is { Map: 24, Phase: PcPhase.Battle, Flying: false, RoomDoor: null, PendingFieldScript: null, Dialogue: null,
                Story.Stage: PcStoryStage.NamekFinalFrieza, Story.Scene: null,
                Story.FinalFrieza: { Phase: PcFinalFriezaPhase.Battle, Transformed: true, InitialPartyCount: 4, Rewarded: false, Ending: null },
                Battle: { Encounter: 86, Round: 15, EventCursor: 2, Events.Count: 3,
                    Presentation: { MotionClip: 74, SkillClip: null, Event: 2, Frame: 112, Frames: 239, PlayerIdentity: 59, EnemyIdentity: 56, EnemyAttacks: true } }, Party.Count: 4 } &&
            rawNative.Party[0] is { Id: 59, Curve: 0, Hp: 128, MaxHp: 800, BodyFlags: 192, Unavailable: false } &&
            rawNative.Party[1] is { Id: 66, Curve: 1, Hp: 0, BodyFlags: 128 } &&
            rawNative.Party[2] is { Id: 80, Curve: 7, Hp: 0, BodyFlags: 128 } &&
            rawNative.Party[3] is { Id: 61, Curve: 2, Hp: 0, BodyFlags: 128 };
        if (nativeOnly && !(thirdBattleNativePrefix || porungaNativePrefix || finalRecoveryNativePrefix))
            throw new InvalidDataException("Native-only continuation requires an exact audited living checkpoint hash and shape.");
        var inheritedReport = nativeCheckpoint is not null && Path.GetDirectoryName(nativeCheckpoint) is { } parent && parent.EndsWith(".checkpoints", StringComparison.Ordinal)
            && File.Exists(parent[..^12]) ? parent[..^12] : null;
        var inheritedReportHash = inheritedReport is null ? null : Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(inheritedReport))).ToLowerInvariant();
        report = Path.GetFullPath(report);
        if (report == inheritedReport) throw new InvalidDataException("A declared native retry requires its own report; the negative prefix stays unchanged.");
        var folder = report + ".checkpoints"; Directory.CreateDirectory(folder);
        var progressPath = Path.Combine(folder, "progress.json");
        var progress = File.Exists(progressPath) ? JsonSerializer.Deserialize<Progress>(File.ReadAllText(progressPath))! : new Progress {
            SourceSha256 = sourceHash, Content = content.Identity, NativeStartPath = nativeCheckpoint, NativeStartSha256 = nativeHash,
            InheritedReportPath = inheritedReport, InheritedReportSha256 = inheritedReportHash };
        if (progress.SourceSha256 != sourceHash || progress.Content != content.Identity || progress.NativeStartPath != nativeCheckpoint || progress.NativeStartSha256 != nativeHash ||
            progress.InheritedReportPath != inheritedReport || progress.InheritedReportSha256 != inheritedReportHash)
            throw new InvalidDataException("Connected route resume belongs to another source/content/native prefix; use a fresh report path.");
        var game = progress.Latest.Length != 0 ? PcSession.Restore(content, File.ReadAllText(progress.Latest)) : nativeBytes is not null
            ? PcSession.Restore(content, Encoding.UTF8.GetString(nativeBytes)) : PcSession.LoadSave(content, Encoding.UTF8.GetString(sourceBytes!));
        if (game.State.TestAssisted && !testFinalHealing || game.State.LegacyImport?.SourceSha256 != sourceHash)
            throw new InvalidDataException("Connected route requires unedited retained old-host provenance.");
        var resumed = progress.Latest.Length != 0;
        var replayNext = true;
        string Json(object? value) => JsonSerializer.Serialize(value);
        string Key() => Json(new { progress.Leg, game.State.Map, game.State.Phase, game.State.PendingFieldScript,
            game.State.Flying, Stage = game.State.Story?.Stage, Frieza = game.State.Story?.Frieza?.Phase,
            Combat = game.State.Story?.Frieza?.Combat?.Phase, Fusion = game.State.Story?.NamekFusion?.Phase,
            Guards = game.State.Story?.Guards?.Phase, Wave = game.State.Story?.Guards?.Wave,
            Chase = game.State.Story?.Chase?.Sequence, Third = game.State.Story?.ThirdFrieza?.Phase,
            Final = game.State.Story?.FinalFrieza?.Phase, Ending = game.ActiveEnding?.Phase,
            Dialogue = game.State.Dialogue?.Script, Battle = game.State.Battle?.Encounter, Round = game.State.Battle?.Round });
        object Status() => new { progress.Leg, game.State.Map, game.State.X, game.State.Y, game.State.Flying, game.State.Phase,
            Stage = game.State.Story?.Stage, Dialogue = game.State.Dialogue?.Script, Battle = game.State.Battle?.Encounter,
            Round = game.State.Battle?.Round, Ending = game.ActiveEnding?.Phase, Mask = game.ActiveEnding?.Mask,
            Party = game.State.Party.Select(p => new { p.Id, p.Curve, p.Hp, p.Ki, p.Level, p.Experience }),
            game.State.FieldEncounterCount, game.State.ChaseField, game.State.Region, game.State.EncounterRate, game.State.EncounterDelay,
            game.State.EncounterAvoidance, game.State.TrainingAllowance };
        void Report(bool passed, string? error = null, bool verifySource = false)
        {
            bool? unchanged = verifySource && !nativeOnly ? Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(legacy6473Path))).Equals(sourceHash, StringComparison.OrdinalIgnoreCase) : null;
            bool? nativeUnchanged = verifySource && nativeCheckpoint is not null ? Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(nativeCheckpoint))).Equals(nativeHash, StringComparison.OrdinalIgnoreCase) : null;
            bool? inheritedUnchanged = verifySource && inheritedReport is not null ? Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(inheritedReport))).Equals(inheritedReportHash, StringComparison.OrdinalIgnoreCase) : null;
            File.WriteAllText(report, Json(new { Passed = passed, Error = error, SourceSha256 = sourceHash, SourceUnchanged = unchanged,
                Provenance = testFinalHealing
                    ? "Connected native story continuation with explicitly logged final-Goku HP-test healing; inherited old-host ancestry, not an unassisted NewGame campaign."
                    : "Unedited native continuation of a retained old-host checkpoint; successful actions form a native suffix, not an uninterrupted native NewGame campaign.",
                SourceHashProvenance = nativeOnly ? "Hash-pinned native save's inherited LegacyImport.SourceSha256; desktop parent bytes not checked." : "Actual read-only desktop parent bytes.",
                NativeOnlyHashPinnedResume = nativeOnly, OriginalParentBytesChecked = !nativeOnly && verifySource,
                OriginalParentBytesUnavailable = nativeOnly,
                DeclaredNativeRetry = nativeCheckpoint is not null, NativePrefixPath = nativeCheckpoint, NativePrefixSha256 = nativeHash, NativePrefixUnchanged = nativeUnchanged,
                InheritedReportPath = inheritedReport, InheritedReportSha256 = inheritedReportHash, InheritedReportUnchanged = inheritedUnchanged,
                PriorNegativeOutcomeRewritten = false, FreshSuffixCountersExcludeInheritedPrefix = true,
                NativePrefixNormalizedFollowingRequest = followingNativePrefix, NativePrefixAuditedThirdBattle = thirdBattleNativePrefix, NativePrefixAuditedPorungaBoundary = porungaNativePrefix, NativePrefixAuditedFinalRecoveryTail = finalRecoveryNativePrefix,
                FollowingRequestNormalization = "Only neutral map24 following63 dispatches through public ContinuePendingStory before strict canonical checks; Restore applies the same named Introduction85 owner to a raw inherited63 prefix.",
                Controller = "Heal injured required Gohan before other recovery; after recovery use actual held Porunga Hand only when no Ki card remains and its unused EnemyHp wish against third-form HP above50, retaining its actual partial stock; in map24 third-form combat order Piccolo alone with slot4 on the best Ki card, converting the highest-Attack card with an actually held ChiChi only when no Ki card exists; use held Shenron below half required-Gohan, sole-Piccolo or final-Goku HP after queued presentations finish; existing map22 policy lets underpowered Gohan await while Piccolo fights; final Goku prioritizes actually affordable Ki cards; public battle-caption confirmations and60Hz battle clock/full native event presentation ticks; leg8 terrain patrol releases direction after each8 movement frames; no seed peeking or counter writes.",
                Resumed = resumed, Progress = progress, State = Status(), StatEdits = game.State.TestAssisted || progress.TestFinalHpHeals > 0, TestFinalHealing = testFinalHealing, FlagEdits = false, CounterEdits = false,
                SuppliedCards = false, TrainingCalls = 0, OriginalCpuExecuted = false, RomRead = false, GameWindowOpened = false,
                AudioDeviceOpened = false, PlayerFilesTouched = false, WholeCampaignAccepted = false }));
            if (unchanged == false || nativeUnchanged == false || inheritedUnchanged == false) throw new InvalidOperationException("A read-only source/native-prefix report changed.");
        }
        void Capture(string name, bool canonical = true)
        {
            var saved = game.Save();
            if (canonical && PcSession.Restore(content, saved).Save() != saved) throw new InvalidOperationException("Connected handoff is not canonical: " + name);
            var filename = $"{++progress.Checkpoints:D5}-{progress.Inputs:D6}-{name}.pcsave.json";
            var path = Path.Combine(folder, filename); File.WriteAllText(path, saved);
            progress.Latest = path; progress.LastKey = Key();
            File.WriteAllText(progressPath, Json(progress)); replayNext = true;
            Report(false, "Continuation in progress; latest checkpoint is resumable.");
        }
        bool ClockEligible(PcSession g) => !g.DendeRecoveryActive && !g.CardUtilityActive && g.State.Phase == PcPhase.Battle &&
            g.State.Battle?.ScouterScan is not { Phase: not PcScouterPhase.Broken } && g.State.Dialogue is not { WaitTicks: > 0 };
        void Step(string label, Action<PcSession> action, bool representative = false, bool inputFrame = true)
        {
            if (++progress.Inputs > 80000) throw new InvalidOperationException("Connected route reached its80000-input bound.");
            if (game.InKingKaiTraining || game.InGravityTraining || game.InPiccoloTraining || game.State.Story?.Stage == PcStoryStage.OptionalTraining)
                throw new InvalidOperationException("Connected late-Namek route refuses training-session control.");
            // Host advances its60Hz clock before an active input frame,
            // including event playback, but excludes Dende's separate owner.
            var clock = inputFrame && ClockEligible(game);
            if (clock && ++progress.BattleClockFrames > 1000000) throw new InvalidOperationException("Connected public battle-clock frame bound reached.");
            bool Apply(PcSession g)
            {
                if (clock) g.TickBattleClock(); action(g);
                // Host services this zero-duration request before returning
                // control. Restore already performs exactly this named dispatch.
                if (g.State is { Map: 24, Phase: PcPhase.Field, RoomDoor: null, Story: null, Battle: null, Dialogue: null,
                    PendingFieldScript: 63, ChaseField.FollowingRequested: true })
                {
                    if (!g.ContinuePendingStory()) throw new InvalidOperationException("Qualified following63 public dispatch refused.");
                    return true;
                }
                return false;
            }
            var replay = representative || replayNext || progress.Inputs % 257 == 0;
            replayNext = false;
            if (replay)
            {
                var before = game.Save();
                var copy = PcSession.Restore(content, before);
                if (copy.Save() != before) throw new InvalidOperationException("Connected predecessor is not canonical.");
                var dispatched = Apply(game); var copyDispatched = Apply(copy);
                if (dispatched != copyDispatched) throw new InvalidOperationException("Following63 saved dispatch differs.");
                if (dispatched) progress.FollowingRequestDispatches++;
                if (copy.Save() != game.Save()) throw new InvalidOperationException("Connected saved one-step future differs: " + label);
                if (PcSession.Restore(content, game.Save()).Save() != game.Save()) throw new InvalidOperationException("Connected successor is not canonical: " + label);
                progress.Futures++;
            }
            else if (Apply(game)) progress.FollowingRequestDispatches++;
            if (game.State.TestAssisted && !testFinalHealing) throw new InvalidOperationException("Connected suffix acquired assistance metadata.");
            var key = Key();
            if (key != progress.LastKey)
            {
                progress.Handoffs.Add(label + " " + key); Console.WriteLine("Connected Namek: " + label + " " + key);
                Capture("handoff");
            }
            else if (progress.Inputs % 250 == 0) Capture("continuation");
        }
        void SetLeg(int leg)
        { progress.Leg = leg; Capture("leg-" + leg); }
        void Move(int dx, int dy, bool fast = false)
        {
            if (++progress.Moves > 20000) throw new InvalidOperationException("Connected route reached its20000-movement bound.");
            var before = (game.State.Map, game.State.X, game.State.Y);
            Step("move", g => g.Move(dx, dy, fast));
            if (before == (game.State.Map, game.State.X, game.State.Y) && game.State.Story is null && game.State.Battle is null && game.State.PendingFieldScript is null)
                throw new InvalidOperationException($"Connected movement blocked at{before} toward{dx},{dy}.");
            if (progress.Leg == 8 && ++progress.PatrolMovementFrames % 8 == 0 && game.State.Phase == PcPhase.Field &&
                game.State.Story is null && game.State.Dialogue is null && game.State.PendingFieldScript is null)
            {
                // A fixed released-input frame is normal Host Move(0,0), not
                // a counter/clock edit or a search for a favorable random seed.
                // Continuous two-pixel reversal otherwise aliases the low-rate
                // map's64-frame refresh against its120-frame encounter cadence.
                Step("field-direction-release", g => g.Move(0, 0), inputFrame: false); progress.FieldReleaseFrames++;
            }
        }
        void Sample(string name)
        {
            var saved = game.Save();
            var pixels = game.State.Battle is not null ? PcBattleRenderer.Render(game) : game.State.Story?.Scene is not null ? PcEarlyStoryRenderer.Render(game) : PcFieldRenderer.Render(game);
            if (saved != game.Save() || (pixels.Length != 256 * 128 * 4 && pixels.Length != 256 * 224 * 4 && pixels.Length != 256 * 239 * 4))
                throw new InvalidOperationException("Representative rendering mutated gameplay or returned an invalid surface.");
            File.WriteAllBytes(Path.Combine(folder, name + ".rgba"), pixels); progress.RenderContexts++;
        }
        int ThirdBattlePiccolo() => game.State.Map == 24 && game.State.Battle is { Encounter: 85 } &&
            game.State.Story?.ThirdFrieza is { Phase: PcThirdFriezaPhase.ThirdBattle }
                ? game.PlanningPlayers.FirstOrDefault(i => (game.State.Party[i].RosterIdentity ?? game.State.Party[i].Curve) == 2, -1) : -1;
        bool HeldPorunga()
        {
            if (ThirdBattlePiccolo() < 0 || !game.CanOpenBattleItems) return false;
            bool Wish(PcPorungaWish wish)
            {
                var slot = Enumerable.Range(0, game.State.Inventory.Count).FirstOrDefault(i => game.CanUsePorungaWish(i, wish), -1);
                if (slot < 0) return false;
                var stock = game.State.Inventory.Count;
                // One public wish/input. The existing card owns its charge,
                // used-type mask and eventual single physical-card removal.
                Step("held-Porunga-" + wish, g => g.UsePorunga(slot, wish), true);
                if (game.State.Inventory.Count < stock) progress.ItemsUsed++;
                if (wish == PcPorungaWish.Hand) progress.PorungaHandWishes++;
                else progress.PorungaEnemyHpWishes++;
                progress.PorungaChargeSpent += 50;
                Capture("held-Porunga-" + wish);
                return true;
            }
            if (!game.State.Hand.Any(c => c.Style == 5) && Wish(PcPorungaWish.Hand)) return true;
            // This write is not a scripted victory. A real subsequent contact
            // must still pass the source threshold and required-survivor rule.
            return game.State.Battle!.Enemies.Any(e => e.Hp > 50) && Wish(PcPorungaWish.EnemyHp);
        }
        bool Support()
        {
            if (game.DendeRecoveryActive) { Step("Dende-tick", g => g.TickDendeRecovery()); return true; }
            if (!game.CanOpenBattleItems) return false;
            var thirdFormGohanRequired = game.State.Map == 24 && game.State.Battle is { Encounter: 85 } &&
                game.State.Story?.ThirdFrieza is { Phase: PcThirdFriezaPhase.ThirdBattle };
            var requiredGohan = (game.State.Map == 22 && game.State.Story?.Frieza is not null || thirdFormGohanRequired)
                ? game.PlanningPlayers.FirstOrDefault(i => (game.State.Party[i].RosterIdentity ?? game.State.Party[i].Curve) == 1, -1) : -1;
            var endangered = game.PlanningPlayers.OrderBy(i => i == requiredGohan ? 0 : (game.State.Party[i].RosterIdentity ?? game.State.Party[i].Curve) is 0 or 1 ? 1 : 2)
                .ThenBy(i => (double)game.State.Party[i].Hp / Math.Max(1, game.State.Party[i].MaxHp)).ToArray();
            foreach (var caster in game.DendeRecoveryCasters)
            {
                var targets = game.DendeRecoveryTargets(caster);
                var target = requiredGohan >= 0 && targets.Contains(requiredGohan) && game.State.Party[requiredGohan].Hp < game.State.Party[requiredGohan].MaxHp
                    ? requiredGohan : endangered.FirstOrDefault(i => targets.Contains(i) && (game.State.Party[i].Hp < game.State.Party[i].MaxHp * 4 / 5 || game.State.Party[i].Ki < game.State.Party[i].MaxKi / 3), -1);
                if (target < 0) continue;
                Step("Dende-heal", g => g.BeginDendeRecovery(caster, target), true); progress.DendeHeals++; return true;
            }
            // ServiceOne reaches Support only after actual queued scenes/events
            // drain. CanUseShenron also enforces that ordinary command boundary.
            // Finite stock is consumed by the same public item API as the Host.
            var solePiccolo = ThirdBattlePiccolo();
            var finalFriezaBattle = game.State.Map == 24 && game.State.Battle is { Encounter: 86 } && game.State.Story?.FinalFrieza is { Phase: PcFinalFriezaPhase.Battle };
            var requiredFinalGoku = finalFriezaBattle ? game.PlanningPlayers.FirstOrDefault(i => (game.State.Party[i].RosterIdentity ?? game.State.Party[i].Curve) == 0, -1) : -1;
            if (testFinalHealing && requiredFinalGoku >= 0 && game.CanOpenCharacterTools &&
                game.State.Party[requiredFinalGoku].Hp < game.State.Party[requiredFinalGoku].MaxHp * 3 / 4)
            {
                // Explicitly assisted handoff coverage: the same public HP-only
                // character tool exposed to the player. Keep Ki, XP, power,
                // enemy records, story flags, stock and real combat outcomes.
                Step("character-test-final-Goku-HP", g => {
                    var hero = g.State.Party[requiredFinalGoku];
                    g.EditCharactersForTesting([new(requiredFinalGoku, hero.MaxHp, hero.Ki, hero.Experience)]);
                }, true);
                progress.TestFinalHpHeals++; Capture("assisted-final-Goku-HP"); return true;
            }
            bool BelowHalf(int player) => player >= 0 && game.State.Party[player].Hp * 2 < game.State.Party[player].MaxHp;
            if ((thirdFormGohanRequired && (BelowHalf(requiredGohan) || BelowHalf(solePiccolo))) || (finalFriezaBattle && BelowHalf(requiredFinalGoku)))
            {
                var shenron = Enumerable.Range(0, game.State.Inventory.Count).FirstOrDefault(game.CanUseShenron, -1);
                if (shenron >= 0)
                {
                    Step(finalFriezaBattle ? "held-Shenron-required-final-Goku" : "held-Shenron-required-hero-or-Piccolo", g => g.UseBattleItem(shenron, -1), true);
                    progress.ItemsUsed++; progress.ShenronHeals++;
                    if (finalFriezaBattle) Capture("held-Shenron-final-Goku-recovery");
                    return true;
                }
            }
            foreach (var target in endangered)
            {
                var p = game.State.Party[target];
                for (var slot = 0; slot < game.State.Inventory.Count; slot++)
                {
                    var id = game.State.Inventory[slot].Id;
                    var needed = id is 0 or 1 or 2 or 8 && p.Hp < (target == requiredGohan ? p.MaxHp : p.MaxHp / 2) || id is 3 or 4 && p.Ki < p.MaxKi / 5 ||
                        id is 5 or 6 && (p.RosterIdentity ?? p.Curve) == 0 && p.Id == 59;
                    if (!needed || !game.BattleItemTargets(slot).Contains(target)) continue;
                    var selected = slot; Step("held-item-" + id, g => g.UseBattleItem(selected, target), true); progress.ItemsUsed++; return true;
                }
            }
            return HeldPorunga();
        }
        void Round()
        {
            var b = game.State.Battle!;
            var id = b.Encounter.ToString(); progress.RoundCounts[id] = progress.RoundCounts.GetValueOrDefault(id) + 1;
            if (++progress.BattleRounds > 200 || progress.RoundCounts[id] > 120) throw new InvalidOperationException("Connected route reached its bounded real combat budget.");
            var beamPiccolo = ThirdBattlePiccolo();
            if (game.State.Map == 24 && b.Encounter == 85 && game.State.Story?.ThirdFrieza is { Phase: PcThirdFriezaPhase.ThirdBattle } && beamPiccolo < 0)
                throw new InvalidOperationException("Bounded Piccolo-only policy has no living orderable Piccolo; required Gohan remains unassigned.");
            if (beamPiccolo >= 0)
            {
                // This owner accepts an ordinary subset of orders. Only Piccolo
                // receives a negative control marker, shielding unassigned Gohan
                // without changing his required-survivor rule or physical row.
                var card = Enumerable.Range(0, game.State.Hand.Count).Where(c => game.State.Hand[c].Style == 5)
                    .OrderByDescending(c => game.State.Hand[c].Attack).ThenByDescending(c => game.State.Hand[c].Defense).FirstOrDefault(-1);
                if (game.State.Party[beamPiccolo].Ki < game.SkillCost(beamPiccolo, 0, 4))
                    throw new InvalidOperationException("Bounded Piccolo beam policy exhausted actual affordable Ki; no synthetic refill.");
                if (card < 0)
                {
                    card = Enumerable.Range(0, game.State.Hand.Count).OrderByDescending(c => game.State.Hand[c].Attack)
                        .ThenByDescending(c => game.State.Hand[c].Defense).First();
                    var chiChi = Enumerable.Range(0, game.State.Inventory.Count).FirstOrDefault(slot =>
                        game.State.Inventory[slot].Id == 12 && game.BattleItemTargets(slot).Contains(card), -1);
                    if (chiChi < 0) throw new InvalidOperationException("Bounded Piccolo beam policy exhausted actual Ki cards/held ChiChi; no generated replacement.");
                    var beforeHand = game.State.Hand.ToArray(); var beforeStock = game.State.Inventory.Count;
                    Step("held-ChiChi-Piccolo-Ki", g => g.UseBattleItem(chiChi, card), true);
                    if (game.State.Inventory.Count != beforeStock - 1 || !game.State.Hand.SequenceEqual(beforeHand.Select((c, i) => i == card ? c with { Style = 5 } : c)))
                        throw new InvalidOperationException("Public ChiChi must consume one held card and preserve every hand field except the selected Ki symbol.");
                    progress.ItemsUsed++; progress.ChiChiKiCards++;
                }
                if (!game.AvailableSkills(beamPiccolo, card).Contains(4) || !game.BattleOrderTargets(beamPiccolo, card, 4).Contains(0))
                    throw new InvalidOperationException("Bounded Piccolo beam policy has no actual public slot4/target0 command.");
                Step("round-" + id + "-Piccolo-beam", g => g.CommitRound([new(beamPiccolo, card, 4, 0)]), true);
                progress.PiccoloOnlyBeamRounds++; progress.RequiredGohanWaitRounds++; return;
            }
            var scriptedSurvival = game.State.Story?.Frieza is { Phase: PcFirstFriezaPhase.Battle } ||
                game.State.Story?.Chase is not null || game.State.Story?.Guards?.Phase == PcNamekGuardPhase.Runner ||
                game.State.Story?.ThirdFrieza?.Phase == PcThirdFriezaPhase.SurrogateBattle;
            var candidates = game.PlanningPlayers.OrderByDescending(i => game.State.Party[i].Bp).Take(5).ToList();
            if (scriptedSurvival)
            {
                var safe = candidates.FirstOrDefault(i => (game.State.Party[i].RosterIdentity ?? game.State.Party[i].Curve) == (game.State.Story?.Frieza?.Phase == PcFirstFriezaPhase.Battle ? 1 : 2), -1);
                candidates = [safe >= 0 ? safe : candidates.First()];
            }
            if (candidates.Count == 0) throw new InvalidOperationException("No living native fighter can receive a real order.");
            var gohan = candidates.FirstOrDefault(i => (game.State.Party[i].RosterIdentity ?? game.State.Party[i].Curve) == 1, -1);
            var piccolo = candidates.FirstOrDefault(i => (game.State.Party[i].RosterIdentity ?? game.State.Party[i].Curve) == 2, -1);
            // Public orders may omit a ready fighter. Enemy target selection
            // and grouped contacts use the actual negative-control recipients;
            // do not expose underpowered required Gohan when Piccolo can fight.
            var awaitGohan = !scriptedSurvival && game.State.Map == 22 && game.State.Story?.Frieza is not null &&
                gohan >= 0 && piccolo >= 0 && game.State.Party[piccolo].Bp > game.State.Party[gohan].Bp * 2;
            if (awaitGohan) { candidates.Remove(gohan); progress.RequiredGohanWaitRounds++; }
            var cards = Enumerable.Range(0, game.State.Hand.Count).ToList(); var orders = new List<PcOrder>();
            var important = candidates.FirstOrDefault(i => (game.State.Party[i].RosterIdentity ?? game.State.Party[i].Curve) == 0,
                candidates.FirstOrDefault(i => (game.State.Party[i].RosterIdentity ?? game.State.Party[i].Curve) == 1, candidates[0]));
            candidates = candidates.OrderBy(i => i == important ? 0 : 1).ThenByDescending(i => game.State.Party[i].Bp).ToList();
            foreach (var player in candidates)
            {
                var finalGoku = game.State.Story?.FinalFrieza is { Phase: PcFinalFriezaPhase.Battle } &&
                    (game.State.Party[player].RosterIdentity ?? game.State.Party[player].Curve) == 0;
                // Prefer an actually affordable Ki card for Goku in the final
                // fight. The earlier defense-first controller repeatedly chose
                // physical attacks while retaining usable Ki and beam cards.
                var card = finalGoku
                    ? cards.OrderByDescending(c => game.State.Hand[c].Style == 5 && game.AvailableSkills(player, c).Any(s => s > 0))
                        .ThenByDescending(c => game.State.Hand[c].Attack).ThenByDescending(c => game.State.Hand[c].Defense).First()
                    : awaitGohan && player == piccolo
                    ? cards.OrderByDescending(c => game.State.Hand[c].Style == 5 && game.AvailableSkills(player, c).Any(s => s > 0))
                        .ThenByDescending(c => game.State.Hand[c].Attack).ThenByDescending(c => game.State.Hand[c].Defense).First()
                    : cards.OrderByDescending(c => player == important ? game.State.Hand[c].Defense : game.State.Hand[c].Attack).ThenByDescending(c => game.State.Hand[c].Attack).First();
                cards.Remove(card); var fighter = game.State.Party[player];
                // Avoid sacrifice, Body Change and charge commands in this one
                // branch. Ordinary damage skills and forced continuations remain public.
                var allowed = new HashSet<int> { 2, 3, 5, 6, 8, 9, 10, 14, 17, 18, 19, 20, 21, 22, 23, 24, 25, 28, 29, 32, 38, 39, 40, 41, 43, 48, 50, 52, 55, 63 };
                var skill = scriptedSurvival ? 0 : game.AvailableSkills(player, card).Where(s => s > 0 && allowed.Contains(content.Data.ResolveAction(fighter.Id, s, game.State.Hand[card].Attack).ActionId))
                    .OrderByDescending(s => content.Data.ResolveAction(fighter.Id, s, game.State.Hand[card].Attack).Scale).FirstOrDefault();
                if (!game.AvailableSkills(player, card).Contains(skill)) throw new InvalidOperationException("Planner found no public affordable command.");
                var targets = game.BattleOrderTargets(player, card, skill);
                var target = targets.Contains(PcSession.AllBattleTargets) ? PcSession.AllBattleTargets : targets.OrderBy(i => b.Enemies[i].Hp).First();
                orders.Add(new(player, card, skill, target));
            }
            Step("round-" + id, g => g.CommitRound(orders), true);
        }
        bool ServiceOne()
        {
            if (game.State.Phase == PcPhase.Defeat) throw new InvalidOperationException("Actual native party defeat retained; no synthetic recovery or outcome replacement.");
            if (game.DendeRecoveryActive) return Support();
            if (game.State.Dialogue is { } d)
            {
                if (d.UnportedEvent is not null) throw new InvalidOperationException("Unowned dialogue: " + d.UnportedEvent);
                if (d.Shop is not null) throw new InvalidOperationException("Unexpected shop; this connected route spends no training/shop budget.");
                if (d.WaitTicks > 0) Step("dialogue-wait", g => g.TickDialogue());
                else if (d.PendingGift is not null)
                {
                    var slot = game.State.Inventory.FindIndex(PcSession.CanDiscard); if (slot < 0) throw new InvalidOperationException("Full gift inventory has no legal discard.");
                    Step("gift-replace", g => g.ReplaceForGift(slot), true);
                }
                else if (d.Choice is not null)
                {
                    if (d.Choice != 31) throw new InvalidOperationException("Unexpected route dialogue choice: " + d.Choice);
                    Step("keep-Dende", g => g.ChooseDialogue(1), true);
                }
                else Step("dialogue-" + d.Script, g => g.AdvanceDialogue());
                return true;
            }
            if (game.State.Battle is { } b)
            {
                if (game.BattlePresentationActive)
                {
                    if (game.NativeSelectionGate is { Kind: DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Page or DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Confirmation })
                        Step("native-battle-caption-confirm", g => g.ConfirmNativeSelection(), true);
                    else if (game.SuperSaiyanNeedsConfirmation) Step("Super-Saiyan-confirm", g => g.ConfirmSuperSaiyanCaption(), true);
                    else
                    {
                        var p = b.Presentation!; var frames = Math.Min(16, p.Frames - p.Frame);
                        if (game.ActiveSuperSaiyan is { } movie && p.ConfirmedGates < movie.Gates.Length)
                            frames = Math.Min(frames, movie.Gates[p.ConfirmedGates].Frame - p.Frame);
                        if (frames <= 0 || (progress.PresentationFrames += frames) > 1000000)
                            throw new InvalidOperationException("Connected native presentation frame bound reached.");
                        if (ClockEligible(game) && (progress.BattleClockFrames += frames) > 1000000)
                            throw new InvalidOperationException("Connected public battle-clock frame bound reached.");
                        // Batch only adjacent actual60Hz frames. Each frame
                        // keeps Host order: clock first, then native scene tick.
                        Step("battle-scene-frames", g => {
                            for (var i = 0; i < frames; i++) { if (ClockEligible(g)) g.TickBattleClock(); g.TickBattlePresentation(); }
                        }, inputFrame: false);
                    }
                    return true;
                }
                if (b.EventCursor < b.Events.Count)
                {
                    if (b.RewardReceipt is null && content.Data.BattleArtwork is not null)
                        Step("battle-event-scene", g => g.BeginBattlePresentation(), true);
                    else Step(b.RewardReceipt is null ? "battle-event" : "drop-receipt", g => g.AdvanceEvent());
                    return true;
                }
                if (game.State.Phase == PcPhase.Victory) { Step("victory-" + b.Encounter, g => g.CompleteVictory(), true); return true; }
                if (Support()) return true;
                // Ordinary requests count when they occur; a real successful
                // Run is sufficient, without suppressing/arming the next request.
                if (game.State.Story is null && game.CanAttemptRun && !b.RunFailureLatched)
                { Step("ordinary-run", g => g.TryRun(), true); progress.RunAttempts++; return true; }
                Round(); return true;
            }
            if (game.NamekStoryConfirmation) { Step("story-confirm", g => g.ContinueNamekStoryPage()); return true; }
            if (game.StoryNeedsTicks)
            {
                if (++progress.StoryTicks > 50000) throw new InvalidOperationException("Connected route reached its50000-story-tick bound.");
                Step("story-tick", g => g.TickStory()); return true;
            }
            if (game.State.PendingFieldScript is not null)
            { Step("pending-story", g => { if (!g.ContinuePendingStory()) throw new InvalidOperationException("Unowned pending field request."); }, true); return true; }
            if (game.State.Story is not null) throw new InvalidOperationException("Unowned connected story boundary: " + Key());
            return false;
        }
        bool FlightLegal(int x, int y, int dx, int dy, int distance)
        {
            var map = content.Data.Map(game.State.Map);
            bool Probe(int px, int py) => map.TerrainAt(px, py) is not(2 or 0x10);
            for (var n = 1; n <= distance; n++)
            {
                var xx = x + dx * n; var yy = y + dy * n;
                if (xx < 16 || yy < 16 || xx > map.Width - 16 || yy > map.Height - 16 ||
                    (dx != 0 ? !Probe(xx + dx * 8, yy) : !Probe(xx + 4, yy + dy * 4) || !Probe(xx - 4, yy + dy * 4))) return false;
            }
            return true;
        }
        void FlyTo(int mapId, int x, int y)
        {
            if (game.State.Map != mapId) throw new InvalidOperationException("Unexpected route map: " + Key());
            if (!game.State.Flying) Step("takeoff", g => { if (!g.ToggleFlight()) throw new InvalidOperationException("Native takeoff refused."); });
            var start = (X: game.State.X, Y: game.State.Y);
            var goal = (X: x - ((x - start.X) % 4 + 4) % 4, Y: y - ((y - start.Y) % 4 + 4) % 4);
            var queue = new PriorityQueue<(int X, int Y), int>(); queue.Enqueue(start, 0);
            var costs = new Dictionary<(int X, int Y), int> { [start] = 0 };
            var previous = new Dictionary<(int X, int Y), ((int X, int Y) Parent, int Dx, int Dy)>();
            while (queue.TryDequeue(out var at, out _))
            {
                if (at == goal) break;
                if (costs.Count > 400000) throw new InvalidOperationException("Read-only flight planner exceeded bounded terrain search.");
                foreach (var (dx, dy) in new[] { (0, -1), (-1, 0), (1, 0), (0, 1) })
                {
                    var next = (X: at.X + dx * 4, Y: at.Y + dy * 4); var cost = costs[at] + 1;
                    if (!FlightLegal(at.X, at.Y, dx, dy, 4) || costs.TryGetValue(next, out var old) && old <= cost) continue;
                    costs[next] = cost; previous[next] = (at, dx, dy); queue.Enqueue(next, cost + (Math.Abs(next.X - goal.X) + Math.Abs(next.Y - goal.Y)) / 4);
                }
            }
            if (!costs.ContainsKey(goal)) throw new InvalidOperationException($"No native terrain flight path to{mapId}:{x},{y}.");
            var path = new List<(int Dx, int Dy)>();
            for (var at = goal; at != start;) { var edge = previous[at]; path.Add((edge.Dx, edge.Dy)); at = edge.Parent; }
            path.Reverse();
            foreach (var (dx, dy) in path)
            { Move(dx, dy, true); if (game.State.Battle is not null || game.State.Story is not null || game.State.PendingFieldScript is not null) return; }
            while (game.State.X != x || game.State.Y != y)
            {
                var dx = Math.Sign(x - game.State.X); var dy = dx == 0 ? Math.Sign(y - game.State.Y) : 0;
                Move(dx, dy); if (game.State.Battle is not null || game.State.Story is not null || game.State.PendingFieldScript is not null) return;
            }
        }
        void Land()
        { if (game.State.Flying) Step("landing", g => { if (!g.ToggleFlight()) throw new InvalidOperationException("Native landing refused at" + Key()); }); }
        void Contact(int map, int x, int y, bool talk)
        {
            if (game.State.Flying || Math.Abs(game.State.X - x) > 4 || Math.Abs(game.State.Y - y) > 4) FlyTo(map, x, y);
            if (game.State.Story is not null || game.State.Battle is not null || game.State.PendingFieldScript is not null) return;
            Land();
            if (talk)
            {
                // Facing an NPC may be a legal blocked move: the ordinary
                // Talk input, rather than movement through its body, owns contact.
                if (++progress.Moves > 20000) throw new InvalidOperationException("Connected movement bound reached.");
                Step("face-NPC", g => g.Move(0, -1));
                if (game.State.Story is null && game.State.PendingFieldScript is null) Step("talk", g => g.Talk(), true);
            }
            else for (var n = 0; n < 24 && game.State.Story is null && game.State.Battle is null && game.State.PendingFieldScript is null; n++) Move(0, -1);
        }
        try
        {
            if (!resumed)
            {
                if (nativeCheckpoint is null)
                {
                    if (game.State is not { Map: 22, X: 890, Y: 562, Flying: true, Story: null, Battle: null, FirstFriezaField: null })
                        throw new InvalidOperationException("Qualified6473 import did not retain its actual neutral map22 origin.");
                    Capture("imported-origin");
                }
                else
                {
                    var liveGohan = game.State.Party.Any(p => (p.RosterIdentity ?? p.Curve) == 1 && p.Hp > 0 && p.BattlePresent);
                    var combatPrefix = game.State.Map == 22 && game.State.Phase == PcPhase.Battle && game.State.Battle is { Encounter: 83 or 84 } &&
                        game.State.Story?.Frieza?.Combat is { Phase: PcFriezaCombatPhase.FirstBattle or PcFriezaCombatPhase.SecondBattle };
                    var postGuardPrefix = game.State.Map == 24 && game.State.Phase == PcPhase.Field && game.State.Story is null && game.State.Battle is null &&
                        game.State.Dialogue is null && game.State.PendingFieldScript is null && game.State.NamekField is { GuardsComplete: true } &&
                        game.State.ChaseField is { FollowingRequested: false } && game.QuestFlag(0) && !game.QuestFlag(8) && game.State.FirstFriezaField is null && game.State.LateFriezaField is null;
                    var followingPrefix = followingNativePrefix && game.State.Map == 24 && game.State.Phase == PcPhase.Field &&
                        game.State.PendingFieldScript is null && game.State.Story?.ThirdFrieza is { Phase: PcThirdFriezaPhase.Introduction, SuspendedBattle.Encounter: 85 } &&
                        game.State.Dialogue is { Script: 280 } && game.State.ChaseField is { FollowingRequested: false };
                    var thirdBattlePrefix = (thirdBattleNativePrefix || porungaNativePrefix) && game.State.Map == 24 && game.State.Phase == PcPhase.Battle &&
                        game.State.Story?.ThirdFrieza is { Phase: PcThirdFriezaPhase.ThirdBattle } && game.State.Battle is { Encounter: 85 } prefixBattle && prefixBattle.Round == (porungaNativePrefix ? 11 : 4);
                    var finalRecoveryPrefix = finalRecoveryNativePrefix && game.State.Map == 24 && game.State.Phase == PcPhase.Battle &&
                        game.State.Story?.FinalFrieza is { Phase: PcFinalFriezaPhase.Battle, Transformed: true } && game.State.Battle is { Encounter: 86, Round: 15 } &&
                        game.State.Party[0] is { Id: 59, Curve: 0, Hp: >0, BodyFlags: 192 };
                    if (!(liveGohan && (combatPrefix || postGuardPrefix || followingPrefix || thirdBattlePrefix)) && !finalRecoveryPrefix)
                        throw new InvalidDataException("Declared continuation requires audited live first/two-form combat, post-guard field, literal following63 request or either hash-pinned live13896/13964 third-form boundary, or the exact living14145 final presentation tail; never Defeat or an inferred chapter.");
                    progress.Leg = finalRecoveryPrefix ? 11 : followingPrefix || thirdBattlePrefix ? 9 : postGuardPrefix ? 8 : 3;
                    Capture(finalRecoveryPrefix ? "audited-live14145-final-recovery-presentation-tail" : followingPrefix ? "following63-dispatched-Introduction85" : thirdBattlePrefix ? porungaNativePrefix ? "audited-live13964-held-Porunga-boundary" : "audited-live13896-ThirdBattle85" : "audited-native-prefix");
                }
            }
            while (true)
            {
                if (game.State.Phase == PcPhase.Defeat) throw new InvalidOperationException("Actual native Defeat retained; no forced ending.");
                if (game.ActiveEnding is { Phase: PcEndingPhase.EndCard } && !game.StoryNeedsTicks)
                { Sample(game.ActiveEnding.Second is null ? "first-END" : "second-END"); Capture("terminal-END"); Report(true, verifySource: true); return new { Passed = true, Report = report, Checkpoints = folder, Progress = progress }; }
                switch (progress.Leg)
                {
                    case 0:
                        if (game.State.FirstFriezaField is not null) { SetLeg(1); break; }
                        if (ServiceOne()) break;
                        // Exact already-qualified adjacent6473 approach.
                        if (game.State.Flying && game.State.X == 890 && game.State.Y == 562) Move(1, 0);
                        Land(); Contact(22, 892, 562, false); break;
                    case 1:
                        if (game.State.FirstFriezaField is { Arrived: true } && game.State.Story is null) { Capture("Piccolo-arrival-field"); SetLeg(2); break; }
                        if (!ServiceOne()) throw new InvalidOperationException("First contact did not reach its real Piccolo arrival."); break;
                    case 2:
                        if (game.State.Story?.Frieza is not null || game.State.FirstFriezaField is { Fused: true }) { SetLeg(3); break; }
                        if (!ServiceOne()) Contact(22, 628, 1136, true); break;
                    case 3:
                        if (game.State.Map == 24 && game.State.Story is null) { Capture("map24-entry-field"); SetLeg(4); break; }
                        if (!ServiceOne()) throw new InvalidOperationException("Nail/fusion/forms did not reach native map24 return."); break;
                    case 4:
                        if (game.State.Story?.NamekFusion is not null) { SetLeg(5); break; }
                        if (!ServiceOne()) Contact(24, 1656, 1168, true); break;
                    case 5:
                        if (game.State.Story is null && game.State.Dialogue is null) { Capture("Namekian-fusion-field"); SetLeg(6); break; }
                        if (!ServiceOne()) throw new InvalidOperationException("Namekian conversation lost its native owner."); break;
                    case 6:
                        if (game.State.Story?.Guards is not null) { SetLeg(7); break; }
                        if (!ServiceOne()) Contact(24, 1632, 1424, false); break;
                    case 7:
                        if (game.State.NamekField is { GuardsComplete: true } && game.State.Story is null) { Capture("guards-complete-field"); SetLeg(8); break; }
                        if (!ServiceOne()) throw new InvalidOperationException("Guard sequence lost its native owner."); break;
                    case 8:
                        if (game.State.Story?.ThirdFrieza is not null || game.State.LateFriezaField is not null) { SetLeg(9); break; }
                        if (ServiceOne()) break;
                        if (!game.State.Flying) Step("chase-takeoff", g => { if (!g.ToggleFlight()) throw new InvalidOperationException("Chase field takeoff refused."); });
                        // Real travel in map24's full-map region1. The fixed
                        // release cadence in Move models ordinary direction
                        // changes; neither delay/rate/history is read to time it.
                        var waypoint = progress.PatrolWaypoint % 2 == 0 ? (X: 2176, Y: 2720) : (X: 1632, Y: 1424);
                        FlyTo(24, waypoint.X, waypoint.Y);
                        if (game.State.Story is null && game.State.Battle is null && game.State.PendingFieldScript is null &&
                            game.State.X == waypoint.X && game.State.Y == waypoint.Y) progress.PatrolWaypoint++;
                        break;
                    case 9:
                        if (game.State.LateFriezaField is not null && game.State.Story is null) { Capture("Goku-arrival-field"); SetLeg(10); break; }
                        if (!ServiceOne()) throw new InvalidOperationException("Third Frieza/Goku arrival lost its connected owner."); break;
                    case 10:
                        if (game.State.Story?.FinalFrieza is not null) { Sample("final-introduction"); SetLeg(11); break; }
                        if (!ServiceOne()) Contact(24, 2176, 2720, false); break;
                    case 11:
                        if (!ServiceOne()) throw new InvalidOperationException("Final battle/ending lost its real native continuation."); break;
                    default: throw new InvalidDataException("Invalid connected route leg.");
                }
            }
        }
        catch (Exception error)
        {
            // Keep the exact negative outcome, including genuine Defeat. The
            // next run with the same report resumes this state, never a cheated retry.
            Capture("failure", canonical: false); Report(false, error.ToString(), verifySource: true); throw;
        }
    }
}
