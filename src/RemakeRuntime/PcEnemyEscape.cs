using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Actions;
using DbzLotss.RemakeCore.Battle.Power;
using DbzLotss.RemakeCore.Random;
namespace DbzLotss.RemakeRuntime;

public static class PcEnemyEscape
{
    // Resolved105 actor policies from0D:83D9. These are game rules,not code or
    // a cartridge address space. Both nibble branches remain explicit.
    public static byte Policy(int identity)=>identity switch
    {
        5 or 26=>0x44,18 or 21=>0x15,19 or 23=>0x35,20=>0x56,22=>0x55,
        25 or 33=>0x22,28=>0x33,29=>0x66,32 or 45=>0x77,38 or 39=>0x34,
        60 or 82 or 83 or 84 or 97=>0,>=0 and <105=>0x88,
        _=>throw new ArgumentOutOfRangeException(nameof(identity))
    };
    public static bool Attempts(BattleRecord actor,IReadOnlyList<BattleRecord> players,IReadOnlyList<BattleRecord> enemies,int round,byte latch,byte aliasedPowerHigh)
    {
        var packed=Policy(actor.CardId);var policy=((latch&64)!=0?packed>>4:packed)&15;
        switch(policy)
        {
            case 0:case 8:return false;
            case 1:return unchecked((byte)round)>=3;
            // BC A1/A5 write multiplication registers. Completed multiplication
            // leaves the final multiplier (maxHP high byte) in RDDIV.
            case 2:case 3:return actor.CurrentHp<((actor.MaxHp>>8)&255)&&(latch&3)==0;
            case 4:return actor.CurrentKi==0;
            case 5:case 6:
                var ally=players.FirstOrDefault(p=>(p.SlotFlags&64)!=0&&(policy==6||CardBattlePower.GetOriginalCardClass(p.CardId)==15));
                if(ally is null)return false;
                var borrow=(ally.BaseBattlePower&65535)<(actor.BaseBattlePower&65535)?1:0;
                return aliasedPowerHigh-(actor.BaseBattlePower>>16)-borrow>=0&&(latch&(policy==6?3:1))==0;
            case 7:return enemies.Count(p=>p.CurrentHp>0)!=enemies.Count(p=>(p.SlotFlags&64)!=0)&&(latch&1)==0;
            default:throw new InvalidDataException("Unknown enemy escape policy.");
        }
    }
}

public sealed partial class PcSession
{
    private void ResolveEnemyEscape(BattleRecord[] players,BattleRecord[] enemies,int index,int targetIndex,OriginalRandomState random,IReadOnlyDictionary<int,ActionListEntry> selected)
    {
        var battle=State.Battle!;var enemy=enemies[index];var latch=random.AttackByte;
        var pursuer=Array.FindIndex(players,p=>(p.SlotFlags&64)!=0&&CardBattlePower.GetOriginalCardClass(p.CardId)==15);
        battle.AppendEvent(new(index,true,index,0,0,false,false,PcBattleEventKind.EscapeAttempt));
        var pursued=pursuer>=0&&(CardBattlePower.GetOriginalCardAttribute(players[pursuer].CardId)&128)==0&&latch<128;
        CaptureNativeEscapeAttempt(players,enemies,index,targetIndex,pursuer,pursued,random);
        if(!pursued)
        {
            enemy.SlotFlags&=0xBF;enemy.Control|=0x70;battle.EscapedSlots.Add(index);
            battle.AppendEvent(new(index,true,index,0,0,false,false,PcBattleEventKind.EnemyEscape));return;
        }
        enemy.Control=0xF0;var actor=players[pursuer];actor.ActionId=0;
        var queued=selected.GetValueOrDefault(pursuer)??Data.ResolveAction(actor.CardId,0,actor.CardAttack);
        ApplyAttack(players,enemies,pursuer,false,index,new(queued.SelectorKey,0,0,queued.Metadata,queued.Scale),latch,240,battle.RetainedAttackModifier,pursuit:true,skillRandom:random);
        // Flow flag01 skips Ki and exhausts the pursuer's queued action.
        actor.Control|=0x70;
    }
    private static void ValidateEnemyEscape(PcSave state)
    {
        if(state.Battle is not{} battle)return;
        if(battle.EscapedSlots.Any(i=>(uint)i>=battle.Enemies.Count||battle.Enemies[i].Hp<=0)||
            battle.Enemies.Where((e,i)=>e.Unavailable!=battle.EscapedSlots.Contains(i)).Any())
            throw new InvalidDataException("Invalid retained enemy escape.");
    }
}
