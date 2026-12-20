namespace DbzLotss.RemakeRuntime;

public enum PcNamekSurvivorPhase { Ask, OfferCard, BeforeConversion, AfterConversion, Reward, Refusal, FriendlyReward }
public sealed record PcNamekHealingCardDisplay(int[] Cards,int Selection,long Ticks);
public sealed class PcNamekSurvivorState
{
    public PcNamekSurvivorPhase Phase { get; set; }
    public int Ticks { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int Selection { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public long SelectorTicks { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNamekHealingCardDisplay? HeldMenu { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public byte HeldChoicePhase { get; set; }
}
public sealed class PcNamekFieldState
{
    // Native17 removes the current interaction records. A map reload rebuilds them.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool GuardsComplete { get; set; }
    public bool ReturnedParty { get; set; }
    public bool BulmaReturned { get; set; }
    public int ReminderTicks { get; set; }
    public HashSet<int> RemovedNpcs { get; set; }=[];
}

public sealed partial class PcSession
{
    private const string NamekSurvivorsHealed="namek:survivors-healed";
    private bool HealedSurvivorCopy(PcNpcPlacement npc)=>State.Map==9&&State.RoomDoor is null&&npc.Id is 62 or 63&&State.StoryFlags.Contains(NamekSurvivorsHealed);
    private void RepairNamekSurvivorCopies()
    {
        if(State.Story?.Stage==PcStoryStage.NamekSurvivors||!QuestFlag(23)||!QuestFlag(27))return;
        if(State.Party.Concat(State.StoredParty).Any(p=>(p.RosterIdentity??p.Curve) is 9 or 10))
            State.StoryFlags.Add(NamekSurvivorsHealed);
    }
    public static bool IsNamekHealingCard(int id)=>id is >=0 and <5 or 8 or 14 or 15;
    public bool NeedsNamekHealingCard=>State.Story?.Stage==PcStoryStage.NamekSurvivors&&State.Story.Survivors?.Phase==PcNamekSurvivorPhase.OfferCard;
    public bool NamekHealingCardPresentationActive=>NeedsNamekHealingCard||
        State.Story?.Survivors is {HeldMenu:not null,Phase:PcNamekSurvivorPhase.BeforeConversion or PcNamekSurvivorPhase.AfterConversion};
    private bool NamekSurvivorNeedsTicks=>State.Story?.Stage==PcStoryStage.NamekSurvivors&&State.Story.Survivors?.Phase is PcNamekSurvivorPhase.BeforeConversion or PcNamekSurvivorPhase.AfterConversion;
    private bool NamekiansConverted=>State.Story?.Survivors?.Phase is PcNamekSurvivorPhase.AfterConversion or PcNamekSurvivorPhase.Reward;

    private void BeginNamekSurvivors()
    {
        if(State.Map!=9||State.RoomDoor is not null||State.Flying)throw new InvalidOperationException("Namek survivors need their field.");
        State.PendingFieldScript=null;if(State.NamekField is {} field)field.ReminderTicks=0;QuestFlag(27,true);
        State.Story=new(){Stage=PcStoryStage.NamekSurvivors,Survivors=new()};
        // Script15 branches on flag1C BEFORE the card offer. The friendly
        // route after Dende's rescue gives the ball/recruits without a donation.
        if(!QuestFlag(28))
        {
            State.Story.Survivors!.Phase=PcNamekSurvivorPhase.FriendlyReward;
            State.Dialogue=new(){Script=0xD0,SourceValue=34,SourceKind="item",Money=2};PumpDialogue();
        }
        else StartMessage(0xC2);
    }
    private void ChooseNamekOffer(int selection)
    {
        if(State.Story?.Stage!=PcStoryStage.NamekSurvivors||State.Story.Survivors?.Phase!=PcNamekSurvivorPhase.Ask||State.Dialogue is not{Script:0xC2,Operation:1,Choice:25})
            throw new InvalidOperationException("No Namek card offer is active.");
        // 01:D84F sets flag20 for No, or when no eligible recovery card exists.
        QuestFlag(32,selection!=0||!State.Inventory.Any(i=>IsNamekHealingCard(i.Id)));
        State.Story!.Survivors!.HeldChoicePhase=(byte)((FrameCounter>>3)&1);
        State.Dialogue=null;
        if(QuestFlag(32)){State.Story!.Survivors!.Phase=PcNamekSurvivorPhase.Refusal;StartMessage(0xC3);}
        else State.Story!.Survivors!.Phase=PcNamekSurvivorPhase.OfferCard;
    }
    public void GiveNamekHealingCard(int slot)
    {
        if(!NeedsNamekHealingCard||(uint)slot>=State.Inventory.Count||!IsNamekHealingCard(State.Inventory[slot].Id))
            throw new ArgumentException("Choose a recovery card for the Namekians.");
        // 03:BB87 accepts exactly these IDs, consumes one complete inventory entry,
        // and offers no cancel path after the initial affirmative answer.
        var owner=State.Story!.Survivors!;
        // BB87 consumes the entry but leaves its already drawn card window
        // and cursor untouched through both native16 conversion delays.
        owner.HeldMenu=new(State.Inventory.Select(item=>item.Id).ToArray(),slot,FrameCounter);
        State.Inventory.RemoveAt(slot);
        owner.Phase=PcNamekSurvivorPhase.BeforeConversion;owner.Ticks=0;owner.Selection=0;owner.SelectorTicks=0;
    }
    private void TickNamekSurvivors()
    {
        State.Ticks++;var owner=State.Story!.Survivors!;
        if(++owner.Ticks<32)return;
        owner.Ticks=0;
        if(owner.Phase==PcNamekSurvivorPhase.BeforeConversion){owner.Phase=PcNamekSurvivorPhase.AfterConversion;return;}
        owner.HeldMenu=null;owner.HeldChoicePhase=0;
        owner.Phase=PcNamekSurvivorPhase.Reward;
        // Script15 prepares item22 and number82. Native01:C671 reads the
        // inventory definition; temporary1641=50 is not the final attributes.
        State.Dialogue=new(){Script=0xC4,SourceValue=34,SourceKind="item",Money=2};PumpDialogue();
    }
    private void ContinueNamekSurvivorDialogue()
    {
        var owner=State.Story!.Survivors!;
        var healed=owner.Phase is PcNamekSurvivorPhase.Reward or PcNamekSurvivorPhase.FriendlyReward;
        if(healed){if(owner.Phase==PcNamekSurvivorPhase.FriendlyReward)QuestFlag(28,true);RecruitNamekSurvivors();}
        else if(owner.Phase!=PcNamekSurvivorPhase.Refusal)throw new InvalidOperationException("Unexpected Namek survivor dialogue.");
        // Native17 removes all current type27 records, including the type28
        // survivors converted by native16. Refusal leaves type28 records present.
        var removed=VisibleNpcs.Where(n=>n.Type==39).Select(n=>n.Id).ToArray();
        State.NamekField??=new();State.NamekField.RemovedNpcs.UnionWith(removed);
        // Keep the healed pair gone across reloads, even after they later
        // leave the party. Other village casualties retain their own records.
        if(healed)State.StoryFlags.Add(NamekSurvivorsHealed);
        if(owner.Phase!=PcNamekSurvivorPhase.FriendlyReward){QuestFlag(23,true);QuestFlag(32,false);QuestFlag(6,false);}State.Story=null;
    }
    private void RecruitNamekSurvivors()
    {
        // 03:BC75 searches the nine physical records for the first inactive
        // record or identity0C, retains that record and writes the two recruits
        // followed by the retained record. It does not shift the whole roster.
        var records=new PcFighter?[11];for(var i=0;i<State.Party.Count;i++)records[i]=State.Party[i];
        var slot=0;while(slot<9&&records[slot] is {} p&&p.Hp>0&&!p.Unavailable&&p.Curve!=12)slot++;
        if(slot==9)return;
        var retained=records[slot];
        for(var i=0;i<2;i++)
        {
            var id=35+i;var actor=Data.Actor(id);var fighter=PcFighter.Create(Data,id);
            fighter.Curve=9+i;fighter.Level=actor.Level;fighter.Experience=0;records[slot+i]=fighter;
        }
        records[slot+2]=retained;
        State.Party=records.Take(9).Where(p=>p is not null).Select(p=>p!).ToList();
        foreach(var p in State.Party){p.Status=0;p.ActionCursor=0;}
    }
    private static void ValidateNamekSurvivors(PcGameData data,PcSave state)
    {
        var story=state.Story!;var n=story.Survivors;
        if(n is null||n.HeldChoicePhase>1||!Enum.IsDefined(n.Phase)||state.Map!=9||state.RoomDoor is not null||state.Flying||state.Phase!=PcPhase.Field||state.Battle is not null||
            state.PendingFieldScript is not null||story.Scene is not null||story.Namek is not null||story.Saiyan is not null||story.Recruitment is not null||story.RemainingTicks!=0||
            n.Ticks<0||n.Ticks>=32||!state.StoryFlags.Contains("quest:27"))throw new InvalidDataException("Invalid Namek survivor owner.");
        var message=n.Phase switch{PcNamekSurvivorPhase.Ask=>0xC2,PcNamekSurvivorPhase.Reward=>0xC4,PcNamekSurvivorPhase.FriendlyReward=>0xD0,PcNamekSurvivorPhase.Refusal=>0xC3,_=>-1};
        if(message<0?state.Dialogue is not null:state.Dialogue?.Script!=message)throw new InvalidDataException("Invalid Namek survivor dialogue.");
        if(n.Selection<0||n.SelectorTicks<0||(n.Phase==PcNamekSurvivorPhase.OfferCard?n.Selection>=state.Inventory.Count:n.Selection!=0||n.SelectorTicks!=0))
            throw new InvalidDataException("Invalid Namek healing-card selector.");
        if(n.HeldMenu is{} held&&(n.Phase is not(PcNamekSurvivorPhase.BeforeConversion or PcNamekSurvivorPhase.AfterConversion)||
            held.Cards is not{Length:>=1 and <=24}||held.Cards.Any(id=>!data.Items.Any(item=>item.Id==id))||
            (uint)held.Selection>=held.Cards.Length||!IsNamekHealingCard(held.Cards[held.Selection])||held.Ticks<0||
            !held.Cards.Where((_,index)=>index!=held.Selection).SequenceEqual(state.Inventory.Select(item=>item.Id))))
            throw new InvalidDataException("Invalid retained Namek healing-card picture.");
        if(n.Phase is not(PcNamekSurvivorPhase.BeforeConversion or PcNamekSurvivorPhase.AfterConversion)&&n.Ticks!=0||
            n.Phase==PcNamekSurvivorPhase.OfferCard&&!state.Inventory.Any(i=>IsNamekHealingCard(i.Id)))throw new InvalidDataException("Invalid Namek survivor card/timer.");
        if(n.Phase is PcNamekSurvivorPhase.Reward or PcNamekSurvivorPhase.FriendlyReward&&(state.Dialogue!.SourceValue!=34||state.Dialogue.SourceKind!="item"||state.Dialogue.GiftAttributes is not null||state.Dialogue.Money!=2))
            throw new InvalidDataException("Invalid Namek Dragon Ball reward.");
        if(n.Phase==PcNamekSurvivorPhase.Ask&&(state.Dialogue!.Operation>1||state.Dialogue.Choice!=(state.Dialogue.Operation==1?25:null)||state.Dialogue.SourceValue is not null||state.Dialogue.SourceKind is not null))
            throw new InvalidDataException("Invalid Namek offer choice.");
        if(n.Phase==PcNamekSurvivorPhase.Refusal&&!state.StoryFlags.Contains("quest:32"))throw new InvalidDataException("Invalid Namek refusal.");
    }
    private static void ValidateNamekField(PcGameData data,PcSave state)
    {
        if(state.NamekField is not {} field)return;
        var fieldMap=state.RoomDoor is{} door?data.Rooms.Single(r=>r.Door==door).ExteriorMap:state.Map;
        if(field.RemovedNpcs is null)throw new InvalidDataException("Missing Namek NPC records.");
        if(fieldMap==24)
        {if(field.ReminderTicks!=0||field.ReturnedParty||field.BulmaReturned||field.RemovedNpcs.Any(id=>id is not(95 or 96 or 100))||field.RemovedNpcs.Contains(95)!=field.RemovedNpcs.Contains(96)&&!(state.Story?.NamekFusion is{Cadence:1,Phase:PcNamekFusionPhase.FirstFusionMovie,Timer:140 or 141}&&field.RemovedNpcs.Contains(96)&&!field.RemovedNpcs.Contains(95))||field.GuardsComplete!=field.RemovedNpcs.Contains(100))throw new InvalidDataException("Invalid fused Namekian interaction records.");return;}
        if(field.GuardsComplete)throw new InvalidDataException("Guard completion outside map24.");
        if(fieldMap==11)
        {if(state.RoomDoor is not null||field.ReminderTicks!=0||field.RemovedNpcs.Any(id=>!data.Map(11).Npcs.Any(n=>n.Id==id&&n.Type==4))||field.RemovedNpcs.Count>0&&!state.StoryFlags.Contains("quest:6")||field.ReturnedParty&&!state.StoryFlags.Contains("quest:31")||field.BulmaReturned&&!field.ReturnedParty)throw new InvalidDataException("Invalid returned Namek interactions.");return;}
        if(field.ReturnedParty||field.BulmaReturned||fieldMap!=9||state.RoomDoor is not null||field.ReminderTicks is <0 or >=128||field.RemovedNpcs.Any(id=>!data.Map(9).Npcs.Any(n=>n.Id==id&&n.Type is 39 or 40)))
            throw new InvalidDataException("Invalid removed Namek interaction records.");
    }
}
