using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Battle.Power;
using DbzLotss.RemakeCore.Random;

namespace DbzLotss.RemakeRuntime;

public static class PcYajirobeSupport
{
    // 1D:8B7B: the ordinary selector (including ties) runs first. The helper
    // compares attack only, wins equality, and waits through a forced transfer.
    public static bool Wins(PcCard card,BattleRecord? ordinary,bool forcedTransfer=false)=>
        card.Attack!=0&&!forcedTransfer&&(ordinary is null||card.Attack>=ordinary.CardAttack);

    // 1D:8BDC is a transient zero-HP record, not a tenth party member.
    public static BattleRecord Actor(PcCard card,int physicalTarget)=>new()
    {
        SlotFlags=192,CardId=83,QueuedCardId=83,Level=5,BaseBattlePower=750,
        PriorityValue=4,CardAttack=card.Attack,CardDefense=card.Defense,Mode=card.Style,
        FavoriteCardStyle=1,Control=(byte)(128|physicalTarget),ActionMetadata=16,ActionScale=4
    };
    public static int Target(IReadOnlyList<BattleRecord> enemies,IReadOnlyList<int> formation,int wanted)
    {
        for(var step=0;step<5;step++)
        {
            var physical=(wanted+step)%5;
            for(var i=0;i<enemies.Count;i++)if(formation[i]==physical&&(enemies[i].SlotFlags&64)!=0)return i;
        }
        throw new InvalidDataException("Yajirobe has no present enemy target.");
    }
    public static void ApplyResult(BattleRecord target,BattleResultState result,int scenario,int bodyState=0)
    {
        // Effect6B's giant branch (1E:B8E7 -> B92E) always runs command67
        // before A435. A52E restores identity/BP and bypasses damage, even
        // when the ordinary helper accuracy calculation returned no hits.
        if (PcGiantForms.CutTail(target, 1)) return;
        PostDamageController.Apply(target,result,BattleSide.Opponent,scenarioId:scenario,bodySwitchState:bodyState);
        PcFriezaThreshold.Apply(target,result);
    }
    public static BattleResultState Calculate(PcGameData data,PcCard card,BattleRecord target,int scenario,byte staged,byte latch,byte repeat)
    {
        var actor=Actor(card,0);
        bool Flagged(byte id)=>(CardBattlePower.GetOriginalCardAttribute(id)&128)!=0;
        var power=CardBattlePower.CalculateEffectiveBattlePower(actor,Flagged)&0xFFFFFF;
        var defense=CardBattlePower.CalculateEffectiveBattlePower(target,Flagged)&0xFFFFFF;
        var hits=BattleResultAccumulator.Calculate(actor,target,power,defense,actor.ActionMetadata,latch,0,staged,repeat);
        var damage=DamageFormula.Calculate(new(){AttackerEffectiveBattlePower=power,DefenderEffectiveBattlePower=defense,
            AttackCardValue=actor.CardAttack,DefenseCardValue=target.CardDefense,DefenseRepeatCounter=repeat,
            AttackScale=actor.ActionScale,AttackScaleModifier=hits==0?1:0,DefenseScale=target.DefenseScale,
            TargetMaxHp=target.MaxHp,Entry=DamageFormulaEntry.ShiftBy3});
        var rank=damage.Rank;
        if((scenario&0xFE)==0x38&&CardBattlePower.GetOriginalCardClass(target.CardId)==15)rank&=1;
        else if(scenario==5)rank=staged<2?rank&1:staged==2?rank<2?1:3:rank;
        var flags=ActionPropertyFlagConsumer.Apply(data.Actions.Single(a=>a.Id==0).Flags,hits,rank);
        return BattleResultState.FromDamage(damage.Damage,flags.HitCount,flags.Rank);
    }
}

