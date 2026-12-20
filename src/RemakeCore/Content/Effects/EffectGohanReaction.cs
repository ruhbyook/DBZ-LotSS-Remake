using DbzLotss.RemakeCore.Battle.Power;

namespace DbzLotss.RemakeCore.Content.Effects;

// 05:860A captures a message-only selection detour. EE completes the selected
// turn; EF returns through8887 to the same attack after its message finishes.
public sealed record EffectGohanReaction(bool Rage, byte State)
{
    public ushort VisualId => Rage ? (ushort)0xEF : (ushort)0xEE;

    public bool Supports(EffectOrdinarySkillInput input)
    {
        if(input.EnemyAttacks || input.Action>80 || input.Result.Staged!=0 ||
            (Rage ? State is not (81 or 82 or 83) : State is not (129 or 130 or 131)))return false;
        var actor=input.Party.Single(row=>row.Index==input.SelectedPlayerIndex).Snapshot;
        if(CardBattlePower.GetOriginalCardClass(actor.CardId)!=9 || actor.CurrentHp==0 ||
            (actor.SlotFlags&64)==0 || actor.Control<128 || actor.StatusCounter>=128)return false;
        return Rage || input.Effect==0 && input.Result.FlowFlags==0 &&
            input.Result.Result is {HitCount:0,Rank:0,Damage24:0};
    }

    internal void Prepare(IEffectGraphicsData data,EffectVmMemory memory)
    {
        memory.WriteByte(0x14EA,State);
        if(!Rage)
            foreach(var address in new[]{0x1507,0x1517,0x1560,0x1568})memory.WriteByte(address,0);
        new EffectBattleVisualScript(data,memory).StartSelected(VisualId);
    }
}
