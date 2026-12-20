using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeCore.Random;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcCapturedMenuBatchChecks
{
    internal static object Run(PcContent content,byte[] rom,string burterPartyStart,string jeicePartyStart)
    {
        var data=content.Data;var source=new OriginalEffectData(rom);var checks=0;var futures=0;var captures=0;var casts=0;var refusals=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        void Step(PcSession g,Action<PcSession> action)
        {
            var before=g.Save();var loaded=PcSession.Restore(content,before);Check(loaded.Save()==before,"Captured menu batch canonical predecessor");
            action(g);action(loaded);Check(g.Save()==loaded.Save(),"Captured menu batch exact public saved future");
            Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"Captured menu batch canonical successor");futures++;
        }
        void Drain(PcSession g){while(g.State.Battle is{} b&&b.EventCursor<b.Events.Count)Step(g,x=>x.AdvanceEvent());}
        void Reject(PcSession g,PcOrder order)
        {
            var before=g.Save();try{g.CommitRound([order]);}catch(ArgumentException){Check(g.Save()==before,"Invalid captured menu order refuses atomically");refusals++;return;}
            throw new InvalidOperationException("Invalid captured menu order accepted.");
        }
        void Pin(int address,string hex){var bytes=Convert.FromHexString(hex);Check(bytes.Select((v,i)=>source.ReadByte(address+i)==v).All(ok=>ok),$"Primary counted menu/cost/side-neutral owner pin {address:X6}");}
        Pin(0x02B8FA,"03000C0D100A1004000A001400");
        Pin(0x02B918,"04003BFF10100E0E1004000A000C001900");
        Pin(0x02BB3F,"050038FF2829100E0E101004000A000C001E001800");
        Pin(0x02BB66,"050038FF2B29100E0E0E1004000A000C001E001800");
        Pin(0x038858,"0A06060A");Pin(0x038873,"08050C08");
        Pin(0x058B0B,"C92CD01320B2B622AAA905A0290022A99305A91485AB6B");
        var anchors=new Dictionary<int,(string Save,int Player)>();var acquisition=new List<object>();
        void PrepareManual(PcSession g,int captain)
        {
            foreach(var p in g.State.Party){p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=300;p.Bp=1;p.Status=129;}
            g.State.Party[captain].Status=0;g.State.Party[captain].Bp=0x700000;
            foreach(var e in g.State.Battle!.Enemies){e.Hp=e.MaxHp=60000;e.Ki=e.MaxKi=300;e.Bp=1;e.Status=129;e.Attack=e.Defense=1;e.Style=0;}
            g.State.Hand[0]=new(8,8,5);
        }
        foreach(var (actor,map,encounter) in new[]{(6,17,46),(8,16,58)})
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Map=map;g.State.X=g.State.Y=128;g.State.WorldPlayerGroup=1;
            g.State.Party=[PcFighter.Create(data,49,7,36),PcFighter.Create(data,9,1,20)];
            Check(data.Map(map).Regions.Any(r=>r.Groups.Contains(encounter)),"Ordinary target belongs to its actual regional Namek encounter");g.BeginBattle(encounter);
            Check(g.State.Battle!.Enemies[0].Id==actor&&g.State.Battle.Enemies[1].Id==actor,"Real ordinary encounter supplies both distinct capture targets");
            PrepareManual(g,0);Step(g,x=>x.CommitRound([new(0,0,4,0)]));captures++;Drain(g);
            Check(g.State.Party[0].Id==49&&g.State.Party.All(p=>p.Id!=actor)&&g.State.Battle!.BodyChange is{State:2,Player:0},"Single cast alone does not acquire the selected body");
            Step(g,x=>x.ReorderParty([1,0]));PrepareManual(g,1);Step(g,x=>x.CommitRound([new(1,0,4,1)]));captures++;Drain(g);
            Check(g.State.Party[0].Id==actor&&g.State.Party[0].BodyChangeOrigin==9&&g.State.Battle!.BodyChange is{State:2,Player:1},"Actual repeated public cast/reorder acquires the ordinary enemy outside the newly bound menu alias");
            anchors.Add(actor,(g.Save(),0));acquisition.Add(new{Actor=actor,Map=map,Encounter=encounter,Player=0,PhysicalFlags=g.State.Party[0].ToRecord(data).SlotFlags,Ancestry="Declared assisted retained-Ginyu/stat component; actual public acquisition, no earned campaign claim"});
        }
        var inputs=new[]{(Path:Path.GetFullPath(burterPartyStart),Actor:43),(Path:Path.GetFullPath(jeicePartyStart),Actor:46)};
        var inputHashes=inputs.Select(i=>Hash(File.ReadAllBytes(i.Path))).ToArray();
        foreach(var input in inputs)
        {
            var g=PcSession.Restore(content,File.ReadAllText(input.Path));g.State.TestAssisted=true;Step(g,x=>x.TickStory());
            Check(g.State.Story?.GinyuParty?.Phase==PcGinyuPartyPhase.Battle&&g.State.Battle is{} battle&&battle.Encounter==(input.Actor==43?80:79)&&battle.Enemies.Select(e=>e.Id).SequenceEqual(new[]{98,input.Actor}),"Retained source-qualified branch enters its actual native Ginyu-party battle");
            // Component parameters from the existing actual Ginyu-party switch
            // witness. No target body identity is edited or inserted.
            g.State.Inventory.RemoveAll(i=>i.Id==24);while((g.State.Ticks&7)!=4)Step(g,x=>x.TickBattleClock());
            foreach(var p in g.State.Party){p.Hp=p.MaxHp=60000;p.Bp=50000;p.BattlePowerBackup=p.Bp;p.Ki=p.MaxKi=300;}
            g.State.Party[1].Bp=200000;g.State.Party[1].BattlePowerBackup=200000;
            g.State.Hand[0]=new(1,1,0);g.State.Hand[1]=new(1,1,0);
            var b=g.State.Battle!;b.Enemies[0].Hp=b.Enemies[0].MaxHp>>1;b.Enemies[0].Bp=150000;b.Enemies[0].Ki=300;b.Enemies[0].Style=5;b.Enemies[0].Attack=b.Enemies[0].Defense=8;
            b.Enemies[1].Style=0;b.Enemies[1].Attack=b.Enemies[1].Defense=1;b.Enemies[1].Bp=150000;b.Enemies[1].Status=129;g.State.AttackRandom=0;
            Step(g,x=>x.CommitRound([new(0,0,0,1),new(1,1,0,1)]));captures++;Drain(g);
            Check(g.State.Story!.GinyuParty!.Body is{State:2,Player:1,Enemy:0}&&g.State.Party[1].Id==49&&g.State.Party[1].Hp>0&&g.State.Battle!.Events.Any(e=>e.EnemyActor&&e.Kind==PcBattleEventKind.BodySwitch),"Actual enemy Ginyu cast supplies a living manual captain: "+JsonSerializer.Serialize(new{g.State.Party,Body=g.State.Story.GinyuParty.Body,g.State.Battle!.Events}));
            Step(g,x=>x.ReorderParty([1,0]));PrepareManual(g,0);Step(g,x=>x.CommitRound([new(0,0,4,1)]));captures++;Drain(g);
            Check(g.State.Party[1].Id==input.Actor&&g.State.Party[0].Id==49&&g.State.Story!.GinyuParty!.Body is{State:2,Player:0,Enemy:1},"Public reordered captain captures the actual surviving Burter/Jeice into the earlier nonbound physical player");
            anchors.Add(input.Actor,(g.Save(),1));acquisition.Add(new{Actor=input.Actor,Map=16,Encounter=g.State.Battle!.Encounter,Player=1,PhysicalFlags=g.State.Party[1].ToRecord(data).SlotFlags,Input=input.Path,InputSha256=Hash(File.ReadAllBytes(input.Path)),Ancestry="Unedited retained native Ginyu-party request, followed by declared assisted stat/card/RNG component and actual enemy/manual Body Change acquisition; no earned campaign claim"});
        }
        var commands=new[]{(Actor:6,Slot:2,Raw:13,Cost:10,Metadata:16,Scale:20),(Actor:8,Slot:3,Raw:16,Cost:10,Metadata:16,Scale:25),
            (Actor:43,Slot:3,Raw:40,Cost:8,Metadata:16,Scale:30),(Actor:43,Slot:4,Raw:41,Cost:5,Metadata:16,Scale:24),
            (Actor:46,Slot:3,Raw:43,Cost:8,Metadata:14,Scale:30),(Actor:46,Slot:4,Raw:41,Cost:5,Metadata:16,Scale:24)};
        var menus=commands.Select(c=>{var anchor=anchors[c.Actor];var g=PcSession.Restore(content,anchor.Save);g.State.Hand[0]=new(8,8,5);return new{c.Actor,c.Slot,c.Raw,c.Cost,AcquiredActor=g.State.Party[anchor.Player].Id,Player=anchor.Player,Supported=g.SupportedSkills(c.Actor),Available=g.AvailableSkills(anchor.Player,0),Targets=g.BattleOrderTargets(anchor.Player,0,c.Slot)};}).ToArray();
        Check(inputs.Select((i,index)=>Hash(File.ReadAllBytes(i.Path))==inputHashes[index]).All(ok=>ok),"Retained native input files stay byte-identical");
        var runtime=Hash(File.ReadAllBytes(typeof(PcSession).Assembly.Location));
        if(menus.Any(m=>!m.Supported.Contains(m.Slot)||!m.Available.Contains(m.Slot)))return new{Passed=false,Stage="CapturedBatchManualAvailability",ExpectedRawSelectors=new[]{13,16,40,41,43},Acquisitions=acquisition,Menus=menus,ActualCaptureRounds=captures,RuntimeSha256=runtime,Checks=checks,SavedFutures=futures};
        var observations=new List<object>();
        foreach(var command in commands)
        {
            var anchor=anchors[command.Actor];var g=PcSession.Restore(content,anchor.Save);var pi=anchor.Player;var b=g.State.Battle!;var ti=pi==0?4:0;
            Check(data.ResolveAction(command.Actor,command.Slot,8) is{} a&&a.ActionId==command.Raw&&a.KiCost==command.Cost&&a.Metadata==command.Metadata&&a.Scale==command.Scale,"Counted source command retains exact action, cost and coefficients");
            var low=PcSession.Restore(content,anchor.Save);low.State.Hand[0]=new(8,8,5);low.State.Party[pi].Ki=command.Cost-1;Reject(low,new(pi,0,command.Slot,ti));
            var wrong=PcSession.Restore(content,anchor.Save);wrong.State.Hand[0]=new(8,8,0);Reject(wrong,new(pi,0,command.Slot,ti));
            foreach(var p in g.State.Party){p.Hp=p.MaxHp=60000;p.Status=129;}
            var actor=g.State.Party[pi];actor.Status=0;actor.StatusGate=0;actor.Bp=5000;actor.Ki=command.Cost;actor.BattleRage=3;
            foreach(var e in b.Enemies){e.Hp=e.MaxHp=60000;e.Ki=0;e.Bp=5000;e.Status=129;e.StatusGate=0;e.Attack=1;e.Defense=8;e.Style=0;e.BattleRage=0;e.Level=actor.Level+20;}
            g.State.Hand[0]=new(8,8,5);g.State.AttackRandom=3;b.RepeatedSide=1;b.RepeatedTarget=0;b.RepeatedCount=0;
            Check(g.BattleOrderTargets(pi,0,command.Slot).SequenceEqual(Enumerable.Range(0,b.Enemies.Count)),"Actual captured40/nonfavorite Ki command uses chosen-enemy targeting");Reject(PcSession.Restore(content,g.Save()),new(pi,0,command.Slot,PcSession.AllBattleTargets));
            var latch=new OriginalRandomState(3,0).AdvanceAttack();Check(data.Combat.ProgressDeltas[data.Combat.ProgressProfiles[command.Actor]*4+(latch&3)]==0x70,"Declared source latch isolates one selected command");
            var record=actor.ToRecord(data);record.CardAttack=record.CardDefense=8;record.Mode=5;record.ActionId=(byte)command.Raw;record.ActionMetadata=(byte)command.Metadata;record.ActionScale=(byte)command.Scale;var target=b.Enemies[ti].ToRecord(data);
            var calc=PcReferenceCombat.Calculate(rom,record,target,b.Encounter,0,latch,0,1,false);var flags=ActionPropertyFlagConsumer.Apply(data.Actions.Single(definition=>definition.Id==command.Raw).Flags,calc.Hits,calc.Rank);
            var result=new BattleResultState(flags.HitCount,flags.Rank,calc.Damage);var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x14C2,0);m.WriteByte(0xB7,command.Raw+31);m.WriteByte(0xEA3,b.Encounter);
            m.WriteByte(0x1400,record.SlotFlags);m.WriteByte(0x1401,command.Actor);m.WriteByte(0x1420,command.Actor);m.WriteWord(0x1403,60000);
            m.WriteByte(0x1440,target.SlotFlags);m.WriteByte(0x1441,target.CardId);m.WriteByte(0x1460,target.CardId);m.WriteWord(0x1443,60000);m.WriteWord(0x144A,60000);
            m.WriteByte(0x14CC,result.HitCount);m.WriteByte(0x14CD,result.Rank);m.WriteWord(0x14CF,result.DamageLowWord);m.WriteByte(0x14D1,result.DamageHigh);new OriginalBattleResultApplication(source,m).Apply();var expectedHp=m.ReadWord(0x1443);
            if(command.Raw==13){m.WriteByte(0xAB,6);new OriginalBattleStateDispatch(source,m).ExecuteTick();Check(m.ReadWord(0x1403)==0&&m.ReadByte(0xAB)==0x14,"Source2C post-result dispatch KOs its active player and requests the self-destruct caption");}
            var expectedActorHp=command.Raw==13?0:60000;
            string Resources()=>JsonSerializer.Serialize(new{g.State.Zeni,g.State.Inventory,g.State.StoredParty,Flags=g.State.StoryFlags.Order(StringComparer.Ordinal),Party=g.State.Party.Select(p=>new{p.Id,p.Curve,p.RosterIdentity,p.Bp,p.Level,p.Experience,p.MaxHp,p.MaxKi}),OtherHp=g.State.Party.Where((p,i)=>i!=pi).Select(p=>p.Hp)});
            var resources=Resources();var hand=g.State.Hand.ToArray();Step(g,x=>x.CommitRound([new(pi,0,command.Slot,ti)]));casts++;b=g.State.Battle!;
            var ev=b.Events.Where(e=>!e.EnemyActor&&e.Actor==pi&&e.Action==command.Raw&&e.Kind==PcBattleEventKind.Damage).ToArray();
            var witness=new{command.Actor,command.Raw,command.Slot,ExpectedHp=expectedHp,ActualHp=b.Enemies[ti].Hp,ExpectedActorHp=expectedActorHp,ActorHp=g.State.Party[pi].Hp,Ki=g.State.Party[pi].Ki,Events=b.Events};observations.Add(witness);
            Check(ev.Length==1&&ev[0].Target==ti&&ev[0].Damage==60000-expectedHp&&ev[0].Missed==(flags.HitCount==0)&&g.State.Party[pi].Hp==expectedActorHp&&g.State.Party[pi].Ki==0&&b.Enemies[ti].Hp==expectedHp,"Actual captured command matches its source contact and single debit: "+JsonSerializer.Serialize(witness));
            Check(b.Events.Any(e=>!e.EnemyActor&&e.Actor==pi&&e.Kind==PcBattleEventKind.SelfDestruct)==(command.Raw==13),"Only the source suicide action KOs its caster");
            Check(Resources()==resources&&g.State.Hand.Count==5&&g.State.Hand.Take(4).SequenceEqual(hand.Skip(1))&&b.Enemies.Where((e,i)=>i!=ti).All(e=>e.Hp==60000)&&g.State.Phase==PcPhase.Battle,"Command preserves unselected bodies, resources, unused cards and the still-live battle");Drain(g);
        }
        Check(inputs.Select((i,index)=>Hash(File.ReadAllBytes(i.Path))==inputHashes[index]).All(ok=>ok),"All source input files remain unchanged after native casts");
        return new{Passed=true,Checks=checks,RawSelectors=new[]{13,16,40,41,43},ManualMenuEntries=commands.Length,ActualCaptureRounds=captures,ActualNativeCasts=casts,SavedFutures=futures,Refusals=refusals,Acquisitions=acquisition,Menus=menus,Observations=observations,RuntimeSha256=runtime,OriginalCpuExecuted=false,MediaAdded=false,Scope="Finite captured-menu mechanics batch: real ordinary Namek6/8 two-cast acquisition plus actual retained native Ginyu-party Burter/Jeice branch, enemy acquisition of49 and public reorder/manual capture. Source menu/costs/HP, player self-destruct, canonical futures and unchanged source checkpoints. Explicit assisted components; no earned NewGame/campaign or new media claim. Deferred37/12/64/11/boss/pre-Ginyu captures unchanged."};
    }
}
