namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private PcWorldObject SearchObjectAppearance(PcWorldObject o)
    {
        var changed=State.SearchObjects is{} changes&&changes.Map==State.Map&&changes.Opened.Contains(o.Id);
        if(o.Type!=15||!changed&&!(o.ConsumedFlag is{} flag&&QuestFlag(flag)))return o;
        var images=Data.Search?.OpenedImages;
        return images is not{Length:2}?o:o with{Type=16,Image=images[Data.Map(State.Map).PlayerGroup==0?0:1]};
    }
    private bool TrySearchObject()
    {
        if(Data.Search is not{} catalog)return false;
        var point=InteractionPoint(State.Facing);
        var obj=VisibleObjects.FirstOrDefault(o=>o.Id is >=160 and <=210&&Overlaps(point.X,point.Y,o.X,o.Y,12,12));
        if(obj is null)return false;
        // Completed cave variants retain the same empty mechanism prompt.
        if(obj.Id==175&&IsNamekCrankPromptMap(State.Map,QuestFlag(0)))return TrySearchNamekCrank();
        var rule=catalog.Objects.Single(o=>o.Id==obj.Id);
        var n=new PcSearchState{Object=obj.Id,Map=State.Map,X=State.X,Y=State.Y,Facing=State.Facing,Item=rule.Item};
        switch(rule.Preparation)
        {
            case PcSearchPreparation.DamageTrap:
                var at=State.AttackRandom&7;n.TrapRank=new[]{1,1,1,2,2,3,4,5}[at];n.TrapDamage=new[]{10,10,10,20,20,30,40,50}[at];break;
            case PcSearchPreparation.Theft:
                var slot=State.Inventory.FindIndex(i=>(i.Attributes&4)==0);
                if(State.Inventory.Count==0){n.EmptyTheft=true;n.StolenSlot=0;n.StolenEntry=new(0,0);n.Item=0;}
                else if(slot<0)QuestFlag(14,true);
                else{n.StolenSlot=slot;n.StolenEntry=State.Inventory[slot];n.Item=n.StolenEntry.Id;}
                break;
        }
        var repeat=!rule.AlwaysSet&&rule.Flag is{} flag&&QuestFlag(flag);
        if(!repeat&&rule.SetBefore)QuestFlag(rule.Flag!.Value,true);
        n.Message=repeat?rule.RepeatMessage:rule.FirstMessage;
        State.Story=new(){Stage=PcStoryStage.FieldSearch,Search=n};
        State.Dialogue=new(){Script=n.Message,SourceValue=n.Item,SourceKind=n.Item is null?null:"item",Money=rule.Preparation==PcSearchPreparation.Money?40:0,LastConditionFlag=rule.AlwaysSet?0:rule.Flag??0};
        PumpDialogue();return true;
    }
    private bool OpenSearchedObject()
    {
        if(State.Story?.Search is not{} n||State.Story.Stage!=PcStoryStage.FieldSearch)return false;
        if(State.SearchObjects is null)State.SearchObjects=new(){Map=State.Map};
        State.SearchObjects.Opened.Add(n.Object);return true;
    }
    private static void ValidateFieldSearch(PcGameData data,PcSave state)
    {
        if(state.SearchObjects is{} changed&&(changed.Map!=state.Map||state.RoomDoor is not null||changed.Opened is null||changed.Opened.Count==0||changed.Opened.Any(id=>!data.Map(state.Map).Objects.Any(o=>o.Id==id&&id is >=160 and <=210))))throw new InvalidDataException("Invalid searched object changes.");
        if(state.SearchObjects is{} c&&c.Removed is{} removed&&(removed.Count==0||removed.Any(id=>!c.Opened.Contains(id))))throw new InvalidDataException("Invalid removed Search objects.");
        var n=state.Story?.Search;
        if(n is null){if(state.Story?.Stage==PcStoryStage.FieldSearch)throw new InvalidDataException("Missing Search owner.");return;}
        if(n.CrankPrompt){ValidateCrankPrompt(data,state,n);return;}
        if(n.InteriorTreasure){ValidateInteriorTreasure(data,state,n);return;}
        var rule=data.Search?.Objects.SingleOrDefault(o=>o.Id==n.Object);
        if(rule is null||state.Story!.Stage!=PcStoryStage.FieldSearch||state.Phase!=PcPhase.Field||state.Battle is not null||state.PendingFieldScript is not null||state.Flying||state.RoomDoor is not null||state.Map!=n.Map||state.X!=n.X||state.Y!=n.Y||state.Facing!=n.Facing||!data.Map(state.Map).Objects.Any(o=>o.Id==n.Object)||state.Story.RemainingTicks!=0||typeof(PcStoryState).GetProperties().Any(p=>p.Name is not(nameof(PcStoryState.Stage) or nameof(PcStoryState.Search) or nameof(PcStoryState.RemainingTicks))&&p.GetValue(state.Story) is not null))throw new InvalidDataException("Invalid Search owner.");
        if(n.EmptyTheft&&rule.Preparation!=PcSearchPreparation.Theft)throw new InvalidDataException("Invalid empty Search theft.");
        if(n.Effect is not null){ValidateSearchEffect(data,state,n);return;}
        if(n.Message!=rule.FirstMessage&&n.Message!=rule.RepeatMessage||state.Dialogue is not{} d||d.Script!=n.Message||d.Npc is not null||d.SourceValue!=n.Item||d.SourceKind!=(n.Item is null?null:"item")||d.TargetValue is not null||d.Money!=(rule.Preparation==PcSearchPreparation.Money?40:0)||d.GiftAttributes is not null||d.LastConditionFlag!=(rule.AlwaysSet?0:rule.Flag??0)||d.WaitTicks!=0||d.StopBeforeOperation is not null||d.Shop is not null||d.Choice is not(null or 4)||d.PendingGift is{} gift&&gift!=n.Item)throw new InvalidDataException("Invalid Search dialogue.");
        if(rule.Preparation==PcSearchPreparation.Item?n.Item!=rule.Item:rule.Preparation!=PcSearchPreparation.Theft&&n.Item is not null)throw new InvalidDataException("Invalid Search item source.");
        if(rule.Preparation==PcSearchPreparation.DamageTrap?!(n.TrapRank is >=1 and <=5&&n.TrapDamage==n.TrapRank*10):n.TrapRank!=0||n.TrapDamage!=0)throw new InvalidDataException("Invalid prepared Search trap.");
        if(n.EmptyTheft){if(state.Inventory.Count!=0||n.StolenSlot!=0||n.StolenEntry!=new PcInventoryItem(0,0)||n.Item!=0)throw new InvalidDataException("Invalid empty inventory probe.");return;}
        if(rule.Preparation!=PcSearchPreparation.Theft?(n.StolenSlot is not null||n.StolenEntry is not null):n.StolenSlot is{} slot?(n.StolenEntry is null||(uint)slot>=state.Inventory.Count||state.Inventory[slot]!=n.StolenEntry||(n.StolenEntry.Attributes&4)!=0||n.Item!=n.StolenEntry.Id):n.StolenEntry is not null||n.Item is not null||!state.StoryFlags.Contains("quest:14"))throw new InvalidDataException("Invalid prepared Search theft.");
    }
}
