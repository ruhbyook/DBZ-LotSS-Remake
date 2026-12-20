using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeCore.Random;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcCapturedLuChecks
{
    internal static object Run(PcContent content,byte[] rom)
    {
        var data=content.Data;var source=new OriginalEffectData(rom);var checks=0;var futures=0;var captureRounds=0;var casts=0;var contacts=0;var refusals=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action)
        {
            var save=g.Save();var loaded=PcSession.Restore(content,save);Check(loaded.Save()==save,"Captured Lu canonical predecessor");
            action(g);action(loaded);Check(g.Save()==loaded.Save(),"Captured Lu exact saved public future");
            Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"Captured Lu canonical successor");futures++;
        }
        void Drain(PcSession g){while(g.State.Battle is{} b&&b.EventCursor<b.Events.Count)Step(g,x=>x.AdvanceEvent());}
        void Reject(PcSession g,PcOrder order)
        {
            var before=g.Save();try{g.CommitRound([order]);}catch(ArgumentException){Check(g.Save()==before,"Invalid Lu command refuses atomically");refusals++;return;}
            throw new InvalidOperationException("Invalid captured Lu command accepted.");
        }
        var menu=Convert.FromHexString("03002324101010040008000C00");
        Check(menu.Select((value,i)=>source.ReadByte(0x02BAFA+i)==value).All(ok=>ok),"Primary82:BAFA retains counted Lu menu00/23/24, metadata10 and scales4/8/12");
        var marking=Convert.FromHexString("A00000B9000B29C0C9C0D015B9180B1010B9120B20F9B1D008B9180B090899180B");
        Check(marking.Select((value,i)=>source.ReadByte(0x05B19D+i)==value).All(ok=>ok),"Primary85:B19D requires bothC0 player flags before automatically marking a special queued action");
        Check(source.ReadByte(0x03884B+35)==2&&source.ReadByte(0x03884B+36)==10,"Source raw selector35/36 costs remain2/10");
        var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;game.State.Map=24;game.State.X=game.State.Y=128;game.State.WorldPlayerGroup=2;
        // Declared retained-Ginyu/stat component: target identity is acquired by
        // two real public casts and reorder, rather than edited into the party.
        game.State.Party=[PcFighter.Create(data,49,7,36),PcFighter.Create(data,9,1,20)];
        Check(data.Map(24).Regions.Any(r=>r.Groups.Contains(68))&&data.Map(22).Regions.Any(r=>r.Groups.Contains(68)),"Lu group68 is an actual ordinary Namek encounter");
        game.BeginBattle(68);Check(game.State.Battle!.Enemies.Select(e=>e.Id).SequenceEqual(new[]{41,38,38,25,25}),"Actual encounter68 supplies two physical Lu bodies");
        void PrepareCast(int captain)
        {
            foreach(var p in game.State.Party){p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=250;p.Bp=1;p.Status=129;}
            game.State.Party[captain].Bp=0x700000;game.State.Party[captain].Status=0;
            foreach(var e in game.State.Battle!.Enemies){e.Hp=e.MaxHp=60000;e.Ki=e.MaxKi=250;e.Bp=1;e.Status=129;e.Attack=e.Defense=1;e.Style=0;}
            game.State.Hand[0]=new(8,8,5);
        }
        PrepareCast(0);Step(game,g=>g.CommitRound([new(0,0,4,0)]));captureRounds++;Drain(game);
        Check(game.State.Party[0].Id==49&&game.State.Party.All(p=>p.Id!=38)&&game.State.Battle!.BodyChange is{State:2,Player:0},"Single cast retains Ginyu and does not falsely prove Lu acquisition");
        Step(game,g=>g.ReorderParty([1,0]));PrepareCast(1);Step(game,g=>g.CommitRound([new(1,0,4,1)]));captureRounds++;Drain(game);
        Check(game.State.Party[0] is{Id:38,Curve:1,BodyChangeOrigin:9}&&game.State.Party[1].Id==49&&game.State.Battle!.BodyChange is{State:2,Player:1},"Double cast/reorder acquires Lu outside the newly bound player1 menu alias");
        game.State.Hand[0]=new(8,8,5);
        var supported=game.SupportedSkills(38).ToArray();var available=game.AvailableSkills(0,0).ToArray();
        var runtimeHash=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(PcSession).Assembly.Location)));
        if(!supported.SequenceEqual(new[]{0,1,2})||!available.Contains(1)||!available.Contains(2))
            return new{Passed=false,Stage="CapturedLuManualAvailability",ActualCaptureRounds=captureRounds,AcquiredActor=game.State.Party[0].Id,Supported=supported,Available=available,SourceMenu=data.Actor(38).Skills,Costs=new[]{game.SkillCost(0,0,1),game.SkillCost(0,0,2)},Targets=new[]{game.BattleOrderTargets(0,0,1),game.BattleOrderTargets(0,0,2)},Expected=new[]{0,1,2},RuntimeSha256=runtimeHash,Checks=checks,SavedFutures=futures};
        foreach(var (slot,action,cost,scale) in new[]{(1,35,2,8),(2,36,10,12)})
        {
            Check(data.ResolveAction(38,slot,8) is{} a&&a.ActionId==action&&a.Metadata==16&&a.Scale==scale&&game.SkillCost(0,0,slot)==cost&&game.SkillName(0,0,slot)==data.Actions.Single(definition=>definition.Id==action).Name,"Captured Lu retains original manual label, cost and coefficients");
            var low=PcSession.Restore(content,game.Save());low.State.Party[0].Ki=cost-1;Check(!low.AvailableSkills(0,0).Contains(slot),"Lu requires its full Ki cost");Reject(low,new(0,0,slot,4));
            var wrong=PcSession.Restore(content,game.Save());wrong.State.Hand[0]=new(8,8,0);Check(!wrong.AvailableSkills(0,0).Contains(slot),"Lu Ki actions require the ordinary Ki symbol");Reject(wrong,new(0,0,slot,4));
        }
        Check(game.State.Party[0].ToRecord(data).SlotFlags==0x40,"Actual repeated Body Change transfers Lu's source physical40 flags, without inventing the player high marker");
        var acquired=game.Save();var observations=new List<object>();
        foreach(var (slot,action,cost,scale,chosenTarget) in new[]{(1,35,2,8,4),(1,35,2,8,PcSession.AllBattleTargets),(2,36,10,12,4)})
        {
            var g=PcSession.Restore(content,acquired);var b=g.State.Battle!;var actor=g.State.Party[0];
            foreach(var p in g.State.Party){p.Hp=p.MaxHp=60000;p.Status=129;}
            actor.Status=0;actor.StatusGate=0;actor.Bp=5000;actor.Ki=cost;actor.BattleRage=3;actor.BattleFavorite=3;
            foreach(var e in b.Enemies){e.Hp=e.MaxHp=60000;e.Ki=0;e.Bp=5000;e.Status=129;e.StatusGate=0;e.Attack=1;e.Defense=8;e.Style=0;e.BattleRage=0;e.Level=actor.Level+20;}
            g.State.Hand[0]=new(8,8,5);g.State.AttackRandom=1;b.RepeatedSide=1;b.RepeatedTarget=0;b.RepeatedCount=0;
            var offersGroup=action==35;var expectedTargets=Enumerable.Range(0,5).Concat(offersGroup||(actor.ToRecord(data).SlotFlags&16)!=0?new[]{PcSession.AllBattleTargets}:Array.Empty<int>()).ToArray();
            Check(g.BattleOrderTargets(0,0,slot).SequenceEqual(expectedTargets),"Lu manual target menu permits explicitAll for special action23hex and ordinary chosen enemies");
            // Special-action marking is conditional on physicalC0. A captured
            // Lu40 therefore keeps a chosen target; explicitAll still sets08.
            var queuedControl=0x80|(chosenTarget==PcSession.AllBattleTargets?8:chosenTarget);
            var queued=new EffectVmMemory(new byte[0x20000]);queued.WriteByte(0x1A0,24);queued.WriteByte(0xEA3,68);
            for(var i=0;i<g.State.Party.Count;i++)
            {
                queued.WriteByte(0xB00+i*32,g.State.Party[i].ToRecord(data).SlotFlags);queued.WriteByte(0xB01+i*32,g.State.Party[i].Id);
                queued.WriteByte(0xB18+i*32,i==0?queuedControl:0);queued.WriteByte(0xB12+i*32,i==0?action:0);
            }
            queued.WriteByte(0xE00,0x40);queued.WriteByte(0xE01,b.Enemies[0].Id);
            var decision=new OriginalBattleCompletion(source,queued).ExecuteEndDecision();var sourceControl=queued.ReadByte(0xB18);
            Check(decision.Kind==OriginalBattleEndKind.Continue&&sourceControl==queuedControl,"Source queued40 Lu does not acquire an automatic group marker; explicitAll retains its selected08");
            var grouped=(sourceControl&8)!=0||(actor.ToRecord(data).SlotFlags&16)!=0;var selected=grouped?Enumerable.Range(0,5).ToArray():new[]{chosenTarget};
            if(!offersGroup&&!grouped)Reject(PcSession.Restore(content,g.Save()),new(0,0,slot,PcSession.AllBattleTargets));
            var random=new OriginalRandomState(1,0);var latch=random.AdvanceAttack();var repeat=new RepeatedTargetState(1,0,0);var expectedHp=new Dictionary<int,int>();
            foreach(var targetIndex in selected)
            {
                if(targetIndex!=selected[0])latch=random.AdvanceAttack();
                var record=actor.ToRecord(data);record.CardAttack=record.CardDefense=8;record.Mode=5;record.ActionId=(byte)action;record.ActionMetadata=16;record.ActionScale=(byte)scale;
                var target=b.Enemies[targetIndex].ToRecord(data);repeat=repeat.Select(0,0,(ushort)(b.Enemies[targetIndex].FormationSlot*32));
                var calculation=PcReferenceCombat.Calculate(rom,record,target,68,0,latch,0,repeat.Count,false);
                var flags=ActionPropertyFlagConsumer.Apply(data.Actions.Single(a=>a.Id==action).Flags,calculation.Hits,calculation.Rank);
                var result=new BattleResultState(flags.HitCount,flags.Rank,calculation.Damage);
                var memory=new EffectVmMemory(new byte[0x20000]);memory.WriteByte(0x14C2,0);memory.WriteByte(0xB7,action+31);memory.WriteByte(0xEA3,68);
                memory.WriteByte(0x1400,record.SlotFlags);memory.WriteByte(0x1401,38);memory.WriteByte(0x1420,38);memory.WriteWord(0x1403,60000);
                memory.WriteByte(0x1440,target.SlotFlags);memory.WriteByte(0x1441,target.CardId);memory.WriteByte(0x1460,target.CardId);memory.WriteWord(0x1443,60000);memory.WriteWord(0x144A,60000);
                memory.WriteByte(0x14CC,result.HitCount);memory.WriteByte(0x14CD,result.Rank);memory.WriteWord(0x14CF,result.DamageLowWord);memory.WriteByte(0x14D1,result.DamageHigh);
                new OriginalBattleResultApplication(source,memory).Apply();expectedHp[targetIndex]=memory.ReadWord(0x1443);
                Check(memory.ReadWord(0x1403)==60000,"Source Lu effects42/43 leave caster HP intact");contacts++;
            }
            string Resources()=>JsonSerializer.Serialize(new{g.State.Zeni,g.State.Inventory,g.State.StoredParty,Flags=g.State.StoryFlags.Order(StringComparer.Ordinal),Party=g.State.Party.Select(p=>new{p.Id,p.Curve,p.RosterIdentity,p.Hp,p.Bp,p.Level,p.Experience,p.MaxHp,p.MaxKi})});
            var resources=Resources();var hand=g.State.Hand.ToArray();
            Step(g,x=>x.CommitRound([new(0,0,slot,chosenTarget)]));casts++;b=g.State.Battle!;
            var damage=b.Events.Where(e=>!e.EnemyActor&&e.Actor==0&&e.Action==action&&e.Kind==PcBattleEventKind.Damage).ToArray();
            var witness=new{Action=action,Slot=slot,Cost=cost,ChosenTarget=chosenTarget,PhysicalFlags=actor.ToRecord(data).SlotFlags,QueuedControl=queuedControl,SourceControl=sourceControl,Grouped=grouped,Targets=damage.Select(e=>e.Target).ToArray(),ExpectedHp=expectedHp,ActualHp=b.Enemies.Select(e=>e.Hp).ToArray(),Ki=g.State.Party[0].Ki,Events=b.Events};observations.Add(witness);
            Check(damage.Select(e=>e.Target).SequenceEqual(selected)&&selected.All(i=>b.Enemies[i].Hp==expectedHp[i])&&damage.All(e=>e.Damage==60000-expectedHp[e.Target])&&g.State.Party[0].Ki==0,"Actual Lu public cast spends Ki once and matches source contacts: "+JsonSerializer.Serialize(witness));
            Check(b.Events.Any(e=>!e.EnemyActor&&e.Actor==0&&e.Action==action&&e.Kind==PcBattleEventKind.GroupAttack)==grouped,"Only source-marked or explicitly grouped Lu blasts use the group contact path");
            Check(Resources()==resources&&g.State.Hand.Count==5&&g.State.Hand.Take(4).SequenceEqual(hand.Skip(1))&&b.Enemies.Where((e,i)=>!selected.Contains(i)).All(e=>e.Hp==60000),"Lu preserves party resources, unused hand slots, unselected enemy HP, roster, XP and economy");
            Check(g.State.Party[0].QueuedAction==action&&g.State.Phase==PcPhase.Battle,"Lu consumes/refills the selected round card without prematurely leaving combat");Drain(g);
        }
        var dead=PcSession.Restore(content,acquired);dead.State.Battle!.Enemies[4].Hp=0;Reject(dead,new(0,0,2,4));
        return new{Passed=true,Checks=checks,ActualCaptureRounds=captureRounds,ActualLuCasts=casts,SourceContacts=contacts,SavedFutures=futures,PublicOrderRefusals=refusals,Observations=observations,RuntimeSha256=runtimeHash,Scope="Actual regional68 repeated Ginyu casts/reorder acquire Lu38; counted source manual35/36, original2/10Ki, source40-flag chosen targets versus explicitAll group, source HP contacts and exact saved public futures. Assisted retained-Ginyu/stat component; no earned campaign, new normal-party feature or media claim."};
    }
}
