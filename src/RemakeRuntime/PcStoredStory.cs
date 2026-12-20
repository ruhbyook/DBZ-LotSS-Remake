namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private static void ReadyStoredStoryFighter(PcFighter stored)
    {stored.Unavailable=false;stored.BodyFlags=0xC0;stored.PowerCard=null;}

    private bool RestoreStoredStoryFighter(PcFighter stored)
    {
        // Opcode2B/03:B4A2 readies the bank before testing any active slot.
        // BPL accepts00/40,unlike constructor1C's flags&C0 test. A full
        // negative nine-record roster receives no copy andno slot0 fallback.
        ReadyStoredStoryFighter(stored);
        var slot=State.Party.FindIndex(p=>p.ToRecord(Data).SlotFlags<128);
        if(slot<0){if(State.Party.Count==9)return false;slot=State.Party.Count;}
        var copy=CloneFighter(stored);
        // E461 transfers32record bytes,not the separate indexed status gate.
        copy.StatusGate=slot<State.Party.Count?State.Party[slot].StatusGate:(byte)0;
        if(slot==State.Party.Count)State.Party.Add(copy);else State.Party[slot]=copy;
        return true;
    }
    private static bool StoredStoryRestoreBlocked(PcSave s,PcGameData data,int identity)
        =>s.Party.Count==9&&s.Party.All(p=>p.ToRecord(data).SlotFlags>=128)&&s.StoredParty.Any(p=>p.Curve==identity&&!p.Unavailable&&p.BodyFlags==0xC0);
    private static bool SkippedGokuRestoreValid(PcSave s,PcGameData data)
        =>s.Party.All(p=>p.Curve!=0)&&StoredStoryRestoreBlocked(s,data,0);

    private static void RepairEarlyGokuPresence(PcSave s,PcGameData data)
    {
        var early=s.Story?.GinyuField is{Phase:PcGinyuFieldPhase.Battle or PcGinyuFieldPhase.ReturnRequest}&&s.StoryFlags.Contains("quest:16")||s.Story?.GinyuDuo is{Phase:PcGinyuDuoPhase.Battle or PcGinyuDuoPhase.ReturnRequest}&&s.StoryFlags.Contains("quest:17");
        if(!early||!s.StoryFlags.Contains("quest:33"))return;
        // A missing nullable marker identifies older PC saves. An explicit
        // new false marker still has to pass ordinary owner validation.
        var oldMarker=s.Story?.GinyuField is{} field?field.GokuRestoreSkipped:s.Story?.GinyuDuo?.GokuRestoreSkipped;
        if(oldMarker is null&&s.Party.All(p=>p.Curve!=0)&&s.Party.Count==9&&s.Party.All(p=>p.ToRecord(data).SlotFlags>=128))
        {
            var stored=s.StoredParty.SingleOrDefault(p=>p.Curve==0);
            if(stored is not null)
            {ReadyStoredStoryFighter(stored);if(s.Story!.GinyuField is{} f)f.GokuRestoreSkipped=true;else s.Story.GinyuDuo!.GokuRestoreSkipped=true;}
        }
        // Older PC arrivals cleared Unavailable butkept absent bankflags.
        // Restore only the source ready flags;never heal a KO orother owner.
        foreach(var p in s.Party.Concat(s.StoredParty).Where(p=>p.Curve==0&&p.Id is 57 or 58&&p.Hp>0&&!p.Unavailable&&p.BodyFlags is 0 or 128))p.BodyFlags=0xC0;
    }
}
