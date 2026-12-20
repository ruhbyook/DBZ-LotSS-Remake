using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Power;

namespace DbzLotss.RemakeRuntime;

public enum PcGohanReaction { None, Fear, Rage }
public static class PcGohanReactions
{
    // 05:AC26: only the first ready base-class9 record can seed the round.
    // Triggered fear/rage persists as high bits; lower conditions are rescanned
    // until that first reaction, then discarded at the next round entry.
    public static byte Prepare(byte previous, IReadOnlyList<BattleRecord> players, IReadOnlyList<BattleRecord> enemies)
    {
        var state = (byte)(previous & 0xC0);
        if (state != 0) return state;
        var gohan = players.FirstOrDefault(p => (p.SlotFlags & 64) != 0 && CardBattlePower.GetOriginalCardClass(p.CardId) == 9);
        if (gohan is null || gohan.Control < 128) return 0;
        if (gohan.Level >= 11) state |= 16;
        var threshold = gohan.BaseBattlePower * 10;
        if (threshold < 0x1000000 && enemies.Any(e => (e.SlotFlags & 64) != 0 && e.BaseBattlePower >= threshold)) state |= 1;
        if (players.Any(p => (p.SlotFlags & 64) != 0 && p.CurrentHp < 20 && p.CurrentHp * 10 < p.MaxHp)) state |= 2;
        return state;
    }
    // 05:860A/8DAE: fear skips this selected attack, but still completes the
    // turn and pays its chosen Ki cost. Rage resumes that same attack.
    public static PcGohanReaction Select(BattleRecord actor, bool enemy, ref byte state)
    {
        if (enemy || actor.HasStatusSkip || CardBattlePower.GetOriginalCardClass(actor.CardId) != 9 || state >= 64 || (state & 3) == 0)
            return PcGohanReaction.None;
        var reaction = (state & 16) == 0 ? PcGohanReaction.Fear : PcGohanReaction.Rage;
        state |= (byte)(reaction == PcGohanReaction.Fear ? 128 : 64);
        return reaction;
    }
    // 05:BB89 doubles the byte attack scale after the modifier's two ADCs.
    public static bool DoublesScale(BattleRecord actor, bool enemy, byte state) => !enemy && (state & 64) != 0 && CardBattlePower.GetOriginalCardClass(actor.CardId) == 9;
    public static bool ValidState(byte state) => state is 0 or 1 or 2 or 3 or 16 or 17 or 18 or 19 or 64 or 81 or 82 or 83 or 128 or 129 or 130 or 131;
}
