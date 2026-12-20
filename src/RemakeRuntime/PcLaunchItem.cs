using System.Text.Json;
using DbzLotss.RemakeCore.Battle;

namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    // 01:8C79 reads the existing latch. It does not advance or reroll it.
    public bool CanAttemptLaunch(int slot)=>CanOpenBattleItems&&(uint)slot<State.Inventory.Count&&State.Inventory[slot].Id==9;
    public bool CanUseLaunchAlternate(int slot)=>CanAttemptLaunch(slot)&&(State.AttackRandom&3)==0;
    private PcBattleItemResult UseLaunchAlternate(int slot)
    {
        var candidate=new PcSession(Content,JsonSerializer.Deserialize<PcSave>(Save())!);
        // ECAA/ECB8/ECC2/ECD7: message/animation7/ack, then common DDCF
        // consumes the carried9, although the dispatched effect is1B.
        candidate.State.Inventory.RemoveAt(slot);State=candidate.State;
        return new(9,-1,0,0,0,0);
    }
    private void ApplyLaunch(PcFighter fighter)
    {
        // E074 marks the physical body, not a persistent roster identity.
        fighter.BodyFlags=(byte)(fighter.ToRecord(Data).SlotFlags|0x10);
    }
    private static void CopyLaunchFlags(BattleRecord record,PcFighter fighter)
    {
        // A body exchange can move or remove the marker. Preserve actual
        // copyback for either the old owner or a newly marked recipient.
        if(fighter.BodyFlags is not null||(record.SlotFlags&16)!=0)fighter.BodyFlags=record.SlotFlags;
    }
}
