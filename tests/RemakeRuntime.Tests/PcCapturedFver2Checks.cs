using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeCore.Random;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcCapturedFver2Checks
{
    internal static object Run(PcContent content,byte[] rom)
    {
        var data=content.Data;var source=new OriginalEffectData(rom);var checks=0;var futures=0;var captures=0;var casts=0;var refusals=0;var presentationTicks=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action)
        {
            var before=g.Save();var loaded=PcSession.Restore(content,before);Check(loaded.Save()==before,"Captured F.ver2 canonical predecessor");
            action(g);action(loaded);Check(g.Save()==loaded.Save(),"Captured F.ver2 exact saved public future");
            Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"Captured F.ver2 canonical successor");futures++;
        }
        void Drain(PcSession g){while(g.State.Battle is{} b&&b.EventCursor<b.Events.Count)Step(g,x=>x.AdvanceEvent());}
        void Reject(PcSession g,PcOrder order)
        {
            var before=g.Save();try{g.CommitRound([order]);}catch(ArgumentException){Check(g.Save()==before,"Invalid Surrounding Blasts refuses atomically");refusals++;return;}
            throw new InvalidOperationException("Invalid captured F.ver2 command accepted.");
        }
        var menu=Convert.FromHexString("02002A101004001900");
        Check(menu.Select((value,i)=>source.ReadByte(0x02BB5D+i)==value).All(ok=>ok)&&source.ReadByte(0x038875)==12,"Primary82:BB5D counted menu00/2A, metadata10, scale25 and83:8875 cost12");
        var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;game.State.Map=24;game.State.X=game.State.Y=128;game.State.WorldPlayerGroup=2;
        // Explicit retained-Ginyu/stat component, not an earned campaign.
        // The selected target identity is never injected into the party.
        game.State.Party=[PcFighter.Create(data,49,7,36),PcFighter.Create(data,9,1,20)];
        Check(data.Map(24).Regions.Any(r=>r.Groups.Contains(71)),"F.ver2 group71 belongs to actual ordinary Namek encounters");
        game.BeginBattle(71);Check(game.State.Battle!.Enemies.Select(e=>e.Id).SequenceEqual(new[]{45,48,48}),"Real group71 supplies F.ver2 and two Jeice2 bodies");
        void PrepareCapture(int captain)
        {
            foreach(var p in game.State.Party){p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=250;p.Bp=1;p.Status=129;}
            game.State.Party[captain].Bp=0x700000;game.State.Party[captain].Status=0;
            foreach(var e in game.State.Battle!.Enemies){e.Hp=e.MaxHp=60000;e.Ki=e.MaxKi=250;e.Bp=1;e.Status=129;e.Attack=e.Defense=1;e.Style=0;}
            game.State.Hand[0]=new(8,8,5);
        }
        // The first cast targets Jeice, leaving F.ver2 available for the
        // second Prepare exchange into the earlier nonbound physical player.
        PrepareCapture(0);Step(game,g=>g.CommitRound([new(0,0,4,1)]));captures++;Drain(game);
        Check(game.State.Party[0].Id==49&&game.State.Party.All(p=>p.Id!=45)&&game.State.Battle!.BodyChange is{State:2,Player:0},"Single Jeice cast retains Ginyu and does not falsely prove F.ver2 acquisition");
        Step(game,g=>g.ReorderParty([1,0]));PrepareCapture(1);Step(game,g=>g.CommitRound([new(1,0,4,0)]));captures++;Drain(game);
        Check(game.State.Party[0] is{Id:45,Curve:1,BodyChangeOrigin:9}&&game.State.Party[1].Id==49&&game.State.Battle!.BodyChange is{State:2,Player:1},"Actual second cast on F.ver2 acquires45 outside the newly bound player1 menu alias");
        Check(game.State.Party[0].ToRecord(data).SlotFlags==0x40,"Captured F.ver2 retains transferred physical40 flags");
        game.State.Hand[0]=new(8,8,5);var supported=game.SupportedSkills(45).ToArray();var available=game.AvailableSkills(0,0).ToArray();
        var runtime=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(PcSession).Assembly.Location)));
        if(!supported.SequenceEqual(new[]{0,1})||!available.Contains(1))
            return new{Passed=false,Stage="CapturedFver2ManualAvailability",AcquiredActor=game.State.Party[0].Id,ActualCaptureRounds=captures,Supported=supported,Available=available,Expected=new[]{0,1},SourceMenu=data.Actor(45).Skills,Cost=game.SkillCost(0,0,1),Targets=game.BattleOrderTargets(0,0,1),RuntimeSha256=runtime,Checks=checks,SavedFutures=futures};
        Check(data.ResolveAction(45,1,8) is{ActionId:42,Metadata:16,Scale:25}&&game.SkillCost(0,0,1)==12&&game.SkillName(0,0,1)==data.Actions.Single(a=>a.Id==42).Name,"Captured F.ver2 exposes its original Surrounding Blasts coefficients, label and12Ki cost");
        Check(game.BattleOrderTargets(0,0,1).SequenceEqual(new[]{0,1,2}),"Captured40/nonfavorite Ki uses ordinary chosen-enemy targets without implicit or explicitAll");
        var acquired=game.Save();var low=PcSession.Restore(content,acquired);low.State.Party[0].Ki=11;Check(!low.AvailableSkills(0,0).Contains(1),"Surrounding Blasts requires all12Ki");Reject(low,new(0,0,1,2));
        var wrong=PcSession.Restore(content,acquired);wrong.State.Hand[0]=new(8,8,0);Check(!wrong.AvailableSkills(0,0).Contains(1),"Surrounding Blasts requires a Ki symbol");Reject(wrong,new(0,0,1,2));
        Reject(PcSession.Restore(content,acquired),new(0,0,1,PcSession.AllBattleTargets));
        var observations=new List<object>();
        foreach(var scenario in new[]{(Name:"strong",ActorBp:5000L,TargetBp:5000L,Hp:60000),(Name:"weak",ActorBp:1L,TargetBp:0xFFFFFFL,Hp:60000),(Name:"KO",ActorBp:0xFFFFFFL,TargetBp:1L,Hp:25)})
        {
            var g=PcSession.Restore(content,acquired);var b=g.State.Battle!;var actor=g.State.Party[0];
            foreach(var p in g.State.Party){p.Hp=p.MaxHp=60000;p.Status=129;}
            actor.Status=0;actor.StatusGate=0;actor.Bp=scenario.ActorBp;actor.Ki=12;actor.BattleRage=3;
            foreach(var e in b.Enemies){e.Hp=e.MaxHp=60000;e.Ki=0;e.Bp=scenario.TargetBp;e.Status=129;e.StatusGate=0;e.Attack=1;e.Defense=8;e.Style=0;e.BattleRage=0;e.Level=actor.Level+20;}
            var target=b.Enemies[2];target.Hp=scenario.Hp;g.State.Hand[0]=new(8,8,5);g.State.AttackRandom=1;b.RepeatedSide=1;b.RepeatedTarget=0;b.RepeatedCount=0;
            var latch=new OriginalRandomState(1,0).AdvanceAttack();Check(data.Combat.ProgressDeltas[data.Combat.ProgressProfiles[45]*4+(latch&3)]==0x70,"Declared component seed isolates one source F.ver2 turn");
            var record=actor.ToRecord(data);record.CardAttack=record.CardDefense=8;record.Mode=5;record.ActionId=42;record.ActionMetadata=16;record.ActionScale=25;
            var opposing=target.ToRecord(data);var calculation=PcReferenceCombat.Calculate(rom,record,opposing,71,0,latch,0,1,false);
            var flags=ActionPropertyFlagConsumer.Apply(data.Actions.Single(a=>a.Id==42).Flags,calculation.Hits,calculation.Rank);var result=new BattleResultState(flags.HitCount,flags.Rank,calculation.Damage);
            var memory=new EffectVmMemory(new byte[0x20000]);memory.WriteByte(0x14C2,0);memory.WriteByte(0xB7,0x49);memory.WriteByte(0xEA3,71);
            memory.WriteByte(0x1400,record.SlotFlags);memory.WriteByte(0x1401,45);memory.WriteByte(0x1420,45);memory.WriteWord(0x1403,60000);
            memory.WriteByte(0x1440,opposing.SlotFlags);memory.WriteByte(0x1441,opposing.CardId);memory.WriteByte(0x1460,opposing.CardId);memory.WriteWord(0x1443,scenario.Hp);memory.WriteWord(0x144A,60000);
            memory.WriteByte(0x14CC,result.HitCount);memory.WriteByte(0x14CD,result.Rank);memory.WriteWord(0x14CF,result.DamageLowWord);memory.WriteByte(0x14D1,result.DamageHigh);
            new OriginalBattleResultApplication(source,memory).Apply();var expectedHp=memory.ReadWord(0x1443);
            Check(memory.ReadWord(0x1403)==60000,"Source effect49 leaves caster HP intact");
            if(scenario.Name=="strong")Check(expectedHp>0&&expectedHp<scenario.Hp,"Strong source vector inflicts ordinary surviving damage");
            if(scenario.Name=="weak")Check(expectedHp==scenario.Hp,"Weak source vector preserves target HP after the raw24 action flags");
            if(scenario.Name=="KO")Check(expectedHp==0,"Strong source vector reaches actual HP/KO cleanup");
            string Resources()=>JsonSerializer.Serialize(new{g.State.Zeni,g.State.Inventory,g.State.StoredParty,Flags=g.State.StoryFlags.Order(StringComparer.Ordinal),Party=g.State.Party.Select(p=>new{p.Id,p.Curve,p.RosterIdentity,p.Hp,p.Bp,p.Level,p.Experience,p.MaxHp,p.MaxKi})});
            var resources=Resources();var hand=g.State.Hand.ToArray();Step(g,x=>x.CommitRound([new(0,0,1,2)]));casts++;b=g.State.Battle!;
            var events=b.Events.Where(e=>!e.EnemyActor&&e.Actor==0&&e.Action==42&&e.Kind==PcBattleEventKind.Damage).ToArray();
            var witness=new{scenario.Name,ExpectedHp=expectedHp,ActualHp=b.Enemies[2].Hp,Ki=g.State.Party[0].Ki,calculation.Hits,calculation.Rank,Events=b.Events};observations.Add(witness);
            Check(events.Length==1&&events[0].Target==2&&events[0].Damage==scenario.Hp-expectedHp&&events[0].Ko==(expectedHp==0)&&events[0].Missed==(flags.HitCount==0)&&b.Enemies[2].Hp==expectedHp&&g.State.Party[0].Ki==0,"Actual Surrounding Blasts applies one selected source contact and spends12Ki once: "+JsonSerializer.Serialize(witness));
            Check(Resources()==resources&&g.State.Hand.Count==5&&g.State.Hand.Take(4).SequenceEqual(hand.Skip(1))&&b.Enemies.Take(2).All(e=>e.Hp==60000)&&!b.Events.Any(e=>!e.EnemyActor&&e.Actor==0&&e.Kind==PcBattleEventKind.GroupAttack),"Surrounding Blasts preserves unselected enemies, party HP/BP/XP, economy and unused cards");
            if(scenario.Name=="strong")
            {
                var index=b.Events.FindIndex(e=>!e.EnemyActor&&e.Actor==0&&e.Action==42&&e.Kind==PcBattleEventKind.Damage);while(b.EventCursor<index)Step(g,x=>x.AdvanceEvent());
                Step(g,x=>x.BeginBattlePresentation());var presentation=b.Presentation!;
                Check(presentation.PlayerIdentity==45&&presentation.EnemyIdentity==target.Id&&!presentation.EnemyAttacks&&presentation.SkillClip is null&&presentation.MotionClip is null&&!presentation.PoseTimeline,"Captured F.ver2 uses the explicit existing generic native fallback; no new animation is fabricated");
                var save=g.Save();var loaded=PcSession.Restore(content,save);Check(PcBattleRenderer.Render(g).SequenceEqual(PcBattleRenderer.Render(loaded))&&g.Save()==save,"Generic fallback rendering is read-only and resumes identical saved pixels");
                while(g.BattlePresentationActive){Check(presentationTicks<64,"Fallback presentation is bounded");Step(g,x=>x.TickBattlePresentation());presentationTicks++;}
                Check(b.EventCursor==index+1&&Resources()==resources&&g.State.Party[0].Ki==0,"Fallback playback releases one event without repeating HP or Ki changes");
            }
            Drain(g);
        }
        var dead=PcSession.Restore(content,acquired);dead.State.Battle!.Enemies[2].Hp=0;Reject(dead,new(0,0,1,2));
        return new{Passed=true,Checks=checks,ActualCaptureRounds=captures,ActualSurroundingBlastCasts=casts,SourceContactCases=casts,SavedFutures=futures,PublicOrderRefusals=refusals,GenericFallbackTicks=presentationTicks,NativeAnimationAdded=false,Observations=observations,RuntimeSha256=runtime,Scope="Actual regional71 firstJeice/secondF.ver2 repeated Body Change plus reorder acquire45; source counted selector42/cost12, chosen target, strong/weak/KO, held resources and exact saved futures. Existing generic native presentation only. Assisted retained-Ginyu/stat component; no earned campaign, new normal-party feature or animation-completion claim."};
    }
}
