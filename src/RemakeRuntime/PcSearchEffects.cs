using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Power;
namespace DbzLotss.RemakeRuntime;

public enum PcSearchEffectPhase { Explosion,Message,Damage,Knockouts,Defeated }
public sealed record PcSearchDamageTarget(int Index,int Identity,int Roster,int Hp,byte Flags);
public sealed class PcSearchEffect
{
    public int Event { get; set; }
    public PcSearchEffectPhase Phase { get; set; }
    public int Timer { get; set; }
    public int Cursor { get; set; }
    public PcSearchDamageTarget[] Targets { get; set; }=[];
}
public static class PcSearchTrapRules
{
    public static (int Hp,byte Flags) Damage(int hp,byte flags,int roster,int amount)
    {
        if((flags&128)==0||roster==12)return(hp,flags);
        var result=unchecked((ushort)(hp-amount));
        if(unchecked((short)result)>=0&&result>=6)return(result,flags);
        return roster>=11?(6,flags):(0,(byte)128);
    }
    public static bool Defeated(int map,IReadOnlyList<BattleRecord> party)
    {
        // Only source modes1/3 occur on mapped Search explosion fields.
        byte Find(int kind)
        {var p=party.FirstOrDefault(p=>p.SlotFlags>=128&&(CardBattlePower.GetOriginalCardAttribute(p.CardId)&127)==kind);return p is not null?(byte)((p.SlotFlags&64)^64):(byte)(party.Any(p=>(p.SlotFlags&0xC0)==0xC0)?0:255);}
        return map switch{2=>Find(0)!=0||Find(1)!=0,10 or 12 or 13 or 15 or 26 or 27=>Find(9)!=0,_=>throw new InvalidDataException("Unmapped Search defeat policy.")};
    }
    public static (int X,int Y)[] Positions(int x,int y)
    {
        var carry=false;
        int Add(int value,int amount){var sum=value+amount+(carry?1:0);carry=sum>65535;return sum&65535;}
        int Sub(int value,int amount){var sum=value-amount-(carry?0:1);carry=sum>=0;return sum&65535;}
        var x1=Add(x,1);var y1=Add(y,9);var x2=Sub(x,10);var y2=Sub(y,4);var x3=Add(x,10);var y3=Sub(y,2);
        return[(x,y),(x1,y1),(x2,y2),(x3,y3)];
    }
}
public sealed partial class PcSession
{
    public bool SearchDefeated=>State.Story?.Search?.Effect?.Phase==PcSearchEffectPhase.Defeated;
    private bool SearchNeedsTicks=>State.Story?.Search?.Effect?.Phase is PcSearchEffectPhase.Explosion or PcSearchEffectPhase.Damage;
    private bool HandleSearchEvent(int id)
    {
        if(State.Story?.Search is not{} n||State.Story.Stage!=PcStoryStage.FieldSearch||State.Dialogue is not{} d||n.Effect is not null)return false;
        var rule=Data.Search!.Objects.Single(o=>o.Id==n.Object);
        if(id==39)
        {
            if(rule.Preparation!=PcSearchPreparation.Theft||d.Script!=62||n.StolenSlot is not{} slot||n.StolenEntry is null||(n.EmptyTheft?State.Inventory.Count!=0||slot!=0||n.StolenEntry!=new PcInventoryItem(0,0):(uint)slot>=State.Inventory.Count||State.Inventory[slot]!=n.StolenEntry))throw new InvalidOperationException("No prepared Search theft.");
            // Source01:D9E9 compacts only this entry and sets14. It does not
            // call fieldscript46 or damage the party.
            if(!n.EmptyTheft)State.Inventory.RemoveAt(slot);QuestFlag(14,true);d.Operation++;return true;
        }
        if(id is not(40 or 41)||rule.Preparation!=PcSearchPreparation.DamageTrap||d.Script!=(id==40?61:54))return false;
        OpenSearchedObject();
        n.Effect=new(){Event=id,Targets=State.Party.Select((p,i)=>new PcSearchDamageTarget(i,p.Id,p.RosterIdentity??p.Curve??0,p.Hp,p.ToRecord(Data).SlotFlags)).ToArray()};
        State.Dialogue=null;return true;
    }
    private void TickSearchEffect()
    {
        var n=State.Story!.Search!;var e=n.Effect!;
        if(!SearchNeedsTicks)throw new InvalidOperationException("Search is waiting for input.");
        State.Ticks++;
        if(e.Phase==PcSearchEffectPhase.Explosion)
        {
            if(++e.Timer<128)return;
            // Source03:BDE1 clears temporary explosion state and1084, not
            // the searched object header. Hole41 retains type17;chest40 stays open.
            e.Timer=0;e.Phase=PcSearchEffectPhase.Message;
            State.Dialogue=new(){Script=e.Event==40?295:300,Money=n.TrapDamage};PumpDialogue();return;
        }
        foreach(var t in e.Targets)
        {
            var p=State.Party[t.Index];var goal=PcSearchTrapRules.Damage(t.Hp,t.Flags,t.Roster,n.TrapDamage);
            p.Hp=goal.Hp;
            if(goal.Flags!=t.Flags||p.ToRecord(Data).SlotFlags!=goal.Flags){p.BodyFlags=goal.Flags;p.Unavailable=(goal.Flags&64)==0;if((goal.Flags&0x24)==0)p.PowerCard=null;}
        }
        e.Phase=PcSearchEffectPhase.Knockouts;e.Cursor=0;NextSearchKnockout();
    }
    private void ContinueSearchDialogue()
    {
        var n=State.Story!.Search!;var e=n.Effect;
        if(e is null){State.Story=null;return;}
        if(e.Phase==PcSearchEffectPhase.Message){e.Phase=PcSearchEffectPhase.Damage;return;}
        if(e.Phase!=PcSearchEffectPhase.Knockouts)throw new InvalidOperationException("Unexpected Search effect dialogue.");
        if(PcSearchTrapRules.Defeated(n.Map,State.Party.Select(p=>p.ToRecord(Data)).ToArray())){e.Phase=PcSearchEffectPhase.Defeated;return;}
        e.Cursor++;NextSearchKnockout();
    }
    private void NextSearchKnockout()
    {
        var e=State.Story!.Search!.Effect!;
        while(e.Cursor<e.Targets.Length)
        {
            var p=State.Party[e.Cursor];if((p.ToRecord(Data).SlotFlags&0xC0)==0x80){State.Dialogue=new(){Script=294,SourceValue=p.Id,SourceKind="actor"};PumpDialogue();return;}e.Cursor++;
        }
        // Source03:EF29 stores and compacts only occupied nonpresent rows;
        // surviving records/resources and inventory attributes are retained.
        foreach(var p in State.Party.Where(p=>(p.ToRecord(Data).SlotFlags&0xC0)==0x80))
        {
            p.Status=0;p.QueuedAction=0;p.ActionCursor=0;
            if(p.Curve is{} curve){State.StoredParty.RemoveAll(old=>(old.RosterIdentity??old.Curve)==(p.RosterIdentity??curve));State.StoredParty.Add(CloneFighter(p));}
        }
        State.Party.RemoveAll(p=>(p.ToRecord(Data).SlotFlags&0xC0)==0x80);State.Story=null;
    }
    private void ResumeSearchService()
    {
        if(State.Story?.Search?.Effect is not null||State.Dialogue?.UnportedEvent is not{} pending||State.Story?.Stage!=PcStoryStage.FieldSearch)return;
        if(pending is not("message event 39" or "message event 40" or "message event 41"))return;
        State.Dialogue.UnportedEvent=null;PumpDialogue();
    }
    private static void ValidateSearchEffect(PcGameData data,PcSave state,PcSearchState n)
    {
        var e=n.Effect!;var rule=data.Search!.Objects.Single(o=>o.Id==n.Object);
        if(n.Message!=rule.FirstMessage||n.Message!=(e.Event==40?61:54)||n.TrapRank is <1 or >5||n.TrapDamage!=n.TrapRank*10||!Enum.IsDefined(e.Phase)||e.Event is not(40 or 41)||rule.Preparation!=PcSearchPreparation.DamageTrap||e.Targets is null||e.Targets.Length!=state.Party.Count||e.Targets.Length==0||e.Timer<0||e.Timer>127||e.Phase!=PcSearchEffectPhase.Explosion&&e.Timer!=0||e.Cursor<0||e.Cursor>=e.Targets.Length||e.Phase<PcSearchEffectPhase.Knockouts&&e.Cursor!=0||state.SearchObjects?.Opened.Contains(n.Object)!=true)throw new InvalidDataException("Invalid Search effect owner.");
        for(var i=0;i<e.Targets.Length;i++)
        {
            var t=e.Targets[i];var p=state.Party[i];if(t is null||t.Index!=i||t.Identity!=p.Id||t.Roster!=(p.RosterIdentity??p.Curve??0)||t.Hp<0||t.Hp>p.MaxHp)throw new InvalidDataException("Invalid Search physical target.");
            var goal=e.Phase>=PcSearchEffectPhase.Knockouts?PcSearchTrapRules.Damage(t.Hp,t.Flags,t.Roster,n.TrapDamage):(t.Hp,t.Flags);
            if(p.Hp!=goal.Item1||p.ToRecord(data).SlotFlags!=goal.Item2)throw new InvalidDataException("Search damage differs from retained source operands.");
        }
        if(state.SearchObjects?.Removed?.Contains(n.Object)==true&&e.Phase==PcSearchEffectPhase.Explosion)throw new InvalidDataException("Invalid Search object removal phase.");
        var message=e.Phase==PcSearchEffectPhase.Message?(e.Event==40?295:300):e.Phase==PcSearchEffectPhase.Knockouts?294:0;
        if(message==0?state.Dialogue is not null:state.Dialogue is not{} d||d.Script!=message||d.SourceValue!=(message==294?state.Party[e.Cursor].Id:(int?)null)||d.SourceKind!=(message==294?"actor":null)||d.Money!=(message==294?0:n.TrapDamage)||d.Npc is not null||d.TargetValue is not null||d.WaitTicks!=0||d.PendingGift is not null||d.Choice is not null||d.UnportedEvent is not null||d.Shop is not null||d.StopBeforeOperation is not null||d.GiftAttributes is not null||d.LastConditionFlag!=0)throw new InvalidDataException("Invalid Search effect dialogue.");
        if(e.Phase is PcSearchEffectPhase.Knockouts or PcSearchEffectPhase.Defeated&&(state.Party[e.Cursor].ToRecord(data).SlotFlags&0xC0)!=0x80||e.Phase==PcSearchEffectPhase.Defeated&&!PcSearchTrapRules.Defeated(n.Map,state.Party.Select(p=>p.ToRecord(data)).ToArray()))throw new InvalidDataException("Invalid Search defeat phase.");
    }
}
