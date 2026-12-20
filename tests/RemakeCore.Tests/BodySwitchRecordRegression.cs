using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content;
using DbzLotss.RemakeCore.Content.Effects;

internal static class BodySwitchRecordRegression
{
    // Expectations verified against the owned ROM's actual staging and restore
    // instructions by body-switch-oracle8480/8482, not a full-snapshot swap.
    internal static void ExchangeBoundaries()
    {
        var pack = new ContentPack { Metadata = new() { PackId = "test.body_switch", Name = "Body Switch", License = "MIT" } };
        pack.Effects.Add(new() { Id = "test.stage", Kind = "custom", Operations = new() { new() { Op = "stageBodySwitchSwap", Target = "target" } } });
        pack.Effects.Add(new() { Id = "test.restore", Kind = "custom", Operations = new() { new() { Op = "restoreBodySwitchStagedRecords" } } });
        var runtime = ContentPackRuntimeBuilder.Build(pack);

        foreach (var viaVm in new[] { true, false })
        {
            var source = Record(1);
            var target = Record(2);
            source.CardId = 0x10;
            source.CurrentHp = 80;
            source.FavoriteCardStyle = 3;
            source.Control = 5;
            target.CardId = 0x22;
            target.CurrentHp = 100;
            target.FavoriteCardStyle = 5;
            source.Statuses["source"] = 3;
            target.Statuses["target"] = 7;
            source.Flags.Add("source");
            target.Flags.Add("target");
            source.Flags.Add("original.flag.kaioken_active");
            var state = new BattleState { BodySwitchState = 1 };
            state.PlayerRecords.Add(source);
            state.OpponentRecords.Add(target);
            var context = new ContentEffectContext(state, new(BattleSide.Player, 0), new(BattleSide.Opponent, 0));
            var sourceTail = Tail(source);
            sourceTail[nameof(BattleRecord.Control)] = (byte)0x75;
            var targetTail = Tail(target);

            if (viaVm) EffectVmBattleSlotCommandExecutor.Execute(new byte[] { 0x47 }, 0, state, context.Source, context.Target);
            else ContentEffectExecutor.ExecuteEffect(runtime, context, "test.stage");

            Require(source.CardId == 0x31 && source.CurrentHp == 10 && source.FavoriteCardStyle == 4, "Staged source body");
            Require(target.CardId == 0x10 && target.CurrentHp == 80 && target.FavoriteCardStyle == 3, "Staged target body");
            CheckTail(source, sourceTail);
            CheckTail(target, targetTail);
            Require(!source.Flags.Contains("original.flag.kaioken_active"), "Kaioken cleared");

            source.CardId = 0x66;
            source.CurrentHp = 11;
            source.FavoriteCardStyle = 8;
            target.CardId = 0x77;
            target.CurrentHp = 23;
            target.FavoriteCardStyle = 9;
            source.StatusCounter = 0x88;
            sourceTail[nameof(BattleRecord.StatusCounter)] = (byte)0x88;
            ContentEffectExecutor.ExecuteEffect(runtime, context, "test.restore");

            Require(source.CardId == 0x77 && source.CurrentHp == 23 && source.FavoriteCardStyle == 9, "Restore exchanges live source body");
            Require(target.CardId == 0x66 && target.CurrentHp == 11 && target.FavoriteCardStyle == 8, "Restore exchanges live target body");
            CheckTail(source, sourceTail);
            CheckTail(target, targetTail);
            Require(source.Statuses.Count == 1 && source.Statuses["source"] == 3 && source.Flags.SetEquals(new[] { "source" }), "Source metadata stays owned");
            Require(target.Statuses.Count == 1 && target.Statuses["target"] == 7 && target.Flags.SetEquals(new[] { "target" }), "Target metadata stays owned");
            Require(state.BodySwitchState == 0 && state.BodySwitchSourceSnapshot is null && state.BodySwitchTargetSnapshot is null, "Restore clears staging");
        }
    }

