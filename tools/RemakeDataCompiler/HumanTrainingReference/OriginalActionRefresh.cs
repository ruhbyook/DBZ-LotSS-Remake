using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Actions;
using DbzLotss.RemakeCore.Battle.Power;
using DbzLotss.RemakeCore.Random;

namespace DbzLotss.RemakeGame;

public sealed record OriginalRefreshResult(CardSetupResult Card, int ActionListIndex,
    OriginalCursorResult? CursorSelection, bool ResolverChecked, ActionListEntry ResolvedAction)
{
    public byte ActionId => ResolvedAction.ActionId;
}

internal sealed record OriginalActionMaterialization(int ActionListIndex, OriginalCursorResult? CursorSelection,
    bool ResolverChecked, ActionListEntry ResolvedAction);
internal readonly record struct OriginalOpposingHp(int Hp, int MaxHp);
internal readonly record struct OriginalResolverContext(DbzLotss.RemakeCore.Content.Effects.EffectVmMemory Memory, int Slot)
{
    internal bool SpiritBombPlanning { get; init; }
    internal OriginalRandomState? RandomState { get; init; }
    internal IReadOnlyList<BattleRecord>? PlayerRoster { get; init; }
}

/// <summary>Nonterminal $85:A056/$A0C6 card/action setup. Stateful resolver overrides remain explicit gaps.</summary>
public static class OriginalActionRefresh
{
    public static OriginalRefreshResult Apply(OriginalGameData data, BattleRecord actor, BattleSide side,
        OriginalRandomState random, byte playerRefreshGate = 0, byte spiritBombState = 0)
        => Apply(data, actor, side, random, playerRefreshGate, spiritBombState, null);

