using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeCore.Battle;
internal static class PcGinyuPartyChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var futures=0;var guards=0;var ai=0;var components=0;var rounds=0;
        void Check(bool x,string why){if(!x)throw new InvalidOperationException(why);}
        string Json(object x)=>JsonSerializer.Serialize(x);
        void Step(PcSession g,Action<PcSession> action){var save=g.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Party Ginyu canonical save");action(g);action(copy);Check(g.Save()==copy.Save(),"Party Ginyu saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Drain(PcSession g){while(g.State.Battle is{} b&&b.EventCursor<b.Events.Count)Step(g,x=>x.AdvanceEvent());}
        void Reject(PcSession g,Action<PcSave> change){var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;change(s);try{PcSession.Restore(content,Json(s));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed Ginyu party accepted");}
        object Prefix(BattleRecord p)=>new{p.SlotFlags,p.CardId,p.Level,p.CurrentHp,p.CurrentKi,p.BaseBattlePower,p.MaxHp,p.MaxKi,p.FavoriteCardStyle};
        foreach(var id in new[]{49,98})foreach(var attack in Enumerable.Range(1,9))foreach(var hp in new[]{1,198,199,396})foreach(var ki in new[]{0,1,4,25,300})foreach(var cursor in Enumerable.Range(0,6))foreach(var mode in new byte[]{0,5})
        {
            var p=data.CreateActor(id);p.CardAttack=(byte)attack;p.CurrentHp=hp;p.CurrentKi=ki;p.ActionCursor=(byte)cursor;p.Mode=mode;
            var expected=PcReferenceCombat.EnemyAction(rom,id,(byte)attack,mode,hp,ki,(byte)cursor,1,maxHp:396);var actual=PcEnemyActions.Resolve(data,p,1);
            Check((actual.ActionId,actual.Metadata,actual.Scale,p.ActionCursor,p.Control)==(expected.Action,expected.Metadata,expected.Scale,expected.Cursor,expected.Control),$"Ginyu49/98 exact AI/hidden rescan:{id}/{attack}/{hp}/{ki}/{cursor}/{mode}");ai++;
        }
        var baseGame=PcSession.Restore(content,File.ReadAllText(PcCapturePaths.State(content,output,"ginyu-party-burter-swapped-request")));Step(baseGame,x=>x.TickStory());
        Check(baseGame.State.Battle is{Encounter:80}&&baseGame.State.Battle.Enemies.Select(e=>(e.Id,e.FormationSlot)).SequenceEqual(new[]{(98,1),(43,2)}),"Real waiting party begins original physical slots1/2");
        var planning=baseGame.Save();File.WriteAllText(PcCapturePaths.State(content,output,"ginyu-party-first-planning"),planning);
        Reject(baseGame,s=>s.Story!.GinyuParty!.Solo.NextEncounter=81);Reject(baseGame,s=>s.Story!.GinyuParty!.Body.State=1);Reject(baseGame,s=>s.Story!.GinyuParty!.Body.State=2);Reject(baseGame,s=>s.Party[0].BodyFlags=null);Reject(baseGame,s=>s.Story!.Guru=new());Reject(baseGame,s=>s.StoryFlags.Remove("quest:11"));
        Reject(baseGame,s=>s.Story!.GinyuParty!.Body.AdaptiveFlags=1);Reject(baseGame,s=>s.Story!.GinyuParty!.Body.RemovedEnemies.Add(0));Reject(baseGame,s=>s.Battle!.Enemies[0].Id=5);Reject(baseGame,s=>s.EnemyCardIdentities[1]=49);Reject(baseGame,s=>s.Story!.GinyuParty!.Phase=(PcGinyuPartyPhase)99);Reject(baseGame,s=>s.X++);
        var lost=PcSession.Restore(content,planning);lost.State.Party[0].Hp=1;lost.State.Party[0].Bp=1;lost.State.Party[0].Ki=0;lost.State.Party[1].Hp=lost.State.Party[1].MaxHp=60000;lost.State.Hand[0]=new(1,1,0);lost.State.Battle!.Enemies[0].Bp=0x700000;lost.State.Battle.Enemies[0].Style=0;lost.State.Battle.Enemies[0].Attack=lost.State.Battle.Enemies[0].Defense=8;
        Step(lost,x=>x.CommitRound([new(0,0,0,0)]));rounds++;Drain(lost);Check(lost.State.Phase==PcPhase.Defeat&&lost.State.Party[1].Hp>0&&PcGinyuPartyReference.Defeated(rom,lost.State.Party.Select(p=>p.ToRecord(data)).ToArray())&&!lost.QuestFlag(12),"Map16 source class0/class9 defeat triggers on Gohan KO despite living Vegeta;no solo revival or XP");
        File.WriteAllText(PcCapturePaths.State(content,output,"ginyu-party-controlled-defeat"),lost.Save());
        var actualGame=PcSession.Restore(content,planning);Step(actualGame,x=>x.CommitRound(x.PlanningPlayers.Select((p,i)=>new PcOrder(p,i,0,0)).ToArray()));Drain(actualGame);rounds++;File.WriteAllText(PcCapturePaths.State(content,output,"ginyu-party-first-round"),actualGame.Save());
        // The original adaptive byte is global and uses the enemy's physical
        // offset to read a PLAYER long record,including zero-filled absent slots.
        var longPlayers=baseGame.State.Party.Select(p=>p.ToRecord(data)).ToArray();
        foreach(var id in new[]{66,80,57,58})foreach(var attack in new byte[]{1,5,8})foreach(var ki in new[]{0,10,30,100})foreach(var cursor in new byte[]{0,2,5})foreach(var state in new byte[]{0,128,192,240})foreach(var formation in new[]{1,2})
        {
            var p=BattleRecordSnapshot.FromRecord(longPlayers[0]).ToRecord();p.CardId=(byte)id;p.CardAttack=attack;p.CurrentHp=197;p.MaxHp=396;p.CurrentKi=ki;p.ActionCursor=cursor;p.Mode=5;
            var body=new PcPartyBodyState{AdaptiveFlags=state};var expected=PcReferenceCombat.EnemyAction(rom,id,attack,5,197,ki,cursor,1,maxHp:396,players:longPlayers,adaptiveFlags:state,formation:formation);var found=PcGinyuPartyAi.Resolve(data,p,longPlayers,1,formation,body);
            Check((found.ActionId,found.Metadata,found.Scale,p.ActionCursor,p.Control,body.AdaptiveFlags)==(expected.Action,expected.Metadata,expected.Scale,expected.Cursor,expected.Control,expected.ResolverFlags),$"Swapped body AI source alias:{id}/{attack}/{ki}/{cursor}/{state}/{formation}");ai++;
        }
        foreach(var pi in new[]{0,1})foreach(var ei in new[]{0,1})foreach(var selectedPi in new[]{0,1})foreach(var selectedEi in new[]{0,1})foreach(var ko in new[]{0,1,2})
        {
            var ps=baseGame.State.Party.Select(p=>p.ToRecord(data)).ToArray();var es=baseGame.State.Battle!.Enemies.Select(p=>p.ToRecord(data)).ToArray();var state=new PcPartyBodyState();PcPartyBodyRules.Stage(ps[pi],es[ei],pi,ei,state);
            if(ko is 0 or 2){ps[pi].CurrentHp=0;ps[pi].SlotFlags&=191;}if(ko is 1 or 2){es[ei].CurrentHp=0;es[ei].SlotFlags&=191;}
            var expected=PcGinyuPartyReference.Complete(rom,ps,es,selectedPi,selectedEi,pi,ei,state.SavedEnemyId,state.SavedEnemyFavorite);PcPartyBodyRules.Complete(ps,es,selectedPi,selectedEi,state);
            Check(Json(ps.Select(Prefix))==Json(expected.Players.Select(Prefix))&&Json(es.Select(Prefix))==Json(expected.Enemies.Select(Prefix))&&state.State==expected.State,"Exact source physical-pair knockout binding and six-HP restoration");components++;
        }
        foreach(var previous in new[]{0,1})foreach(var pi in new[]{0,1})foreach(var ei in new[]{0,1})
        {
            var ps=baseGame.State.Party.Select(p=>p.ToRecord(data)).ToArray();var es=baseGame.State.Battle!.Enemies.Select(p=>p.ToRecord(data)).ToArray();
            var expected=PcGinyuPartyReference.Repeat(rom,ps,es,pi,ei,previous);var state=new PcPartyBodyState{State=2,Player=previous};var working=BattleRecordSnapshot.FromRecord(ps[pi]).ToRecord();PcPartyBodyRules.Prepare(ps,es[ei],state);PcGinyuBodyRules.CopyBody(working,ps[pi]);PcPartyBodyRules.Stage(ps[pi],es[ei],pi,ei,state);
            Check(Json(ps.Select(Prefix))==Json(expected.Players.Select(Prefix))&&Json(es.Select(Prefix))==Json(expected.Enemies.Select(Prefix)),"Exact source repeat prepass across different physical players/opponents");components++;
        }
        foreach(var survivor in new[]{"burter","jeice"})foreach(var changed in new[]{"swapped","plain"})
        {
            var g=PcSession.Restore(content,File.ReadAllText(PcCapturePaths.State(content,output,$"ginyu-party-{survivor}-{changed}-request")));var stored=Json(g.State.StoredParty);Step(g,x=>x.TickStory());var b=g.State.Battle!;
            Check(b.Encounter==(changed=="swapped"?79:104)+(survivor=="burter"?1:0)&&stored==Json(g.State.StoredParty),"Allfour source encounter variants preserve stored Goku and party");
            // Controlled frog round: high living targets and a half-HP Ginyu
            // force a real AI attempt through the production priority/hit owner.
            foreach(var p in g.State.Party){p.Hp=p.MaxHp=60000;p.Bp=200000;p.BattlePowerBackup=p.Bp;}
            for(var i=0;i<5;i++)g.State.Hand[i]=new(1,1,0);
            b.Enemies[0].Hp=198;b.Enemies[0].Bp=100000;b.Enemies[0].Style=5;b.Enemies[0].Attack=b.Enemies[0].Defense=8;b.Enemies[1].Attack=b.Enemies[1].Defense=1;b.Enemies[1].Style=0;b.Enemies[1].Bp=0x700000;
            g.State.Inventory.Add(new(24,0x84));g.State.Inventory.Add(new(24,0x84));var frogs=g.State.Inventory.Count(i=>i.Id==24);
            Step(g,x=>x.CommitRound([new(0,0,0,1)]));rounds++;Check(g.State.Battle!.Events.Any(e=>e.Kind==PcBattleEventKind.Frog)&&g.State.Battle.Enemies[0].Hp==0&&g.State.Inventory.Count(i=>i.Id==24)==frogs-1&&g.State.Story!.GinyuParty!.Body.State==128,"Actual automatic N.Frog consumes exactly one entry and KOs Ginyu");Drain(g);
            var xp=g.State.Party.Select(p=>p.Experience).ToArray();var reward=data.Actor(changed=="swapped"?98:49).Experience+data.Actor(survivor=="burter"?43:46).Experience;
            g.State.Party[0].Bp=0x700000;g.State.Hand[0]=new(8,8,0);g.State.Battle!.Enemies[1].Hp=1;g.State.Battle.Enemies[1].Bp=1;
            Step(g,x=>x.CommitRound([new(0,0,0,1)]));rounds++;Drain(g);Check(g.State.Phase==PcPhase.Victory,"Ginyu party actual final KO");Step(g,x=>PcBattleDropChecks.FinishVictory(x));
            Check(g.QuestFlag(12)&&g.State.Dialogue is{Script:94,SourceValue:33,SourceKind:"item"}&&g.State.Party.Select(p=>p.Experience).SequenceEqual(xp.Select(x=>x+reward)),"Original XP once and two-star item receipt");var before=g.State.Inventory.Count(i=>i.Id==33);
            if(survivor=="burter"&&changed=="swapped")
            {
                var full=PcSession.Restore(content,g.Save());full.State.Inventory=[new(24,0x84),..Enumerable.Range(0,23).Select(_=>new PcInventoryItem(0,0x81))];
                Step(full,x=>x.AdvanceDialogue());Check(full.State.Dialogue?.PendingGift==33&&full.State.Inventory.Count==24,"Full inventory retains original two-star receipt");
                var unchanged=full.Save();try{full.ReplaceForGift(0);throw new InvalidOperationException("Protected frog discarded");}catch(ArgumentException){}Check(full.Save()==unchanged,"Protected full-bag replacement is atomic");
                Step(full,x=>x.ReplaceForGift(1));Check(full.State.Story!.GinyuParty!.Phase==PcGinyuPartyPhase.CinematicRequest&&full.State.Inventory.Count(i=>i.Id==33)==1&&full.State.Inventory.Any(i=>i.Id==24),"Full-bag two-star gift exactly once");
                File.WriteAllText(PcCapturePaths.State(content,output,"ginyu-party-full-bag-victory-request"),full.Save());
            }
            Step(g,x=>x.AdvanceDialogue());Check(g.State.Inventory.Count(i=>i.Id==33)==before+1&&g.State.Story!.GinyuParty!.Phase==PcGinyuPartyPhase.CinematicRequest,"Actual message94 gives one two-star DragonBall then requests cinematic11");
            Check(stored==Json(g.State.StoredParty),"No premature cinematic/native2A storage");File.WriteAllText(PcCapturePaths.State(content,output,$"ginyu-party-{survivor}-{changed}-victory-request"),g.Save());
        }
        // Actual successful switch binds the strongest party member,not player0.
        var switched=PcSession.Restore(content,planning);switched.State.Inventory.RemoveAll(i=>i.Id==24);switched.State.TestAssisted=true;
        // Isolate Body Change at native clock phase4:Vegeta accepts his card
        // and does not force first selection. A refusal correctly removes him
        // from Ginyu's eligible targets,so RNG seeds alone cannot isolate this.
        switched.State.Ticks=(switched.State.Ticks&~7L)|4;
        foreach(var p in switched.State.Party){p.Hp=p.MaxHp=60000;p.Bp=50000;p.BattlePowerBackup=p.Bp;}
        switched.State.Party[1].Bp=200000;switched.State.Party[1].BattlePowerBackup=200000;switched.State.Hand[0]=new(1,1,0);switched.State.Hand[1]=new(1,1,0);
        switched.State.Battle!.Enemies[0].Hp=198;switched.State.Battle.Enemies[0].Bp=150000;switched.State.Battle.Enemies[0].Style=5;switched.State.Battle.Enemies[0].Attack=switched.State.Battle.Enemies[0].Defense=8;switched.State.Battle.Enemies[1].Style=0;switched.State.Battle.Enemies[1].Attack=switched.State.Battle.Enemies[1].Defense=1;switched.State.Battle.Enemies[1].Bp=150000;switched.State.Battle.Enemies[1].Status=0x81;
        // Test-only deterministic seed components isolate the staged ten-HP
        // body from a legitimate same-round follow-up KO. No runtime rule changes.
        var selectedSeed=-1;
        for(var seed=0;seed<1024;seed++)
        {
            switched.State.AttackRandom=(ushort)seed;var preview=PcSession.Restore(content,switched.Save());preview.CommitRound([new(0,0,0,1),new(1,1,0,1)]);
            if(preview.State.Story!.GinyuParty!.Body is{State:2,Player:1,Enemy:0}&&preview.State.Party[1].Hp==10){selectedSeed=seed;break;}
        }
        Check(selectedSeed>=0,"A controlled source seed isolates the staged Body Change result");
        Step(switched,x=>x.CommitRound([new(0,0,0,1),new(1,1,0,1)]));rounds++;Drain(switched);
        File.WriteAllText(PcCapturePaths.State(content,output,"ginyu-party-controlled-switch-diagnostic"),switched.Save());
        Check(switched.State.Story!.GinyuParty!.Body is{State:2,Player:1,Enemy:0}&&switched.State.Party[1].Id==49&&switched.State.Party[1].Hp==10&&switched.State.Battle!.Enemies[0].Id==80,"Real Body Change targets strongest physical party slot1 and preserves its ten-HP body");
        File.WriteAllText(PcCapturePaths.State(content,output,"ginyu-party-controlled-switched"),switched.Save());
        var repeated=PcSession.Restore(content,switched.Save());repeated.State.Hand[1]=new(8,8,5);foreach(var foe in repeated.State.Battle!.Enemies){foe.Style=0;foe.Attack=foe.Defense=1;foe.Status=0x81;}
        var expectedRepeat=PcGinyuPartyReference.Repeat(rom,repeated.State.Party.Select(p=>p.ToRecord(data)).ToArray(),repeated.State.Battle.Enemies.Select(p=>p.ToRecord(data)).ToArray(),1,1,1);
        Step(repeated,x=>x.CommitRound([new(1,1,4,1)]));rounds++;Drain(repeated);
        Check(repeated.State.Story!.GinyuParty!.Body is{State:2,Player:1,Enemy:1}&&Json(Prefix(repeated.State.Party[1].ToRecord(data)))==Json(Prefix(expectedRepeat.Players[1]))&&Json(Prefix(repeated.State.Battle!.Enemies[1].ToRecord(data)))==Json(Prefix(expectedRepeat.Enemies[1])),"Actual manual repeat to survivor preserves source prepass/body prefix and completes its turn");
        File.WriteAllText(PcCapturePaths.State(content,output,"ginyu-party-controlled-repeat"),repeated.Save());
        switched.State.Hand[0]=new(8,8,0);switched.State.Party[0].Bp=0x700000;switched.State.Battle!.Enemies[0].Hp=1;switched.State.Battle.Enemies[0].Bp=1;switched.State.Battle.Enemies[0].Style=0;switched.State.Battle.Enemies[0].Attack=switched.State.Battle.Enemies[0].Defense=1;switched.State.Battle.Enemies[1].Status=0x81;
        Step(switched,x=>x.CommitRound([new(0,0,0,0)]));rounds++;Drain(switched);Check(switched.State.Story!.GinyuParty!.Body.State==0&&switched.State.Party[1].Id==80&&switched.State.Party[1].Hp==6&&switched.State.Battle!.Enemies[0].BodyFlags==0,"Live switched opponent KO restores six-HP Vegeta and removes opponent with original body prefix retained");
        // Rage/extra cards may legitimately defeat the survivor in that same
        // round. Continue only if a live opponent still owns another round.
        if(switched.State.Phase==PcPhase.Battle)
        {
            switched.State.Hand[0]=new(8,8,0);switched.State.Battle!.Enemies[1].Hp=1;switched.State.Battle.Enemies[1].Bp=1;switched.State.Battle.Enemies[1].Status=0x81;
            Step(switched,x=>x.CommitRound([new(0,0,0,1)]));rounds++;Drain(switched);
        }
        Check(switched.State.Phase==PcPhase.Victory&&switched.State.Battle!.Enemies.All(e=>e.Hp==0||(e.BodyFlags&64)==0),"Ordinary no-frog switch route defeats both actual opponents");Step(switched,x=>PcBattleDropChecks.FinishVictory(x));Reject(switched,s=>s.Dialogue!.SourceValue=34);Reject(switched,s=>s.StoryFlags.Remove("quest:12"));Step(switched,x=>x.AdvanceDialogue());File.WriteAllText(PcCapturePaths.State(content,output,"ginyu-party-no-frog-victory-request"),switched.Save());
        return [$"Independent party Ginyu:{ai} source AI vectors,{components} physical pair/KO components,{rounds} actual normal/controlled rounds,allfour original encounters,{guards} malformed guards and{futures} canonical saved futures pass. Automatic frog defeat,ten-HP swap,six-HP restoration,original XP andone-time item33 receipt are connected.","Controlled stat/KO/frog cases and assisted predecessor saves are component evidence,not earned uninterrupted acceptance. Cinematic11/native2A,full general body AI/skills/choreography/audio andthe complete independent campaign remain unfinished. Runtime executes no ROM/raw source script/CPU/SPC/APU/reference assembly."];
    }
}
