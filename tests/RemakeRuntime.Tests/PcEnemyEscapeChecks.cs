using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Power;
using DbzLotss.RemakeCore.Random;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
internal static class PcEnemyEscapeChecks
{
    internal static string[] Run(PcContent content,byte[] rom)
    {
        var data=content.Data;var source=new OriginalEffectData(rom);var vectors=0;var futures=0;var escapes=0;var pursuits=0;
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Escape canonical save");action(g);action(copy);Check(g.Save()==copy.Save(),"Escape saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Drain(PcSession g){while(g.State.Battle!.EventCursor<g.State.Battle.Events.Count)Step(g,x=>x.AdvanceEvent());}
        foreach(var actor in data.Actors)Check(PcEnemyEscape.Policy(actor.Id)==source.ReadByte(0x0D83D9+actor.Id),"All105 resolved escape policies match source");
        foreach(var identity in new[]{5,18,19,20,22,25,28,29,32,38,60,24})foreach(byte latch in new byte[]{0,1,3,64,128,192,255})
        foreach(var hp in new[]{1,4,5,6,255,256})foreach(var round in new[]{2,3})foreach(byte alias in new byte[]{0,255})
        {
            var actor=data.CreateActor(identity,identity==60?(int?)0:null,20);actor.CurrentHp=hp;actor.MaxHp=1024;actor.CurrentKi=hp==6?1:0;actor.BaseBattlePower=0x10001;
            var ally=data.CreateActor(74,7,17);ally.BaseBattlePower=hp%2==0?0x10000:0xFFFF;
            var departed=data.CreateActor(5);departed.SlotFlags=0;var foes=new[]{actor,departed};
            var expected=PcEscapeReference.Attempt(rom,actor,new[]{ally},foes,round,latch,alias);
            Check(PcEnemyEscape.Attempts(actor,new[]{ally},foes,round,latch,alias)==expected,"Source escape nibble/HP/round/Ki/borrow/alias/remaining-enemy gate");vectors++;
        }
        PcSession Fixture(ushort seed,bool support)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.Party=[PcFighter.Create(data,0,0,20)];var p=g.State.Party[0];p.Hp=p.MaxHp=60000;p.Bp=1;p.Ki=p.MaxKi=50;
            g.State.Hand[0]=new(1,1,0);g.BeginBattle(23);var foe=g.State.Battle!.Enemies[0];foe.Hp=foe.MaxHp=60000;foe.Bp=24000;foe.Ki=0;foe.Attack=foe.Defense=8;foe.Style=0;foe.Status=0;
            if(support){g.State.Inventory=[new(19,128)];g.UseBattleItem(0,-1);Drain(g);}
            g.State.AttackRandom=seed;return g;
        }
        for(ushort seed=0;seed<256&&(escapes<2||pursuits<2);seed++)
        {
            var g=Fixture(seed,true);var rng=new OriginalRandomState(g.State.AttackRandom,g.State.DefenseRandom);
            var players=g.State.Party.Select(p=>p.ToRecord(data)).ToArray();players[0].CardAttack=players[0].CardDefense=1;players[0].Mode=0;players[0].Control=128;
            var entry=PcVegetaSupport.Begin(data,players[1],rng,unchecked((byte)g.State.Ticks));var enemy=g.State.Battle!.Enemies[0].ToRecord(data);
            if(OriginalTurnPriority.Select(players,new[]{enemy},rng).Actor is not{Side:BattleSide.Opponent})continue;
            var attrs=Enumerable.Range(0,128).Select(i=>CardBattlePower.GetOriginalCardAttribute((byte)i)).ToArray();
            _=OriginalAutomaticTarget.Select(data.Combat.TargetPolicies[5],BattleSide.Opponent,enemy,players,data.Combat.TargetWeights,attrs,rng);var latch=rng.AdvanceAttack();
            var pursue=latch<128;if(pursue&&pursuits>=2||!pursue&&escapes>=2)continue;
            players[1].ActionId=0;players[1].ActionMetadata=entry.Metadata;players[1].ActionScale=entry.Scale;
            var modifier=(byte)(pursuits==0?0:4);var repeat=(byte)(pursuits==0?0:3);g.State.Battle.RetainedAttackModifier=modifier;g.State.Battle.RepeatedCount=repeat;
            var expected=PcReferenceCombat.Calculate(rom,players[1],enemy,23,0,latch,modifier,repeat,false,true,240,physicalSideData:false);
            var beforeHp=enemy.CurrentHp;var beforeKi=g.State.Party[1].Ki;
            Step(g,x=>x.CommitRound([new(0,0,0,0)]));var events=g.State.Battle.Events;
            Check(events[0].Kind==PcBattleEventKind.EscapeAttempt,"Enemy escape replaces its normal attack");
            if(pursue)
            {
                var hit=events.Single(e=>e.Kind==PcBattleEventKind.Pursuit);var damage=expected.Rank<2?0:Math.Min(beforeHp,expected.Damage);
                Check(hit.Actor==1&&!hit.EnemyActor&&hit.Action==0&&hit.Damage==damage&&g.State.Battle.Enemies[0].Hp==beforeHp-damage,"Actual forced240-hit pursuit uses source queued scale,retained repeat and four-shift damage");
                Check(g.State.Party[1].Ki==beforeKi&&!g.State.Battle.Enemies[0].Unavailable&&!events.Any(e=>e.Kind==PcBattleEventKind.EnemyEscape),"Pursuit spends no Ki and prevents departure");pursuits++;
            }
            else
            {
                Check(events.Any(e=>e.Kind==PcBattleEventKind.EnemyEscape)&&g.State.Battle.Enemies[0] is{Unavailable:true,Hp:60000}&&g.State.Phase==PcPhase.Victory,"Failed pursuit retains escaped HP,marks unavailable and ends fight");Drain(g);
                var xp=g.State.Party[0].Experience;Step(g,x=>PcBattleDropChecks.FinishVictory(x));Check(g.State.Party[0].Experience==xp&&g.State.Phase==PcPhase.Field&&g.State.Party.Count==1,"Escaped foe gives no XP and support leaves normally");escapes++;
            }
        }
        Check(escapes==2&&pursuits==2,"Both real pursuit outcomes covered");
        var alone=Fixture(1,false);Step(alone,g=>g.CommitRound([new(0,0,0,0)]));Check(alone.State.Battle!.Events.Any(e=>e.Kind==PcBattleEventKind.EnemyEscape)&&alone.State.Phase==PcPhase.Victory,"No Vegeta permits source escape");Drain(alone);
        var mixed=Fixture(1,false);mixed.State.Battle=null;mixed.State.Phase=PcPhase.Field;mixed.BeginBattle(15);
        foreach(var e in mixed.State.Battle!.Enemies){e.Hp=e.MaxHp=60000;e.Bp=60000;e.Ki=0;e.Style=0;e.Attack=e.Defense=1;e.Status=255;}
        mixed.State.Battle.Enemies[0].Attack=mixed.State.Battle.Enemies[0].Defense=8;mixed.State.Battle.Enemies[0].Status=0;
        Step(mixed,g=>g.CommitRound([new(0,0,0,1)]));Drain(mixed);
        Check(mixed.State.Phase==PcPhase.Battle&&mixed.State.Battle.Enemies[0].Unavailable&&mixed.State.Battle.EscapedSlots.SetEquals(new[]{0}),"Mixed fight retains escaped slot beside living enemies");
        var before=mixed.Save();var refused=false;try{mixed.CommitRound([new(0,0,0,0)]);}catch(ArgumentException){refused=true;}Check(refused&&mixed.Save()==before,"Cannot target an escaped foe in a later round");
        var xpBefore=mixed.State.Party[0].Experience;var reward=mixed.State.Battle.Enemies.Skip(1).Sum(e=>data.Actor(e.Id).Experience);mixed.State.Party[0].Bp=0xFFFFFF;foreach(var e in mixed.State.Battle.Enemies.Where(e=>!e.Unavailable))e.Hp=1;
        for(var rounds=0;mixed.State.Phase==PcPhase.Battle;rounds++)
        {Check(rounds<20,"Mixed assisted battle terminates");mixed.State.Hand[0]=new(8,8,0);var target=mixed.State.Battle.Enemies.FindIndex(e=>e.Hp>0&&!e.Unavailable);Step(mixed,g=>g.CommitRound([new(0,0,0,target)]));Drain(mixed);}
        Check(mixed.State.Phase==PcPhase.Victory,"Mixed escape/KO reaches actual victory");Step(mixed,g=>PcBattleDropChecks.FinishVictory(g));Check(mixed.State.Party[0].Experience==xpBefore+reward,"Only the four defeated enemies grant XP");
        var invalid=JsonSerializer.Deserialize<PcSave>(alone.Save())!;invalid.Battle!.EscapedSlots.Clear();var rejected=false;try{PcSession.Restore(content,JsonSerializer.Serialize(invalid));}catch(InvalidDataException){rejected=true;}Check(rejected,"Malformed retained escape rejected");
        return [$"Independent enemy escape/pursuit:105 source policies,{vectors} source gate cases,{escapes+1} actual escapes,{pursuits} source-damage pursuits,{futures} canonical saved futures pass.",
            "Escaping enemies retain HP but leave targeting/priority/rewards;Vegeta can stop them with forced physical pursuit without Ki or another queued turn. Mixed escaped/KO targeting and XP pass. Full escape/pursuit choreography/audio and aliased1909 production remain unaccepted.",
            "Other Vegeta identities,full counters/raw bytes/global clocks,remaining combat/story/ship/Dodoria/later campaign and PC parity remain unfinished;fixtures are component evidence,not an earned campaign."];
    }
}
