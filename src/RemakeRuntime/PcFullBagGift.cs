using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
namespace DbzLotss.RemakeRuntime;

public enum PcFullBagGiftPhase { Warning,Question,Important,Discarded,Items,Detail,Targets,Drop,Using }
// A saved selector/return owner. The original gift operation is kept pending
// until a confirmed discard or a real item use has actually freed a slot.
public sealed class PcFullBagGift
{
    public PcFullBagGiftPhase Phase {get;set;}
    public int Gift {get;set;}
    public int Item {get;set;}
    public int Cursor {get;set;}
    public int[] Targets {get;set;}=[];
    public int? Refusal {get;set;}
    public PcDialogueReveal? Reveal {get;set;}=new();
    public long MenuClock {get;set;}
    public int Map {get;set;}
    public int X {get;set;}
    public int Y {get;set;}
    public int? Room {get;set;}
    public bool Flying {get;set;}
    public PcDialogueState? ReturnDialogue {get;set;}
    public PcStoryState? ReturnStory {get;set;}
    public PcInventoryItem[] BeforeUse {get;set;}=[];
    public PcScouterEffect? BeforeScouter {get;set;}
}
public sealed partial class PcSave
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public PcFullBagGift? GiftMenu {get;set;}
}
public static class PcFullBagGiftRules
{
    // IDA01:8B77 checks identity before opening Use/Drop. Attribute04
    // is a separate later Drop check at01:8BAB, not a selection filter.
    public static bool Selectable(int id)=>id is not(22 or 23 or 24 or 26)&&id is not(>=33 and<40);
}
public sealed partial class PcSession
{
    public bool FullBagGiftActive=>State.GiftMenu is not null;
    public bool FullBagGiftUsing=>State.GiftMenu?.Phase==PcFullBagGiftPhase.Using;
    public bool FullBagGiftPresentation=>State.GiftMenu is{Phase:not PcFullBagGiftPhase.Using};
    private bool FullBagAllowsItemApi=>State.GiftMenu is null||FullBagGiftUsing&&State.Inventory.Count==24;
    public bool FullBagGiftTextRevealing=>State.GiftMenu?.Reveal is{} r&&FullBagGiftPage is{} p&&r.Cursor<p.Text.Length;
    public PcDialoguePage? FullBagGiftPage
    {
        get
        {
            if(State.GiftMenu is not{} n)return null;
            var script=n.Phase switch{PcFullBagGiftPhase.Warning or PcFullBagGiftPhase.Question=>91,PcFullBagGiftPhase.Important=>93,PcFullBagGiftPhase.Discarded=>92,_=>-1};
            return script<0?null:ResolveDialoguePage(Data,new(){Script=script,Operation=n.Phase==PcFullBagGiftPhase.Question?1:0,SourceKind="item",SourceValue=n.Gift});
        }
    }
    private void BeginFullBagGift()
    {
        if(State.GiftMenu is not null||State.Dialogue?.PendingGift is not{} gift)return;
        if(!PcFieldMenuRenderer.Available(this)||Data.DialogueArtwork is null)return;
        State.GiftMenu=new(){Gift=gift,Map=State.Map,X=State.X,Y=State.Y,Room=State.RoomDoor,Flying=State.Flying};
    }
    private static void RestoreFullBagGift(PcContent content,PcSave state)
    {
        if(state.GiftMenu is null&&state.Dialogue?.PendingGift is not null)
            new PcSession(content,state).BeginFullBagGift();
    }
    public void TickFullBagGift()
    {
        if(State.GiftMenu is not{} n||n.Phase==PcFullBagGiftPhase.Using)throw new InvalidOperationException("No gift selector clock is active.");
        State.Ticks=checked(State.Ticks+1);n.MenuClock=checked(n.MenuClock+1);
        if(!FullBagGiftTextRevealing)return;
        var r=n.Reveal!;var speed=r.Fast?0:TextSpeed;
        if(++r.Pace<PcTextPacing.Interval(speed))return;r.Pace=0;
        var text=FullBagGiftPage!.Text;
        for(var i=0;i<PcTextPacing.Writes(speed)&&r.Cursor<text.Length;i++)r.Cursor+=StringInfo.GetNextTextElementLength(text,r.Cursor);
    }
    public void UpdateFullBagGift(PcFieldMenuInput input,bool declineShortcut=false)
    {
        if(!FullBagGiftPresentation)throw new InvalidOperationException("No gift selector is active.");
        var copy=new PcSession(Content,JsonSerializer.Deserialize<PcSave>(Save())!);
        copy.UpdateFullBagGiftCore(input,declineShortcut);State=copy.State;
    }
    private void GiftPhase(PcFullBagGiftPhase phase,int cursor=0)
    {
        var n=State.GiftMenu!;n.Phase=phase;n.Cursor=cursor;n.Refusal=null;n.Targets=[];
        n.Reveal=phase is PcFullBagGiftPhase.Warning or PcFullBagGiftPhase.Question or PcFullBagGiftPhase.Important or PcFullBagGiftPhase.Discarded?new():null;
        if(phase is PcFullBagGiftPhase.Items or PcFullBagGiftPhase.Detail or PcFullBagGiftPhase.Targets or PcFullBagGiftPhase.Drop)ResetFrameCounterLow(1);
        if(phase==PcFullBagGiftPhase.Items)n.MenuClock=1; //03:AB9A's menu display-clock restart.
    }
    private void UpdateFullBagGiftCore(PcFieldMenuInput input,bool declineShortcut)
    {
        var n=State.GiftMenu!;
        if(declineShortcut&&CanDeclinePendingGift){GiftPhase(PcFullBagGiftPhase.Discarded);return;}
        if(n.Refusal is not null){if(input.Confirm||input.Cancel)n.Refusal=null;return;}
        if(FullBagGiftTextRevealing){if(input.Confirm||input.Cancel){n.Reveal!.Fast=true;n.Reveal.Pace=0;}return;}
        if(n.Phase is PcFullBagGiftPhase.Warning or PcFullBagGiftPhase.Important or PcFullBagGiftPhase.Discarded)
        {
            if(!input.Confirm&&!input.Cancel)return;
            if(n.Phase==PcFullBagGiftPhase.Warning)GiftPhase(PcFullBagGiftPhase.Question);
            else if(n.Phase==PcFullBagGiftPhase.Important)GiftPhase(PcFullBagGiftPhase.Items);
            else DeclinePendingGift();return;
        }
        if(n.Phase==PcFullBagGiftPhase.Question)
        {
            // Gift91 calls01:D54F -> D245: $0048 &0C is vertical only.
            if(input.Up||input.Down)n.Cursor^=1;
            if(input.Cancel){GiftPhase(CanDeclinePendingGift?PcFullBagGiftPhase.Discarded:PcFullBagGiftPhase.Important);return;}
            if(input.Confirm)GiftPhase(n.Cursor==0?PcFullBagGiftPhase.Items:CanDeclinePendingGift?PcFullBagGiftPhase.Discarded:PcFullBagGiftPhase.Important);
            return;
        }
        if(input.Cancel)
        {
            if(n.Phase==PcFullBagGiftPhase.Items){if(CanDeclinePendingGift)GiftPhase(PcFullBagGiftPhase.Discarded);return;}
            GiftPhase(n.Phase==PcFullBagGiftPhase.Drop?PcFullBagGiftPhase.Detail:PcFullBagGiftPhase.Items,n.Phase==PcFullBagGiftPhase.Drop?1:n.Item);return;
        }
        var count=n.Phase==PcFullBagGiftPhase.Items?24:n.Phase==PcFullBagGiftPhase.Targets?n.Targets.Length:2;
        if(input.Up||input.Down||n.Phase==PcFullBagGiftPhase.Targets&&(input.Left||input.Right))n.Cursor=(n.Cursor+(input.Down||input.Right?1:count-1))%count;
        if(n.Phase==PcFullBagGiftPhase.Items)n.Item=n.Cursor;
        if(!input.Confirm)return;
        if(n.Phase==PcFullBagGiftPhase.Items)
        {if(PcFullBagGiftRules.Selectable(State.Inventory[n.Item].Id))GiftPhase(PcFullBagGiftPhase.Detail);return;}
        if(n.Phase==PcFullBagGiftPhase.Drop)
        {if(n.Cursor==0)ReplaceForGift(n.Item);else GiftPhase(PcFullBagGiftPhase.Detail,1);return;}
        if(n.Phase==PcFullBagGiftPhase.Detail&&n.Cursor==1)
        {if(!CanDiscard(State.Inventory[n.Item]))n.Refusal=0x33;else GiftPhase(PcFullBagGiftPhase.Drop);return;}
        var view=GiftUseView();
        if(n.Phase==PcFullBagGiftPhase.Detail)
        {
            if((State.Inventory[n.Item].Attributes&1)!=0){n.Refusal=0x32;return;}
            if(view.CanUseFieldUtility(n.Item)){BeginGiftItemUse(-1);return;}
            var targets=(view.ItemTargetsHand(n.Item)?view.HandItemSelectionTargets(n.Item):view.FieldItemSelectionTargets(n.Item)).ToArray();
            if(targets.Length==0){n.Refusal=0x32;return;}
            if(targets.Length==1&&targets[0]==WholeFieldParty){BeginGiftItemUse(WholeFieldParty);return;}
            GiftPhase(PcFullBagGiftPhase.Targets);State.GiftMenu!.Targets=targets;return;
        }
        var target=n.Targets[n.Cursor];
        if(!(view.ItemTargetsHand(n.Item)?view.HandItemTargets(n.Item):view.FieldItemTargets(n.Item)).Contains(target)){n.Refusal=0x34;return;}
        BeginGiftItemUse(target);
    }
    private PcSession GiftUseView()
    {
        var view=new PcSession(Content,JsonSerializer.Deserialize<PcSave>(Save())!);
        view.State.GiftMenu=null;view.State.Dialogue=null;view.State.Story=null;view.State.PendingFieldScript=null;return view;
    }
    private void BeginGiftItemUse(int target)
    {
        var n=State.GiftMenu!;n.ReturnDialogue=State.Dialogue;n.ReturnStory=State.Story;n.BeforeUse=State.Inventory.ToArray();n.BeforeScouter=State.Scouter;
        n.Phase=PcFullBagGiftPhase.Using;n.Reveal=null;n.Targets=[];n.Cursor=0;n.Refusal=null;
        State.Dialogue=null;State.Story=null;
        if(CanPresentHandChange(n.Item,target))BeginHandChange(n.Item,target);
        else if(ItemTargetsHand(n.Item))UseHandItem(n.Item,target);
        else if(CanUseFieldUtility(n.Item))
        {if(CanPresentItemActivation(n.Item))BeginItemActivation(n.Item);else UseFieldUtility(n.Item);}
        else BeginFieldRecovery(n.Item,target);
        CompleteGiftItemUse();
    }
    private bool GiftUseChildActive=>ItemActivationActive||CardUtilityActive||HandChangeActive||State.Story is not null||State.Dialogue is not null;
    public bool CompleteGiftItemUse()
    {
        if(State.GiftMenu is not{Phase:PcFullBagGiftPhase.Using}||GiftUseChildActive)return false;
        var copy=new PcSession(Content,JsonSerializer.Deserialize<PcSave>(Save())!);copy.CompleteGiftItemUseCore();State=copy.State;return true;
    }
    private void CompleteGiftItemUseCore()
    {
        var n=State.GiftMenu!;
        if(State.Inventory.Count!=23||!State.Inventory.SequenceEqual(n.BeforeUse.Where((_,i)=>i!=n.Item)))
            throw new InvalidOperationException("The pending gift's used inventory entry changed unexpectedly.");
        State.Dialogue=n.ReturnDialogue;State.Story=n.ReturnStory;State.GiftMenu=null;
        var dialogue=State.Dialogue!;State.Inventory.Add(new(n.Gift,dialogue.GiftAttributes??Data.Items.Single(i=>i.Id==n.Gift).Attributes));
        dialogue.PendingGift=null;dialogue.Operation++;PumpDialogue();
    }
    private static void ValidateFullBagGift(PcContent content,PcSave state)
    {
        if(state.GiftMenu is not{} n)return;
        var data=content.Data;
        if(!Enum.IsDefined(n.Phase)||state.Phase!=PcPhase.Field||state.Battle is not null||state.PendingFieldScript is not null||
            state.Map!=n.Map||state.X!=n.X||state.Y!=n.Y||state.RoomDoor!=n.Room||state.Flying!=n.Flying||n.MenuClock<0||
            n.Item is<0 or>=24||n.Targets is null||n.BeforeUse is null||!data.Items.Any(i=>i.Id==n.Gift))throw new InvalidDataException("Invalid pending gift menu origin.");
        if(n.Phase==PcFullBagGiftPhase.Using)
        {
            if(n.ReturnDialogue?.PendingGift!=n.Gift||n.BeforeUse.Length!=24||n.BeforeUse.Any(i=>i is null)||
                n.Reveal is not null||n.Refusal is not null||n.Targets.Length!=0||n.Cursor!=0||!PcFullBagGiftRules.Selectable(n.BeforeUse[n.Item].Id)||
                (n.BeforeUse[n.Item].Attributes&1)!=0||state.Dialogue is not null||state.Story is not null&&state.Story.Stage!=PcStoryStage.FieldRecovery||
                (state.Inventory.Count==24?!state.Inventory.SequenceEqual(n.BeforeUse):state.Inventory.Count!=23||!state.Inventory.SequenceEqual(n.BeforeUse.Where((_,i)=>i!=n.Item))))
                throw new InvalidDataException("Invalid pending gift item-use return.");
            if(state.Inventory.Count==24&&state.Story is null&&state.ItemActivation is null&&state.CardUtility is null&&state.HandChange is null)
                throw new InvalidDataException("Pending gift item use has no active effect.");
            if(state.ItemActivation is{} activation&&activation.Slot!=n.Item||state.CardUtility is{} utility&&utility.Slot!=n.Item||
                state.Story?.Recovery is{} recovery&&recovery.Slot!=n.Item||state.HandChange is{} handChange&&handChange.Slot!=n.Item)
                throw new InvalidDataException("Pending gift item use changed its selected slot.");
            var projected=JsonSerializer.Deserialize<PcSave>(JsonSerializer.Serialize(state))!;
            projected.GiftMenu=null;projected.Dialogue=n.ReturnDialogue;projected.Story=n.ReturnStory;projected.Inventory=n.BeforeUse.ToList();projected.ItemActivation=null;projected.CardUtility=null;projected.HandChange=null;projected.Scouter=n.BeforeScouter;
            _=Restore(content,JsonSerializer.Serialize(projected));return;
        }
        if(state.Dialogue?.PendingGift!=n.Gift||state.Inventory.Count!=24||n.ReturnDialogue is not null||n.ReturnStory is not null||n.BeforeUse.Length!=0||n.BeforeScouter is not null||
            n.Refusal is not(null or 0x32 or 0x33 or 0x34)||n.Phase==PcFullBagGiftPhase.Discarded&&!CanDiscard(new(n.Gift,state.Dialogue.GiftAttributes??data.Items.Single(i=>i.Id==n.Gift).Attributes)))
            throw new InvalidDataException("Invalid pending gift selector.");
        var message=n.Phase is PcFullBagGiftPhase.Warning or PcFullBagGiftPhase.Question or PcFullBagGiftPhase.Important or PcFullBagGiftPhase.Discarded;
        if(message)
        {
            var view=new PcSession(content,state);var text=view.FullBagGiftPage!.Text;
            if(n.Reveal is not{} r||r.Cursor<0||r.Cursor>text.Length||r.Pace<0||r.Pace>=PcTextPacing.Interval(r.Fast?0:state.TextSpeed??2)||
                r.Cursor==text.Length&&r.Pace!=0||n.Cursor<0||n.Cursor>(n.Phase==PcFullBagGiftPhase.Question?1:0)||n.Targets.Length!=0||n.Refusal is not null)
                throw new InvalidDataException("Invalid pending gift message.");
        }
        else
        {
            if(n.Reveal is not null||(n.Phase==PcFullBagGiftPhase.Items?(n.Cursor!=n.Item||n.Cursor is<0 or>=24):n.Phase==PcFullBagGiftPhase.Targets?n.Targets.Length==0||n.Cursor<0||n.Cursor>=n.Targets.Length:n.Cursor is<0 or>1))
                throw new InvalidDataException("Invalid pending gift selection cursor.");
            if(n.Phase!=PcFullBagGiftPhase.Items&&!PcFullBagGiftRules.Selectable(state.Inventory[n.Item].Id))throw new InvalidDataException("Unavailable forced-gift item.");
            if(n.Phase==PcFullBagGiftPhase.Drop&&!CanDiscard(state.Inventory[n.Item]))throw new InvalidDataException("Protected forced-gift drop.");
            if(n.Phase==PcFullBagGiftPhase.Targets)
            {var view=new PcSession(content,state).GiftUseView();var targets=view.ItemTargetsHand(n.Item)?view.HandItemSelectionTargets(n.Item):view.FieldItemSelectionTargets(n.Item);if(!n.Targets.SequenceEqual(targets))throw new InvalidDataException("Invalid gift use targets.");}
            else if(n.Targets.Length!=0)throw new InvalidDataException("Orphaned gift item targets.");
        }
    }
}
