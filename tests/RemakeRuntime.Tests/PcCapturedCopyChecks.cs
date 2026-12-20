using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcCapturedCopyChecks
{
    private sealed record SourceCopy(int Source,int Id,int Hp,int MaxHp,long Bp,int Ki,int Level,int Defense,int MaxKi,int Favorite,int Flags,int Message,int Cost);
    internal static object Run(PcContent content,byte[] rom)
    {
        var data=content.Data;var source=new OriginalEffectData(rom);var checks=0;var futures=0;var captures=0;var casts=0;var refusals=0;var guards=0;var frames=0;var sourceCases=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action)
        {
            var before=g.Save();var loaded=PcSession.Restore(content,before);Check(loaded.Save()==before,"Copy canonical predecessor");
            action(g);action(loaded);Check(g.Save()==loaded.Save(),"Copy exact saved public future");Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"Copy canonical successor");futures++;
        }
        void Drain(PcSession g){while(g.State.Battle is{} b&&b.EventCursor<b.Events.Count)Step(g,x=>x.AdvanceEvent());}
        void Reject(PcSession g,PcOrder order)
        {
            var before=g.Save();try{g.CommitRound([order]);}catch(ArgumentException){Check(g.Save()==before,"Copy refusal is atomic");refusals++;return;}throw new InvalidOperationException("Invalid Copy order accepted.");
        }
        void Pin(int address,string hex){var bytes=Convert.FromHexString(hex);Check(bytes.Select((v,i)=>source.ReadByte(address+i)==v).All(x=>x),$"Copy primary pin {address:X6}");}
        Pin(0x02B8F1,"02004010FF0400FF00");Check(source.ReadByte(0x03888B)==10,"Copy source raw64 costs ten Ki");
        Pin(0x05B1F9,"C912F010C91CF00CC922F008C923F004C927F00060");
        Pin(0x05A5C1,"C95FD018A90585B620B2B6A900990500990600A24000A04D");
        Pin(0x05D330,"20B2B6B90100993F00A200008600C220BD000B294000F01BBD010B29FF00C96100F010C95400F00BBD030BC500900485008602");
        // Scene-zero E837 keeps the current identity, except its explicit3A->39 rule.
        Pin(0x01FE7E,"A00000B9000BC9C0901F");
        Pin(0x06E86B,"A9009D190B9D120B9D130BBD010BC93AD005A9399D010B");
        SourceCopy Oracle(BattleRecord[] players,BattleRecord[] foes,int selected,int expectedSource)
        {
            var m=new EffectVmMemory(new byte[0x20000]);
            void Write(int at,BattleRecord r)
            {
                m.WriteByte(at,r.SlotFlags);m.WriteByte(at+1,r.CardId);m.WriteByte(at+2,r.Level);m.WriteWord(at+3,r.CurrentHp);m.WriteWord(at+5,r.CurrentKi);m.WriteWord(at+7,(int)r.BaseBattlePower);m.WriteByte(at+9,(int)(r.BaseBattlePower>>16));m.WriteWord(at+10,r.MaxHp);m.WriteWord(at+12,r.MaxKi);
                m.WriteByte(at+14,r.PriorityValue);m.WriteByte(at+18,r.ActionId);m.WriteByte(at+20,r.CardAttack);m.WriteByte(at+21,r.CardDefense);m.WriteByte(at+22,r.Mode);m.WriteByte(at+23,r.DefenseScale);m.WriteByte(at+24,r.Control);m.WriteByte(at+25,r.StatusCounter);m.WriteByte(at+27,r.FavoriteCardStyle);m.WriteByte(at+28,r.OriginalRosterIndex);m.WriteByte(at+29,r.ActionMetadata);m.WriteByte(at+30,r.ActionScale);
            }
            for(var i=0;i<players.Length;i++)Write(0xB00+i*32,players[i]);for(var i=0;i<foes.Length;i++)Write(0xE00+i*32,foes[i]);Write(0x1400,players[0]);Write(0x1440,foes[selected]);
            m.WriteByte(0x14C2,0);m.WriteWord(0x14C3,0);m.WriteWord(0x14C5,selected*32);m.WriteByte(0xB7,0x5F);m.WriteWord(0x2F,0x1234);m.WriteWord(0x20,0x1400);
            m.WriteByte(0x1412,64);m.WriteByte(0xB12,64);m.WriteByte(0x1420,5);m.WriteByte(0x1460,foes[selected].CardId);
            var message=new OriginalBattleResultApplication(source,m).Apply();Check(message==0x4D&&m.ReadWord(0x1405)==0,"Source Copy zeroes active PLAYER Ki independently of target HP");
            var actors=new OriginalActorAnimation(source,m);var tick=EffectVmScheduler.ExecuteTick(new byte[]{0x3D},actors.Actor(0x1400),maxInstructions:1);
            Check(tick.EndCursor==1&&tick.StopReason==EffectVmSchedulerStopReason.Returned&&m.ReadWord(0x2F)==0x1234,"Source3D physical-player scan owns no extra RNG draw");
            var copied=new SourceCopy(expectedSource,m.ReadByte(0x1401),m.ReadWord(0x1403),m.ReadWord(0x140A),m.ReadLong(0x1407),m.ReadWord(0x1405),m.ReadByte(0x1402),m.ReadByte(0x1417),m.ReadWord(0x140C),m.ReadByte(0x141B),m.ReadByte(0x1400),message,0);
            var completion=new OriginalBattleCompletion(source,m).ApplyResourcesAndCopyBack();Check(completion.KiCost==10&&m.ReadWord(0xB05)==0,"Source normal completion clamps the original ten-Ki debit after zeroing");sourceCases++;
            return copied with{Cost=completion.KiCost!.Value};
        }
        var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;game.State.Map=17;game.State.X=game.State.Y=128;game.State.WorldPlayerGroup=1;
        game.State.Party=[PcFighter.Create(data,49,7,36),PcFighter.Create(data,9,1,20),PcFighter.Create(data,0,0,20),PcFighter.Create(data,1,2,20)];
        Check(data.Map(17).Regions.Any(r=>r.Groups.Contains(63)),"Post-Ginyu regional63 actually supplies Imite");game.BeginBattle(63);Check(game.State.Battle!.Enemies.Select(e=>e.Id).SequenceEqual(new[]{5,5,5,28,28}),"Actual regional63 bodies and physical formation unchanged");
        void Prepare(int captain)
        {
            foreach(var p in game.State.Party){p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=300;p.Bp=1;p.Status=129;}game.State.Party[captain].Status=0;game.State.Party[captain].Bp=0x700000;
            foreach(var e in game.State.Battle!.Enemies){e.Hp=e.MaxHp=60000;e.Ki=e.MaxKi;e.Bp=1;e.Status=129;e.Attack=e.Defense=1;e.Style=0;}game.State.Hand[0]=new(8,8,5);
        }
        Prepare(0);Step(game,g=>g.CommitRound([new(0,0,4,0)]));captures++;Drain(game);Check(game.State.Party[0].Id==49&&game.State.Party.All(p=>p.Id!=5),"One Body Change is not false Imite acquisition");
        Step(game,g=>g.ReorderParty([1,0,2,3]));Prepare(1);Step(game,g=>g.CommitRound([new(1,0,4,1)]));captures++;Drain(game);
        Check(game.State.Party[0] is{Id:5,BodyChangeOrigin:9}&&game.State.Battle!.BodyChange is{State:2,Player:1},"Repeated Body Change plus public reorder actually acquires Imite outside bound player1");
        game.State.Hand[0]=new(8,8,5);var available=game.AvailableSkills(0,0).ToArray();var supported=game.SupportedSkills(5).ToArray();var hash=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(typeof(PcSession).Assembly.Location)));
        if(!available.Contains(1))return new{Passed=false,Stage="CapturedImiteMissingManualCopy",AcquiredActor=5,ActualCaptureRounds=captures,Available=available,Supported=supported,ExpectedSlot=1,Raw=64,Cost=game.SkillCost(0,0,1),RuntimeSha256=hash,Checks=checks,SavedFutures=futures};
        Check(data.ResolveAction(5,1,8) is{ActionId:64,KiCost:10,Metadata:255,Scale:255},"Original counted Copy slot1/raw40 has original coefficients and cost");
        Check(game.State.Party[0].ToRecord(data) is{SlotFlags:64,FavoriteCardStyle:3},"Actual acquired Imite retains physical40 and favorite3");
        Check(game.BattleOrderTargets(0,0,1).SequenceEqual(new[]{0,1,2,3,4}),"Copy chooses ordinary enemy contacts without forced All");
        var acquired=game.Save();var low=PcSession.Restore(content,acquired);low.State.Party[0].Ki=9;Reject(low,new(0,0,1,0));var physical=PcSession.Restore(content,acquired);physical.State.Hand[0]=new(8,8,0);Reject(physical,new(0,0,1,0));Reject(PcSession.Restore(content,acquired),new(0,0,1,PcSession.AllBattleTargets));
        var dead=PcSession.Restore(content,acquired);dead.State.Battle!.Enemies[4].Hp=0;Reject(dead,new(0,0,1,4));
        var observations=new List<object>();PcSession? continued=null;
        foreach(var scenario in new[]{(Name:"later-equal-HP-ally",Self:false,Sparse:false,Chosen:0,Power:1001L),(Name:"same-ally-other-contact",Self:false,Sparse:false,Chosen:4,Power:1001L),(Name:"self-copy",Self:true,Sparse:false,Chosen:4,Power:0xFFFFFFL),(Name:"unavailable-higher-HP",Self:false,Sparse:true,Chosen:2,Power:0xFFFFFFL)})
        {
            var g=PcSession.Restore(content,acquired);var b=g.State.Battle!;foreach(var p in g.State.Party){p.Status=129;p.Bp=5000;p.Hp=1000;p.MaxHp=1500;}var actor=g.State.Party[0];actor.Status=0;actor.Hp=scenario.Self?1200:300;actor.Bp=scenario.Power;actor.Ki=10;actor.BattleDefense=47;
            g.State.Party[3].Bp=scenario.Power;if(scenario.Sparse){g.State.Party[2].Hp=50000;g.State.Party[2].MaxHp=60000;g.State.Party[2].Unavailable=true;}
            foreach(var e in b.Enemies){e.Status=129;e.Ki=0;e.Bp=1;e.Attack=e.Defense=1;e.Style=0;e.BattleRage=0;}g.State.Hand[0]=new(8,8,5);g.State.AttackRandom=1;
            var players=g.State.Party.Select(p=>p.ToRecord(data)).ToArray();players[0].CardAttack=players[0].CardDefense=8;players[0].Mode=5;players[0].Control=128;players[0].ActionId=64;players[0].ActionMetadata=players[0].ActionScale=255;
            var originalSource=scenario.Self?0:3;var expected=Oracle(players,b.Enemies.Select(p=>p.ToRecord(data)).ToArray(),scenario.Chosen,originalSource);
            var oldLevel=actor.Level;var oldDefense=actor.ToRecord(data).DefenseScale;var oldFavorite=actor.ToRecord(data).FavoriteCardStyle;var oldFlags=actor.ToRecord(data).SlotFlags;var oldMaxKi=actor.MaxKi;
            var enemyResources=b.Enemies.Select(p=>new{p.Id,p.Hp,p.MaxHp,p.Ki,p.MaxKi,p.Bp}).ToArray();var otherParty=JsonSerializer.Serialize(g.State.Party.Skip(1).Select(p=>new{p.Id,p.Hp,p.MaxHp,p.Ki,p.MaxKi,p.Bp,p.Level,p.Experience,p.Curve,p.Unavailable}));var economy=JsonSerializer.Serialize(new{g.State.Inventory,g.State.Zeni,g.State.StoredParty,Flags=g.State.StoryFlags.Order(StringComparer.Ordinal)});var hand=g.State.Hand.ToArray();
            Step(g,x=>x.CommitRound([new(0,0,1,scenario.Chosen)]));casts++;b=g.State.Battle!;actor=g.State.Party[0];var record=actor.ToRecord(data);var events=b.Events.Where(e=>e.Kind==PcBattleEventKind.Copy&&!e.EnemyActor).ToArray();
            var witness=new{scenario.Name,scenario.Chosen,Expected=expected,Actual=new{actor.Id,actor.Hp,actor.MaxHp,actor.Bp,actor.Ki,actor.Level,Defense=record.DefenseScale,actor.MaxKi,Favorite=record.FavoriteCardStyle,Flags=record.SlotFlags,actor.CopyOrigin,actor.BodyChangeOrigin},Events=b.Events};observations.Add(witness);
            Check(events.Length==1&&events[0].Actor==0&&events[0].Target==scenario.Chosen&&actor.Id==expected.Id&&actor.Hp==expected.Hp&&actor.MaxHp==expected.MaxHp&&actor.Bp==expected.Bp&&actor.Ki==expected.Ki&&actor.CopyOrigin==5,"Player Copy matches physical-player source and side-aware fields: "+JsonSerializer.Serialize(witness));
            Check(actor.Level==oldLevel&&record.DefenseScale==oldDefense&&record.FavoriteCardStyle==oldFavorite&&record.SlotFlags==oldFlags&&actor.MaxKi==oldMaxKi&&actor.Level==expected.Level&&record.DefenseScale==expected.Defense&&actor.MaxKi==expected.MaxKi&&record.FavoriteCardStyle==expected.Favorite&&record.SlotFlags==expected.Flags,"Copy retains Imite level/defense/favorite/maxKi/physical flags rather than replacing a whole body");
            Check(enemyResources.SequenceEqual(b.Enemies.Select(p=>new{p.Id,p.Hp,p.MaxHp,p.Ki,p.MaxKi,p.Bp}))&&otherParty==JsonSerializer.Serialize(g.State.Party.Skip(1).Select(p=>new{p.Id,p.Hp,p.MaxHp,p.Ki,p.MaxKi,p.Bp,p.Level,p.Experience,p.Curve,p.Unavailable}))&&economy==JsonSerializer.Serialize(new{g.State.Inventory,g.State.Zeni,g.State.StoredParty,Flags=g.State.StoryFlags.Order(StringComparer.Ordinal)})&&g.State.Hand.Take(4).SequenceEqual(hand.Skip(1)),"Copy only changes the caster's specified fields and played card; chosen enemy, allies and economy are unchanged");
            Check(b.Events.All(e=>e.Kind is not(PcBattleEventKind.FollowUp or PcBattleEventKind.Counterattack)),"Copy does not invent physical follow-up or counterattack");
            if(continued is null)
            {
                while(b.EventCursor<b.Events.Count&&b.Events[b.EventCursor].Kind!=PcBattleEventKind.Copy)Step(g,x=>x.AdvanceEvent());
                var owned=data.BattleArtwork!.Skills!.Find(5,64,false,false,129,4,PcCopyPresentationContext.Create(actor.Id,19),19,enemyResources[scenario.Chosen].Id);
                Step(g,x=>x.BeginBattlePresentation());Check(g.State.Battle!.Presentation is{EnemyAttacks:false,MotionClip:null,PlayerIdentity:5} movie&&movie.SkillClip==owned&&movie.Frames==(owned is null?60:350)&&movie.EnemyIdentity==enemyResources[scenario.Chosen].Id,"Captured Copy uses its installed qualified owner or retained honest native fallback");
                var beforeRender=g.Save();var image=PcBattleRenderer.Render(g);Check(g.Save()==beforeRender&&image.Length==PcBattleRenderer.Width*PcBattleRenderer.Height*4,"Copy presentation renders without mutating gameplay");
                while(g.BattlePresentationActive){Step(g,x=>x.TickBattlePresentation());frames++;}continued=g;
            }
            Drain(g);
        }
        if(continued is null)throw new InvalidOperationException("Missing actual copied-player continuation.");
        var copied=continued.State.Party[0];var fields=(copied.Id,copied.Hp,copied.MaxHp,copied.Bp,copied.Level,copied.MaxKi,copied.Curve,copied.CopyOrigin,copied.BodyChangeOrigin);continued.State.AttackRandom=0;
        Step(continued,x=>Check(x.TryRun(),"Declared roll17 passes source Run threshold without rewards"));Check(continued.State.Phase==PcPhase.Field&&continued.State.Battle is null,"Public Run retires actual copied-player battle");
        copied=continued.State.Party[0];Check(fields==(copied.Id,copied.Hp,copied.MaxHp,copied.Bp,copied.Level,copied.MaxKi,copied.Curve,copied.CopyOrigin,copied.BodyChangeOrigin),"Normal/self Copy body persists through source field re-entry without an Imite restoration");
        var field=continued.Save();foreach(var bad in new[]{0,1,2})
        {
            var state=JsonSerializer.Deserialize<PcSave>(field)!;if(bad==0)state.Party[0].CopyOrigin=3;if(bad==1)state.Party[0].Curve=null;if(bad==2)state.Party[0].BodyFlags=null;
            try{PcSession.Restore(content,JsonSerializer.Serialize(state));throw new InvalidOperationException("Invalid player Copy metadata admitted.");}catch(InvalidDataException){guards++;}
        }
        Step(continued,x=>x.BeginBattle(63));Check(continued.State.Party[0].CopyOrigin==5&&continued.State.Party[0].Id==fields.Id&&continued.State.Party[0].ToRecord(data).Level==fields.Level,"Copied Imite retains actual identity and level in the next ordinary battle");
        return new{Passed=true,Checks=checks,ActualCaptureRounds=captures,ActualCopyRounds=casts,SourceCases=sourceCases,SavedFutures=futures,Refusals=refusals,MalformedSavesRejected=guards,PresentationTicks=frames,Cases=observations,RuntimeSha256=hash,SourceCpuExecuted=false,MediaAdded=false,Scope="Assisted regional63 four-party component; actual repeated Body Change/reorder acquisition of Imite5, source player-row/self Copy64 with ten-Ki debit and no target HP damage, later ties/sparse sources/24bitBP, unchanged resources, exact public saved futures, installed native playback or retained fallback, normal-body field/newbattle persistence. No full campaign/earned acquisition/source Copy movie or copied-giant Run claim."};
    }
}
