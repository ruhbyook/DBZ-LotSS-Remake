using DbzLotss.RemakeCore.Battle;

namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    // The base campaign stores only identities 0..12. Project heroes keep their
    // earned levels, forms and KO state in the project roster until a scripted return.
    private void StoreFallenFighter(PcFighter stored)
    {
        var roster = stored.Curve >= 128 ? State.ModReserve ??= [] : State.StoredParty;
        roster.RemoveAll(old => old.Curve == stored.Curve);
        roster.Add(stored);
    }

    private void CleanupOrdinaryVictory()=>CleanupFieldBattleReturn(highFlagsOnly:true);

    private void CleanupFieldBattleReturn(bool highFlagsOnly)
    {
        // Ordinary rewards finish XP first, then 05:97C9 requests scene zero.
        // 00:8B7A calls 06:E837 and 03:EF29 before releasing field control.
        // Chapter-specific exits retain their existing owners and ordering.
        var removed = new HashSet<PcFighter>();
        foreach (var fighter in State.Party)
        {
            // Victory97C9 first keeps C0; successful planning Run98BC goes
            // directly to scene zero, so its field cleanup retains C7.
            var physicalFlags=fighter.ToRecord(Data).SlotFlags;
            var flags=highFlagsOnly?BattleRecordFlags.KeepHighFlagsOnly(physicalFlags):(byte)(physicalFlags&0xC7);
            if (BattleRecordFlags.HasPresent(flags))
            {
                fighter.BattleDefense = null;
                fighter.BattleFavorite = null;
                var identity = fighter.RosterIdentity ?? fighter.Curve;
                if (identity == 7 && fighter.Level < 17) fighter.Level = 17;
                if (fighter.Id == 84)
                {
                    // The level-zero guest constructor has no favorite field.
                    // 06:E8EE nevertheless reloads its actor-table favorite.
                    fighter.BattleFavorite = checked((byte)Data.Actor(84).Favorite);
                    if (fighter.BattleRage is not null) fighter.BattleRage = 1;
                }
                else if (identity is { } curve)
                {
                    // 02:C13B aliases fixed companions 8/9/10 to curve zero.
                    // Their field Rage can differ from the fixed actor default.
                    var fixedCompanion = curve is >= 8 and <= 10;
                    var row = Data.Curves.SingleOrDefault(c => c.Id == (fixedCompanion ? 0 : curve))?
                        .Levels.SingleOrDefault(l => l.Level == fighter.Level);
                    if (row is not null && (fixedCompanion || identity != fighter.Curve || fighter.BattleRage is not null))
                        fighter.BattleRage = checked((byte)row.Rage);
                }
            }
            if (fighter.BodyFlags is not null) fighter.BodyFlags = flags;
            fighter.Status = 0;
            fighter.QueuedAction = 0;
            fighter.ActionCursor = 0;
            // StatusGate belongs to separate battle scratch, not this field
            // record cleanup. Do not replace it with an inferred reset here.
            if ((flags&0xC0) == BattleRecordFlags.HighMarker && fighter.Curve is not null)
            {
                var storageIdentity = fighter.RosterIdentity ?? fighter.Curve.Value;
                var physicalRage = fighter.ToRecord(Data).PriorityValue;
                fighter.Unavailable = true;
                removed.Add(fighter);
                var stored = CloneFighter(fighter);
                // 03:EF29 uses physical +1C, even when a borrowed body's
                // native curve hint differs. Stored Curve is the slot key.
                if (stored.Curve != storageIdentity) stored.BattleRage ??= physicalRage;
                stored.Curve = stored.RosterIdentity = storageIdentity;
                StoreFallenFighter(stored);
            }
        }
        State.Party.RemoveAll(removed.Contains);
        // Field re-entry refreshes usability, preserving each card's parallel
        // state (including a partially used Porunga) and physical stock order.
        State.Inventory = State.Inventory.Select(item =>
        {
            var attributes = Data.Items.Single(i => i.Id == item.Id).Attributes;
            return item with { Attributes = (byte)(attributes | ((attributes & 0xC0) == 0x80 ? 1 : 0)) };
        }).ToList();
    }
}
