namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private void PlaceConstructedStoryFighter(PcFighter definition)
    {
        // 03:B1E3/opcode1C: flags&C0 occupy a physical slot,including KO
        // andunavailable records. Search all nine,then fall back to slot0.
        // This is construction,not stored-record restoration(opcode2B),
        // which has a different presence test anddoes not insert when full.
        var slot=State.Party.FindIndex(p=>(p.ToRecord(Data).SlotFlags&0xC0)==0);
        if(slot<0)slot=State.Party.Count<9?State.Party.Count:0;
        var fighter=CloneFighter(definition);
        if(slot==State.Party.Count){State.Party.Add(fighter);return;}
        // Construction writes identity/stats/ready flags,not these physical
        // action/card/status bytes(03:B203,00:89B8/8A69). They survive a
        // reused slot,including the separate slot-indexed status gate.
        var previous=State.Party[slot];
        fighter.QueuedAction=previous.QueuedAction;fighter.ActionCursor=previous.ActionCursor;
        fighter.Attack=previous.Attack;fighter.Defense=previous.Defense;fighter.Style=previous.Style;
        fighter.Status=previous.Status;fighter.StatusGate=previous.StatusGate;
        State.Party[slot]=fighter;
    }
}
