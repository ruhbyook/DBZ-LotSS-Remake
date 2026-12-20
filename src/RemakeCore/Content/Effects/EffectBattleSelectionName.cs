namespace DbzLotss.RemakeCore.Content.Effects;

// The message decision reads immutable selected rows. Gameplay already owns
// repeated-target counters and any group/control flag changes.
public static class EffectBattleSelectionName
{
    public static ushort Resolve(IEffectGraphicsData data, EffectOrdinarySkillInput input)
    {
        ArgumentNullException.ThrowIfNull(data);
        ArgumentNullException.ThrowIfNull(input);
        var actor = input.HelperSupport?.Actor.Snapshot ?? (input.EnemyAttacks ? input.Enemies : input.Party)
            .Single(row => row.Index == (input.EnemyAttacks ? input.SelectedEnemyIndex : input.SelectedPlayerIndex))
            .Snapshot;
        if (input.Action != 0) return data.ReadByte(0x1D8E3A + input.Action);
        var others = input.EnemyAttacks ? input.Party : input.Enemies;
        var count = others.Count(row => (row.Snapshot.SlotFlags & 0x40) != 0 &&
            (!input.EnemyAttacks || row.Snapshot.Control >= 0x80));
        var grouped = (input.Result.FlowFlags & 4) != 0;
        var message = grouped ? 0x97 : (input.Result.FlowFlags & 0x80) != 0 ? 0x5D : 0;
        var style = actor.Mode;
        var flags = style == 7 || style == actor.FavoriteCardStyle ? style == 6 ? 8 : 16 : 0;
        if ((actor.SlotFlags & 0x10) != 0) flags |= 4;
        if ((actor.SlotFlags & 0x24) == 0x20) flags |= 2;
        if ((actor.SlotFlags & 0x24) == 0x24) flags |= 1;
        if (flags != 0)
        {
            var index = 0;
            while (index < 23 && data.ReadByte(0x1D8DF4 + index) != flags) index++;
            var offset = index * 2 + (!grouped && count < 2 ? 1 : 0);
            var selected = data.ReadByte(0x1D8E0B + offset);
            if (selected != 0xFF) message = selected;
        }
        return (ushort)message;
    }
}
