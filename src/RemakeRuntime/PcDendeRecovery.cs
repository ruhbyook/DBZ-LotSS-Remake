using System.Text.Json;
using System.Text.Json.Serialization;
namespace DbzLotss.RemakeRuntime;

public sealed class PcDendeRecoveryState
{
    public int Caster { get; set; }
    public int CasterId { get; set; }
    public int Target { get; set; }
    public int TargetId { get; set; }
    public int StartHp { get; set; }
    public int StartKi { get; set; }
    public int GoalHp { get; set; }
    public int GoalKi { get; set; }
    public int Ticks { get; set; }
}
public sealed partial class PcBattleState
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool DendeRecoveryUsed { get; set; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public PcDendeRecoveryState? DendeRecovery { get; set; }
}
public sealed partial class PcSession
{
    public bool DendeRecoveryActive=>State.Battle?.DendeRecovery is not null;
    public bool DendeRecoverySpent=>State.Battle?.DendeRecoveryUsed==true;
    // 01:9ABE selects the physical grid record; 01:99A8/A0D1 check
    // roster0B, level3 and C38, without an HP/readiness test on the caster.
    private static bool DendeCaster(PcFighter p)=>(p.RosterIdentity??p.Curve)==11&&p.Level>=3;
    public IReadOnlyList<int> DendeRecoveryCasters=>!CanOpenBattleItems||DendeRecoverySpent?[]:
        State.Party.Select((p,i)=>(p,i)).Where(x=>DendeCaster(x.p)).Select(x=>x.i).ToArray();
    public IReadOnlyList<int> DendeRecoveryTargets(int caster)=>!DendeRecoveryCasters.Contains(caster)?[]:
        State.Party.Select((p,i)=>(p,i)).Where(x=>x.p.Hp>0&&!x.p.Unavailable&&(x.p.ToRecord(Data).SlotFlags&0xC0)==0xC0).Select(x=>x.i).ToArray();
    public bool CanOpenDendeRecovery=>DendeRecoveryCasters.Any(c=>DendeRecoveryTargets(c).Count>0);
    public void BeginDendeRecovery(int caster,int target)
    {
        if(!DendeRecoveryTargets(caster).Contains(target))throw new ArgumentException("Choose Dende and an available living ally.");
        var copy=new PcSession(Content,JsonSerializer.Deserialize<PcSave>(Save())!);var p=copy.State.Party[target];
        var n=new PcDendeRecoveryState{Caster=caster,CasterId=copy.State.Party[caster].Id,Target=target,TargetId=p.Id,StartHp=p.Hp,StartKi=p.Ki};
        copy.PrepareDendeCriticalRecovery(p);n.GoalHp=p.MaxHp;n.GoalKi=p.MaxKi;
        // The original target selector accepts ready full-health rows too.
        // A completed target spends C38 immediately, with no fabricated effect.
        if(p.Hp==n.GoalHp&&p.Ki==n.GoalKi)copy.State.Battle!.DendeRecoveryUsed=true;
        else copy.State.Battle!.DendeRecovery=n;
        copy.State.Battle!.Hud=null;State=copy.State;
    }
    private void PrepareDendeCriticalRecovery(PcFighter p)
    {
        // 01:E01B calls DC7C/E484, but A150 finishes when phase2 is
        // reached and clears D95. DD59's item1E level/XP completion is skipped.
        // Preserve the original preparation gains without inventing that level.
        var identity=p.RosterIdentity??p.Curve;
        if(p.Hp>=6||identity is not(0 or 1 or 7)||p.Level>=Data.Combat.LevelCaps[identity.Value]||
            (p.ToRecord(Data).SlotFlags&0x22)!=0||identity==0&&p.Kaioken is{Active:true})return;
        var row=Data.Curves.Single(c=>c.Id==identity).Levels.Single(l=>l.Level==p.Level+1);
        p.Bp=(p.Bp+row.Bp)&0xFFFFFF;
        if(p.BattlePowerBackup is{} backup)p.BattlePowerBackup=(backup+row.Bp)&0xFFFFFF;
        p.MaxHp=p.FormHp(row.Hp);p.MaxKi=(p.MaxKi+row.Ki)&65535;p.BattleRage=checked((byte)row.Rage);
    }
    public void TickDendeRecovery()
    {
        var b=State.Battle;var n=b?.DendeRecovery??throw new InvalidOperationException("Dende is not healing an ally.");
        var p=State.Party[n.Target];State.Ticks++;n.Ticks++;
        p.Hp=PcFieldRecoveryRules.Step(p.Hp,n.GoalHp,11);p.Ki=PcFieldRecoveryRules.Step(p.Ki,n.GoalKi,4);
        // Dende's caller exits at the completed HP/Ki phase. It neither waits
        // for the item teardown nor consumes stock, a hand card or caster Ki.
        if(p.Hp==n.GoalHp&&p.Ki==n.GoalKi){b!.DendeRecovery=null;b.DendeRecoveryUsed=true;}
    }
    private static void ValidateDendeRecovery(PcSave state,PcGameData data)
    {
        if(state.Battle?.DendeRecovery is not{} n)return;var b=state.Battle;
        if(state.Phase!=PcPhase.Battle||b.DendeRecoveryUsed||state.Dialogue is not null||state.PendingFieldScript is not null||
            state.CardUtility is not null||b.ScouterScan is not null||b.Presentation is not null||b.EventCursor!=b.Events.Count||
            (uint)n.Caster>=state.Party.Count||(uint)n.Target>=state.Party.Count||n.Ticks is <0 or >65535)
            throw new InvalidDataException("Invalid Dende recovery owner.");
        var caster=state.Party[n.Caster];var target=state.Party[n.Target];
        if(!DendeCaster(caster)||caster.Id!=n.CasterId||target.Id!=n.TargetId||target.Hp==0||target.Unavailable||
            (target.ToRecord(data).SlotFlags&0xC0)!=0xC0||n.GoalHp!=target.MaxHp||n.GoalKi!=target.MaxKi||
            n.StartHp is <1 or >65535||n.StartKi is <0 or >65535||n.GoalHp is <1 or >65535||n.GoalKi is <0 or >65535||
            n.StartHp>=n.GoalHp&&n.StartKi>=n.GoalKi)throw new InvalidDataException("Invalid Dende recovery target.");
        static int Progress(int start,int goal,int amount,int ticks)
        {for(var i=0;i<ticks;i++)start=PcFieldRecoveryRules.Step(start,goal,amount);return start;}
        if(target.Hp!=Progress(n.StartHp,n.GoalHp,11,n.Ticks)||target.Ki!=Progress(n.StartKi,n.GoalKi,4,n.Ticks)||
            target.Hp==n.GoalHp&&target.Ki==n.GoalKi)throw new InvalidDataException("Invalid Dende recovery progress.");
    }
}