    internal static OriginalRefreshResult Apply(OriginalGameData data, BattleRecord actor, BattleSide side,
        OriginalRandomState random, byte playerRefreshGate, byte spiritBombState, OriginalOpposingHp? opposingHp,
        OriginalResolverContext? resolverContext = null)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(actor);
        ArgumentNullException.ThrowIfNull(random);
        if (side is not (BattleSide.Player or BattleSide.Opponent)) throw new ArgumentOutOfRangeException(nameof(side));
        if (actor.HasTerminalControl70) throw new InvalidOperationException("Finished actors do not receive extra-action cards.");
        var staged = BattleRecordSnapshot.FromRecord(actor).ToRecord();
        var card = CardSetupGenerator.Generate(data.CardPolicy(actor.CardId), data.CardValueProfiles,
            data.CardStyles, random.Attack, random.Defense);
        if (side == BattleSide.Player && actor.CardId == 0x3A && card.Mode == 5 && resolverContext is { SpiritBombPlanning: true } spiritContext)
            return ApplySpiritBombRefresh(data, actor, random, card, playerRefreshGate, spiritBombState, spiritContext);
        staged.CardAttack = card.Attack;
        staged.CardDefense = card.Defense;
        staged.Mode = card.Mode;
        staged.Control = TurnControl.RefreshActionSetupBits(staged.Control,
            card.Mode == 7 || card.Mode == staged.FavoriteCardStyle ? (byte)8 : (byte)0);
        staged.SlotFlags = BattleRecordFlags.ClearActionSetupTransientBit(staged.SlotFlags);
        OriginalRandomState? friezaRandom = null;
        if (resolverContext is { } owned && data.ActionResolverTargets[staged.CardId] is 0x8CA1 or 0x8E53)
        {
            friezaRandom = OriginalRandomState.Restore(new(card.AttackRng, card.DefenseRng));
            resolverContext = owned with { RandomState = friezaRandom };
        }
        var action = SelectAndMaterialize(data, staged, side, (byte)card.AttackRng, playerRefreshGate, spiritBombState, opposingHp, resolverContext);
        // Commit only after all original table/resolver lookups succeed.
        BattleRecordSnapshot.FromRecord(staged).ApplyTo(actor);
        random.RestoreSnapshot(friezaRandom?.Snapshot() ?? new(card.AttackRng, card.DefenseRng));
        return new(card, action.ActionListIndex, action.CursorSelection, action.ResolverChecked, action.ResolvedAction);
    }

    private static OriginalRefreshResult ApplySpiritBombRefresh(OriginalGameData data, BattleRecord actor,
        OriginalRandomState random, CardSetupResult card, byte gate, byte charge, OriginalResolverContext context)
    {
        if ((uint)context.Slot >= 9) throw new ArgumentOutOfRangeException(nameof(context));
        var memory = new DbzLotss.RemakeCore.Content.Effects.EffectVmMemory(context.Memory.Bytes.Span);
        var address = 0xB00 + context.Slot * 32;
        OriginalCampaignRecords.WriteRecord(memory, address, BattleRecordSnapshot.FromRecord(actor));
        memory.WriteWord(0x2F, random.Attack); memory.WriteWord(0x31, random.Defense);
        memory.WriteByte(0xD81, gate); memory.WriteByte(0xC37, charge);
        // Reuse the WRAM owner, including the resolver's D84 rescan key and
        // wrapped side-data indices. A charged raw36 is not a visible list key.
        new OriginalBattleCardRefresh(data.CreateEffectData(), memory).Refresh(0, context.Slot * 32);
        var action = (byte)memory.ReadByte(address + 0x12);
        var index = memory.ReadByte(0xD83);
        var entry = new ActionListEntry(action, action, data.KiCost(action),
            (byte)memory.ReadByte(address + 0x1D), (byte)memory.ReadByte(address + 0x1E));
        OriginalCursorResult? cursor = null;
        var selectors = data.ActionOptions(actor.CardId).Select(option => option.Selector).ToArray();
        if (OriginalActionCursor.HasAffordableSkill(selectors, data.RawSelectorCosts, actor.CurrentKi))
        {
            var profile = data.ActionSelectorProfiles[actor.CardId];
            cursor = OriginalActionCursor.Select(profile, data.ActionSelectorSchedules[profile], actor.ActionCursor,
                selectors, data.RawSelectorCosts, actor.CurrentKi);
        }
        actor.SlotFlags = (byte)memory.ReadByte(address); actor.Control = (byte)memory.ReadByte(address + 0x18);
        actor.CardAttack = (byte)memory.ReadByte(address + 0x14); actor.CardDefense = (byte)memory.ReadByte(address + 0x15);
        actor.Mode = (byte)memory.ReadByte(address + 0x16); actor.ActionId = action;
        actor.ActionCursor = (byte)memory.ReadByte(address + 0x13); actor.ActionMetadata = entry.Metadata; actor.ActionScale = entry.Scale;
        foreach (var a in new[] { 0xC37, 0xD83, 0xD84, 0x10 }) context.Memory.WriteByte(a, memory.ReadByte(a));
        random.RestoreSnapshot(new((ushort)memory.ReadWord(0x2F), (ushort)memory.ReadWord(0x31)));
        return new(card, index, cursor, (gate & 0x80) != 0, entry);
    }

    internal static OriginalActionMaterialization SelectAndMaterialize(OriginalGameData data, BattleRecord staged,
        BattleSide side, byte randomLatch, byte playerRefreshGate = 0, byte spiritBombState = 0)
        => SelectAndMaterialize(data, staged, side, randomLatch, playerRefreshGate, spiritBombState, null);

    internal static OriginalActionMaterialization SelectAndMaterialize(OriginalGameData data, BattleRecord staged,
        BattleSide side, byte randomLatch, byte playerRefreshGate, byte spiritBombState, OriginalOpposingHp? opposingHp,
        OriginalResolverContext? resolverContext = null)
    {
        var options = data.ActionOptions(staged.CardId);
        var selectors = options.Select(option => option.Selector).ToArray();
        var index = 0;
        var startingCursor = staged.ActionCursor;
        OriginalCursorResult? cursor = null;
        if (staged.Mode == 5 && OriginalActionCursor.HasAffordableSkill(selectors, data.RawSelectorCosts, staged.CurrentKi))
        {
            var profile = data.ActionSelectorProfiles[staged.CardId];
            if (profile >= data.ActionSelectorSchedules.Count) throw new InvalidDataException("Invalid action-selector profile.");
            cursor = OriginalActionCursor.Select(profile, data.ActionSelectorSchedules[profile], staged.ActionCursor,
                selectors, data.RawSelectorCosts, staged.CurrentKi);
            index = cursor.Value.ListIndex;
            staged.ActionCursor = cursor.Value.NextCursor;
        }
        var entry = data.ResolveActionChoice(staged.CardId, index, staged.CardAttack, spiritBombState);
        var sideIndex = index + ActionVariantExpander.Expand(options[index].Selector, staged.CardAttack, spiritBombState).SideDataIndexDelta;
        staged.ActionId = entry.ActionId;
        var checkResolver = staged.Mode == 5 && (side == BattleSide.Opponent || (playerRefreshGate & 0x80) != 0);
        if (checkResolver && data.ActionResolverTargets[staged.CardId] is 0x8CA1 or 0x8E53 or 0x8B7B)
            return MaterializeOriginalResolver(data, staged, side, index, cursor, randomLatch, playerRefreshGate, resolverContext, startingCursor);
        byte? nextPowerUpMask = null;
        byte? nextResolverScratch = null;
        if (checkResolver)
        {
            var resolver = data.ActionResolverTargets[staged.CardId];
            byte? proposed;
            if (resolver is 0x8C3D or 0x8C89)
            {
                if (resolverContext is not { } owned || (uint)owned.Slot >= (side == BattleSide.Player ? 9u : 5u))
                    throw new NotSupportedException($"Resolver ${resolver:X4} requires its original slot and once-only battle state.");
                var mask = data.CreateEffectData().ReadByte(0x038BCC + owned.Slot);
                if (resolver == 0x8C89)
                {
                    // Unlike8C3D,8C89 does not call8BBA. Its mask is the
                    // caller's final Cost scratch, usually a raw selector.
                    // Reuse the original affordability/cursor owner to retain
                    // zero-Ki, failed-scan and profile-wrap behavior exactly.
                    var scratch = new DbzLotss.RemakeCore.Content.Effects.EffectVmMemory(owned.Memory.Bytes.Span);
                    var record = (side == BattleSide.Player ? 0xB00 : 0xE00) + owned.Slot * 32;
                    OriginalCampaignRecords.WriteRecord(scratch, record, BattleRecordSnapshot.FromRecord(staged));
                    scratch.WriteByte(record + 0x13, startingCursor);
                    scratch.WriteByte(record + 0x12, 0); scratch.WriteWord(0x1E, staged.CurrentKi);
                    var setup = new OriginalBattleCardRefresh(data.CreateEffectData(), scratch);
                    if (setup.HasAffordableSkill(staged.CardId)) setup.SelectCursor(record);
                    mask = (byte)scratch.ReadByte(0x10); nextResolverScratch = mask;
                }
                var used = owned.Memory.ReadByte(0x10C1);
                proposed = null;
                if ((used & mask) == 0)
                {
                    // 03:8C48 consumes the proposal before testing HP or Ki.
                    // The original table also defines offsets beyond enemy slot4.
                    nextPowerUpMask = (byte)(used | mask);
                    var address = 0xE00 + owned.Slot * 32;
                    var hp = side == BattleSide.Opponent ? staged.CurrentHp : owned.Memory.ReadWord(address + 3);
                    var maxHp = side == BattleSide.Opponent ? staged.MaxHp : owned.Memory.ReadWord(address + 10);
                    if (hp <= (maxHp >> 1))
                    {
                        proposed = 0x2C;
                        if (resolver == 0x8C89) nextResolverScratch = 0x2C;
                    }
                }
            }
            else proposed = ResolveSimpleOverride(resolver, randomLatch, staged, side, opposingHp);
            if (proposed is { } selector)
            {
                var variant = ActionVariantExpander.Expand(selector, staged.CardAttack, spiritBombState);
                // Expansion changes $0D83 even when the subsequent affordability check fails.
                sideIndex += variant.SideDataIndexDelta;
                if (staged.CurrentKi >= data.KiCost(variant.ActionId))
                {
                    index = options.FirstOrDefault(option => option.Selector == selector)?.ListIndex ??
                        throw new InvalidDataException("Resolver key has no action-list slot.");
                    // $8838 rescans the selector key and replaces the variant side-data index.
                    entry = new ActionListEntry(selector, variant.ActionId, data.KiCost(variant.ActionId),
                        options[index].Metadata, options[index].DamageScale);
                    sideIndex = index;
                    staged.ActionId = entry.ActionId;
                }
            }
        }
        // Both gate branches converge on $89A4/$89E3, before the side-data loads.
        if ((uint)sideIndex >= options.Count) throw new InvalidDataException("Resolver side-data index exceeded the action list.");
        entry = new ActionListEntry(entry.SelectorKey, entry.ActionId, entry.KiCost,
            options[sideIndex].Metadata, options[sideIndex].DamageScale);
        staged.ActionMetadata = entry.Metadata;
        staged.ActionScale = entry.Scale;
        if (staged.ActionId is 0x12 or 0x1C or 0x23 or 0x27) staged.Control |= 8;
        if (nextPowerUpMask is { } updated) resolverContext!.Value.Memory.WriteByte(0x10C1, updated);
        if (nextResolverScratch is { } scratchValue) resolverContext!.Value.Memory.WriteByte(0x10, scratchValue);
        return new(index, cursor, checkResolver, entry);
    }

    private static OriginalActionMaterialization MaterializeOriginalResolver(OriginalGameData data, BattleRecord actor,
        BattleSide side, int index, OriginalCursorResult? cursor, byte latch, byte playerGate, OriginalResolverContext? context, byte startingCursor)
    {
        if (context is not { } owned || (uint)owned.Slot >= (side == BattleSide.Player ? 9u : 5u))
            throw new NotSupportedException("This action proposal requires its original battle context.");
        var memory = new DbzLotss.RemakeCore.Content.Effects.EffectVmMemory(owned.Memory.Bytes.Span);
        if (data.ActionResolverTargets[actor.CardId] == 0x8B7B && owned.PlayerRoster is { } roster)
            for (var i = 0; i < roster.Count; i++) OriginalCampaignRecords.WriteRecord(memory, 0xB00 + i * 32, BattleRecordSnapshot.FromRecord(roster[i]));
        var address = (side == BattleSide.Player ? 0xB00 : 0xE00) + owned.Slot * 32;
        OriginalCampaignRecords.WriteRecord(memory, address, BattleRecordSnapshot.FromRecord(actor));
        if (data.ActionResolverTargets[actor.CardId] == 0x8B7B)
        {
            // A no-proposal return retains the preceding affordability/cursor
            // Cost scratch. Reuse that owner, including failed/wrapped scans.
            memory.WriteByte(address + 0x12, 0); memory.WriteByte(address + 0x13, startingCursor); memory.WriteWord(0x1E, actor.CurrentKi);
            var selection = new OriginalBattleCardRefresh(data.CreateEffectData(), memory);
            if (selection.HasAffordableSkill(actor.CardId)) selection.SelectCursor(address);
        }
        memory.WriteByte(address + 0x12, index); memory.WriteByte(0xD81, playerGate);
        if (data.ActionResolverTargets[actor.CardId] == 0x8CA1)
        {
            if (owned.RandomState is not { } random)
                throw new NotSupportedException("Frieza's roster-dependent proposal requires the original full random state.");
            memory.WriteWord(0x2F, random.Attack); memory.WriteWord(0x31, random.Defense);
        }
        else memory.WriteByte(0x2F, latch);
        // 03:8CA1 scans the roster before drawing its five-way proposal;
        // 03:8E53 uses four entries without advancing RNG.
        // Reuse the WRAM materializer for39 expansion, failed affordability,
        // sticky D84 keys and byte-wrapped side-data indices.
        new OriginalBattleCardRefresh(data.CreateEffectData(), memory).Materialize(side == BattleSide.Player ? 0 : 1, owned.Slot * 32);
        var raw = (byte)memory.ReadByte(address + 0x12); var resolvedIndex = memory.ReadByte(0xD83);
        var action = new ActionListEntry(raw, raw, data.KiCost(raw), (byte)memory.ReadByte(address + 0x1D), (byte)memory.ReadByte(address + 0x1E));
        actor.ActionId = raw; actor.ActionMetadata = action.Metadata; actor.ActionScale = action.Scale;
        actor.Control = (byte)memory.ReadByte(address + 0x18);
        foreach (var a in new[] { 0xD83, 0xD84, 0x10, 0x10C1 }) owned.Memory.WriteByte(a, memory.ReadByte(a));
        if (data.ActionResolverTargets[actor.CardId] == 0x8B7B) owned.Memory.WriteWord(0x63, memory.ReadWord(0x63));
        if (owned.RandomState is { } updatedRandom && data.ActionResolverTargets[actor.CardId] == 0x8CA1)
            updatedRandom.RestoreSnapshot(new((ushort)memory.ReadWord(0x2F), (ushort)memory.ReadWord(0x31)));
        return new(resolvedIndex, cursor, true, action);
    }

    private static byte? ResolveSimpleOverride(ushort target, byte latch, BattleRecord actor, BattleSide side, OriginalOpposingHp? opposingHp) => target switch
    {
        // 03:8AFD/8B0F read the low HP byte in the enemy record at the
        // current Y offset. Player-side use needs that separate enemy context.
        0x8AFD when side == BattleSide.Opponent => (actor.CurrentHp & 255) < 20 ? (byte)0x0D : null,
        0x8B0F when side == BattleSide.Opponent => (actor.CurrentHp & 255) < 50 ? (byte)0x0D : null,
        // 03:8C62 compares the full enemy HP words, including equality.
        0x8C62 when side == BattleSide.Opponent => actor.CurrentHp <= (actor.MaxHp >> 1) ? (byte)0x2E : null,
        0x8C62 when side == BattleSide.Player && opposingHp is { } hp => hp.Hp <= (hp.MaxHp >> 1) ? (byte)0x2E : null,
        0x8C77 when side == BattleSide.Opponent => actor.CurrentHp <= (actor.MaxHp >> 1) ? (byte)0x2F : null,
        0x8C77 when side == BattleSide.Player && opposingHp is { } drainHp => drainHp.Hp <= (drainHp.MaxHp >> 1) ? (byte)0x2F : null,
        0x8AE3 or 0x8C9E => null,
        0x8AE6 => 0x39,
        0x8AF5 => 2,
        0x8AF9 => 0x40,
        0x8B13 => (latch & 1) != 0 ? (byte)0x10 : (byte)0x3B,
        0x8B6D => (latch & 1) != 0 ? (byte)0x39 : (byte)0x1C,
        0x8BD1 => 0x38,
        0x8BD6 => 0x3B,
        0x8BDB => 0x1C,
        0x8BE0 => 0x1F,
        0x8BE5 or 0x8C33 => 3,
        0x8BEA => 0x1A,
        0x8BF2 => (latch & 1) != 0 ? (byte)0x3F : (byte)0x1F,
        0x8C01 => (latch & 1) != 0 ? (byte)0x23 : (byte)0x24,
        0x8C10 => (latch & 1) != 0 ? (byte)0x1A : (byte)0x25,
        0x8C1F => (latch & 1) != 0 ? (byte)2 : (byte)0x1C,
        0x8C2E => 0x0A,
        0x8C38 => 0x2A,
        _ => throw new NotSupportedException($"Resolver ${target:X4} needs its original roster/state context connected.")
    };
}
