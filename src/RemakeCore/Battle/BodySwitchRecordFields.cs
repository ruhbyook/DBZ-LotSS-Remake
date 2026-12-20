using DbzLotss.RemakeCore.Battle.Events;

namespace DbzLotss.RemakeCore.Battle;

internal static class BodySwitchRecordFields
{
    // $85:D292..D2D0 saves fixed player/opponent selectors and writes the
    // Ginyu body to $1400 even when the opponent initiated the effect.
    internal static (BattleActorRef Player, BattleActorRef Opponent) GetPlayerAndOpponent(
        BattleActorRef first, BattleActorRef second)
    {
        if (first.Side == second.Side)
            throw new ArgumentException("Body Switch requires a player and an opponent.", nameof(second));

        return first.Side == BattleSide.Player ? (first, second) : (second, first);
    }

    // $85:D28D staging and $1D:8BFC restoration exchange only +$00..+$0D
    // and the separate +$1B style byte. Tail fields belong to their record.
    // Both BP properties project the same three-byte body stat in the ROM.
    internal static void Exchange(BattleRecord first, BattleRecord second)
    {
        (first.SlotFlags, second.SlotFlags) = (second.SlotFlags, first.SlotFlags);
        (first.CardId, second.CardId) = (second.CardId, first.CardId);
        (first.Level, second.Level) = (second.Level, first.Level);
        (first.CurrentHp, second.CurrentHp) = (second.CurrentHp, first.CurrentHp);
        (first.CurrentKi, second.CurrentKi) = (second.CurrentKi, first.CurrentKi);
        (first.BaseBattlePower, second.BaseBattlePower) = (second.BaseBattlePower, first.BaseBattlePower);
        (first.EffectiveBattlePower, second.EffectiveBattlePower) = (second.EffectiveBattlePower, first.EffectiveBattlePower);
        (first.MaxHp, second.MaxHp) = (second.MaxHp, first.MaxHp);
        (first.MaxKi, second.MaxKi) = (second.MaxKi, first.MaxKi);
        (first.FavoriteCardStyle, second.FavoriteCardStyle) = (second.FavoriteCardStyle, first.FavoriteCardStyle);
    }
}
