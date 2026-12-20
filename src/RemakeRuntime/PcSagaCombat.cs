using DbzLotss.RemakeCore.Battle;

namespace DbzLotss.RemakeRuntime;

public sealed record PcTechnique(string Move,string Effect,int Percent);
public sealed record PcStrategy(string Fighter,string Target,int Curve,int Threshold,string? Move,int Regen,bool Absorb);
public sealed record PcPhaseCondition(string Kind,int Value,string? Move)
{
    public bool Valid() => Kind switch
    {
        "Member HP %" => int.TryParse(Move,out _) && Value is >=1 and <=100,
        "Boss HP %" => Value is >=1 and <=100,
        "Party member" or "Member down" => Value is >=0 and <192,
        "Enemy down" or "Rage" => true,
        "Fatal hit" or "Foe down" => Value is >=1 and <=5,
        "Item used" => Value is >=0 and <=255,
        "Member hits foe" => Value is >=1 and <=5 && int.TryParse(Move,out _),
        "Custom attack" => PcModFiles.ValidId(Move),
        "Game action" => Value is >=0 and <=255,
        _ => false
    };
}

public sealed partial class PcModStoryBook
{
    internal Dictionary<string,PcTechnique> Skills {get;}=[];
    internal Dictionary<string,PcStrategy> Strategies {get;}=[];

    internal void IndexCombat()
    {
        foreach(var effect in Saga.Conditions??[])
            if(effect.OnHit!=null && !Cast.Values.SelectMany(c=>c.Values).Any(o=>o.Moves.Any(m=>m.Source.Id==effect.OnHit)))
                throw new InvalidDataException("Missing attack for status "+effect.Id);
        if(Saga.Abilities==null || Saga.Abilities.Any(a=>a==null || a.Fighter==null ||
            (a.Fighter=="" ? !ValidCurve(a.Curve) : !Cast.ContainsKey(a.Fighter)) ||
            a.Guard is not ("None" or "KI" or "Physical") || a.Regen is <0 or >100 || a.Below is <1 or >100 || a.Power is <0 or >500 || a.Defense is <0 or 1 or >255))
            throw new InvalidDataException("Check passive abilities. Defense must be 0 (inherit) or 2 to 255.");
        var moves=Cast.Values.SelectMany(c=>c.Values).SelectMany(r=>r.Moves).Select(m=>m.Source.Id).ToHashSet();
        foreach(var rule in Saga.Skills)
            if(rule==null || !moves.Contains(rule.Move) || rule.Percent is <1 or >100 ||
                rule.Effect is not ("Drain HP" or "Drain KI" or "Heal" or "Stun" or "Self-destruct") ||
                !Skills.TryAdd(rule.Move,rule))
                throw new InvalidDataException("Choose a move equipped by a fighter, an effect and a percentage.");
        foreach(var ai in Saga.Strategies)
            if(ai==null || !Cast.TryGetValue(ai.Fighter,out var levels) || ai.Threshold is <1 or >100 ||
                ai.Regen is <0 or >100 || ai.Target is not ("Default" or "Lowest HP" or "Highest BP" or "Character") ||
                ai.Target=="Character" && !ValidCurve(ai.Curve) ||
                ai.Move!=null && !levels.Values.Any(f=>f.Moves.Any(m=>m.Source.Id==ai.Move)) ||
                !Strategies.TryAdd(ai.Fighter,ai))
                throw new InvalidDataException("Check the enemy strategy, target and preferred move.");
        foreach(var step in Definitions.Values.SelectMany(s=>s))
        foreach(var phase in step.Boss?.Phases ?? [])
            if(phase.When is {} gate && (gate.Kind=="Custom attack" && !moves.Contains(gate.Move!) ||
                gate.Kind=="Member HP %" && (!int.TryParse(gate.Move,out int curve) || !ValidCurve(curve)) ||
                gate.Kind is "Party member" or "Member down" && !ValidCurve(gate.Value)))
                throw new InvalidDataException("Unknown move or party member in a boss condition.");
    }
}

