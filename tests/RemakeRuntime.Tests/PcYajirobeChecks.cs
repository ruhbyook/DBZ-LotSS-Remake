using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Random;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeRuntime;

internal static class PcYajirobeChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var cards=0;var priorities=0;var results=0;var rounds=0;var futures=0;var guards=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> command)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Yajirobe canonical save");command(g);command(copy);Check(g.Save()==copy.Save(),"Yajirobe exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Refuse(PcSession g,Action command)
        {var before=g.Save();try{command();}catch(Exception e)when(e is ArgumentException or InvalidDataException or InvalidOperationException){Check(g.Save()==before,"Yajirobe rejection atomic");guards++;return;}throw new InvalidOperationException("Invalid Yajirobe command accepted");}
        void Drain(PcSession g){while(g.State.Battle!.EventCursor<g.State.Battle.Events.Count)Step(g,x=>x.AdvanceEvent());}
        PcCard Card(ushort seed)
        {var original=new PcYajirobeReference(rom).Card(seed,1234);return new((byte)original.Attack,(byte)original.Defense,(byte)original.Style);}
        foreach(var seed in Enumerable.Range(0,64).Select(i=>(ushort)(i*997)).Concat(new ushort[]{0,1,65535}))
        {
            var expected=new PcYajirobeReference(rom).Card(seed,1234,true);var random=new OriginalRandomState(seed,1234);
            var actual=random.GenerateBattlerCard(data.Actor(83).CardPolicy,data.CardProfiles,data.CardStyles);
            Check(actual.Attack==expected.Attack&&actual.Defense==expected.Defense&&actual.Mode==expected.Style&&random.Attack==expected.AttackRng&&random.Defense==expected.DefenseRng,"Original actor83 card and both RNG streams");
            Check(expected.Count==2&&expected.First==20&&expected.Second==18&&expected.Flags==8,"Original Moon then Yajirobe entry stock and request clearing");
            var actor=PcYajirobeSupport.Actor(new(actual.Attack,actual.Defense,actual.Mode),0);var template=new PcYajirobeReference(rom).Template(actual.Attack,actual.Defense,actual.Mode);
            Check(JsonSerializer.Serialize(actor)==JsonSerializer.Serialize(template),"Original zero-HP transient actor83 template,750BP,metadata16/scale4 and card");cards++;
        }
        foreach(byte helper in new byte[]{1,4,8})foreach(byte ordinary in new byte[]{0,1,4,8})foreach(var side in new[]{false,true})foreach(var forced in new[]{false,true})
        {
            var p=new BattleRecord{SlotFlags=192,CardId=1,CurrentHp=100,Control=side?(byte)240:(byte)128,CardAttack=ordinary,CardDefense=8,PriorityValue=4};
            var e=new BattleRecord{SlotFlags=64,CardId=4,CurrentHp=100,Control=side?(byte)128:(byte)240,CardAttack=ordinary,CardDefense=8,PriorityValue=4};
            var reference=new PcYajirobeReference(rom).Select([p],[e],[0],helper,1,0,0,17,forced);var rng=new OriginalRandomState(17,0);
            var winner=OriginalTurnPriority.Select([p],[e],rng).Actor;var record=winner is{} who?(who.Side==BattleSide.Player?p:e):null;
            Check(reference.Helper==PcYajirobeSupport.Wins(new(helper,1,0),record,forced)&&reference.PriorityRng==rng.Attack&&reference.Remaining==(reference.Helper?0:1),"Unchanged source helper inclusive attack-only priority and stock disposition");
            if(reference.Helper)Check(reference.FinalRng==reference.PriorityRng,"Helper target selection draws no extra RNG");priorities++;
        }
        foreach(var wanted in Enumerable.Range(0,5))foreach(var available in new[]{0,1,2})
        {
            var enemies=new[]{new BattleRecord{SlotFlags=available==1?(byte)0:(byte)64,CardId=4,CurrentHp=100,CardAttack=1},new BattleRecord{SlotFlags=available==2?(byte)0:(byte)64,CardId=4,CurrentHp=100,CardAttack=1}};
            var p=new BattleRecord{SlotFlags=192,CardId=1,CurrentHp=100,Control=128,CardAttack=1};
            var reference=new PcYajirobeReference(rom).Select([p],enemies,[1,4],8,1,0,wanted,17);
            var at=PcYajirobeSupport.Target(enemies,[1,4],wanted);Check(reference.Helper&&new[]{1,4}[at]==reference.Physical,"Original chosen physical target and wrap through sparse/removed slots");priorities++;
        }
        foreach(var seed in new ushort[]{0,17,65535})
        {
            var p=new BattleRecord{SlotFlags=192,CardId=1,CurrentHp=100,Control=128,CardAttack=4,CardDefense=4,PriorityValue=4};
            var e=new BattleRecord{SlotFlags=64,CardId=4,CurrentHp=100,Control=128,CardAttack=4,CardDefense=4,PriorityValue=4};
            var reference=new PcYajirobeReference(rom).Select([p],[e],[0],4,1,0,0,seed);var rng=new OriginalRandomState(seed,0);_=OriginalTurnPriority.Select([p],[e],rng);
            Check(reference.Helper&&reference.PriorityRng==rng.Attack&&reference.FinalRng==rng.Attack,"Ordinary tie-break RNG remains advanced even when helper steals the turn");priorities++;
        }
        var cases=new(int Id,int Scenario,byte Stage,long Power,int Hp)[]{(4,18,0,1,5000),(4,18,0,750,5000),(4,18,0,50000,5000),(17,18,0,750,5000),(17,56,0,750,5000),(15,57,0,750,5000),(2,5,0,100,5000),(2,5,1,100,5000),(2,5,2,100,5000),(2,5,3,100,5000),(49,81,0,1,1),(30,18,0,1,31),(53,83,0,1,301),(54,86,0,1,21),(55,87,0,1,51)};
        foreach(var c in cases)foreach(byte attack in new byte[]{1,4,8})foreach(byte style in new byte[]{0,1,7})foreach(byte latch in new byte[]{0,15,255})foreach(byte repeat in new byte[]{1,8})
        {
            var card=new PcCard(attack,4,style);var target=new BattleRecord{SlotFlags=64,CardId=(byte)c.Id,QueuedCardId=(byte)c.Id,Level=20,CurrentHp=c.Hp,MaxHp=5000,CurrentKi=80,MaxKi=80,BaseBattlePower=c.Power,CardAttack=4,CardDefense=4,Mode=1,FavoriteCardStyle=1,PriorityValue=3,DefenseScale=30};
            var expected=new PcYajirobeReference(rom).Result(PcYajirobeSupport.Actor(card,0),target,c.Scenario,c.Stage,latch,repeat);
            var actual=PcYajirobeSupport.Calculate(data,card,target,c.Scenario,c.Stage,latch,repeat);PcYajirobeSupport.ApplyResult(target,actual,c.Scenario);
            Check(actual.HitCount==expected.Hits&&actual.Rank==expected.Rank&&actual.Damage24==expected.Damage&&target.CurrentHp==expected.Hp&&target.SlotFlags==expected.Flags&&target.CardId==expected.Identity&&target.BaseBattlePower==expected.Power,"Original effect6B hit/rank/damage,giant identity,staged thresholds and Ginyu one-HP gate");
            Check(!expected.PlayerCopied&&expected.PlayerUnchanged,"Original completion skips party copyback and retained paid action");results++;
        }
        PcSession Fixture(int count=1)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Party=[PcFighter.Create(data,1,2,20)];
            g.BeginBattle(18);foreach(var p in g.State.Party){p.Hp=40000;p.MaxHp=60000;p.Ki=p.MaxKi=200;p.Bp=100;p.Status=255;}
            var e=g.State.Battle!.Enemies[0];e.Hp=50000;e.MaxHp=60000;e.Bp=10;e.Ki=e.MaxKi=100;e.Style=0;e.Attack=1;e.Defense=1;e.Status=255;
            g.State.Inventory=[new(0,200),new(18,132),new(18,128),new(20,128)];g.State.Hand[0]=new(1,8,5);g.State.DefenseRandom=1234;
            if(count==2){var other=JsonSerializer.Deserialize<PcFighter>(JsonSerializer.Serialize(e))!;other.FormationSlot=4;e.FormationSlot=1;g.State.Battle.Enemies.Add(other);g.State.EnemyCardIdentities[1]=e.Id;g.State.EnemyCardIdentities[4]=other.Id;}
            return g;
        }
        foreach(var seed in new ushort[]{0,17,65535})
        {
            var g=Fixture();g.State.AttackRandom=seed;var card=Card(seed);var sourceCard=new PcYajirobeReference(rom).Card(seed,1234);
            var target=g.State.Battle!.Enemies[0].ToRecord(data);var expected=new PcYajirobeReference(rom).Result(PcYajirobeSupport.Actor(card,0),target,18,0,(byte)sourceCard.AttackRng,1);
            var before=g.Save();var count=g.State.Party.Count;Step(g,x=>x.UseBattleItem(1,0));
            Check(g.State.Battle.YajirobeTarget==0&&g.State.Inventory.Select(i=>i.Id).SequenceEqual(new[]{0,18,20})&&g.State.AttackRandom==seed&&g.State.DefenseRandom==1234&&g.State.Party.Count==count,"Confirmation consumes exact card,queues physical target and does not draw RNG or add a party member");
            File.WriteAllText(PcCapturePaths.State(content,output,$"yaji-{seed}-pending"),g.Save());Step(g,x=>x.CommitRound([new(0,0,1,0)]));rounds++;
            var ev=g.State.Battle.Events.Single(e=>e.Kind==PcBattleEventKind.YajirobeSupport);
            Check(g.State.Battle.Events[0]==ev&&ev.Actor==-1&&!ev.EnemyActor&&ev.Target==0&&ev.Action==0&&ev.Missed==(expected.Hits==0)&&ev.Damage==50000-expected.Hp&&g.State.Battle.Enemies[0].Hp==expected.Hp,"Actual first helper turn matches original effect6B/current latch without ordinary action damage");
            Check(g.State.Battle.YajirobeTarget is null&&g.State.Inventory.Select(i=>i.Id).SequenceEqual(new[]{0,18,20})&&g.State.Party.Count==count&&g.State.Party.All(p=>p.Id!=83&&p.Ki==200&&p.Experience==data.Curves.Single(c=>c.Id==2).Levels.Single(l=>l.Level==20).Experience),"Helper has no party/resource/XP/card/progression replacement or extra consumption");
            Check(g.State.Battle.Events.All(e=>e.Kind is not(PcBattleEventKind.FollowUp or PcBattleEventKind.Counterattack)),"Helper cannot produce follow-up/counter");
            File.WriteAllText(PcCapturePaths.State(content,output,$"yaji-{seed}-shown"),g.Save());Drain(g);Step(g,x=>x.CommitRound([new(0,0,0,0)]));rounds++;
            Check(g.State.Battle.Events.All(e=>e.Kind!=PcBattleEventKind.YajirobeSupport),"Helper is not replayed in next round");Drain(g);
        }
        var repeated=Fixture(2);Step(repeated,x=>x.UseBattleItem(1,0));Step(repeated,x=>x.UseBattleItem(1,1));
        Check(repeated.State.Battle!.YajirobeTarget==4,"Multiple confirmations coalesce and retain last physical target");Step(repeated,x=>x.CommitRound([new(0,0,0,0)]));rounds++;
        Check(repeated.State.Battle.Events.Single(e=>e.Kind==PcBattleEventKind.YajirobeSupport).Target==1&&repeated.State.Inventory.Select(i=>i.Id).SequenceEqual(new[]{0,20}),"Coalesced support strikes last chosen target once and consumes both confirmed cards only");Drain(repeated);
        var waitSeed=Enumerable.Range(0,65536).Select(i=>(ushort)i).First(i=>Card(i).Attack<8);
        foreach(var other in new[]{false,true})
        {
            var g=Fixture(other?2:1);g.State.AttackRandom=waitSeed;g.State.Hand[0]=new(8,8,0);g.State.Party[0].Status=0;g.State.Party[0].Bp=1000000;
            g.State.Battle!.Enemies[0].Hp=1;Step(g,x=>x.UseBattleItem(1,0));Step(g,x=>x.CommitRound([new(0,0,0,0)]));rounds++;
            if(other)Check(g.State.Battle.Events.Single(e=>e.Kind==PcBattleEventKind.YajirobeSupport).Target==1,"Dead chosen enemy falls forward to next physical enemy");
            else Check(g.State.Phase==PcPhase.Victory&&g.State.Battle.Events.All(e=>e.Kind!=PcBattleEventKind.YajirobeSupport)&&g.State.Inventory.Select(i=>i.Id).SequenceEqual(new[]{0,18,20,18})&&g.State.Battle.YajirobeTarget is null,"Battle won before helper selection retains its round-entry card without replay/pending request");
            File.WriteAllText(PcCapturePaths.State(content,output,$"yaji-retarget-{other}"),g.Save());
        }
        var moon=Fixture();moon.State.Party.Add(PcFighter.Create(data,9,1,20));moon.State.Party[1].Status=255;Step(moon,x=>x.UseBattleItem(3,-1));Step(moon,x=>x.UseBattleItem(1,0));Step(moon,x=>x.CommitRound([new(0,0,0,0)]));rounds++;
        Check(moon.State.Battle!.Events.FindIndex(e=>e.Kind==PcBattleEventKind.YajirobeSupport)<moon.State.Battle.Events.FindIndex(e=>e.Kind==PcBattleEventKind.Transformation)&&moon.State.Party[1].Id==16&&moon.State.Inventory.Select(i=>i.Id).SequenceEqual(new[]{0,18}),"Yajirobe precedes Moon and their round-entry tokens do not consume the wrong card");Drain(moon);
        var delayed=Fixture();delayed.State.AttackRandom=waitSeed;delayed.State.Hand[0]=new(8,8,0);delayed.State.Battle!.Enemies[0].Attack=8;
        Step(delayed,x=>x.UseBattleItem(1,0));Step(delayed,x=>x.CommitRound([new(0,0,0,0)]));rounds++;
        Check(delayed.State.Battle.Events[0].Kind==PcBattleEventKind.StatusSkipped&&delayed.State.Battle.Events.FindIndex(e=>e.Kind==PcBattleEventKind.YajirobeSupport)>0,"Higher ordinary attack keeps its turn before the helper");Drain(delayed);
        var raditz=PcSession.New(content,skipOpening:true);raditz.State.TestAssisted=true;var npc=raditz.VisibleNpcs.Single(n=>n.TriggerScript==1);
        raditz.State.X=npc.X;raditz.State.Y=npc.Y+npc.HalfHeight+7;raditz.Move(0,-1);
        while(raditz.State.Dialogue is not null)raditz.AdvanceDialogue();
        for(var intro=0;raditz.RaditzDialogueActive&&intro<2000;intro++)
        {if(raditz.RaditzDialogueReady)raditz.ConfirmRaditzDialogue();raditz.TickRaditzDialogue();}
        Check(!raditz.RaditzDialogueActive,"Held-helper fixture completes the actual Raditz opening first");
        foreach(var p in raditz.State.Party){p.Hp=40000;p.MaxHp=60000;p.Ki=p.MaxKi=200;p.Status=255;}
        var raditzEnemy=raditz.State.Battle!.Enemies[0];raditzEnemy.Hp=1;raditzEnemy.Bp=1;raditzEnemy.Attack=1;raditzEnemy.Defense=1;raditzEnemy.Style=0;raditzEnemy.Status=255;
        raditz.State.Battle.RaditzStage=PcRaditzStage.Held;raditz.State.Battle.Holder=0;raditz.State.Battle.GohanSupportFlags=48;
        raditz.State.Inventory=[new(18,128)];raditz.State.Hand[0]=new(1,8,0);
        Step(raditz,x=>x.UseBattleItem(0,0));Step(raditz,x=>x.CommitRound([new(1,0,0,0)]));rounds++;
        Check(raditz.State.Phase==PcPhase.Victory&&raditz.State.Battle.Enemies[0].Hp==0&&raditz.State.Party[0].Hp==0&&raditz.State.Party[1].Hp==40000&&raditz.State.Party.All(p=>p.Ki==200)&&raditz.State.Battle.Events.Count(e=>e.Kind==PcBattleEventKind.Sacrifice)==1,"Helper held-Raditz KO removes Goku once without charging a party action");
        File.WriteAllText(PcCapturePaths.State(content,output,"yaji-held-raditz-ko"),raditz.Save());Drain(raditz);
        var threshold=Fixture();threshold.State.AttackRandom=0;var foe=threshold.State.Battle!.Enemies[0];foe.Id=30;threshold.State.EnemyCardIdentities[0]=30;foe.Bp=1;foe.Status=255;
        var helperCard=Card(0);var helperRng=new PcYajirobeReference(rom).Card(0,1234);var helperResult=PcYajirobeSupport.Calculate(data,helperCard,foe.ToRecord(data),18,0,(byte)helperRng.AttackRng,1);
        Check(helperResult.Rank>=2&&helperResult.Damage24 is >0 and <50000,"Threshold fixture reaches a genuine damage result");foe.Hp=30+helperResult.Damage24-1;
        Step(threshold,x=>x.UseBattleItem(1,0));Step(threshold,x=>x.CommitRound([new(0,0,0,0)]));rounds++;
        Check(threshold.State.Phase==PcPhase.Victory&&threshold.State.Battle.Enemies[0] is{Hp:30,BodyFlags:0},"Source identity1E threshold survives exact native copyback and victory");
        File.WriteAllText(PcCapturePaths.State(content,output,"yaji-staged-threshold"),threshold.Save());Drain(threshold);
        var guard=Fixture();Refuse(guard,()=>guard.UseBattleItem(1,-1));Refuse(guard,()=>guard.UseBattleItem(1,1));Refuse(guard,()=>guard.UseBattleItem(-1,0));
        guard.State.Battle!.Enemies[0].Hp=0;Refuse(guard,()=>guard.UseBattleItem(1,0));guard.State.Battle.Enemies[0].Hp=1;guard.State.Battle.Enemies[0].BodyFlags=0;Refuse(guard,()=>guard.UseBattleItem(1,0));
        foreach(var invalid in new[]{-1,5,int.MaxValue}){var g=Fixture();g.State.Battle!.YajirobeTarget=invalid;Refuse(g,()=>PcSession.Restore(content,g.Save()));}
        foreach(var invalid in new[]{new PcBattleEvent(0,false,0,0,0,false,false,PcBattleEventKind.YajirobeSupport),new(-1,true,0,0,0,false,false,PcBattleEventKind.YajirobeSupport),new(-1,false,5,0,0,false,false,PcBattleEventKind.YajirobeSupport),new(-1,false,0,1,0,false,false,PcBattleEventKind.YajirobeSupport),new(-1,false,0,0,1,true,false,PcBattleEventKind.YajirobeSupport)})
        {var g=Fixture();g.State.Battle!.Events.Add(invalid);Refuse(g,()=>PcSession.Restore(content,g.Save()));}
        var field=PcSession.New(content,skipOpening:true);field.State.Inventory=[new(18,128)];Refuse(field,()=>field.UseBattleItem(0,0));
        var scan=PcSession.New(content,skipOpening:true);scan.State.Inventory=[new(16,128),new(18,128)];scan.UseFieldUtility(0);scan.BeginBattle(18);Refuse(scan,()=>scan.UseBattleItem(0,0));
        var busy=Fixture();busy.State.Battle!.Events.Add(new(-1,false,0,0,0,false,false,PcBattleEventKind.YajirobeSupport));Refuse(busy,()=>busy.UseBattleItem(1,0));
        var duplicate=Fixture();duplicate.State.Battle!.Events=[new(-1,false,0,0,0,false,false,PcBattleEventKind.YajirobeSupport),new(-1,false,0,0,0,false,false,PcBattleEventKind.YajirobeSupport)];Refuse(duplicate,()=>PcSession.Restore(content,duplicate.Save()));
        var none=new PcYajirobeReference(rom).Select([new BattleRecord{SlotFlags=192,CardId=1,Control=240}], [new BattleRecord{SlotFlags=64,CardId=4,CurrentHp=100,Control=240}],[0],1,1,0,0,17);
        Check(none.Helper&&PcYajirobeSupport.Wins(new(1,1,0),null)&&none.Remaining==0,"Helper is selected when no ordinary winner remains");priorities++;
        var legacy=Fixture();var old=legacy.Save();Check(!old.Contains("YajirobeTarget")&&PcSession.Restore(content,old).Save()==old,"Old native saves omit and restore the optional request");Check((int)PcBattleEventKind.GohanSupport==33&&(int)PcBattleEventKind.YajirobeSupport==34,"Existing event enum values remain stable");
        return [$"Independent Yajirobe card: {cards} original card/template/RNG comparisons, {priorities} unchanged-source priority/target cases, {results} complete original result/copyback comparisons, {rounds} native rounds, {guards} atomic/save guards and {futures} exact saved futures; assisted components, not full campaign/presentation acceptance."];
    }
}
