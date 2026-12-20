using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Power;
namespace DbzLotss.RemakeRuntime;

// 03:8683/85F0: ready original roster0, level47+, final group56 and an
// actual loss from the starting party. The last growth row is absolute here.
public static class PcFinalGokuForm
{
    // 05:8772..87B1 runs before the selected actor's move, including a
    // status-skipped move. A KO from another turn only sets the pending mask.
    public static bool Requests(BattleRecord actor,int encounter,byte knockoutMask) =>
        encounter is 86 or 110 && CardBattlePower.GetOriginalCardClass(actor.CardId)==0 &&
        actor.FavoriteCardStyle!=6 && actor.Level>=47 && knockoutMask!=0;

    public static byte KnockoutBit(byte identity) => CardBattlePower.GetOriginalCardClass(identity) switch
    { 9=>1,1=>2,15=>4,10=>8,11=>16,12=>32,13=>64,_=>0 };

    public static int Apply(PcGameData data,IReadOnlyList<BattleRecord> players,int initialCount,int encounter=86,int? physicalCount=null)
    {
        var index=Enumerable.Range(0,players.Count).FirstOrDefault(i=>players[i].SlotFlags>=192&&players[i].OriginalRosterIndex==0,-1);
        if(index<0||players[index].Level<47||encounter!=86)return -1;
        if((physicalCount??players.Count)>=initialCount&&players.Count(p=>p.SlotFlags>=192)>=initialCount)return -1;
        var p=players[index];var row=data.Curves.Single(c=>c.Id==0).Levels.Single(l=>l.Level==data.Combat.LevelCaps[0]+1);
        p.CardId=59;p.Level=(byte)row.Level;p.BaseBattlePower=row.Bp;p.MaxHp=p.CurrentHp=row.Hp;p.MaxKi=p.CurrentKi=row.Ki;p.PriorityValue=(byte)row.Rage;
        p.Defense=p.DefenseScale=data.Actor(59).Defense;p.FavoriteCardStyle=6;p.SlotFlags&=0xD9;
        p.EffectiveBattlePower=CardBattlePower.CalculateEffectiveBattlePower(p);return index;
    }
}
public sealed partial class PcSession
{
    private bool TryFinalGokuForm(BattleRecord[] players,BattleRecord[] enemies,int actor,int target,
        DbzLotss.RemakeCore.Random.OriginalRandomState random,byte latch)
    {
        if(State.Story?.FinalFrieza is not{Phase:PcFinalFriezaPhase.Battle,Transformed:false} n||
            !PcFinalGokuForm.Requests(players[actor],State.Battle!.Encounter,n.KnockoutMask??0))return false;
        var active=players[actor];var from=active.CardId;var mask=n.KnockoutMask!.Value;
        var nativeTransform=CaptureNativeSuperSaiyan(players,enemies,actor,target,mask,random,latch);
        TurnControl.ConsumeStatusTurn(active);
        // Effect68 consumes every pending death bit through caption11E,
        // even when its later stat callback refuses a fully revived party.
        n.KnockoutMask=0;
        var index=PcFinalGokuForm.Apply(Data,players,n.InitialPartyCount);
        // The request clears charging/Kaio-Ken even if the later source
        // callback cannot grant stats (for example, the party was revived).
        State.Battle!.SpiritBomb=null;State.Party[actor].Kaioken=null;
        if(index>=0)
        {
            var goku=players[index];var fighter=State.Party[index];fighter.Kaioken=null;fighter.PowerCard=null;
            fighter.BattlePowerBackup=goku.BaseBattlePower;fighter.BattleRage=goku.PriorityValue;n.Transformed=true;
        }
        // 05:92C9 consumes Goku's remaining order without a skill Ki debit,
        // damage calculation, progress roll or card refresh for that order.
        active.Control|=0x70;State.Battle.AppendEvent(new(actor,false,target,0,0,false,false,PcBattleEventKind.SuperSaiyan));
        (State.Battle.SuperSaiyanVisuals??=[]).Add(State.Battle.Events.Count-1,new(from,mask));
        if(nativeTransform is not null)
            (State.Battle.NativeSkills??=[]).Add(State.Battle.Events.Count-1,nativeTransform);
        return true;
    }
}