    internal static void CopyBackGates()
    {
        var pack = new ContentPack { Metadata = new() { PackId = "test.body_copyback", Name = "Body copy-back", License = "MIT" } };
        pack.Effects.Add(new() { Id = "test.copy", Kind = "custom", Operations = new() { new() { Op = "runBodySwitchCopyBack" } } });
        var runtime = ContentPackRuntimeBuilder.Build(pack);
        foreach (var mode in new[] { "living", "different", "normal", "ginyu" })
        {
            var source = Record(1);
            var target = Record(2);
            source.CardId = 0x31;
            source.CurrentHp = mode == "living" ? 23 : 0;
            source.SlotFlags = 0xC0;
            source.FavoriteCardStyle = 4;
            target.CardId = 0x66;
            target.Level = 11;
            target.CurrentKi = 22;
            target.MaxKi = 61;
            target.BaseBattlePower = target.EffectiveBattlePower = 123456;
            target.MaxHp = 277;
            target.FavoriteCardStyle = 8;
            source.Statuses["source"] = 3;
            target.Statuses["target"] = 7;
            var sourceTail = Tail(source);
            var targetTail = Tail(target);
            var state = new BattleState
            {
                ScenarioId = mode == "ginyu" ? 0x51 : 0x50,
                BodySwitchState = 2,
                BodySwitchSourceSide = BattleSide.Player,
                BodySwitchSourceIndex = 0,
                BodySwitchTargetSide = BattleSide.Opponent,
                BodySwitchTargetIndex = 0,
                BodySwitchSourceSnapshot = BattleRecordSnapshot.FromRecord(new() { CardId = 0x10 }),
                BodySwitchTargetSnapshot = BattleRecordSnapshot.FromRecord(new() { CardId = 0x28, FavoriteCardStyle = 10, CurrentKi = 40, MaxKi = 50 })
            };
            state.PlayerRecords.Add(source);
            state.PlayerRecords.Add(new());
            state.OpponentRecords.Add(target);
            var context = new ContentEffectContext(state, new(BattleSide.Player, mode == "different" ? 1 : 0), new(BattleSide.Opponent, 0));
            ContentEffectExecutor.ExecuteEffect(runtime, context, "test.copy");
            CheckTail(source, sourceTail);
            CheckTail(target, targetTail);
            Require(source.SlotFlags == 0xC0 && source.Statuses["source"] == 3 && target.Statuses["target"] == 7, "Record ownership retained");
            if (mode is "living" or "different")
            {
                Require(source.CardId == 0x31 && source.FavoriteCardStyle == 4 && source.CurrentHp == (mode == "living" ? 23 : 0), "Copy-back must wait for selected KO");
                Require(target.CardId == 0x66 && target.FavoriteCardStyle == 8 && state.BodySwitchState == 2 && state.BodySwitchTargetSnapshot is not null, "Deferred staged identity retained");
                continue;
            }
            Require(source.CardId == 0x66 && source.CurrentHp == 0 && source.Level == 11 && source.FavoriteCardStyle == 8, "Live target body copied to KO source");
            Require(source.CurrentKi == 22 && source.MaxKi == 61 && source.MaxHp == 277 && source.BaseBattlePower == 123456 && source.EffectiveBattlePower == 123456, "Later body stats retained");
            Require(target.CardId == 0x28 && target.FavoriteCardStyle == 10, "Only opposing identity restored from saved bytes");
            Require(state.BodySwitchState == (mode == "ginyu" ? 2 : 0), "Captain Ginyu staging exception");
            Require((state.BodySwitchSourceSnapshot is null) == (mode == "normal"), "Normal resolution clears saved staging");
        }
    }

