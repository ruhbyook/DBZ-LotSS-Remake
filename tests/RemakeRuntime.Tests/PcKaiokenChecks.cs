using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Random;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcKaiokenChecks
{
    internal static string[] Run(PcContent content,byte[] rom)
    {
        var data=content.Data;var boosts=0;var costs=0;var beams=0;var futures=0;
        void Check(bool ok,string name){if(!ok)throw new InvalidOperationException(name);}
        void Step(PcSession g,Action<PcSession> action)
        {var s=g.Save();var copy=PcSession.Restore(content,s);Check(copy.Save()==s,"Kaio-Ken canonical save");action(g);action(copy);Check(g.Save()==copy.Save(),"Kaio-Ken saved future");futures++;}
        void Drain(PcSession g){while(g.State.Battle!.EventCursor<g.State.Battle.Events.Count)Step(g,x=>x.AdvanceEvent());}
        var source=new OriginalEffectData(rom);for(var i=0;i<304;i++)Check(data.Combat.KaiokenFactors[i]==source.ReadByte(0x1D8E7B+i),"Converted Kaio-Ken factor table");
        foreach(var level in new[]{1,10,11,20,48})foreach(byte card in new byte[]{1,4,8})foreach(var power in new[]{0,999,0xF00001})foreach(byte previous in new byte[]{0,4})
        {
            var actor=data.CreateActor(57,0,20);actor.Level=(byte)level;actor.CardAttack=card;actor.CurrentHp=123;actor.CurrentKi=50;actor.BaseBattlePower=power;
            var state=new PcKaiokenState{BasePower=777,Factor=previous};state.Activate(data,actor);
            var expected=PcReferenceCombat.KaiokenBoost(rom,level,card,power,previous,777);
            Check(actor.CardId==expected.Identity&&actor.BaseBattlePower==expected.Power&&actor.CurrentHp==expected.Hp&&actor.CurrentKi==expected.Ki&&state.BasePower==expected.BasePower&&state.Factor==expected.Factor&&state.Active==expected.Active,"Pure source boost/old backup/odd power/24-bit carry");boosts++;
        }
        foreach(var ki in new[]{0,9,10,11,19,20,21,65535})foreach(var active in new[]{false,true})foreach(var previous in new[]{false,true})foreach(var player in new[]{false,true})foreach(var action in new[]{0,0x33,0x34,0x3C})
        {
            var actor=data.CreateActor(58,0,20);actor.CurrentHp=123;actor.CurrentKi=ki;actor.BaseBattlePower=1200;
            var state=new PcKaiokenState{BasePower=777,Factor=4,Active=active,PreviousActive=previous};var raw=data.Actions.Single(a=>a.Id==action).KiCost;
            state.Complete(actor,raw,player,action);var expected=PcReferenceCombat.KaiokenResources(rom,58,ki,1200,777,4,active,previous,action,player);
            Check(actor.CardId==expected.Identity&&actor.CurrentKi==expected.Ki&&actor.BaseBattlePower==expected.Power&&state.Active==expected.Active&&state.PreviousActive==expected.PreviousActive,"Pure source upkeep/clamp/exhaustion/side/grab gate");costs++;
        }
        PcSession Fixture()
        {
            var g=PcSession.New(content,skipOpening:true);g.State.Party=[PcFighter.Create(data,57,0,20)];var p=g.State.Party[0];p.Hp=12345;p.MaxHp=60000;p.Ki=p.MaxKi=200;p.Bp=40;
            g.State.Hand[0]=new(8,8,5);g.BeginBattle(18);var e=g.State.Battle!.Enemies[0];e.Hp=e.MaxHp=60000;e.Bp=40;e.Ki=0;e.Style=0;e.Attack=1;e.Defense=8;e.Status=255;return g;
        }
        var game=Fixture();Check(game.AvailableSkills(0,0).Contains(6),"Actual trained Goku Kaio-Ken slot");
        Step(game,g=>g.CommitRound([new(0,0,6,0)]));var first=game.State.Battle!.Events[0];var goku=game.State.Party[0];
        var turns=game.State.Battle.Events.Count(v=>!v.EnemyActor&&v.Kind is PcBattleEventKind.Damage or PcBattleEventKind.PowerBoost);
        Check(first.Kind==PcBattleEventKind.PowerBoost&&first.Damage==0&&goku.Id==58&&goku.Kaioken is{Active:true}&&goku.Bp>40&&goku.Ki==200-turns*10&&goku.Hp==12345,"Real activation and later same-round upkeep without healing");Drain(game);
        var kiBefore=goku.Ki;game.State.Hand[0]=new(8,8,5);var opponent=game.State.Battle.Enemies[0];opponent.Style=0;opponent.Attack=1;opponent.Status=255;
        var beamActor=goku.ToRecord(data);beamActor.CardAttack=beamActor.CardDefense=8;beamActor.Mode=5;
        var beam=data.ResolveAction(58,5,8);beamActor.ActionId=0x34;beamActor.ActionMetadata=beam.Metadata;beamActor.ActionScale=beam.Scale;
        var beamTarget=opponent.ToRecord(data);var rng=new OriginalRandomState(game.State.AttackRandom,game.State.DefenseRandom);var latch=rng.AdvanceAttack();
        var history=new RepeatedTargetState(game.State.Battle.RepeatedSide,game.State.Battle.RepeatedTarget,game.State.Battle.RepeatedCount).Select(0,0,(ushort)(opponent.FormationSlot*32));
        var calculated=PcReferenceCombat.Calculate(rom,beamActor,beamTarget,18,0,latch,0,history.Count,false);
        var beamDamage=calculated.Hits==0||calculated.Rank<2?0:Math.Min(beamTarget.CurrentHp,calculated.Damage);beamTarget.CurrentHp-=beamDamage;
        var count=PcReferenceCombat.KienzanFollowUp(rom,beamActor,beamTarget,calculated.Hits,calculated.Rank,latch,true,0x53);
        beamActor.ActionId=0;var follow=PcReferenceCombat.Calculate(rom,beamActor,beamTarget,18,0,latch,calculated.Hits==0?(byte)1:(byte)0,unchecked((byte)(history.Count+1)),false,true,count);
        Step(game,g=>g.CommitRound([new(0,0,5,0)]));goku=game.State.Party[0];
        Check(game.State.Battle.Events[0].Damage==beamDamage,"Actual boosted beam source damage with retained repeat history");
        var physical=game.State.Battle.Events.Where(v=>v.Kind==PcBattleEventKind.FollowUp).ToArray();
        Check(physical.Length==(count==0?0:1),"Boosted beam source physical follow-up gate");
        if(physical.Length!=0)Check(physical[0].Damage==(follow.Rank<2?0:Math.Min(beamTarget.CurrentHp,follow.Damage)),"Boosted beam source physical follow-up damage");
        Check(game.State.Battle.Events[0] is{EnemyActor:false,Action:0x34},"Actual boosted Goku beam slot");
        var later=game.State.Battle.Events.Count(v=>!v.EnemyActor&&v.Kind==PcBattleEventKind.Damage&&v.Action==0);
        Check(goku.Ki==kiBefore-20-later*10&&goku.Id==58&&goku.Kaioken is{Active:true},"Boosted beam and physical continuations debit raw cost/upkeep once");Drain(game);
        goku.Ki=10;game.State.Hand[0]=new(8,8,1);opponent=game.State.Battle.Enemies[0];opponent.Style=0;opponent.Attack=1;opponent.Status=255;
        Step(game,g=>g.CommitRound([new(0,0,0,0)]));
        Check(game.State.Party[0] is{Id:57,Ki:0,Bp:40,Kaioken:null}&&game.State.Battle.Events.Any(v=>v.Kind==PcBattleEventKind.PowerRestored),"Real exhaustion restores normal Goku and retained base power");Drain(game);
        var earned=Fixture();Step(earned,g=>g.CommitRound([new(0,0,6,0)]));Drain(earned);goku=earned.State.Party[0];
        var reward=data.Actor(6).Experience;goku.Experience=data.Curves.Single(c=>c.Id==0).Levels.Single(l=>l.Level==21).Experience-reward;
        var normal=goku.ToRecord(data);normal.CardId=57;normal.BaseBattlePower=40;
        var growth=PcReferenceCombat.LevelUp(rom,normal,0,goku.Experience+reward);
        earned.State.Battle!.Enemies[0].Hp=0;earned.State.Phase=PcPhase.Victory;Step(earned,g=>PcBattleDropChecks.FinishVictory(g));goku=earned.State.Party[0];
        Check(goku.Id==57&&goku.Kaioken is null&&goku.BattlePowerBackup is null&&goku.Bp==growth.Bp&&goku.Level==growth.Level&&goku.Hp==growth.Hp&&goku.Ki==growth.Ki,"Pre-battle power restores before earned XP/level increments");
        var bad=Fixture();bad.State.Party[0].Ki=9;var before=bad.Save();var rejected=false;
        try{bad.CommitRound([new(0,0,6,0)]);}catch(ArgumentException){rejected=true;}Check(rejected&&bad.Save()==before,"Unpayable boost rejects atomically");
        bad=Fixture();Step(bad,g=>g.CommitRound([new(0,0,6,0)]));var invalid=JsonSerializer.Deserialize<PcSave>(bad.Save())!;invalid.Party[0].Kaioken!.Active=false;rejected=false;
        try{PcSession.Restore(content,JsonSerializer.Serialize(invalid));}catch(InvalidDataException){rejected=true;}Check(rejected,"Invalid saved Kaio-Ken owner rejected");
        invalid=JsonSerializer.Deserialize<PcSave>(bad.Save())!;invalid.Party[0].BattlePowerBackup=null;rejected=false;
        try{PcSession.Restore(content,JsonSerializer.Serialize(invalid));}catch(InvalidDataException){rejected=true;}Check(rejected,"Missing saved boost power backup rejected");
        foreach(var seed in new ushort[]{0,1,15,255})foreach(var level in new[]{9,20})foreach(var enemyPower in new[]{100L,1000L})
        {
            var g=PcSession.New(content,skipOpening:true);g.State.Party=[PcFighter.Create(data,9,1,level)];var p=g.State.Party[0];p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=100;p.Bp=1000;
            g.State.Hand[0]=new(8,8,5);g.BeginBattle(21);var e=g.State.Battle!.Enemies[0];e.Hp=e.MaxHp=60000;e.Bp=enemyPower;e.Ki=0;e.Attack=1;e.Defense=8;e.Style=0;g.State.AttackRandom=seed;
            var actor=p.ToRecord(data);var target=e.ToRecord(data);actor.CardAttack=8;actor.CardDefense=8;actor.Mode=5;var action=data.ResolveAction(9,4,8);actor.ActionId=17;actor.ActionMetadata=action.Metadata;actor.ActionScale=action.Scale;
            var random=new OriginalRandomState(seed,g.State.DefenseRandom);var expected=PcReferenceCombat.Calculate(rom,actor,target,21,0,random.AdvanceAttack(),0,1,false);
            Step(g,x=>x.CommitRound([new(0,0,4,0)]));var ev=g.State.Battle.Events[0];
            Check(!ev.EnemyActor&&ev.Action==17&&ev.Damage==(expected.Hits==0||expected.Rank<2?0:Math.Min(60000,expected.Damage))&&g.State.Party[0].Ki==85,"Actual healthy Gohan Masenko source damage and15Ki cost");beams++;Drain(g);
        }
        return [$"Independent Kaio-Ken passes {boosts} pure-source boost vectors,{costs} exact resource/upkeep gates,{beams} actual Masenko damage cases and {futures} saved futures.",
            "Actual boost/boosted beam/physical upkeep/exhaustion and original power before earned levels pass; typed retained state and atomic invalid orders are checked. All304 factor bytes match the offline source.",
            "Gohan support/rage,flag5 route,Vegeta victory scenes,full presentation/audio/combat and complete campaign remain unfinished; altered-stat and selected-victory fixtures are component evidence."];
    }
}
