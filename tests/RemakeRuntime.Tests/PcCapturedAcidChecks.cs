using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeCore.Random;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcCapturedAcidChecks
{
    internal static object Run(PcContent content,byte[] rom)
    {
        var data=content.Data;var source=new OriginalEffectData(rom);var checks=0;var futures=0;var captureRounds=0;var playerCasts=0;var enemyCasts=0;var refusals=0;var sourceCases=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action)
        {
            var before=g.Save();var loaded=PcSession.Restore(content,before);Check(loaded.Save()==before,"Acid canonical predecessor");
            action(g);action(loaded);Check(g.Save()==loaded.Save(),"Acid exact saved public future");
            Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"Acid canonical successor");futures++;
        }
        void Drain(PcSession g){while(g.State.Battle is{} b&&b.EventCursor<b.Events.Count)Step(g,x=>x.AdvanceEvent());}
        void Reject(PcSession g,PcOrder order)
        {
            var before=g.Save();try{g.CommitRound([order]);}catch(ArgumentException){Check(g.Save()==before,"Invalid Acid command refuses atomically");refusals++;return;}
            throw new InvalidOperationException("Invalid captured Acid order accepted.");
        }
        void Pin(int address,string hex){var bytes=Convert.FromHexString(hex);Check(bytes.Select((v,i)=>source.ReadByte(address+i)==v).All(ok=>ok),$"Primary Acid owner pin {address:X6}");}
        Pin(0x02B8FA,"03000C0D100A1004000A001400");Check(source.ReadByte(0x038857)==6,"Raw12 retains six-Ki cost");
        Pin(0x05A7AC,"C92BD035A900EBADC3144A4A4A4AAAC220BF88A9052D2A15D01CBF88A9050D2A158D2A15E22020C0B6B917004A85004A186500991700E22060");
        Pin(0x05B6C0,"A00014ADC2142901D003A0401460");Pin(0x05A988,"010002000400080010002000400080000001");
        Pin(0x059701,"9CE8159CC1149CF314C2209CF414E2209CE8149CEE019CEA149CED149CEE149C29159C2A15");
        // Pins preserve the byte-width reset. This test covers physical slots
        // zero through two only; no assertion about the ninth bit's lifetime.
        (int Defense,int Hp,int Mask) Oracle(bool enemy,int playerSlot,int mask,int defense,int hp,BattleResultState result)
        {
            var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x14C2,enemy?1:0);m.WriteWord(0x14C3,playerSlot*32);m.WriteWord(0x152A,mask);m.WriteByte(0xB7,0x2B);m.WriteByte(0xEA3,46);
            foreach(var at in new[]{0x1400,0x1440}){m.WriteByte(at,0x40);m.WriteByte(at+1,at==0x1400?6:25);m.WriteByte(at+32,at==0x1400?6:25);m.WriteWord(at+3,60000);m.WriteWord(at+10,60000);}
            var target=enemy?0x1400:0x1440;m.WriteWord(target+3,hp);m.WriteByte(target+23,defense);
            m.WriteByte(0x14CC,result.HitCount);m.WriteByte(0x14CD,result.Rank);m.WriteWord(0x14CF,result.DamageLowWord);m.WriteByte(0x14D1,result.DamageHigh);
            new OriginalBattleResultApplication(source,m).Apply();sourceCases++;return(m.ReadByte(target+23),m.ReadWord(target+3),m.ReadWord(0x152A));
        }
        foreach(var enemy in new[]{false,true})foreach(var defense in new[]{0,1,31,255})
        {
            var result=Oracle(enemy,2,0,defense,60000,new(0,0,0));var half=defense>>1;
            Check(result==(half+(half>>1),60000,4),"Source Acid reduces opposing defense on a miss, using its physical player-slot word mask");
        }
        var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;game.State.Map=17;game.State.X=game.State.Y=128;game.State.WorldPlayerGroup=1;
        game.State.Party=[PcFighter.Create(data,49,7,36),PcFighter.Create(data,9,1,20),PcFighter.Create(data,11,3,20)];
        Check(data.Map(17).Regions.Any(r=>r.Groups.Contains(46)),"Actual ordinary Namek17 group46 supplies Saibaman");game.BeginBattle(46);
        void PrepareCapture(int captain)
        {
            foreach(var p in game.State.Party){p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=300;p.Bp=1;p.Status=129;}
            game.State.Party[captain].Status=0;game.State.Party[captain].Bp=0x700000;
            foreach(var e in game.State.Battle!.Enemies){e.Hp=e.MaxHp=60000;e.Ki=e.MaxKi=300;e.Bp=1;e.Status=129;e.Attack=e.Defense=1;e.Style=0;}
            game.State.Hand[0]=new(8,8,5);
        }
        PrepareCapture(0);Step(game,g=>g.CommitRound([new(0,0,4,0)]));captureRounds++;Drain(game);
        Check(game.State.Party[0].Id==49&&game.State.Party.All(p=>p.Id!=6)&&game.State.Battle!.BodyChange is{State:2,Player:0},"Single cast alone does not prove Saibaman acquisition");
        Step(game,g=>g.ReorderParty([1,0,2]));PrepareCapture(1);Step(game,g=>g.CommitRound([new(1,0,4,1)]));captureRounds++;Drain(game);
        Check(game.State.Party[0] is{Id:6,BodyChangeOrigin:9}&&game.State.Battle!.BodyChange is{State:2,Player:1}&&game.State.Party[0].ToRecord(data).SlotFlags==0x40,"Actual repeated cast acquires physical Saibaman outside bound menu slot1");
        game.State.Hand[0]=new(8,8,5);var supported=game.SupportedSkills(6).ToArray();var available=game.AvailableSkills(0,0).ToArray();
        var runtime=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(PcSession).Assembly.Location)));
        if(!supported.Contains(1)||!available.Contains(1))return new{Passed=false,Stage="CapturedAcidManualAvailability",AcquiredActor=game.State.Party[0].Id,ActualCaptureRounds=captureRounds,Supported=supported,Available=available,ExpectedSlot=1,Raw=12,Cost=game.SkillCost(0,0,1),RuntimeSha256=runtime,Checks=checks,SavedFutures=futures};
        Check(data.ResolveAction(6,1,8) is{ActionId:12,KiCost:6,Metadata:10,Scale:10},"Captured Acid uses original counted slot1 and raw12 coefficients");
        var acquired=game.Save();var low=PcSession.Restore(content,acquired);low.State.Party[0].Ki=5;Reject(low,new(0,0,1,4));
        var wrong=PcSession.Restore(content,acquired);wrong.State.Hand[0]=new(8,8,0);Reject(wrong,new(0,0,1,4));Reject(PcSession.Restore(content,acquired),new(0,0,1,PcSession.AllBattleTargets));
        var observations=new List<object>();
        int Mask(PcSession g)=>g.State.Battle!.AcidTargets.Aggregate(0,(mask,index)=>mask|source.ReadWord(0x05A988+index*2));
        void PrepareRound(PcSession g,int player,bool weak=false)
        {
            foreach(var p in g.State.Party){p.Status=129;}
            g.State.Party[player].Status=0;g.State.Party[player].StatusGate=0;g.State.Party[player].Bp=weak?1:5000;g.State.Party[player].BattleRage=3;
            foreach(var e in g.State.Battle!.Enemies){e.Status=129;e.StatusGate=0;e.Ki=0;e.Bp=weak?0xFFFFFF:5000;e.Attack=1;e.Defense=8;e.Style=0;e.BattleRage=0;e.Level=g.State.Party[player].Level+20;}
            g.State.Hand[0]=new(8,8,5);g.State.AttackRandom=3;
        }
        void Cast(PcSession g,int pi,int ti,bool weak=false)
        {
            PrepareRound(g,pi,weak);var b=g.State.Battle!;var actor=g.State.Party[pi];var target=b.Enemies[ti];var defense=target.ToRecord(data).DefenseScale;var hp=target.Hp;var ki=actor.Ki;var mask=Mask(g);
            Check(g.BattleOrderTargets(pi,0,1).SequenceEqual(Enumerable.Range(0,b.Enemies.Count)),"Captured Acid uses ordinary living chosen-enemy targets");
            var a=actor.ToRecord(data);a.CardAttack=a.CardDefense=8;a.Mode=5;a.ActionId=12;a.ActionMetadata=a.ActionScale=10;var opposing=target.ToRecord(data);
            var repeat=new RepeatedTargetState(b.RepeatedSide,b.RepeatedTarget,b.RepeatedCount).Select(0,(ushort)(pi*32),(ushort)(target.FormationSlot*32));var latch=new OriginalRandomState(3,0).AdvanceAttack();
            var calc=PcReferenceCombat.Calculate(rom,a,opposing,b.Encounter,0,latch,0,repeat.Count,false);var flags=ActionPropertyFlagConsumer.Apply(data.Actions.Single(d=>d.Id==12).Flags,calc.Hits,calc.Rank);
            var expected=Oracle(false,pi,mask,defense,hp,new(flags.HitCount,flags.Rank,calc.Damage));
            var before=JsonSerializer.Serialize(new{g.State.Inventory,g.State.Zeni,g.State.StoredParty,Party=g.State.Party.Select(p=>new{p.Id,p.Curve,p.Hp,p.Bp,p.Level,p.Experience,p.MaxHp,p.MaxKi}),Others=b.Enemies.Where((e,i)=>i!=ti).Select(e=>new{e.Id,e.Hp,e.Ki,e.Bp,EffectiveDefense=e.ToRecord(data).DefenseScale})});
            var hand=g.State.Hand.ToArray();var rawDefenseBefore=b.Enemies.Select((e,i)=>new{Index=i,e.Id,RawDefense=e.BattleDefense,EffectiveDefense=e.ToRecord(data).DefenseScale}).ToArray();Step(g,x=>x.CommitRound([new(pi,0,1,ti)]));playerCasts++;b=g.State.Battle!;
            var ev=b.Events.Where(e=>!e.EnemyActor&&e.Actor==pi&&e.Action==12&&e.Kind==PcBattleEventKind.Damage).ToArray();
            var witness=new{Player=pi,Target=ti,Weak=weak,BeforeDefense=defense,ExpectedDefense=expected.Defense,ActualDefense=b.Enemies[ti].ToRecord(data).DefenseScale,ExpectedHp=expected.Hp,ActualHp=b.Enemies[ti].Hp,BeforeMask=mask,ExpectedMask=expected.Mask,ActualMask=Mask(g),KiBefore=ki,KiAfter=g.State.Party[pi].Ki,Events=b.Events};observations.Add(witness);
            Check(ev.Length==1&&ev[0].Target==ti&&ev[0].Damage==hp-expected.Hp&&b.Enemies[ti].Hp==expected.Hp&&b.Enemies[ti].ToRecord(data).DefenseScale==expected.Defense&&Mask(g)==expected.Mask&&g.State.Party[pi].Ki==ki-6,"Actual player Acid matches source old-defense damage, opposing reduction and shared physical mask: "+JsonSerializer.Serialize(witness));
            var after=JsonSerializer.Serialize(new{g.State.Inventory,g.State.Zeni,g.State.StoredParty,Party=g.State.Party.Select(p=>new{p.Id,p.Curve,p.Hp,p.Bp,p.Level,p.Experience,p.MaxHp,p.MaxKi}),Others=b.Enemies.Where((e,i)=>i!=ti).Select(e=>new{e.Id,e.Hp,e.Ki,e.Bp,EffectiveDefense=e.ToRecord(data).DefenseScale})});
            var resources=new{Player=pi,Target=ti,ResourcesMatch=before==after,Before=JsonSerializer.Deserialize<JsonElement>(before),After=JsonSerializer.Deserialize<JsonElement>(after),BeforeHand=hand,AfterHand=g.State.Hand,BeforeDefenses=rawDefenseBefore,AfterDefenses=b.Enemies.Select((e,i)=>new{Index=i,e.Id,RawDefense=e.BattleDefense,EffectiveDefense=e.ToRecord(data).DefenseScale}).ToArray()};observations.Add(resources);
            Check(before==after&&g.State.Hand.Count==5&&g.State.Hand.Take(4).SequenceEqual(hand.Skip(1)),"Acid changes only selected enemy HP/defense, one caster Ki debit and the played card: "+JsonSerializer.Serialize(resources));Drain(g);
        }
        var main=PcSession.Restore(content,acquired);main.State.Party[0].Ki=24;foreach(var e in main.State.Battle!.Enemies)e.BattleDefense=31;
        Cast(main,0,4);Check(main.State.Battle!.Enemies[4].BattleDefense==22&&main.State.Battle.AcidTargets.SetEquals([0]),"First source31 defense becomes22 and spends caster0's shared bit");var afterFirst=main.Save();
        main.State.Battle.Enemies[3].BattleDefense=255;Cast(main,0,3);Check(main.State.Battle.Enemies[3].BattleDefense==255,"Saved caster0 bit blocks another enemy's defense reduction");
        Step(main,g=>g.ReorderParty([2,1,0]));Check(main.State.Party[2].Id==6&&main.State.Battle!.BodyChange is{Player:1}&&main.State.Battle.AcidTargets.SetEquals([0]),"Public reorder moves the body to unbound slot2 while source mask remains physical0");
        Cast(main,2,3);Check(main.State.Battle!.Enemies[3].BattleDefense==190&&main.State.Battle.AcidTargets.SetEquals([0,2]),"New physical caster2 uses its independent bit and reduces255 to190");
        var weak=PcSession.Restore(content,acquired);weak.State.Party[0].Ki=6;weak.State.Battle!.Enemies[4].BattleDefense=31;Cast(weak,0,4,true);Check(weak.State.Battle.Enemies[4].BattleDefense==22,"Weak or missed Acid still reduces defense");
        void EnemyAcid(PcSession g,bool alreadyUsed)
        {
            var b=g.State.Battle!;Check((g.State.Party[0].Id==6)&&b.Enemies[2].Id==6,"Actual captured party and untouched Saibaman enemy supply both Acid sides");
            foreach(var p in g.State.Party)p.Status=129;var player=g.State.Party[0];player.Status=0;player.Bp=5000;player.BattleDefense=31;
            foreach(var e in b.Enemies){e.Status=129;e.Ki=0;e.Bp=5000;e.Attack=1;e.Defense=8;e.Style=0;}
            Check(((Mask(g)&1)!=0)==alreadyUsed,"Cross-side fixture preserves its actual prior physical0 mask");var sourceDefense=Oracle(true,0,Mask(g),31,player.Hp,new(0,0,0));
            var enemy=b.Enemies[2];enemy.Status=0;enemy.Hp=enemy.MaxHp=60000;enemy.Bp=1;enemy.Ki=6;enemy.Style=5;enemy.Attack=enemy.Defense=8;g.State.Hand[0]=new(1,8,0);g.State.AttackRandom=3;
            Step(g,x=>x.CommitRound([new(0,0,0,4)]));enemyCasts++;b=g.State.Battle!;
            Check(b.Events.Any(e=>e.EnemyActor&&e.Actor==2&&e.Target==0&&e.Action==12)&&g.State.Party[0].BattleDefense==sourceDefense.Defense&&b.Enemies[2].Ki==0&&Mask(g)==sourceDefense.Mask&&b.AcidTargets.SetEquals([0]),"Actual enemy Acid shares player0's existing mask with the manual caster: "+JsonSerializer.Serialize(new{alreadyUsed,Defense=g.State.Party[0].BattleDefense,Mask=b.AcidTargets,b.Events}));Drain(g);
        }
        var playerFirst=PcSession.Restore(content,afterFirst);EnemyAcid(playerFirst,true);
        var enemyFirst=PcSession.Restore(content,acquired);enemyFirst.State.Party[0].Ki=24;EnemyAcid(enemyFirst,false);enemyFirst.State.Battle!.Enemies[4].BattleDefense=31;Cast(enemyFirst,0,4);Check(enemyFirst.State.Battle.Enemies[4].BattleDefense==31,"Prior enemy cast blocks player0 Acid on a fresh enemy target");
        enemyFirst.State.AttackRandom=0;var hpBefore=enemyFirst.State.Party.Select(p=>p.Hp).ToArray();var kiBefore=enemyFirst.State.Party.Select(p=>p.Ki).ToArray();Step(enemyFirst,g=>Check(g.TryRun(),"Declared source roll permits public Run without a combat round"));
        Check(enemyFirst.State.Battle is null&&enemyFirst.State.Phase==PcPhase.Field&&enemyFirst.State.Party.All(p=>p.BattleDefense is null)&&enemyFirst.State.Party.Select(p=>p.Hp).SequenceEqual(hpBefore)&&enemyFirst.State.Party.Select(p=>p.Ki).SequenceEqual(kiBefore),"Public field return restores defense while preserving actual remaining HP/Ki");
        Step(enemyFirst,g=>g.BeginBattle(46));Check(enemyFirst.State.Battle!.AcidTargets.Count==0,"New battle clears the tested low-slot mask history");enemyFirst.State.Battle.Enemies[4].BattleDefense=31;Cast(enemyFirst,0,4);Check(enemyFirst.State.Battle.Enemies[4].BattleDefense==22,"Physical caster0 can apply Acid again in a new battle");
        return new{Passed=true,Checks=checks,SourceCases=sourceCases,ActualCaptureRounds=captureRounds,ActualPlayerAcidCasts=playerCasts,ActualEnemyAcidCasts=enemyCasts,SavedFutures=futures,Refusals=refusals,SharedMaskSlots=new[]{0,2},PublicRunAndFreshBattle=true,NinthBitLifetimeClaimed=false,Observations=observations,RuntimeSha256=runtime,Scope="Actual three-party regional46 repeated Body Change capture; original raw12 player/opponent recipient and shared physical-player mask, unconditional reduction, old-defense first damage, saves, reorder outside bound menu, both enemy/player mask-collision orders, six-Ki/resources and public Run/new-battle low-slot cleanup. Assisted retained-Ginyu/stat components, no earned campaign or ninth-bit persistence claim."};
    }
}
