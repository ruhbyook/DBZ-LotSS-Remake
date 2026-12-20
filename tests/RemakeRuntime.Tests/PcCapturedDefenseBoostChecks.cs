using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeCore.Random;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcCapturedDefenseBoostChecks
{
    private sealed record SourceBoost(int Recipient,int Rng,int[] Before,int[] Prepass,int[] After,int WorkingDefense,int Ki,int FollowUpDamage,int Message);
    internal static object Run(PcContent content,byte[] rom)
    {
        var data=content.Data;var source=new OriginalEffectData(rom);var checks=0;var futures=0;var captures=0;var casts=0;var enemiesCast=0;var refusals=0;var sourceCases=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action)
        {
            var before=g.Save();var loaded=PcSession.Restore(content,before);Check(loaded.Save()==before,"Defense boost canonical predecessor");
            action(g);action(loaded);Check(g.Save()==loaded.Save(),"Defense boost exact saved public future");
            Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"Defense boost canonical successor");futures++;
        }
        void Drain(PcSession g){while(g.State.Battle is{} b&&b.EventCursor<b.Events.Count)Step(g,x=>x.AdvanceEvent());}
        void Reject(PcSession g,PcOrder order)
        {
            var before=g.Save();try{g.CommitRound([order]);}catch(ArgumentException){Check(g.Save()==before,"Invalid captured boost refuses atomically");refusals++;return;}
            throw new InvalidOperationException("Invalid captured defense boost accepted.");
        }
        void Pin(int address,string hex){var bytes=Convert.FromHexString(hex);Check(bytes.Select((v,i)=>source.ReadByte(address+i)==v).All(ok=>ok),$"Primary defense boost pin {address:X6}");}
        Pin(0x02BB07,"03001A2510FFFF0400FF00FF00");Check(source.ReadByte(0x038870)==6,"Raw37 retains six-Ki cost");
        Pin(0x05B3C8,"2263B60522A38200A900EBA5100A0A0AAA6410A52F291FDFE5B3059005E610E880F54C8BB3");
        Pin(0x0D8397,"12");Pin(0x05B2B9,"48A900EB68AABF70830D4822A3820068242F50044A4A4A4A290F8510");
        Pin(0x05A34A,"C944D04622A38200");Pin(0x059D6F,"AEC514BD120E48A00000B940149D000EE8C8C0200090F368AEC5149D120E");
        Check(source.ReadWord(0x1E8088)==0xACAF&&source.ReadWord(0x1E8182)==0xACE4,"Actual effect44 paired stream pointers are unchanged");
        // Exact full effect44 source regions: display/impact/sound commands
        // leave working defense unchanged before the qualified32-byte copyback.
        Pin(0x1EACAF,"2B00272802402427F204402427F303402B140E240A423364172B000E002B183518013C2B000A0027F003402B140E280A1401150000");
        Pin(0x1EACE4,"1501140042333C17350B2B16013C35FF00");
        SourceBoost Oracle(BattleRecord[] players,BattleRecord[] foes,int player,int selected,bool enemy,ushort prepassRng,bool followUp=false)
        {
            var m=new EffectVmMemory(new byte[0x20000]);
            void Write(int at,BattleRecord r)
            {
                m.WriteByte(at,r.SlotFlags);m.WriteByte(at+1,r.CardId);m.WriteByte(at+2,r.Level);m.WriteWord(at+3,r.CurrentHp);m.WriteWord(at+5,r.CurrentKi);m.WriteWord(at+7,(int)r.BaseBattlePower);m.WriteByte(at+9,(int)(r.BaseBattlePower>>16));m.WriteWord(at+10,r.MaxHp);m.WriteWord(at+12,r.MaxKi);
                m.WriteByte(at+14,r.PriorityValue);m.WriteByte(at+18,r.ActionId);m.WriteByte(at+20,r.CardAttack);m.WriteByte(at+21,r.CardDefense);m.WriteByte(at+22,r.Mode);m.WriteByte(at+23,r.DefenseScale);m.WriteByte(at+24,r.Control);m.WriteByte(at+25,r.StatusCounter);m.WriteByte(at+27,r.FavoriteCardStyle);m.WriteByte(at+28,r.OriginalRosterIndex);m.WriteByte(at+29,r.ActionMetadata);m.WriteByte(at+30,r.ActionScale);
            }
            for(var i=0;i<players.Length;i++)Write(0xB00+i*32,players[i]);for(var i=0;i<foes.Length;i++)Write(0xE00+i*32,foes[i]);Write(0x1400,players[player]);Write(0x1440,foes[selected]);
            m.WriteWord(0x14C3,player*32);m.WriteWord(0x14C5,selected*32);m.WriteByte(0x14C2,enemy?1:0);m.WriteByte(0xB7,0x44);m.WriteWord(0x2F,prepassRng);m.WriteByte(0x14DF,1);m.WriteByte(0x14DC,enemy?1:0);m.WriteWord(0x14DD,(enemy?player:selected)*32);m.WriteByte(0xEA3,76);
            var active=enemy?0x1440:0x1400;m.WriteByte(active+18,37);m.WriteByte(active+29,255);m.WriteByte(active+30,255);m.WriteByte((enemy?0xE00+selected*32:0xB00+player*32)+18,37);
            m.WriteByte(0xAB,3);m.WriteWord(0x726,1);var before=foes.Select(e=>e.DefenseScale).ToArray();new OriginalBattleStateDispatch(source,m).ExecuteTick();
            var prepass=Enumerable.Range(0,foes.Length).Select(i=>m.ReadByte(0xE17+i*32)).ToArray();var working=m.ReadByte(0x1457);var rng=m.ReadWord(0x2F);var recipient=(rng&7);var message=new OriginalBattleResultApplication(source,m).Apply();
            Check(recipient<foes.Length&&message==0x50&&m.ReadWord(0x1527)==0&&working==before[selected],"Source prepass changes a persistent enemy only; selected working defense remains old and result caption50 has no HP effect");
            var damage=0;
            if(followUp)
            {
                var hp=m.ReadWord(0x1443);m.WriteByte(0xAB,6);new OriginalBattleStateDispatch(source,m).ExecuteTick();Check(m.ReadByte(0xB7)==0x12&&m.ReadByte(0x14CC)==1,"Source boost's updated latch permits the controlled physical continuation");new OriginalBattleResultApplication(source,m).Apply();damage=hp-m.ReadWord(0x1443);
            }
            new OriginalBattleCompletion(source,m).ApplyResourcesAndCopyBack();sourceCases++;
            return new(recipient,rng,before,prepass,Enumerable.Range(0,foes.Length).Select(i=>m.ReadByte(0xE17+i*32)).ToArray(),working,m.ReadWord(active+5),damage,message);
        }
        PcSession EnemyFixture()
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Map=24;g.State.X=g.State.Y=128;g.State.WorldPlayerGroup=2;g.State.Party=[PcFighter.Create(data,9,1,40)];g.State.Party[0].Hp=g.State.Party[0].MaxHp=60000;g.State.Party[0].Bp=1;
            g.BeginBattle(76);return g;
        }
        var enemyObservations=new List<object>();var enemyOwnersPass=true;
        foreach(var seed in new ushort[]{6,0})
        {
            var g=EnemyFixture();var b=g.State.Battle!;foreach(var e in b.Enemies){e.Hp=e.MaxHp=60000;e.Ki=0;e.Bp=5000;e.Status=129;e.Style=0;e.Attack=1;e.Defense=8;e.BattleRage=0;e.BattleDefense=40;}
            var actor=b.Enemies[2];actor.Status=0;actor.Ki=6;actor.Style=5;actor.Attack=actor.Defense=8;b.Enemies[4].BattleDefense=250;g.State.Hand[0]=new(1,8,0);g.State.AttackRandom=seed;
            var ps=g.State.Party.Select(p=>p.ToRecord(data)).ToArray();ps[0].CardAttack=1;ps[0].CardDefense=8;ps[0].Control=128;var es=b.Enemies.Select(e=>e.ToRecord(data)).ToArray();es[2].ActionId=37;es[2].ActionMetadata=es[2].ActionScale=255;
            // Source85:B20E priority and85:B2B9 automatic targeting precede
            // the per-action latch; even one eligible player uses policy2 weighted RNG.
            foreach(var e in es)e.Control|=128;
            var rng=new OriginalRandomState(seed,0);var priority=OriginalTurnPriority.Select(ps,es,rng);var afterPriority=rng.Attack;
            Check(priority.Actor is{Side:BattleSide.Opponent,Index:2}&&priority.RandomTieBreaks==0&&afterPriority==seed,"Source priority isolates Lu2 without hidden tie RNG");
            var policy=OriginalAutomaticTarget.Select(source.ReadByte(0x0D8370+39),BattleSide.Opponent,es[2],ps,Enumerable.Range(0,72).Select(i=>source.ReadByte(0x05B3ED+i)).ToArray(),Enumerable.Range(0,128).Select(i=>source.ReadByte(0x0D8200+i)).ToArray(),rng);var afterTarget=rng.Attack;
            Check(policy.Policy==2&&policy.PreferredIndex==0&&policy.ActionOverride is null&&policy.RandomAdvances==2&&afterTarget==(seed==6?252:102),"Source automatic target policy consumes both policy and target draws with one participating player");
            rng.AdvanceAttack();var actionRng=rng.Attack;var expected=Oracle(ps,es,0,2,true,actionRng);
            Check(actionRng==(seed==6?1277:527)&&expected.Rng==(seed==6?6402:2652)&&expected.Recipient==(seed==6?2:4),"Source full RNG prefix reaches selected versus disjoint defense recipients");
            var primitive=es.Select(e=>BattleRecordSnapshot.FromRecord(e).ToRecord()).ToArray();var primitiveRng=new OriginalRandomState(rng.Attack,0);var picked=PcGuardSkills.BoostDefense(primitive,primitiveRng,Enumerable.Range(0,5).ToArray());
            Check(picked==expected.Recipient&&primitiveRng.Attack==expected.Rng&&primitive.Select(e=>e.DefenseScale).SequenceEqual(expected.Prepass),"Unchanged native prepass selects source physical recipient and full rejection-sampled RNG");
            Step(g,x=>x.CommitRound([new(0,0,0,0)]));enemiesCast++;b=g.State.Battle!;var actual=b.Enemies.Select(e=>e.ToRecord(data).DefenseScale).ToArray();var ev=b.Events.Where(e=>e.EnemyActor&&e.Actor==2&&e.Action==37&&e.Kind==PcBattleEventKind.DefenseBoost).ToArray();
            var ok=actual.SequenceEqual(expected.After)&&ev.Length==1&&ev[0].Target==expected.Recipient&&b.Enemies[2].Ki==0;enemyOwnersPass&=ok;
            enemyObservations.Add(new{Seed=seed,SourcePriority=priority,AfterPriorityRng=afterPriority,TargetPolicy=policy,AfterTargetRng=afterTarget,ActionRng=actionRng,Expected=expected,Actual=actual,ActorKi=b.Enemies[2].Ki,Passed=ok,Events=b.Events});Drain(g);
        }
        var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;game.State.Map=24;game.State.X=game.State.Y=128;game.State.WorldPlayerGroup=2;game.State.Party=[PcFighter.Create(data,49,7,36),PcFighter.Create(data,9,1,20)];
        Check(data.Map(24).Regions.Any(r=>r.Groups.Contains(76)),"Actual regional76 supplies Lu2");game.BeginBattle(76);Check(game.State.Battle!.Enemies.Select(e=>e.Id).SequenceEqual(new[]{48,39,39,39,39}),"Real76 physical bodies remain unchanged");
        void Prepare(int captain)
        {
            foreach(var p in game.State.Party){p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=300;p.Bp=1;p.Status=129;}game.State.Party[captain].Status=0;game.State.Party[captain].Bp=0x700000;
            foreach(var e in game.State.Battle!.Enemies){e.Hp=e.MaxHp=60000;e.Ki=e.MaxKi=300;e.Bp=1;e.Status=129;e.Attack=e.Defense=1;e.Style=0;}game.State.Hand[0]=new(8,8,5);
        }
        Prepare(0);Step(game,g=>g.CommitRound([new(0,0,4,0)]));captures++;Drain(game);Check(game.State.Party[0].Id==49&&game.State.Party.All(p=>p.Id!=39),"Single first cast is not false Lu2 acquisition");
        Step(game,g=>g.ReorderParty([1,0]));Prepare(1);Step(game,g=>g.CommitRound([new(1,0,4,1)]));captures++;Drain(game);
        Check(game.State.Party[0] is{Id:39,BodyChangeOrigin:9}&&game.State.Battle!.BodyChange is{State:2,Player:1},"Actual double cast/reorder acquires Lu2 outside bound player1 menu alias");game.State.Hand[0]=new(8,8,5);
        var available=game.AvailableSkills(0,0).ToArray();var supported=game.SupportedSkills(39).ToArray();var runtime=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(PcSession).Assembly.Location)));
        if(!enemyOwnersPass||!available.Contains(2))return new{Passed=false,Stage="SelectedRecipientCopyBackAndCapturedMenu",EnemyOwnerPassed=enemyOwnersPass,EnemyCases=enemyObservations,AcquiredActor=game.State.Party[0].Id,ActualCaptureRounds=captures,Available=available,Supported=supported,ExpectedSlot=2,Raw=37,Cost=game.SkillCost(0,0,2),RuntimeSha256=runtime,Checks=checks,SavedFutures=futures};
        Check(data.ResolveAction(39,2,8) is{ActionId:37,Metadata:255,Scale:255,KiCost:6},"Captured Power Up KI retains source counted slot2/raw25 and six-Ki cost");
        var acquired=game.Save();var low=PcSession.Restore(content,acquired);low.State.Party[0].Ki=5;Reject(low,new(0,0,2,0));var wrong=PcSession.Restore(content,acquired);wrong.State.Hand[0]=new(8,8,0);Reject(wrong,new(0,0,2,0));Reject(PcSession.Restore(content,acquired),new(0,0,2,PcSession.AllBattleTargets));
        var observations=new List<object>();
        void Cast(PcSession g,int chosen,bool followUp=false)
        {
            var b=g.State.Battle!;foreach(var p in g.State.Party)p.Status=129;var actor=g.State.Party[0];actor.Status=0;actor.Bp=5000;actor.BattleRage=3;
            foreach(var e in b.Enemies){e.Status=129;e.Ki=0;e.Bp=5000;e.Attack=1;e.Defense=8;e.Style=0;e.BattleRage=0;e.Level=actor.Level+20;}if(followUp)b.Enemies[chosen].Level=1;
            g.State.Hand[0]=new(8,8,5);g.State.AttackRandom=1;Check(g.BattleOrderTargets(0,0,2).SequenceEqual(new[]{0,1,2,3,4}),"Captured Lu2 chooses an ordinary enemy; source randomized beneficiary is separate");
            var ps=g.State.Party.Select(p=>p.ToRecord(data)).ToArray();ps[0].CardAttack=ps[0].CardDefense=8;ps[0].Mode=5;ps[0].ActionId=37;ps[0].ActionMetadata=ps[0].ActionScale=255;var es=b.Enemies.Select(e=>e.ToRecord(data)).ToArray();var rng=new OriginalRandomState(1,0);rng.AdvanceAttack();
            b.RepeatedSide=1;b.RepeatedTarget=0;b.RepeatedCount=0;var expected=Oracle(ps,es,0,chosen,false,rng.Attack,followUp);var ki=actor.Ki;var hp=b.Enemies.Select(e=>e.Hp).ToArray();
            var before=JsonSerializer.Serialize(new{g.State.Inventory,g.State.Zeni,g.State.StoredParty,Party=g.State.Party.Select(p=>new{p.Id,p.Curve,p.Hp,p.Bp,p.Level,p.Experience,p.MaxHp,p.MaxKi}),Flags=g.State.StoryFlags.Order(StringComparer.Ordinal)});var hand=g.State.Hand.ToArray();
            Step(g,x=>x.CommitRound([new(0,0,2,chosen)]));casts++;b=g.State.Battle!;var ev=b.Events.Where(e=>!e.EnemyActor&&e.Actor==0&&e.Action==37&&e.Kind==PcBattleEventKind.DefenseBoost).ToArray();
            var witness=new{ChosenEnemy=chosen,FollowUp=followUp,Expected=expected,ActualDefense=b.Enemies.Select(e=>e.ToRecord(data).DefenseScale).ToArray(),Ki=g.State.Party[0].Ki,Events=b.Events};observations.Add(witness);
            Check(ev.Length==1&&ev[0].Target==expected.Recipient&&b.Enemies.Select(e=>e.ToRecord(data).DefenseScale).SequenceEqual(expected.After)&&g.State.Party[0].Ki==ki-6,"Player cast buffs source enemy recipient, preserves selected-working overwrite and debits once: "+JsonSerializer.Serialize(witness));
            var physical=b.Events.Where(e=>!e.EnemyActor&&e.Actor==0&&e.Kind==PcBattleEventKind.FollowUp).ToArray();Check(physical.Sum(e=>e.Damage)==expected.FollowUpDamage&&physical.Length==(followUp?1:0),"Controlled physical follow-up uses OLD selected working defense");
            Check(b.Enemies.Select((e,i)=>e.Hp==hp[i]-(i==chosen?expected.FollowUpDamage:0)).All(ok=>ok)&&before==JsonSerializer.Serialize(new{g.State.Inventory,g.State.Zeni,g.State.StoredParty,Party=g.State.Party.Select(p=>new{p.Id,p.Curve,p.Hp,p.Bp,p.Level,p.Experience,p.MaxHp,p.MaxKi}),Flags=g.State.StoryFlags.Order(StringComparer.Ordinal)})&&g.State.Hand.Take(4).SequenceEqual(hand.Skip(1))&&g.State.Hand.Count==5,"Defense boost preserves source HP except an explicit continuation, party stats/economy and unused hand slots");Drain(g);
        }
        var repeated=PcSession.Restore(content,acquired);repeated.State.Party[0].Ki=24;foreach(var e in repeated.State.Battle!.Enemies)e.BattleDefense=40;
        Cast(repeated,0);Check(repeated.State.Battle!.Enemies[4].BattleDefense==60,"Disjoint enemy recipient keeps20 defense");Cast(repeated,0);Check(repeated.State.Battle.Enemies[4].BattleDefense==80,"No once mask: repeated disjoint casts stack20");
        Cast(repeated,4);Check(repeated.State.Battle.Enemies[4].BattleDefense==80,"Selecting the random beneficiary overwrites only the current boost at copyback");
        var saturated=PcSession.Restore(content,acquired);saturated.State.Party[0].Ki=6;foreach(var e in saturated.State.Battle!.Enemies)e.BattleDefense=40;saturated.State.Battle.Enemies[4].BattleDefense=250;Cast(saturated,0);Check(saturated.State.Battle.Enemies[4].BattleDefense==255,"Source defense saturates at255 without byte wrap");
        var continuation=PcSession.Restore(content,acquired);continuation.State.Party[0].Ki=6;foreach(var e in continuation.State.Battle!.Enemies)e.BattleDefense=40;Cast(continuation,4,true);
        var dead=PcSession.Restore(content,acquired);dead.State.Battle!.Enemies[4].Hp=0;Reject(dead,new(0,0,2,4));
        return new{Passed=true,Checks=checks,SourceCases=sourceCases,ActualEnemyBoostRounds=enemiesCast,ActualCaptureRounds=captures,ActualPlayerBoostRounds=casts,SavedFutures=futures,Refusals=refusals,EnemyCases=enemyObservations,PlayerCases=observations,RuntimeSha256=runtime,NewOnceMask=false,MediaAdded=false,Scope="Actual regional76 double Body Change/reorder capture of Lu2; source raw37/cost6 always random ENEMY beneficiary, selected-working copyback loss on both sides, retained disjoint boosts/repeat/saturation/RNG, old-defense physical continuation, resources/cards/refusals and canonical futures. Assisted components; no friendly retarget, ninth-bit, earned campaign or new media claim."};
    }
}
