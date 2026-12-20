using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Actions;
using DbzLotss.RemakeCore.Battle.Events;
using DbzLotss.RemakeCore.Random;

namespace DbzLotss.RemakeGame;

// 05:865D..86BC. This follows the normal selection prepass; the caller
// retains the original action-list pointer used by the cursor helper.
internal sealed class OriginalPurpleCometSelection(OriginalEffectData data, EffectVmMemory memory)
{
    internal sealed record Change(int Enemy, int ActionListIndex, ActionListEntry Action, byte FlowFlags);

    internal static Change? Apply(OriginalGameData game, IReadOnlyList<BattleRecord> players, IReadOnlyList<BattleRecord> enemies,
        BattleActorRef actor, BattleActorRef target, byte action, int listOwner, OriginalRandomState random, OriginalBodySwitchExchangeState? owner)
    {
        if (action != 0x29) return null;
        var data = game.CreateEffectData();
        bool Present(int identity) => enemies.Any(e => BattleRecordFlags.HasPresent(e.SlotFlags) &&
            (data.ReadByte(0x0D8200 + (e.CardId & 127)) & 127) == identity);
        if (Present(0x2B) && Present(0x2E)) return null;
        var m = owner is null ? new EffectVmMemory(new byte[0x20000]) : new EffectVmMemory(owner.Memory.Bytes.Span);
        for (var i = 0; i < players.Count; i++) OriginalCampaignRecords.WriteRecord(m, 0xB00 + i * 32, BattleRecordSnapshot.FromRecord(players[i]));
        for (var i = 0; i < enemies.Count; i++) OriginalCampaignRecords.WriteRecord(m, 0xE00 + i * 32, BattleRecordSnapshot.FromRecord(enemies[i]));
        var pi = actor.Side == BattleSide.Player ? actor.Index : target.Index;
        var ei = actor.Side == BattleSide.Opponent ? actor.Index : target.Index;
        OriginalCampaignRecords.WriteRecord(m, 0x1400, BattleRecordSnapshot.FromRecord(players[pi]));
        OriginalCampaignRecords.WriteRecord(m, 0x1440, BattleRecordSnapshot.FromRecord(enemies[ei]));
        m.WriteByte(actor.Side == BattleSide.Player ? 0x1412 : 0x1452, action);
        m.WriteByte(0x14C2, actor.Side == BattleSide.Player ? 0 : 1); m.WriteWord(0x14C3, pi * 32); m.WriteWord(0x14C5, ei * 32);
        m.WriteByte(0x14C7, 0); m.WriteWord(0x2F, random.Attack); m.WriteWord(0x31, random.Defense);
        // Commit/materialization and extra-card refresh own the retained list.
        // Keep that owner even if its fighter has since been knocked out.
        m.WriteWord(0x1A, data.ReadWord(0x02B7D2 + listOwner * 2)); m.WriteByte(0x1C, 2);
        var changed = new OriginalPurpleCometSelection(data, m).Execute();
        if (changed != ei) throw new InvalidOperationException("Purple Comet reselection lost its opposing physical slot.");
        var address = 0xE00 + ei * 32; var next = enemies[ei]; var raw = (byte)m.ReadByte(address + 0x12);
        var entry = new ActionListEntry(raw, raw, game.KiCost(raw), (byte)m.ReadByte(address + 0x1D), (byte)m.ReadByte(address + 0x1E));
        if (!OriginalBattleExchange.SupportsAction(raw, owner is not null))
            throw new NotSupportedException($"Reselected enemy action ${raw:X2} still requires its original exchange route.");
        next.ActionId = raw; next.ActionCursor = (byte)m.ReadByte(address + 0x13); next.Control = (byte)m.ReadByte(address + 0x18);
        next.ActionMetadata = entry.Metadata; next.ActionScale = entry.Scale;
        random.RestoreSnapshot(new((ushort)m.ReadWord(0x2F), (ushort)m.ReadWord(0x31)));
        if (owner is not null) for (var a = 0; a < 0x20000; a++) owner.Memory.WriteByte(a, m.ReadByte(a));
        return new(ei, m.ReadByte(0xD83), entry, (byte)m.ReadByte(0x14C7));
    }

    internal int? Execute()
    {
        var active = (memory.ReadByte(0x14C2) & 1) == 0 ? 0x1400 : 0x1440;
        if (memory.ReadByte(active + 0x12) == 0) return null;
        if (memory.ReadByte(active + 0x12) == 0x29 && (!HasEnemy(0x2B) || !HasEnemy(0x2E)))
        {
            var offset = memory.ReadWord(0x14C5); var record = 0xE00 + offset; var control = memory.ReadByte(record + 0x18);
            var refresh = new OriginalBattleCardRefresh(data, memory); refresh.SelectCursor(record);
            memory.WriteByte(0, memory.ReadByte(record + 0x18) & 8);
            memory.WriteByte(record + 0x18, control | memory.ReadByte(0));
            if (memory.ReadByte(record + 0x12) == 0x29) memory.WriteByte(record + 0x12, 0);
            refresh.Materialize(1, offset);
            memory.WriteWord(0x1452, memory.ReadWord(record + 0x12)); memory.WriteWord(0x145D, memory.ReadWord(record + 0x1D));
            if (memory.ReadByte(0x1452) != 0) memory.WriteByte(0x14C7, memory.ReadByte(0x14C7) | 0x40);
            return offset / 32;
        }
        memory.WriteByte(0x14C7, memory.ReadByte(0x14C7) | 0x40); return null;
    }

    private bool HasEnemy(int identity)
    {
        memory.WriteByte(0, identity);
        for (var offset = 0; offset < 160; offset += 32)
            if ((memory.ReadByte(0xE00 + offset) & 0x40) != 0 &&
                (data.ReadByte(0x0D8200 + (memory.ReadByte(0xE01 + offset) & 127)) & 127) == identity) return true;
        return false;
    }
}