    internal static void OpposingKnockoutCopyBack()
    {
        var pack = new ContentPack { Metadata = new() { PackId = "test.body_opposing_ko", Name = "Body opposing KO", License = "MIT" } };
        pack.Effects.Add(new() { Id = "test.copy", Kind = "custom", Operations = new() { new() { Op = "runBodySwitchCopyBack" } } });
        var runtime = ContentPackRuntimeBuilder.Build(pack);
        foreach (var mode in new[] { "target", "ginyu", "both", "both-ginyu", "source-alias", "target-alias", "different-target", "different-source" })
        {
            var both = mode.StartsWith("both");
            var source = Record(1);
            var target = Record(2);
            source.SlotFlags = 0xC1;
            source.CardId = 0x31;
            source.CurrentHp = both ? 0 : 23;
            source.FavoriteCardStyle = 4;
            target.SlotFlags = 0x42;
            target.CardId = 0x66;
            target.CurrentHp = 0;
            target.Level = 11;
            target.CurrentKi = 22;
            target.MaxKi = 61;
            target.MaxHp = 277;
            target.BaseBattlePower = target.EffectiveBattlePower = 123456;
            target.FavoriteCardStyle = 8;
            source.Statuses["source"] = 3;
            target.Statuses["target"] = 7;
            var sourceTail = Tail(source);
            var targetTail = Tail(target);
            var state = new BattleState
            {
                ScenarioId = mode.Contains("ginyu") ? 0x51 : 0x50,
                BodySwitchState = 2,
                BodySwitchSourceSide = BattleSide.Player,
                BodySwitchSourceIndex = 0,
                BodySwitchTargetSide = BattleSide.Opponent,
                BodySwitchTargetIndex = 0,
                BodySwitchSourceSnapshot = BattleRecordSnapshot.FromRecord(new() { CardId = 0x10 }),
                BodySwitchTargetSnapshot = BattleRecordSnapshot.FromRecord(new() { CardId = 0x28, FavoriteCardStyle = 10 }),
                ActiveSlot = mode == "source-alias" ? source : mode == "target-alias" ? target : null
            };
            var originalLane = state.ActiveSlot is null ? null : BattleRecordSnapshot.FromRecord(state.ActiveSlot);
            state.PlayerRecords.Add(source);
            state.PlayerRecords.Add(new());
            state.OpponentRecords.Add(target);
            state.OpponentRecords.Add(new());
            var context = new ContentEffectContext(state, new(BattleSide.Player, mode == "different-source" ? 1 : 0), new(BattleSide.Opponent, mode == "different-target" ? 1 : 0));
            var result = ContentEffectExecutor.ExecuteEffect(runtime, context, "test.copy");
            CheckTail(source, sourceTail);
            CheckTail(target, targetTail);
            Require(source.Statuses["source"] == 3 && target.Statuses["target"] == 7, "Record metadata remains owned");
            if (mode == "different-target")
            {
                Require(source.CurrentHp == 23 && source.CardId == 0x31 && target.SlotFlags == 0x42 && state.BodySwitchState == 2, "Unselected opposing KO must wait");
                continue;
            }
            Require(source.CurrentHp == 6 && source.SlotFlags == (mode == "both" ? 0xC1 : 0xC2), "Player recovered at exactly 6 HP with original high flags");
            Require(target.SlotFlags == 0 && state.BodySwitchState == 0 && state.BodySwitchSourceSnapshot is null && state.BodySwitchTargetSnapshot is null, "Opponent removed and staging cleared");
            Require(source.CardId == (mode == "both-ginyu" ? 0x28 : 0x66) && source.FavoriteCardStyle == (mode == "both-ginyu" ? 10 : 8), "Ordered source/opponent KO identity handling");
            Require(target.CardId == (mode == "both" ? 0x28 : mode == "both-ginyu" ? 0x66 : 0x31), "Opposing long-record identity survives removal");
            Require(source.CurrentKi == 22 && source.MaxKi == 61 && source.MaxHp == 277 && source.BaseBattlePower == 123456 && source.EffectiveBattlePower == 123456, "Live recovered body stats retained");
            Require(result.Events.Any(e => e.Kind == ContentEffectEventKind.HpChanged && e.CurrentValue == 6), "Recovery event emitted");
            if (originalLane is not null)
            {
                Require(state.ActiveSlot is not null && !ReferenceEquals(state.ActiveSlot, source) && !ReferenceEquals(state.ActiveSlot, target), "Exchange lane detached from persistent record");
                Require(state.ActiveSlot!.CardId == source.CardId && state.ActiveSlot.CurrentHp == originalLane.CurrentHp && state.ActiveSlot.SlotFlags == originalLane.SlotFlags && state.ActiveSlot.CurrentKi == originalLane.CurrentKi, "Lane identity updated without stat refresh");
            }
        }
    }

