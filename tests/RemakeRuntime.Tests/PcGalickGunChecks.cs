using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Power;
using DbzLotss.RemakeCore.Random;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeRuntime;

internal static class PcGalickGunChecks
{
    internal static string[] Run(PcContent content,byte[] rom)
    {
        var data=content.Data;var checkedAttacks=0;var futures=0;var sawDamage=false;var sawMiss=false;var sawKo=false;
        void Check(bool ok,string name){if(!ok)throw new InvalidOperationException(name);}
        foreach(var seed in new ushort[]{0,1,15,255})
        foreach(byte attack in new byte[]{4,8})foreach(byte defense in new byte[]{1,8})
        foreach(var enemyPower in new[]{100L,1000L})foreach(var hp in new[]{1,40000})
        {
            // Isolated ordinary-form combat, not an earned campaign route.
            var g=PcSession.New(content,skipOpening:true);g.State.Party=[PcFighter.Create(data,0x39,0,9)];
            var p=g.State.Party[0];p.Hp=hp;p.MaxHp=60000;p.Bp=100;
            g.State.Hand[0]=new(1,defense,0);g.BeginBattle(21);
            var e=g.State.Battle!.Enemies[0];e.Hp=e.MaxHp=60000;e.Bp=enemyPower;e.Ki=e.MaxKi=100;
            e.Attack=attack;e.Defense=8;e.Style=5;e.ActionCursor=3;g.State.AttackRandom=seed;
            var actor=e.ToRecord(data);var target=p.ToRecord(data);
            target.CardAttack=1;target.CardDefense=defense;target.Mode=0;target.Control=0x80;
            var action=PcEnemyActions.Resolve(data,actor,(byte)seed);
            Check(action.ActionId==29,"Vegeta cursor selects actual Galick Gun");
            var random=new OriginalRandomState(seed,g.State.DefenseRandom);
            var first=OriginalTurnPriority.Select([target],[actor],random).Actor;
            Check(first is {Side:BattleSide.Opponent,Index:0},"Galick Gun acts first in source comparison");
            var attrs=Enumerable.Range(0,128).Select(i=>CardBattlePower.GetOriginalCardAttribute((byte)i)).ToArray();
            OriginalAutomaticTarget.Select(data.Combat.TargetPolicies[15],BattleSide.Opponent,actor,[target],data.Combat.TargetWeights,attrs,random);
            var latch=random.AdvanceAttack();
            var expected=PcReferenceCombat.Calculate(rom,actor,target,21,0,latch,0,1,true);
            // Effect3C has no skill-result override in05:A291/A581. Its flags60
            // preserve zero rank;05:A435 applies ordinary hit/rank/24-bit damage.
            Check(data.Actions.Single(a=>a.Id==29).Flags==0x60,"Galick Gun source property flags");
            var amount=expected.Hits==0||expected.Rank<2?0:Math.Min(p.Hp,expected.Damage);
            var saved=g.Save();var copy=PcSession.Restore(content,saved);
            g.CommitRound([new(0,0,0,g.BattleOrderTargets(0,0,0).First())]);copy.CommitRound([new(0,0,0,copy.BattleOrderTargets(0,0,0).First())]);
            Check(g.Save()==copy.Save(),"Galick Gun saved round future");futures++;
            var ev=g.State.Battle.Events[0];
            Check(ev.EnemyActor&&ev.Action==29&&ev.Damage==amount&&ev.Missed==(expected.Hits==0)&&ev.Ko==(amount==hp),
                $"Galick Gun source result {seed}/{attack}/{defense}/{enemyPower}: {ev}, expected{expected}");
            sawDamage|=amount>0;sawMiss|=expected.Hits==0;sawKo|=ev.Ko;checkedAttacks++;
            var spent=g.State.Battle.Events.Where(v=>v.EnemyActor&&v.Kind==PcBattleEventKind.Damage)
                .Sum(v=>data.Actions.Single(a=>a.Id==v.Action).KiCost);
            Check(g.State.Battle.Enemies[0].Ki==100-spent,"Executed attacks spend their actual Ki costs");
            Check(g.State.Party[0].Hp==hp-g.State.Battle.Events.Where(v=>v.EnemyActor&&v.Target==0&&v.Kind is PcBattleEventKind.Damage or PcBattleEventKind.FollowUp or PcBattleEventKind.Counterattack).Sum(v=>v.Damage),"Galick Gun andseparate follow-ups account forHP exactly once");
            while(g.State.Battle.EventCursor<g.State.Battle.Events.Count)
            {
                Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"Galick Gun canonical event save");
                Check(g.AdvanceEvent()==copy.AdvanceEvent()&&g.Save()==copy.Save(),"Galick Gun saved event future");futures++;
            }
        }
        Check(sawDamage&&sawMiss&&sawKo,"Galick Gun comparison includes damage, miss and lethal outcomes");
        return [$"Independent Galick Gun passes {checkedAttacks} exact first-attack source comparisons and {futures} saved round/event futures, including hit/miss/KO, real Ki spending and unchanged non-damaged HP.",
            "Ordinary-form Vegeta Galick Gun is connected. Gohan support/rage, victory scenes and full campaign remain unfinished; isolated altered-stat tests are component evidence."];
    }
}
