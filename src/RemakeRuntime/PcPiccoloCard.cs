namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private PcBattleItemResult BeginPiccoloCard(int slot,int target)
    {
        var item=State.Inventory[slot];var battle=State.Battle!;var enemy=battle.Enemies[target];
        State.CardUtility=new(){Item=29,Slot=slot,Attributes=item.Attributes,InventoryCount=State.Inventory.Count,Context=PcPhase.Battle,Map=State.Map,Room=State.RoomDoor,Encounter=battle.Encounter,Round=battle.Round,Phase=PcCardUtilityPhase.Waiting,OriginalHand=State.Hand.ToArray(),EnemyTarget=new(){Index=target,PhysicalSlot=enemy.FormationSlot,Identity=enemy.Id,Card=new(enemy.Attack,enemy.Defense,enemy.Style)}};
        return new(29,target,0,0,0,0);
    }
    private void TickPiccoloCard(PcCardUtilityState n)
    {
        // ED2E's confirmed phase2 is DD54/F150(48). Phase3 EDC6 writes
        // 0101 toE14/E15 and01 toE16,then uses that same48-tick wait.
        switch(n.Phase)
        {
            case PcCardUtilityPhase.Waiting:
                if(++n.Timer==48){n.Timer=0;n.Phase=PcCardUtilityPhase.AfterSwap;}return;
            case PcCardUtilityPhase.AfterSwap:
                var enemy=State.Battle!.Enemies[n.EnemyTarget!.Index];enemy.Attack=enemy.Defense=enemy.Style=1;
                if(++n.Timer==48){n.Timer=0;n.Phase=PcCardUtilityPhase.Consume;}return;
            case PcCardUtilityPhase.Consume:CompleteCardUtility();return;
            default:throw new InvalidDataException("Invalid Piccolo card phase.");
        }
    }
    private static void ValidatePiccoloCard(PcSave state,PcCardUtilityState n)
    {
        var target=n.EnemyTarget;
        if(state.Battle is not{} battle||n.Context!=PcPhase.Battle||target is null||(uint)target.Index>=battle.Enemies.Count||target.Card is not{} card||card.Attack is <1 or >8||card.Defense is <1 or >8||card.Style>7||n.Cursor!=0||!state.Hand.SequenceEqual(n.OriginalHand))throw new InvalidDataException("Invalid Piccolo card target.");
        var enemy=battle.Enemies[target.Index];
        var valid=n.Phase switch{PcCardUtilityPhase.Waiting or PcCardUtilityPhase.AfterSwap=>n.Timer is >=0 and <48,PcCardUtilityPhase.Consume=>n.Timer==0,_=>false};
        var changed=n.Phase==PcCardUtilityPhase.Consume||n.Phase==PcCardUtilityPhase.AfterSwap&&n.Timer>0;
        var expected=changed?new PcCard(1,1,1):card;
        if(!valid||enemy.FormationSlot!=target.PhysicalSlot||enemy.Id!=target.Identity||enemy.Hp<=0||enemy.Unavailable||!enemy.BattlePresent||new PcCard(enemy.Attack,enemy.Defense,enemy.Style)!=expected)throw new InvalidDataException("Invalid Piccolo card continuation.");
    }
}
