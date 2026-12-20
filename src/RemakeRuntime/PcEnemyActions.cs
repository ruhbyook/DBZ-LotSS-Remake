using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Actions;

namespace DbzLotss.RemakeRuntime;

// Explicit translations including03:8AE6,03:8AF5,03:8AFD,03:8B6D and03:8B7B,rejected proposals'
// side-data index changes. No original runtime or instruction execution.
public static class PcEnemyActions
{
    public static bool Supports(int id)=>id is 2 or 4 or 52 or 5 or 7 or 8 or 18 or 19 or 20 or 21 or 22 or 23 or 26 or 28 or 32 or 34 or 35 or 36 or 103 or 25 or 33 or 42 or 45 or 48 or 6 or 14 or 15 or 16 or 17 or 24 or 27 or 29 or 30 or 31 or 37 or 38 or 39 or 40 or 41 or 43 or 44 or 46 or 47 or 49 or 50 or 51 or 53 or 54 or 55 or 56 or 75 or 98 or 99 or 100 or 104;
    public static ActionListEntry Resolve(PcGameData data,BattleRecord actor,byte latch,bool giantParty=false)
    {
        byte once=0;return ResolveWithState(data,actor,latch,ref once,0,giantParty);
    }
    public static ActionListEntry ResolveWithState(PcGameData data,BattleRecord actor,byte latch,ref byte once,int formation,bool giantParty=false,int? proposalSlot=null)
    {
        var result=ResolveCore(data,actor,latch,giantParty,ref once,formation,proposalSlot);actor.ActionId=result.ActionId;actor.ActionMetadata=result.Metadata;actor.ActionScale=result.Scale;
        if(result.ActionId is 18 or 28 or 35 or 39)actor.Control|=8;return result;
    }
    // A queued player Auto card already ran03:8E7B during card assignment.
    // Reuse the same proposal/rescan owner without consuming a second cursor.
    public static ActionListEntry ResolveSelected(PcGameData data, BattleRecord actor, byte latch,
        ref byte once, int formation, int listIndex, bool giantParty = false,
        int? proposalSlot = null, byte? sourceSlotMask = null)
    {
        return ResolveCore(data, actor, latch, giantParty, ref once, formation, proposalSlot,
            listIndex, sourceSlotMask);
    }

