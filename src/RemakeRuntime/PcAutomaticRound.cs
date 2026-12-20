using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Actions;
using DbzLotss.RemakeCore.Random;

namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    // Auto resolves in the same detached transaction as manually queued cards.
    public void CommitAutomaticRound(IReadOnlyList<PcOrder>? retainedOrders = null)
    {
        if (InBountyCourse && !State.Story!.OptionalTraining!.ChoosingCards)
            throw new InvalidOperationException("Choose Atk before selecting course cards.");
        var candidate = new PcSession(Content, JsonSerializer.Deserialize<PcSave>(Save())!);
        candidate.ResolveRound(retainedOrders ?? Array.Empty<PcOrder>(), automatic: true);
        State = candidate.State;
    }

    private sealed record AutomaticRoundPlan(IReadOnlyList<PcOrder> Orders, HashSet<int> Players,
        HashSet<int> ChargingPlayers, IReadOnlyList<PcCard> RemainingHand);

    // 03:812D..8400. Card indices refer to the current compact hand throughout
    // this preparation. Marking used indices preserves source compaction order.
    private AutomaticRoundPlan PrepareAutomaticRound(BattleRecord[] players, IReadOnlyList<PcOrder> retained, IReadOnlyList<PcRaditzSpReservation> reservedSpCards)
    {
        var orders = retained.ToList();
        var assigned = retained.Select(order => order.Player).ToHashSet();
        var used = retained.Where(order => UsesBattleCard(order))
            .Select(order => order.Card).Concat(reservedSpCards.Select(row=>row.Card)).ToHashSet();
        var charging = retained.Where(order => IsSpiritContinuation(order.Skill)).Select(order => order.Player).ToHashSet();
        var returned = new SortedDictionary<int, PcCard>();
        foreach (var player in PlanningPlayers)
            if (!assigned.Contains(player) && IsChargingSpiritBomb(player))
            {
                charging.Add(player);
                assigned.Add(player);
                orders.Add(new(player, -1, KeepSpiritBomb, 0));
            }
        var remaining = PlanningPlayers.Where(player => !assigned.Contains(player)).ToList();
        while (remaining.Count != 0 && used.Count < State.Hand.Count)
        {
            var player = remaining[0];
            foreach (var next in remaining.Skip(1))
                if (((players[player].BaseBattlePower - players[next].BaseBattlePower) & 0x800000) != 0)
                    player = next;
            remaining.Remove(player);
            var actor = players[player];
            var card = BestAttack(index => State.Hand[index].Style == 5);
            var slot = 0;
            var physical = card < 0;
            if (card >= 0 && ModHero(player) is {} hero)
            {
                // Follow the same target order as the card picker. A paid
                // technique would heal an absorber or bounce off a KI guard.
                var targetIndex = BattleOrderTargets(player, card, 0).FirstOrDefault(t => t >= 0, -1);
                var avoidKi = targetIndex >= 0 && (OpponentAt(targetIndex) is {} targetFoe &&
                    Tactics(targetFoe)?.Absorb == true || Passive(State.Battle!.Enemies[targetIndex])?.Guard == "KI");
                slot = Enumerable.Range(0, hero.Moves.Length)
                    .Where(i => hero.Moves[i].Source.KiCost == 0 ||
                        !avoidKi && hero.Moves[i].Source.KiCost <= actor.CurrentKi)
                    .MaxBy(i => hero.Moves[i].Source.DamagePercent);
                physical = slot == 0;
            }
            else if (card >= 0)
            {
                var skills = Data.Actor(actor.CardId).Skills;
                var selectors = skills.Select(skill => skill.Selector).ToArray();
                if (OriginalActionCursor.HasAffordableSkill(selectors, Data.Combat.RawSelectorCosts, actor.CurrentKi))
                {
                    var profile = Data.Combat.SelectorProfiles[actor.CardId];
                    var choice = OriginalActionCursor.Select(profile, Data.Combat.SelectorSchedules[profile],
                        actor.ActionCursor, selectors, Data.Combat.RawSelectorCosts, actor.CurrentKi);
                    actor.ActionCursor = choice.NextCursor;
                    slot = choice.ListIndex;
                    physical = slot == 0;
                }
                else physical = Enumerable.Range(0, State.Hand.Count)
                    .Any(index => !used.Contains(index) && State.Hand[index].Style != 5);
            }
            if (physical)
            {
                card = BestAttack(index => State.Hand[index].Style == actor.FavoriteCardStyle);
                if (card >= 0)
                {
                    if (State.Hand[card].Attack < 5)
                    {
                        var stronger = Enumerable.Range(0, State.Hand.Count).FirstOrDefault(
                            index => !used.Contains(index) && State.Hand[index].Attack >= 5, -1);
                        if (stronger >= 0) card = stronger;
                    }
                }
                else
                {
                    card = BestAttack(_ => true);
                    if (card >= 0 && State.Hand[card].Attack < 4)
                    {
                        var defense = -1;
                        for (var index = 0; index < State.Hand.Count; index++)
                            if (!used.Contains(index) && (defense < 0 || State.Hand[index].Defense >= State.Hand[defense].Defense))
                                defense = index;
                        if (defense >= 0 && State.Hand[defense].Defense >= 4) card = defense;
                    }
                }
                slot = 0;
            }
            if (card < 0) break;
            // 03:8243 returns cards assigned to source NPC roster names>=0B.
            // They still participate in the strongest-first selection above.
            used.Add(card);
            if (actor.OriginalRosterIndex is >= 0x0B and < 128)
            {
                returned.Add(player, State.Hand[card]);
                continue;
            }
            assigned.Add(player);
            var group = physical && State.Hand[card].Style == actor.FavoriteCardStyle;
            var targets = BattleOrderTargets(player, card, slot);
            var target = group && targets.Contains(AllBattleTargets) ? AllBattleTargets : targets.FirstOrDefault();
            orders.Add(new(player, card, slot, target));
        }
        var hand = State.Hand.Where((_, index) => !used.Contains(index)).Concat(returned.Values).ToArray();
        return new(orders, orders.Select(order => order.Player).ToHashSet(), charging, hand);

        int BestAttack(Func<int, bool> accepts)
        {
            var selected = -1;
            for (var index = 0; index < State.Hand.Count; index++)
                if (!used.Contains(index) && accepts(index) && State.Hand[index].Attack != 0 &&
                    (selected < 0 || State.Hand[index].Attack >= State.Hand[selected].Attack)) selected = index;
            return selected;
        }
    }

    // 03:8BCC has five masks followed by four real opcode bytes. The source
    // reads the same nine-byte domain for later physical player positions.
    private static byte AutomaticSlotMask(int player) =>
        new byte[] { 0x80, 0x40, 0x20, 0x10, 0x08, 0xA9, 0x38, 0x4C, 0xE8 }[player];

    // 03:8980/8A11, after one cursor selection. Proposals inspect the retained
    // attack latch without advancing the random generator.
    private ActionListEntry MaterializeAutomaticPlayer(BattleRecord actor, BattleRecord[] players,
        BattleRecord[] enemies, int player, ActionListEntry initial, OriginalRandomState random,
        HashSet<int> newlyMarkedKaioken)
    {
        if (actor.Mode != 5) return initial;
        var battle = State.Battle!;
        var body = PartyBodyOwner;
        var key = body?.RescanKey ?? battle.SpiritRescanKey;
        if (initial.SelectorKey is >= 0x38 and <= 0x3E) key = (byte)(initial.SelectorKey | 128);
        int? proposal = null;
        var id = actor.CardId;
        var latch = random.AttackByte;
        var proposalDelta = 0;
        switch (id)
        {
            case 10: case 65:
                if (enemies.Length >= 4) proposal = 18;
                break;
            case 11: case 68: case 71:
                if (actor.MaxHp / 10 >= actor.CurrentHp) proposal = 20;
                break;
            case 13: case 70: case 73:
                if (actor.MaxHp / 10 < actor.CurrentHp) proposal = 27;
                break;
            case 15:
                if (players.Any(row => row.SlotFlags >= 0xC0 && (row.SlotFlags & 2) != 0)) proposal = 19;
                else if (actor.CurrentKi < 50) proposal = 30;
                break;
            case 16: case 17: case 76: case 77: case 79:
                proposal = 2;
                break;
            case 57:
                if (enemies.Take(5).Any(row => (row.BaseBattlePower & 0xFFFFFF) > (actor.BaseBattlePower & 0xFFFFFF)))
                {
                    var fighter = State.Party[player];
                    fighter.BattlePowerBackup ??= actor.BaseBattlePower;
                    var boost = fighter.Kaioken ??= new() { BasePower = actor.BaseBattlePower };
                    if (!boost.Active) newlyMarkedKaioken.Add(player);
                    boost.Active = true;
                    actor.CardId = 58;
                    proposal = 51;
                }
                break;
            case 58:
                var charge = battle.SpiritBomb?.Charge ?? 0;
                var selected = PcSpiritBombRules.Proposal(Data, actor, enemies, latch, ref charge);
                battle.SpiritBomb = charge == 0 ? null : new() { Owner = player, Charge = charge };
                if (selected >= 0) proposal = selected;
                break;
            case 60: case 64:
                if (players.Any(row => (row.SlotFlags & 2) != 0)) proposal = 19;
                else if (actor.CurrentKi < 60 && (battle.PlayerAutomaticGalickFlags & AutomaticSlotMask(player)) == 0)
                {
                    battle.PlayerAutomaticGalickFlags |= AutomaticSlotMask(player);
                    proposal = 29;
                }
                break;
            case 74: case 75: case 80:
                var flags = body?.AdaptiveFlags ?? battle.EnemyAdaptiveFlags;
                foreach (var flag in new byte[] { 128, 64, 32, 16 })
                {
                    if ((flags & flag) != 0) continue;
                    flags |= flag;
                    var use = flag switch
                    {
                        128 => (actor.MaxKi >> 3) >= actor.CurrentKi,
                        64 => (actor.MaxKi >> 1) >= actor.CurrentKi,
                        32 => ((actor.MaxHp & 255) >> 3) >= (actor.CurrentHp & 255),
                        _ => ((actor.MaxHp & 255) >> 1) >= (actor.CurrentHp & 255)
                    };
                    if (use) { proposal = 29; break; }
                }
                if (body is not null) body.AdaptiveFlags = flags;
                else battle.EnemyAdaptiveFlags = flags;
                break;
            case 2: case 4: case 5: case 6: case 7: case 8: case 14:
            case 18: case 19: case 20: case 21: case 22: case 23: case 24: case 25: case 26: case 28:
            case 31: case 32: case 33: case 34: case 35: case 36: case 38: case 39:
            case 41: case 42: case 44: case 45: case 47: case 49: case 50: case 52: case 56:
            case 98: case 99: case 103: case 104:
                var selectedSlot = Data.Actor(id).Skills.Single(skill => skill.Selector == initial.SelectorKey).Slot;
                var record = actor;
                if (id is 6 or 7 or 47 or 49 or 50 or 98)
                {
                    // Those source handlers read physical E+Y even for a
                    // player-side body. Resolve against that retained HP row.
                    var physical = battle.Enemies.FindIndex(enemy => enemy.FormationSlot == player);
                    var hp = physical >= 0 ? enemies[physical] : new BattleRecord();
                    record = BattleRecordSnapshot.FromRecord(actor).ToRecord();
                    record.CurrentHp = hp.CurrentHp; record.MaxHp = hp.MaxHp;
                }
                var once = battle.EnemyOnceFlags;
                var captured = id == 56
                    ? PcFinalEnemyActions.ResolveSelected(Data, record, players, random, ref once, player, selectedSlot)
                    : PcEnemyActions.ResolveSelected(Data, record, latch, ref once, player, selectedSlot,
                        players.Any(row => row.SlotFlags >= 0xC0 && (row.SlotFlags & 2) != 0),
                        sourceSlotMask: AutomaticSlotMask(player));
                battle.EnemyOnceFlags = once;
                key = captured.SelectorKey;
                battle.SpiritRescanKey = key;
                if (body is not null) body.RescanKey = key;
                if (captured.ActionId is 18 or 28 or 35 or 39) actor.Control |= 8;
                return captured;
            case 84: case 97:
                var selector = new byte[] { 0x39, 0x30, 0x23, 0x31 }[latch & 3];
                var variant = ActionVariantExpander.Expand(selector, actor.CardAttack);
                proposal = variant.ActionId;
                proposalDelta = variant.SideDataIndexDelta;
                if (selector == 0x39) key = 0xB9;
                else if (key < 128) key = selector;
                break;
        }
        if (proposal is { } requested && Data.Actions.Single(action => action.Id == requested).KiCost > actor.CurrentKi)
        {
            if (id is 84 or 97 && proposalDelta != 0)
            {
                var index = ActionVariantExpander.Expand(initial.SelectorKey, actor.CardAttack).SideDataIndexDelta +
                    proposalDelta;
                var side = PcBodyAliasCoefficients.ForIndex(id, index);
                initial = new(initial.SelectorKey, initial.ActionId, initial.KiCost, side.Metadata, side.Scale);
            }
            proposal = null;
        }
        key = (byte)(key >= 128 ? key & 127 : proposal ?? 255);
        battle.SpiritRescanKey = key;
        if (body is not null) body.RescanKey = key;
        var result = initial;
        if (proposal is { } accepted)
        {
            var sourceId = id;
            var row = Data.Combat.BodyRescans.SingleOrDefault(entry => entry.Actor == sourceId);
            var coefficients = sourceId is 84 or 97 ? PcBodyAliasCoefficients.ForKey(sourceId, key) : row?.Values[key];
            var skill = Data.Actor(sourceId).Skills.FirstOrDefault(entry => entry.Selector == key);
            if (coefficients is null && skill is not null) coefficients = new(skill.Metadata, skill.Scale);
            // Older content omitted actor70 from BodyRescans. The original
            // C2:BD65 lookup for the retained key7F wraps its list index to28,
            // yielding metadata00/scale19 (also observed in the original round).
            // Keep those packs playable without substituting a different move.
            if (coefficients is null && sourceId == 70 && key == 0x7F)
                coefficients = new(0, 25);
            if (coefficients is null) throw new InvalidDataException("Missing converted automatic selector side data.");
            result = new(key, checked((byte)accepted), Data.Actions.Single(action => action.Id == accepted).KiCost,
                coefficients.Metadata, coefficients.Scale);
        }
        if (result.ActionId is 18 or 28 or 35 or 39) actor.Control |= 8;
        return result;
    }
}

public sealed partial class PcBattleState
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool AutomaticActionsUsed { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public byte PlayerAutomaticGalickFlags { get; set; }
}
