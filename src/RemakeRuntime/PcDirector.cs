using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Power;
using System.Text.Json.Serialization;

namespace DbzLotss.RemakeRuntime;

public sealed record PcIntervention(string Action,PcModAlly? Ally,int Subject,int Partner,int Share,PcModForm? Form);
public sealed record PcGoal(string Kind,int Round,int Target);
public sealed record PcAbility(string Fighter,int Curve,bool Infinite,string Guard,int Regen,int Below,int Power)
{
    // Zero retains the actor's defense, including its original battle rules.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public int Defense { get; init; }
}

public sealed partial class PcBattleState
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool MissionComplete { get; set; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool MissionFailed { get; set; }
}

public sealed partial class PcModStoryBook
{
    private void CheckDirector(PcGameData data,PcModStoryStep step)
    {
        if(step.Boss?.Goal is {} goal && (goal.Kind is not ("Survive" or "Protect" or "Escape" or "Defeat target" or "Deadline")
            || goal.Round is <1 or >99 || goal.Kind=="Protect" && !ValidCurve(goal.Target)
            || goal.Kind=="Defeat target" && goal.Target is <0 or >4))
            throw new InvalidDataException("Check the objective, member, round and target.");
        foreach(var a in (step.Boss?.Phases??[]).Select(p=>p.Action).Append(step.Action).OfType<PcIntervention>())
        {
            if(a.Action is not ("Join" or "Leave" or "Sacrifice" or "Transform" or "Fuse" or "Absorb")
                || a.Share is <0 or >100 || !ValidCurve(a.Subject)
                || a.Action=="Join" && a.Ally==null || a.Action=="Transform" && a.Form==null
                || a.Action=="Fuse" && (!ValidCurve(a.Partner) || a.Subject==a.Partner))
                throw new InvalidDataException("Choose the participants and an action. Fusion needs two different members.");
            if(a.Ally!=null)CheckTeam(data,[a.Ally]);
            if(a.Form is {} f && (f.Curve!=a.Subject || !data.Actors.Any(x=>x.Id==f.Actor)
                || f.SpriteCurve is int c && !Heroes.Any(h=>h.Curve==c && h.Fighter!=null)
                || f.Bp is <0 or >999999999 || f.Hp is <0 or >65535 || f.Ki is <0 or >65535))
                throw new InvalidDataException("Check the form and its owner.");
        }
    }
}

public sealed partial class PcSession
{
    private PcAbility? Passive(PcFighter p)
    {
        if(Content.ModStory?.Saga.Abilities is not {Length:>0} abilities)return null;
        if(p.Curve is int curve)return abilities.FirstOrDefault(x=>x.Fighter=="" && x.Curve==p.ActiveForm?.SpriteCurve) ??
            abilities.FirstOrDefault(x=>x.Fighter=="" && x.Curve==curve);
        var index=State.Battle?.Enemies.IndexOf(p)??-1;
        return index>=0 && OpponentAt(index) is {} foe ? abilities.FirstOrDefault(x=>x.Fighter==foe.FighterId) : null;
    }

    private void EndTurnAbility(PcFighter p)
    {
        if(p.Hp<=0 || p.Unavailable || Passive(p) is not {} a)return;
        if(a.Infinite)p.Ki=p.MaxKi;
        if(a.Regen>0 && p.Hp*100<=p.MaxHp*a.Below)p.Hp=Math.Min(p.MaxHp,p.Hp+Math.Max(1,p.MaxHp*a.Regen/100));
    }

    private long AdjustedPower(PcFighter p) => p.Bp*(100+(Passive(p)?.Power??0))/100;
    private long PeakPower() => State.Party.Concat(State.Battle!.Enemies).Max(AdjustedPower);

    private int CombatPowerDivisor()
    {
        // The favorite-card calculation happens after preparation. Keep the
        // full 25% bonus inside the 24-bit damage and hit calculations too.
        long peak = PeakPower();
        return peak + peak / 4 <= 0xFFFFFF ? 1 : (int)(1 + peak / 8000000);
    }

