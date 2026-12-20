namespace DbzLotss.RemakeRuntime;

public sealed class PcBattleRewardReceipt
{
    public byte Roll { get; set; }
    public int Experience { get; set; }
    // A pending victory keeps the rules used when it was awarded, even if
    // Studio edits the mod before the player finishes reading the receipts.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcModDropRule[]? Rules { get; set; }
    public int[] Drops { get; set; }=[];
    public int Cursor { get; set; }
    public int InventoryStart { get; set; }
    public int CombatEvents { get; set; }
}
public sealed partial class PcSession
{
    private static int OrdinaryReward(PcGameData data,PcSave state,PcBattleState battle)=>battle.LegacyRewardExperience??PcStockExperience.Sum(data,state,battle);
    private static int[] BattleDrops(PcContent content,PcSave state,PcBattleState battle,int roll,int xp,int start,PcModDropRule[]? rules)
    {
        var cards = rules != null ? content.ModStory!.RollDrops(state,battle,rules) :
            xp == 0 ? [] : content.Data.BattleDropChoices[battle.Encounter][roll];
        return cards.Take(24-start).ToArray();
    }
    private bool TryBeginBattleDrops()
    {
        var battle=State.Battle!;if(battle.RewardReceipt is not null)throw new InvalidOperationException("Confirm the current item receipt first.");
        var reward=OrdinaryReward(Data,State,battle);
        var rules = Content.ModStory?.RulesFor(State,battle);
        var roll = (byte)(State.AttackRandom&15);
        var drops = BattleDrops(Content,State,battle,roll,reward,State.Inventory.Count,rules);
        if (drops.Length == 0) return false;
        battle.RewardReceipt=new(){Rules=rules,Roll=roll,Experience=reward,Drops=drops,InventoryStart=State.Inventory.Count,CombatEvents=battle.Events.Count};
        ContinueBattleDrops();return true;
    }
    private void ContinueBattleDrops()
    {
        var battle=State.Battle!;var receipt=battle.RewardReceipt??throw new InvalidOperationException("No item receipt.");
        if(battle.EventCursor!=battle.Events.Count)throw new InvalidOperationException("Confirm the current item receipt first.");
        if(receipt.Cursor==receipt.Drops.Length){FinishOrdinaryVictory();return;}
        var item=receipt.Drops[receipt.Cursor++];State.Inventory.Add(new(item,0));
        battle.AppendEvent(new(0,false,0,0,item,false,false,PcBattleEventKind.ItemDrop));
    }
    private static void ValidateBattleDrops(PcContent content,PcSave state)
    {
        var battle=state.Battle;if(battle is null)return;var receipt=battle.RewardReceipt;
        if(receipt is null){if(battle.Events.Any(e=>e.Kind==PcBattleEventKind.ItemDrop))throw new InvalidDataException("Orphaned item receipt event.");return;}
        var data = state.ModEvent is { Id: {} key } e && content.ModStory?.Opponents.GetValueOrDefault((key,e.Step)) is {} custom
            ? custom.View.Value : content.Data;
        if((uint)battle.Encounter>=data.BattleDropChoices.Length||state.EnemyCardIdentities is not{Length:5}||battle.Enemies.Any(e=>e.FormationSlot is <0 or >4))throw new InvalidDataException("Invalid receipt encounter/formation.");
        if(state.Phase!=PcPhase.Victory||battle.RewardsGranted||state.Dialogue is not null||receipt.Roll>15||receipt.Roll!=(state.AttackRandom&15)||receipt.Experience<0||receipt.Experience!=OrdinaryReward(data,state,battle)||receipt.InventoryStart is <0 or >=24||receipt.Drops is null||receipt.Drops.Length==0||receipt.Cursor<1||receipt.Cursor>receipt.Drops.Length||receipt.CombatEvents<0||receipt.CombatEvents>battle.Events.Count||battle.EventCursor!=battle.Events.Count-1)throw new InvalidDataException("Invalid native battle drop owner.");
        if(state.Story?.Stage is PcStoryStage.OptionalTraining or PcStoryStage.NamekFirstFrieza or PcStoryStage.NamekThirdFrieza or PcStoryStage.NamekFinalFrieza or PcStoryStage.NamekChase or PcStoryStage.NamekGuards or PcStoryStage.NamekNail or PcStoryStage.KingKaiTraining||state.Story?.Gravity?.Phase==PcGravityPhase.Training||state.Story?.Piccolo?.Phase==PcNamekPiccoloPhase.Training)throw new InvalidDataException("Conflicting chapter reward owner.");
        if (receipt.Rules is {} rules)
        {
            if (content.ModStory == null || rules.Length == 0 || rules.Length > battle.Enemies.Count)
                throw new InvalidDataException("Invalid saved drop rules.");
            content.ModStory.ValidateDrops(content.Data,rules);
        }
        if(!receipt.Drops.SequenceEqual(BattleDrops(content,state,battle,receipt.Roll,receipt.Experience,receipt.InventoryStart,receipt.Rules))||state.Inventory.Count!=receipt.InventoryStart+receipt.Cursor||!state.Inventory.Skip(receipt.InventoryStart).SequenceEqual(receipt.Drops.Take(receipt.Cursor).Select(id=>new PcInventoryItem(id,0)))||battle.Events.Count!=receipt.CombatEvents+receipt.Cursor||battle.Events.Take(receipt.CombatEvents).Any(e=>e.Kind==PcBattleEventKind.ItemDrop)||!battle.Events.Skip(receipt.CombatEvents).SequenceEqual(receipt.Drops.Take(receipt.Cursor).Select(id=>new PcBattleEvent(0,false,0,0,id,false,false,PcBattleEventKind.ItemDrop))))throw new InvalidDataException("Invalid saved battle drop receipt.");
    }
}
