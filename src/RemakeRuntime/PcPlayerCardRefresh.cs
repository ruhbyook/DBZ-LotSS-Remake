using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Actions;
using DbzLotss.RemakeCore.Random;

namespace DbzLotss.RemakeRuntime;

public static class PcPlayerCardRefresh
{
    // 05:A056/A0C6: manual player's extra action. The source can choose a Ki
    // list entry before materialization, even with the automatic resolver off.
    // Goku58 keeps his separate charge/rescan owner; ordinary players share this.
    public static ActionListEntry Refresh(PcGameData data, BattleRecord actor, OriginalRandomState random)
    {
        var info=data.Actor(actor.CardId);
        var card=random.GenerateBattlerCard(info.CardPolicy,data.CardProfiles,data.CardStyles);
        actor.CardAttack=card.Attack;actor.CardDefense=card.Defense;actor.Mode=card.Mode;
        actor.Control=(byte)((actor.Control&0xF0)|7|(actor.Mode==7||actor.Mode==actor.FavoriteCardStyle?8:0));
        actor.SlotFlags&=0xEF;
        var slot=0;var selectors=info.Skills.Select(s=>s.Selector).ToArray();
        if(actor.Mode==5&&OriginalActionCursor.HasAffordableSkill(selectors,data.Combat.RawSelectorCosts,actor.CurrentKi))
        {
            var profile=data.Combat.SelectorProfiles[actor.CardId];
            var choice=OriginalActionCursor.Select(profile,data.Combat.SelectorSchedules[profile],actor.ActionCursor,selectors,data.Combat.RawSelectorCosts,actor.CurrentKi);
            slot=choice.ListIndex;actor.ActionCursor=choice.NextCursor;
        }
        var action=data.ResolveAction(actor.CardId,slot,actor.CardAttack);
        if(action.ActionId is 0x12 or 0x1C or 0x23 or 0x27)actor.Control|=8;
        return action;
    }
}