    internal static void StagePhysicalLanes()
    {
        var pack = new ContentPack { Metadata = new() { PackId = "test.body_lanes", Name = "Body lanes", License = "MIT" } };
        pack.Effects.Add(new() { Id = "test.stage", Kind = "custom", Operations = new() { new() { Op = "stageBodySwitchSwap", Target = "target" } } });
        pack.Effects.Add(new() { Id = "test.copy", Kind = "custom", Operations = new() { new() { Op = "runBodySwitchCopyBack" } } });
        var runtime = ContentPackRuntimeBuilder.Build(pack);
        foreach (var viaVm in new[] { true, false })
        foreach (var opponentInitiates in new[] { false, true })
        {
            var player = Record(1);
            var opponent = Record(2);
            player.SlotFlags = opponent.SlotFlags = 0xC0;
            player.CardId = 0x10;
            player.CurrentHp = 80;
            player.CurrentKi = 50;
            player.FavoriteCardStyle = 3;
            player.Control = 5;
            opponent.CardId = 0x22;
            opponent.CurrentHp = 100;
            opponent.FavoriteCardStyle = 5;
            var playerTail = Tail(player);
            playerTail[nameof(BattleRecord.Control)] = (byte)0x75;
            var opponentTail = Tail(opponent);
            var state = new BattleState { BodySwitchState = 1 };
            state.PlayerRecords.Add(new());
            state.PlayerRecords.Add(player);
            state.OpponentRecords.Add(new());
            state.OpponentRecords.Add(new());
            state.OpponentRecords.Add(opponent);
            var playerRef = new DbzLotss.RemakeCore.Battle.Events.BattleActorRef(BattleSide.Player, 1);
            var opponentRef = new DbzLotss.RemakeCore.Battle.Events.BattleActorRef(BattleSide.Opponent, 2);
            var context = new ContentEffectContext(state, opponentInitiates ? opponentRef : playerRef, opponentInitiates ? playerRef : opponentRef);
            if (viaVm) EffectVmBattleSlotCommandExecutor.Execute(new byte[] { 0x47 }, 0, state, context.Source, context.Target);
            else ContentEffectExecutor.ExecuteEffect(runtime, context, "test.stage");
            Require(player.CardId == 0x31 && player.CurrentHp == 10 && player.FavoriteCardStyle == 4 && player.SlotFlags == 0xC0, "Fixed player lane receives Ginyu body");
            Require(opponent.CardId == 0x10 && opponent.CurrentHp == 80 && opponent.FavoriteCardStyle == 3 && opponent.SlotFlags == 0x40, "Fixed opponent lane receives player body");
            Require(state.BodySwitchSourceSide == BattleSide.Player && state.BodySwitchSourceIndex == 1 && state.BodySwitchTargetSide == BattleSide.Opponent && state.BodySwitchTargetIndex == 2, "Saved selectors remain physical lanes");
            Require(state.BodySwitchSourceSnapshot!.CardId == 0x10 && state.BodySwitchTargetSnapshot!.CardId == 0x22, "Saved identities remain physical lanes");
            Require(BodySwitchPresentationIdentity.ResolveCardId(state, playerRef, player.CardId) == 0x10 && BodySwitchPresentationIdentity.ResolveCardId(state, opponentRef, opponent.CardId) == 0x22, "Presentation uses saved physical identities");
            CheckTail(player, playerTail);
            CheckTail(opponent, opponentTail);

            player.CurrentHp = 0;
            ContentEffectExecutor.ExecuteEffect(runtime, new(state, playerRef, opponentRef), "test.copy");
            Require(player.CardId == 0x10 && player.CurrentHp == 0 && player.CurrentKi == 50 && opponent.CardId == 0x22 && opponent.FavoriteCardStyle == 5 && state.BodySwitchState == 0, "Fixed saved selectors compose with later copy-back");
        }
        foreach (var viaVm in new[] { true, false })
        {
            var state = new BattleState { BodySwitchState = 1 };
            state.PlayerRecords.Add(new() { CardId = 0x10, CurrentHp = 80 });
            state.PlayerRecords.Add(new() { CardId = 0x11, CurrentHp = 90 });
            var context = new ContentEffectContext(state, new(BattleSide.Player, 0), new(BattleSide.Player, 1));
            var rejected = false;
            try
            {
                if (viaVm) EffectVmBattleSlotCommandExecutor.Execute(new byte[] { 0x47 }, 0, state, context.Source, context.Target);
                else ContentEffectExecutor.ExecuteEffect(runtime, context, "test.stage");
            }
            catch (ArgumentException) { rejected = true; }
            Require(rejected && state.BodySwitchState == 1 && state.PlayerRecords[0].CardId == 0x10 && state.PlayerRecords[1].CardId == 0x11 && state.BodySwitchSourceSnapshot is null, "Ambiguous same-side staging fails before mutation");
        }
    }

    private static BattleRecord Record(int seed)
    {
        var record = new BattleRecord();
        var index = seed * 30;
        foreach (var property in typeof(BattleRecord).GetProperties().Where(p => p.CanWrite))
            property.SetValue(record, Convert.ChangeType(++index, property.PropertyType));
        return record;
    }

    private static Dictionary<string, object> Tail(BattleRecord record)
    {
        var body = new HashSet<string> { "SlotFlags", "CardId", "Level", "CurrentHp", "CurrentKi", "BaseBattlePower", "EffectiveBattlePower", "MaxHp", "MaxKi", "FavoriteCardStyle" };
        return typeof(BattleRecord).GetProperties().Where(p => p.CanWrite && !body.Contains(p.Name)).ToDictionary(p => p.Name, p => p.GetValue(record)!);
    }

    private static void CheckTail(BattleRecord record, Dictionary<string, object> expected)
    {
        foreach (var (name, value) in expected)
            Require(Equals(typeof(BattleRecord).GetProperty(name)!.GetValue(record), value), "Record tail changed: " + name);
    }

    private static void Require(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }
}
