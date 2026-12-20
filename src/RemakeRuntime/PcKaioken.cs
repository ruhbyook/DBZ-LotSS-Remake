using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Actions;
namespace DbzLotss.RemakeRuntime;

// Typed ownership of the source1EB..1EF/C36 power and upkeep state.
public sealed class PcKaiokenState
{
    public long BasePower { get; set; }
    public byte Factor { get; set; }
    public bool Active { get; set; }
    public bool PreviousActive { get; set; }
    public void BeginRound(BattleRecord actor,int action)
    {
        if(!Active)Factor=0;
        if(action==0x33){BasePower=actor.BaseBattlePower;Active=false;actor.CardId=0x39;}
        PreviousActive=Active;
    }
    public void Activate(PcGameData data,BattleRecord actor)
    {
        if(Factor!=0)actor.BaseBattlePower=BasePower;
        var index=Math.Max(0,actor.Level-11)*8+(actor.CardAttack-1);
        Factor=data.Combat.KaiokenFactors[index];BasePower=actor.BaseBattlePower;
        actor.BaseBattlePower=actor.EffectiveBattlePower=(BasePower+BasePower*Factor/2)&0xFFFFFF;
        actor.CardId=0x3A;Active=true;
    }
    public bool Complete(BattleRecord actor,int rawCost,bool player,int action=0)
    {
        if(player&&action==0x3C)return false;
        var upkeep=player&&PreviousActive?10:0;
        if(player)PreviousActive=Active;
        var result=ActionKiConsumption.Apply(actor,checked((ushort)(rawCost+upkeep)));
        if(!result.Exhausted||upkeep==0)return false;
        Active=PreviousActive=false;actor.CardId=0x39;
        actor.BaseBattlePower=actor.EffectiveBattlePower=BasePower;return true;
    }
}
public sealed partial class PcSession
{
    private void RestoreBattlePower(bool normalizeGiants=true)
    {
        if(State.Battle is{} battle){battle.SpiritBomb=null;battle.MoonPending=false;battle.GohanSupportFlags=0;battle.YajirobeTarget=null;}
        // 01:FE7E precedes XP/levels. KO records do not satisfy sourceC0.
        foreach(var p in State.Party)
        {
            if((p.ToRecord(Data).SlotFlags&0xC0)==0xC0&&p.BattlePowerBackup is {} power)p.Bp=power;
            if(p.BodyFlags is{} flags)
            {
                // Source field re-entry clears transient08/10/20 for every
                // physical slot, including KO. Native form normalization also
                // retires the derived giant bit when its identity is reverted.
                p.BodyFlags=DbzLotss.RemakeCore.Battle.BattleRecordFlags.ClearResetTransientBits(flags);
                if(normalizeGiants&&PcGiantForms.IsGiant(p.Id))p.BodyFlags=(byte)(p.BodyFlags.Value&0xFD);
            }
            p.QueuedAction=0;p.BattlePowerBackup=null;p.Kaioken=null;p.PowerCard=null;
            // Rewards8DDA callsB5C4; planning Run98BC goes straight to scene zero.
            if(normalizeGiants)p.Id=PcGiantForms.NormalIdentity(p.Id);
            if(p.Id==0x3A)p.Id=0x39;
        }
    }
    private static void ValidateKaioken(PcFighter p,bool extended)
    {
        if(p.BattlePowerBackup<0 || p.BattlePowerBackup>(extended?999999999:0xFFFFFF))throw new InvalidDataException("Invalid saved battle power backup.");
        if(p.Kaioken is {} k&&(p.Id!=0x3A||!k.Active||p.BattlePowerBackup is null||k.BasePower is <0 or >0xFFFFFF))
            throw new InvalidDataException("Invalid saved Kaio-Ken state.");
    }
}
