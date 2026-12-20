using System.Reflection;
using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;

internal static class PcNativeSelectedSkillRequestChecks
{
    internal static object Run()
    {
        var checks = 0;
        var refusals = 0;
        void Check(bool value, string reason)
        {
            checks++;
            if (!value) throw new InvalidDataException(reason);
        }
        void Reject(PcNativeSelectedSkillRequest request, string reason)
        {
            var refused = false;
            try { _ = request.Input(2, 238); }
            catch (Exception error) when (error is ArgumentException or InvalidDataException) { refused = true; }
            Check(refused, reason);
            refusals++;
        }
        BattleRecordSnapshot Record(byte identity, byte action) => BattleRecordSnapshot.FromRecord(new BattleRecord
        {
            CardId = identity, SlotFlags = 0xC0, Level = 33, CurrentHp = 730, MaxHp = 800,
            CurrentKi = 185, MaxKi = 189, BaseBattlePower = 4999999, Control = 0x80,
            ActionId = action, FavoriteCardStyle = 3, OriginalStatusGate = 8
        });
        var player = Record(59, 0);
        player.Statuses["captured"] = 4;
        player.Flags.Add("immutable-capture");
        var enemy = Record(56, 49);
        var request = new PcNativeSelectedSkillRequest([new(0, -1, player)], [new(0, 2, enemy)],
            0, 0, true, 49, 0x50, new(2, 4, 932, 255, 0, 47, 0, 0xC0, 3, 7),
            new(24, 1, 86, 0, 0, false, 22746, 750, false));
        var initialJson = JsonSerializer.Serialize(request);
        var saveOptions = (JsonSerializerOptions)(typeof(PcSession).GetField("SaveOptions", BindingFlags.Static | BindingFlags.NonPublic)
            ?? throw new MissingFieldException("Missing gameplay save serializer.")).GetValue(null)!;
        Check(JsonSerializer.Serialize(new PcSave(), saveOptions).Length > 0,
            "Normal save metadata configuration fails even before a native event is captured.");
        var saveJson = JsonSerializer.Serialize(request, saveOptions);
        var savedRequest = JsonSerializer.Deserialize<PcNativeSelectedSkillRequest>(saveJson, saveOptions)!;
        Check(savedRequest.Identity() == request.Identity(),
            "The normal gameplay save serializer cannot preserve captured record collections.");
        Check(!initialJson.Contains("BountyCourse"), "An ordinary request retains its original environment JSON.");
        var course = request with { Environment = request.Environment with { BountyCourse = true } };
        var savedCourse = JsonSerializer.Deserialize<PcNativeSelectedSkillRequest>(JsonSerializer.Serialize(course))!;
        Check(savedCourse.Environment.BountyCourse && savedCourse.Input(2, 238).Environment.BountyCourse &&
            savedCourse.Identity() == course.Identity() && savedCourse.Identity() != request.Identity(),
            "Paid-course mode survives the request, input and saved identity.");
        Check(!initialJson.Contains("SpiritBombCharge"), "Earlier ordinary requests omit optional Spirit Bomb data.");
        var spiritActor = player.ToRecord();
        spiritActor.CardId = 58; spiritActor.ActionId = 53;
        var spirit = request with
        {
            Party = [new(0, -1, BattleRecordSnapshot.FromRecord(spiritActor))],
            EnemyAttacks = false, Action = 53, Effect = 0x59, SpiritBombCharge = 129,
            Result = request.Result with { Staged = 0 }
        };
        var savedSpirit = JsonSerializer.Deserialize<PcNativeSelectedSkillRequest>(JsonSerializer.Serialize(spirit))!;
        Check(savedSpirit.SpiritBombCharge == 129 && savedSpirit.Identity() == spirit.Identity() &&
            EffectOrdinarySkillInitializer.SupportsSpiritBomb(savedSpirit.Input(2,238)),
            "Spirit Bomb charge survives its request and typed input.");
        foreach (var charge in new byte[] { 0, 64, 128, 134, 193 })
            Reject(spirit with { SpiritBombCharge = charge }, "Malformed post-result Spirit Bomb charge was accepted.");
        var identity = request.Identity();
        var roundtrip = JsonSerializer.Deserialize<PcNativeSelectedSkillRequest>(initialJson)!;
        Check(JsonSerializer.Serialize(roundtrip) == initialJson && roundtrip.Identity() == identity,
            "Actual persisted native-request DTO changed across its JSON roundtrip.");
        Check(!initialJson.Contains("\"AttackSeed\"") && !initialJson.Contains("\"DefenseSeed\""),
            "Null optional seeds changed legacy saved request JSON.");
        var seeded = roundtrip with { Result = roundtrip.Result with { AttackSeed = 0xBEEF, DefenseSeed = 0x1234 } };
        var seededJson = JsonSerializer.Serialize(seeded);
        var seededRestore = JsonSerializer.Deserialize<PcNativeSelectedSkillRequest>(seededJson)!;
        var seededInput = seededRestore.Input(22746, 750);
        Check(seededRestore.Identity() == seeded.Identity() && seededRestore.Identity() != identity &&
            seededInput.Result.AttackSeed == 0xBEEF && seededInput.Result.DefenseSeed == 0x1234 &&
            seededInput.Result.Latch == 47 && roundtrip.Result.AttackSeed is null && roundtrip.Result.DefenseSeed is null,
            "Saved private RNG words were truncated, required to equal the latch, or changed legacy capture defaults.");
        var input = roundtrip.Input(65535, 32768);
        Check(input.Environment.Clock4F == 65535 && input.Environment.Clock51 == 32768 &&
            roundtrip.Environment.Clock4F == 22746 && roundtrip.Environment.Clock51 == 750 &&
            roundtrip.Identity() == identity, "Entry clock selection mutated captured contact clocks or request identity.");
        Check(input.SelectedPlayerIndex == 0 && input.SelectedEnemyIndex == 0 && input.Enemies[0].Formation == 2 &&
            input.Party[0].Snapshot.CardId == 59 && input.Enemies[0].Snapshot.CardId == 56 &&
            input.Result.Result is { HitCount: 2, Rank: 4, Damage24: 932, Companion: 255 } &&
            input.Result is { Modifier: 0, Latch: 47, Staged: 0, FlowFlags: 0xC0, RepeatCount: 3, BranchSelector14C1: 7 },
            "Persisted request changed source slots, result or graphics branch inputs.");
        var ownedCopy = typeof(PcNativeSelectedSkillRequest).GetMethod("OwnedCopy", BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new MissingMethodException("Native request ownership method is absent.");
        var owned = (PcNativeSelectedSkillRequest)ownedCopy.Invoke(request, null)!;
        player.CardId = 0;
        player.CurrentHp = 1;
        player.Statuses.Clear();
        player.Flags.Clear();
        request.Party[0] = new(0, -1, Record(1, 0));
        request.Enemies[0].Record.CardId = 37;
        Check(owned.Identity() == identity && request.Identity() != identity,
            "Captured owned request retained caller arrays, records or mutable status containers.");
        var capturedInput = owned.Input(22746, 750);
        owned.Party[0].Record.CurrentHp = 2;
        owned.Party[0].Record.Statuses.Clear();
        Check(capturedInput.Party[0].Snapshot.CurrentHp == 730 && capturedInput.Party[0].Snapshot.Statuses.ContainsKey("captured"),
            "Constructed private input retained mutable persisted record references.");

        var clean = JsonSerializer.Deserialize<PcNativeSelectedSkillRequest>(initialJson)!;
        Reject(clean with { Player = 1 }, "Missing captured physical player reference was accepted.");
        Reject(clean with { Enemy = 1 }, "Missing captured logical enemy reference was accepted.");
        Reject(clean with { Enemies = [clean.Enemies[0] with { Formation = -1 }] }, "Missing enemy persistent formation was accepted.");
        Reject(clean with { Party = [clean.Party[0], clean.Party[0]] }, "Duplicate physical party reference was accepted.");
        Reject(clean with { Result = clean.Result with { Hits = -1 } }, "Negative saved raw hit count was accepted.");
        Reject(clean with { Result = clean.Result with { Hits = 256 } }, "Saved raw hit count exceeding its source byte was accepted.");
        Reject(clean with { Result = clean.Result with { Rank = 256 } }, "Saved raw rank exceeding its source byte was accepted.");
        Reject(clean with { Result = clean.Result with { Damage = -1 } }, "Negative saved raw damage was accepted.");
        Reject(clean with { Result = clean.Result with { Damage = 0x1000000 } }, "Saved damage exceeding its source24bit field was accepted.");
        Reject(clean with { Effect = 0x51 }, "Persisted ordinary action/effect mismatch was accepted.");
        return new { Passed = true, Checks = checks, ExistingRequestRefusals = refusals,
            ActualRuntimeDtoJsonRoundtrip = true, CapturedRequestOwnedCopy = true,
            EntryClocksOverrideOnlyPrivateInput = true, CoreInputDirectJsonRequired = false,
            SyntheticSnapshotFixture = true, ActualGameplayCommands = 0,
            LiveHistoricalEventValidationCoveredHere = false, LargeResidencyQualified = false };
    }
}
