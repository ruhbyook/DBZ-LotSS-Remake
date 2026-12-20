using System.Text.Json;

namespace DbzLotss.RemakeRuntime;

public enum PcPorungaWish { Hand,Level,EnemyHp }

public sealed partial class PcSession
{
    public bool CanUseShenron(int slot)=>CanOpenBattleItems&&(uint)slot<State.Inventory.Count&&State.Inventory[slot].Id==14;
    public bool CanUsePorunga(int slot)=>CanOpenBattleItems&&(uint)slot<State.Inventory.Count&&State.Inventory[slot].Id==15;
    public IReadOnlyList<int> PorungaLevelTargets(int slot)
    {
        if(!CanUsePorungaWish(slot,PcPorungaWish.Level))return [];
        return State.Party.Select((p,i)=>(p,i)).Where(v=>
        {
            var identity=v.p.RosterIdentity??v.p.Curve;
            return identity is{} id&&id<Data.Combat.LevelCaps.Length&&v.p.Level<Data.Combat.LevelCaps[id]&&
                v.p.Hp>0&&!v.p.Unavailable&&(v.p.ToRecord(Data).SlotFlags&0xE2)==0xC0&&
                !(id==0&&v.p.Kaioken is{Active:true});
        }).Select(v=>v.i).ToArray();
    }
    public PcBattleItemResult UsePorunga(int slot,PcPorungaWish wish,int target=-1)
    {
        if(!CanUsePorungaWish(slot,wish)||(wish==PcPorungaWish.Level?!PorungaLevelTargets(slot).Contains(target):target!=-1))
            throw new ArgumentException("Choose an available Porunga wish and eligible target.");
        var candidate=new PcSession(Content,JsonSerializer.Deserialize<PcSave>(Save())!);
        var result=candidate.ApplyPorunga(slot,wish,target);State=candidate.State;return result;
    }
    private PcBattleItemResult ApplyPorunga(int slot,PcPorungaWish wish,int target)
    {
        var result=new PcBattleItemResult(15,target,0,0,0,0);
        switch(wish)
        {
            case PcPorungaWish.Hand:ApplyPorungaHand();break;
            case PcPorungaWish.Level:
                var p=State.Party[target];var identity=p.RosterIdentity??p.Curve!.Value;
                var level=Math.Min(99,p.Level+1);if(identity==7&&level<17)level=17;
                var row=Data.Curves.Single(c=>c.Id==identity).Levels.Single(l=>l.Level==level);
                var before=p.Bp;var oldLevel=p.Level;p.Level=level;p.Experience=row.Experience;
                p.Bp=(p.Bp+row.Bp)&0xFFFFFF;if(p.BattlePowerBackup is{} backup)p.BattlePowerBackup=(backup+row.Bp)&0xFFFFFF;
                p.MaxHp=p.FormHp(row.Hp);p.MaxKi=(p.MaxKi+row.Ki)&65535;p.BattleRage=checked((byte)row.Rage);
                result=result with{PowerChange=p.Bp-before,Levels=p.Level-oldLevel};break;
            case PcPorungaWish.EnemyHp:
                // E5C2 checks the physical flag byte, not ready/present status.
                // Every visited lane receives the goal store, including an empty
                // flag byte. Keep its physical presence unchanged on revival.
                foreach(var enemy in State.Battle!.Enemies)
                {
                    var flags=enemy.ToRecord(Data).SlotFlags;
                    if(enemy.Hp==0)enemy.BodyFlags=flags;
                    enemy.Hp=Math.Max(1,enemy.Hp>>1);
                }
                break;
        }
        SpendPorungaWish(slot,wish);return result;
    }
    private void ApplyPorungaHand()
    {
        // E2D6/E2F2 visits all five compact cards without maximum refusal.
        for(var i=0;i<State.Hand.Count;i++)State.Hand[i]=new(8,8,5);
    }
    private PcBattleItemResult UseBattleShenron(int slot)
    {
        var candidate=new PcSession(Content,JsonSerializer.Deserialize<PcSave>(Save())!);
        var hp=candidate.State.Party.Sum(p=>p.Hp);var ki=candidate.State.Party.Sum(p=>p.Ki);
        var power=candidate.State.Party.Sum(p=>p.Bp);var levels=candidate.State.Party.Sum(p=>p.Level);
        // E21A finds the first ready physical record for each Saiyan identity
        // before the whole-party recovery changes anyone's HP.
        foreach(var identity in new[]{0,1,7})
        {
            var p=candidate.State.Party.FirstOrDefault(p=>(p.RosterIdentity??p.Curve)==identity&&p.ToRecord(Data).SlotFlags>=0xC0);
            if(p is not null&&(p.ToRecord(Data).SlotFlags&0x22)==0)candidate.PrepareCriticalRecovery(p);
        }
        // Knocked-out records are retained in the PC party for saved identity
        // and later story cleanup, unlike the compact original active list.
        // Group recovery only visits the corresponding living present records;
        // it neither revives nor changes the stored resources of a casualty.
        foreach(var p in candidate.State.Party.Where(p=>p.Hp>0&&!p.Unavailable&&p.BattlePresent))
        {
            p.Hp=p.MaxHp;p.Ki=p.MaxKi;
        }
        candidate.State.Inventory.RemoveAt(slot);State=candidate.State;
        return new(14,-1,State.Party.Sum(p=>p.Hp)-hp,State.Party.Sum(p=>p.Ki)-ki,State.Party.Sum(p=>p.Bp)-power,State.Party.Sum(p=>p.Level)-levels);
    }
}