    // Work on transient combat records. Round-trip unmodified values exactly.
    private int PreparePowers(BattleRecord[] players,BattleRecord[] foes)
    {
        if(Content.ModStory==null)return 1;
        int divisor=CombatPowerDivisor();
        void Apply(PcFighter p,BattleRecord r)
        {
            var a=Passive(p);
            if(a?.Infinite==true)r.CurrentKi=r.MaxKi;
            // Do not write a project or form override back to BattleDefense.
            if(a is { Defense: > 0 })r.DefenseScale=a.Defense;
            if(divisor==1 && a?.Power is null or 0)return;
            r.BaseBattlePower=Math.Max(1,AdjustedPower(p)/divisor);
            r.EffectiveBattlePower=CardBattlePower.CalculateEffectiveBattlePower(r);
        }
        for(int i=0;i<players.Length;i++)Apply(State.Party[i],players[i]);
        for(int i=0;i<foes.Length;i++)Apply(State.Battle!.Enemies[i],foes[i]);
        return divisor;
    }

    private bool MissionResult(PcBattleState fight)
    {
        if(CurrentModStep?.Boss?.Goal is not {} g)return false;
        bool lost=g.Kind=="Protect" && !State.Party.Any(p=>p.Curve==g.Target && p.Hp>0 && !p.Unavailable)
            || g.Kind=="Deadline" && fight.Round>=g.Round && fight.Enemies.Any(p=>p.Hp>0 && !p.Unavailable);
        if(lost){fight.MissionFailed=true;State.Phase=PcPhase.Defeat;return true;}
        if(fight.Enemies.All(e=>e.Hp==0 || e.Unavailable))return false;
        if(g.Kind is "Survive" or "Escape" && fight.Round>=g.Round ||
           g.Kind=="Defeat target" && g.Target<fight.Enemies.Count && fight.Enemies[g.Target].Hp==0)
            fight.MissionComplete=true;
        return false;
    }

    private static void Inherit(PcFighter receiver,PcFighter donor,int share)
    {
        int hp=Math.Min(65535-receiver.MaxHp,donor.MaxHp*share/100);
        int ki=Math.Min(65535-receiver.MaxKi,donor.MaxKi*share/100);
        receiver.MaxHp+=hp; receiver.Hp+=hp;
        receiver.MaxKi+=ki; receiver.Ki+=ki;
        receiver.Bp=Math.Min(999999999,receiver.Bp+donor.Bp*share/100);
        if(receiver.BattlePowerBackup!=null)receiver.BattlePowerBackup=receiver.Bp;
    }

    private void Intervene(PcIntervention? a)
    {
        if(a==null)return;
        var party=State.Party;
        var p=party.FirstOrDefault(x=>x.Curve==a.Subject);
        if(a.Action=="Join" && a.Ally is {} ally)
        {
            if(party.Count>=9 || party.Any(x=>x.Curve==ally.Curve))return;
            var stored=State.ModReserve?.FirstOrDefault(x=>x.Curve==ally.Curve);
            if(stored!=null)State.ModReserve!.Remove(stored);
            party.Add(stored??CreateModAlly(ally)); return;
        }
        if(p==null)return;
        bool safe=party.Any(x=>x!=p && x.Hp>0 && x.CanReceiveOrders);
        switch(a.Action)
        {
            case "Leave" when safe:
                party.Remove(p);(State.ModReserve??=[]).Add(p);return;
            case "Sacrifice" when safe:p.Hp=0;return;
            case "Absorb" when safe && State.Battle is {} battle:
                Inherit(battle.Enemies[0],p,a.Share);party.Remove(p);return;
            case "Fuse":
                var donor=party.FirstOrDefault(x=>x.Curve==a.Partner);
                if(donor==null || p.Hp==0 || !p.CanReceiveOrders)return;
                Inherit(p,donor,a.Share);party.Remove(donor);break;
        }
        if(a.Form is {} f && p.Level>=f.MinLevel)
        {
            p.Id=f.Actor;SwitchBoost(p,f);
            if(p.BattlePowerBackup!=null)p.BattlePowerBackup=p.Bp;
        }
    }
}