public sealed partial class PcSession
{
    private (PcCard Card,int Target)? PrepareYajirobeRound(OriginalRandomState random)
    {
        var battle=State.Battle!;if(battle.YajirobeTarget is not{} target)return null;
        battle.YajirobeTarget=null;
        // Original entry appends this after Moon, then clears request bit40.
        // If combat ends before selection, the returned card stays in stock.
        State.Inventory.Add(new(18,128));
        var card=random.GenerateBattlerCard(Data.Actor(83).CardPolicy,Data.CardProfiles,Data.CardStyles);
        return(new(card.Attack,card.Defense,card.Mode),target);
    }
    private void ResolveYajirobe(BattleRecord[] players,BattleRecord[] enemies,PcCard card,int wanted,OriginalRandomState random)
    {
        var battle=State.Battle!;
        var latch=random.AttackByte;
        if(State.Inventory.Count==0||State.Inventory[^1].Id!=18)throw new InvalidDataException("Yajirobe is missing his round-entry card.");
        State.Inventory.RemoveAt(State.Inventory.Count-1);
        var at=PcYajirobeSupport.Target(enemies,battle.Enemies.Select(e=>e.FormationSlot).ToArray(),wanted);var target=enemies[at];
        var repeated=new RepeatedTargetState(battle.RepeatedSide,battle.RepeatedTarget,battle.RepeatedCount)
            .Select(0,0,checked((ushort)(battle.Enemies[at].FormationSlot*32)));
        battle.RepeatedSide=repeated.Side;battle.RepeatedTarget=repeated.TargetRecordOffset;battle.RepeatedCount=repeated.Count;
        var result=PcYajirobeSupport.Calculate(Data,card,target,battle.Encounter,(byte)battle.RaditzStage,latch,repeated.Count);
        battle.RetainedAttackModifier=0;var hp=target.CurrentHp;var displayIdentity=target.CardId;
        var helper = PcYajirobeSupport.Actor(card,battle.Enemies[at].FormationSlot);
        var capturedPlayers = players.Select(row => BattleRecordSnapshot.FromRecord(row).ToRecord()).ToArray();
        var capturedEnemies = enemies.Select(row => BattleRecordSnapshot.FromRecord(row).ToRecord()).ToArray();
        PcYajirobeSupport.ApplyResult(target,result,battle.Encounter,State.Story?.GinyuSolo?.BodyState??0);
        if((target.SlotFlags&64)==0)battle.Enemies[at].BodyFlags=target.SlotFlags;
        battle.AppendEvent(new(-1,false,at,0,hp-target.CurrentHp,result.HitCount==0,target.CurrentHp==0,PcBattleEventKind.YajirobeSupport));
        RecordYajirobeSupportVisual(displayIdentity,result);
        CaptureNativeHelper(capturedPlayers,capturedEnemies,at,helper,result,latch,repeated.Count,target,
            random.Attack,random.Defense);
        // A held Raditz KO removes Goku. A nonlethal helper strike does not
        // run the ordinary attack's half-damage, counter or follow-up path.
        if(target.CurrentHp==0&&battle.RaditzStage==PcRaditzStage.Held&&battle.Holder is{} holder)
        {
            var goku=players[holder];var before=goku.CurrentHp;PostDamageController.ApplyKoCleanup(goku);
            battle.AppendEvent(new(holder,false,holder,0,before,false,true,PcBattleEventKind.Sacrifice));
        }
        // Effect6B finishes directly: no party copyback, Ki debit, progression,
        // refresh, counter/follow-up or extra RNG advance for this zero-HP actor.
    }
    private static void ValidateYajirobe(PcBattleState battle)
    {
        if(battle.YajirobeTarget is <0 or >4)throw new InvalidDataException("Invalid pending Yajirobe target.");
        var events=battle.Events.Where(e=>e.Kind==PcBattleEventKind.YajirobeSupport).ToArray();
        if(events.Length>1||events.Any(e=>e.Actor!=-1||e.EnemyActor||(uint)e.Target>=battle.Enemies.Count||e.Action!=0||e.Damage is < -65535 or >65535||e.Missed&&(e.Damage!=0||e.Ko)))
            throw new InvalidDataException("Invalid Yajirobe support presentation.");
    }
}