    private static ActionListEntry ResolveCore(PcGameData data,BattleRecord actor,byte latch,bool giantParty,ref byte once,int formation,int? proposalSlot,
        int? selectedListIndex = null, byte? sourceSlotMask = null)
    {
        if(!Supports(actor.CardId))throw new ArgumentException("Enemy resolver is not ported.");
        if(actor.Mode!=5)return data.ResolveEnemyAction(actor.CardId,0,actor.CardAttack,actor.Mode);
        var skills=data.Actor(actor.CardId).Skills;var selectors=skills.Select(s=>s.Selector).ToArray();var slot=selectedListIndex??0;byte resolverScratch=selectedListIndex is{} selected?selectors[selected]:selectors.Length>1?selectors[1]:(byte)0;
        if(selectedListIndex is null&&OriginalActionCursor.HasAffordableSkill(selectors,data.Combat.RawSelectorCosts,actor.CurrentKi))
        {
            var profile=data.Combat.SelectorProfiles[actor.CardId];
            var chosen=OriginalActionCursor.Select(profile,data.Combat.SelectorSchedules[profile],actor.ActionCursor,selectors,data.Combat.RawSelectorCosts,actor.CurrentKi);
            slot=chosen.ListIndex;actor.ActionCursor=chosen.NextCursor;resolverScratch=selectors[slot];
        }
        var variant=ActionVariantExpander.Expand(selectors[slot],actor.CardAttack);var side=slot+variant.SideDataIndexDelta;
        var initial=data.ResolveAction(actor.CardId,slot,actor.CardAttack);
        var proposal=(actor.CardId is 2 or 4 or 52 or 5 or 18 or 19 or 20 or 21 or 22 or 23 or 26 or 28 or 32 or 34 or 35 or 36 or 103?1:actor.CardId==7?(actor.CurrentHp&255)<50?3:-1:actor.CardId==8?(latch&1)!=0?3:1:actor.CardId==25?1:actor.CardId==33?(latch&1)!=0?1:2:actor.CardId is 42 or 45?1:actor.CardId==48?-1:actor.CardId is 56 or 75?proposalSlot??throw new ArgumentException("Final Frieza requires full random/party context."):actor.CardId==104?new[]{1,4,5,6}[latch&3]:actor.CardId==38?(latch&1)!=0?1:2:actor.CardId==39?(latch&1)!=0?1:2:actor.CardId==41?(latch&1)!=0?1:2:actor.CardId==44?1:actor.CardId==50?actor.CurrentHp<=(actor.MaxHp>>1)?2:-1:actor.CardId is 47 or 51?-1:actor.CardId is 49 or 98?actor.CurrentHp<=(actor.MaxHp>>1)?4:-1:actor.CardId is 27 or 29 or 30 or 37 or 40 or 43 or 46 or 44 or 53 or 54 or 55 or 100?-1:actor.CardId is 24 or 31 or 99?1:actor.CardId is 16 or 17?1:actor.CardId==15?giantParty?6:actor.CurrentKi<50?8:-1:actor.CardId==6?(actor.CurrentHp&255)<20?2:-1:(latch&1)!=0?1:4);
        if(actor.CardId is 47 or 51)
        {
            // Jeice3 installs a descending slot mask; Gur2 instead reads
            // the raw selector left in shared scratch by the affordability scan.
            var bit=actor.CardId==47?sourceSlotMask??(0x80>>formation):resolverScratch;
            if((once&bit)==0){once|=(byte)bit;if(actor.CurrentHp<=(actor.MaxHp>>1))proposal=actor.CardId==47?3:2;}
        }
        if(proposal>=0)
        {
            // 02:BE88 has six selectors. Hidden46 is found at rescan slot9;
            // wrapped side-data offsets16/31 yield metadata0/scale14.
            var proposed=actor.CardId==98?new ActionListEntry(46,46,data.Actions.Single(a=>a.Id==46).KiCost,0,14):data.ResolveAction(actor.CardId,proposal,actor.CardAttack);
            // Expansion happens before the proposal's Ki affordability test.
            if(actor.CardId is 52 or 18 or 21 or 28 or 32 or 25)side+=ActionVariantExpander.Expand(0x38,actor.CardAttack).SideDataIndexDelta;
            if(actor.CardId is 2 or 34 or 35 or 36 or 103 or 14 or 24 or 31 or 99 or 104&&proposal==1||actor.CardId==56&&skills[proposal].Selector==0x39)side+=ActionVariantExpander.Expand(0x39,actor.CardAttack).SideDataIndexDelta;
            if(actor.CardId==19||actor.CardId==8&&proposal==1)side+=ActionVariantExpander.Expand(0x3B,actor.CardAttack).SideDataIndexDelta;
            if(proposed.KiCost<=actor.CurrentKi)
            {
                // Materialize retains an expanded initial selector in D84 when
                // Vegeta proposes a fixed action; its side-data rescan uses that
                // retained base selector, even though the accepted action differs.
                var entry=actor.CardId is 7 or 8 or 15 or 47 or 49 or 98 or 56 or 75&&initial.SelectorKey is >=0x38 and <=0x3E&&!(actor.CardId==56&&skills[proposal].Selector==0x39)?skills.First(s=>s.Selector==initial.SelectorKey):actor.CardId==98?new PcSkill(9,46,0,14,0):skills[proposal];
                return new(entry.Selector,proposed.ActionId,proposed.KiCost,entry.Metadata,entry.Scale);
            }
        }
        var fallback=skills[side];return new(initial.SelectorKey,initial.ActionId,initial.KiCost,fallback.Metadata,fallback.Scale);
    }
}