public sealed partial class PcSession
{
    private bool PhaseReady(PcPhaseCondition? gate,PcBattleState fight) => gate?.Kind switch
    {
        null => true,
        "Fatal hit"=>fight.FatalContact==gate.Value,
        "Foe down"=>fight.Enemies.ElementAtOrDefault(gate.Value-1)?.Hp==0,
        "Item used"=>fight.ItemTrigger==gate.Value,
        "Member hits foe"=>fight.Events.Any(e=>!e.EnemyActor && e.Target==gate.Value-1 && e.Damage>0 &&
            State.Party.ElementAtOrDefault(e.Actor)?.Curve?.ToString()==gate.Move),
        "Member HP %" => State.Party.Any(p=>p.Curve?.ToString()==gate.Move && p.Hp*100<=p.MaxHp*gate.Value),
        "Boss HP %" => fight.Enemies[0].Hp*100<=fight.Enemies[0].MaxHp*gate.Value,
        "Party member" => State.Party.Any(p=>p.Curve==gate.Value && !p.Unavailable),
        "Member down" => State.Party.Any(p=>p.Curve==gate.Value && p.Hp==0),
        "Rage" => fight.Events.Any(e=>e.Kind==PcBattleEventKind.GohanRage),
        "Enemy down" => fight.Enemies.Any(p=>p.Hp==0),
        "Custom attack" => fight.ModMoves?.ContainsValue(gate.Move!)==true,
        "Game action" => fight.Events.Any(e=>e.Action==gate.Value && e.Kind==PcBattleEventKind.Damage),
        _ => false
    };

    private PcStrategy? Tactics(PcModOpponent foe)=>Content.ModStory?.Strategies.GetValueOrDefault(foe.FighterId);
    private PcModMove? PreferredMove(PcModOpponent foe,BattleRecord actor) =>
        Tactics(foe) is {Move:not null} plan && actor.CurrentHp*100<=actor.MaxHp*plan.Threshold
            ? foe.Moves.FirstOrDefault(m=>m.Source.Id==plan.Move && m.Source.KiCost<=actor.CurrentKi) : null;

    private int SagaTarget(PcStrategy plan,BattleRecord[] players,int fallback)
    {
        var eligible=Enumerable.Range(0,players.Length).Where(i=>players[i].CurrentHp>0 &&
            (players[i].SlotFlags&64)!=0 && players[i].Control>=128 && State.Party[i].CanReceiveOrders);
        return plan.Target switch
        {
            "Lowest HP"=>eligible.OrderBy(i=>players[i].CurrentHp).FirstOrDefault(fallback),
            "Highest BP"=>eligible.OrderByDescending(i=>players[i].BaseBattlePower).FirstOrDefault(fallback),
            "Character"=>eligible.FirstOrDefault(i=>State.Party[i].Curve==plan.Curve,fallback),
            _=>fallback
        };
    }

    private static void ApplyTechnique(PcTechnique rule,BattleRecord user,BattleRecord target,int dealt,bool hit)
    {
        int Part(int value)=>value<=0 ? 0 : Math.Max(1,value*rule.Percent/100);
        if(!hit)return;
        switch(rule.Effect)
        {
            case "Drain HP": user.CurrentHp=Math.Min(user.MaxHp,user.CurrentHp+Part(dealt)); break;
            case "Drain KI":
                int amount=Math.Min(target.CurrentKi,Part(target.MaxKi));
                target.CurrentKi-=amount;
                user.CurrentKi=Math.Min(user.MaxKi,user.CurrentKi+amount);
                break;
            case "Heal": user.CurrentHp=Math.Min(user.MaxHp,user.CurrentHp+Part(user.MaxHp)); break;
            case "Stun" when target.CurrentHp>0: target.StatusCounter=0x81; break;
        }
    }
}
