using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Actions;
using DbzLotss.RemakeCore.Battle.Power;
namespace DbzLotss.RemakeRuntime;

// Source05:865D checks physical present bits through0D8200, not names/HP.
// A cleared partner record forces the selected enemy's original cursor rescan.
public static class PcPurpleCometRules
{
 public static bool PartnersPresent(IReadOnlyList<BattleRecord> enemies)
 {
  bool Has(int identity)=>enemies.Any(e=>(e.SlotFlags&64)!=0&&(CardBattlePower.GetOriginalCardAttribute((byte)(e.CardId&127))&127)==identity);
  return Has(43)&&Has(46);
 }
 public static int SelectReplacement(PcGameData data,BattleRecord enemy,int listOwner)
 {
  var selectors=data.Actor(listOwner).Skills.Select(s=>s.Selector).ToArray();var profile=data.Combat.SelectorProfiles[enemy.CardId];
  var choice=OriginalActionCursor.Select(profile,data.Combat.SelectorSchedules[profile],enemy.ActionCursor,selectors,data.Combat.RawSelectorCosts,enemy.CurrentKi);
  enemy.ActionCursor=choice.NextCursor;return choice.ListIndex==41?0:choice.ListIndex;
 }
}
