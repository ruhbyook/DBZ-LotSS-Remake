using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeRuntime;

internal static class PcLaunchChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var selectors=0;var effects=0;var guards=0;var futures=0;var rounds=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> command)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Launch canonical save");command(g);command(copy);Check(g.Save()==copy.Save(),"Launch exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Refuse(PcSession g,Action command)
        {var saved=g.Save();try{command();}catch(Exception e)when(e is ArgumentException or InvalidDataException or InvalidOperationException){Check(g.Save()==saved,"Launch rejection atomic");guards++;return;}throw new InvalidOperationException("Invalid Launch command accepted");}
        void Drain(PcSession g){while(g.State.Battle is{} b&&b.EventCursor<b.Events.Count)Step(g,x=>x.AdvanceEvent());}
        PcSession Fixture(int enemies=1)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Party=[PcFighter.Create(data,1,2,20)];
            var p=g.State.Party[0];p.Hp=50000;p.MaxHp=60000;p.Ki=p.MaxKi=200;p.Bp=2000;
            g.BeginBattle(18);var e=g.State.Battle!.Enemies[0];e.Hp=e.MaxHp=60000;e.Bp=1;e.Ki=0;e.Status=255;e.Attack=e.Defense=1;e.Style=0;
            if(enemies>1)
            {
                g.State.Battle.Enemies=[];
                foreach(var at in new[]{4,0,2}.Take(enemies)){var clone=JsonSerializer.Deserialize<PcFighter>(JsonSerializer.Serialize(e))!;clone.FormationSlot=at;g.State.Battle.Enemies.Add(clone);g.State.EnemyCardIdentities[at]=clone.Id;}
            }
            g.State.Inventory=[new(0,200),new(9,136),new(9,128),new(20,128)];g.State.Hand[0]=new(8,8,0);g.State.AttackRandom=1;return g;
        }
        string Stable(PcSession g,bool flags)
        {var json=JsonNode.Parse(g.Save())!;json["Inventory"]=null;if(flags)json["Party"]![0]!.AsObject().Remove("BodyFlags");return json.ToJsonString();}
        PcLaunchReference.CheckAlternateBody(rom);
        foreach(var seed in Enumerable.Range(0,256).Select(i=>(ushort)i).Concat(new ushort[]{256,257,65534,65535}))
        {
            var g=Fixture();g.State.AttackRandom=seed;var alternate=PcLaunchReference.Alternate(rom,seed);var stable=Stable(g,!alternate);
            Check(g.CanAttemptLaunch(1)&&g.CanUseLaunchAlternate(1)==alternate&&g.BattleItemTargets(1).SequenceEqual(new[]{0}),"Existing latch selects original outcome without pre-use target/availability leak");
            PcBattleItemResult? result=null;Step(g,x=>result=x.UseBattleItem(1,0));
            Check(result==new PcBattleItemResult(9,alternate?-1:0,0,0,0,0)&&Stable(g,!alternate)==stable&&g.State.AttackRandom==seed&&g.State.Inventory.Select(i=>(i.Id,(int)i.Attributes)).SequenceEqual(new[]{(0,200),(9,128),(20,128)}),$"One selected Launch consumed; branch reads no new RNG and alters no resources/time/round/events (latch {seed}, result {result}, stable {Stable(g,!alternate)==stable})");
            Check(((g.State.Party[0].ToRecord(data).SlotFlags&16)!=0)==!alternate,"Original normal group flag or alternate no gameplay effect");selectors++;
        }
        foreach(byte flags in new byte[]{0,64,128,192,196,200,224,228,208,255})
        {
            var g=Fixture();g.State.Party[0].BodyFlags=flags;var record=g.State.Party[0].ToRecord(data);var expected=PcLaunchReference.Grant(rom,record.SlotFlags,record.Control);
            var eligible=(record.SlotFlags&0xC0)==0xC0&&expected.Eligible;
            Check(g.BattleItemTargets(1).Contains(0)==eligible,"Present high-marker target and one group grant per physical body");
            if(!eligible)Refuse(g,()=>g.UseBattleItem(1,0));
            else
            {
                Step(g,x=>x.UseBattleItem(1,0));Check(g.State.Party[0].ToRecord(data).SlotFlags==expected.Flags&&PcAttackGroups.Marked(g.State.Party[0].ToRecord(data))&&((expected.Control&8)!=0),"Original flag store and group-marker consumer agree");Refuse(g,()=>g.UseBattleItem(1,0));
            }
            effects++;
        }
        foreach(var skill in new[]{0,1})
        {
            var g=Fixture(3);g.State.Hand[0]=new(8,8,skill==0?(byte)0:(byte)5);var ki=g.State.Party[0].Ki;var fee=g.SkillCost(0,0,skill);
            foreach(var enemy in g.State.Battle!.Enemies){enemy.Bp=skill==0?2000:10000;enemy.Defense=8;enemy.BattleDefense=30;}
            Check(!g.BattleOrderTargets(0,0,skill).Contains(PcSession.AllBattleTargets),"Nonfavorite card starts without group target");Step(g,x=>x.UseBattleItem(1,0));
            Check(g.BattleOrderTargets(0,0,skill).Contains(PcSession.AllBattleTargets),"Real Launch stock unlocks all-enemy selection");
            File.WriteAllText(PcCapturePaths.State(content,output,$"launch-{skill}-pending"),g.Save());
            for(var round=0;round<2;round++)
            {
                g.State.Hand[0]=new(8,8,skill==0?(byte)0:(byte)5);Step(g,x=>x.CommitRound([new(0,0,skill,PcSession.AllBattleTargets)]));rounds++;
                var events=g.State.Battle!.Events;Check(events.Count(e=>!e.EnemyActor&&e.Kind==PcBattleEventKind.GroupAttack)==1,"One group cast in each round");
                Check(events.Where(e=>!e.EnemyActor&&e.Kind==PcBattleEventKind.Damage).Select(e=>g.State.Battle.Enemies[e.Target].FormationSlot).SequenceEqual(new[]{0,2,4}),"Launch hits every ready enemy once in physical order");
                Check(g.State.Party[0].Ki==ki-fee*(round+1)&&g.State.Party[0].ToRecord(data).SlotFlags>=208&&events.All(e=>e.Kind is not(PcBattleEventKind.FollowUp or PcBattleEventKind.Counterattack)),"Group flag persists between rounds and Ki is paid once per cast without continuation/counter");Drain(g);
            }
            File.WriteAllText(PcCapturePaths.State(content,output,$"launch-{skill}-repeated"),g.Save());
        }
        foreach(var form in new[]{false,true})
        {
            var g=Fixture();if(form){g.State.Party[0]=PcFighter.Create(data,9,1,20);g.State.Party[0].Id=16;g.State.Party[0].Bp=20000;g.State.Party[0].BattlePowerBackup=2000;g.State.Party[0].Ki=g.State.Party[0].MaxKi=200;}
            else{g.State.Inventory.Insert(0,new(5,136));Step(g,x=>x.UseBattleItem(0,0));}
            g.State.AttackRandom=1;Step(g,x=>x.UseBattleItem(1,0));g.State.Battle!.Enemies[0].Hp=1;
            Step(g,x=>x.CommitRound([new(0,0,0,0)]));rounds++;Check(g.State.Phase==PcPhase.Victory,"Launch cleanup fixture wins a real round");Drain(g);Step(g,x=>PcBattleDropChecks.FinishVictory(x));
            var p=g.State.Party[0];Check(g.State.Battle is null&&(p.ToRecord(data).SlotFlags&0x30)==0&&p.PowerCard is null&&p.Bp==2000&&(!form||p.Id==9&&(p.ToRecord(data).SlotFlags&2)==0),"Victory clears group/BP-card flags and derived giant marker with existing power/form restoration");
            File.WriteAllText(PcCapturePaths.State(content,output,$"launch-cleanup-{form}"),g.Save());g.State.Hand[0]=new(8,8,0);Step(g,x=>x.BeginBattle(18));Check(g.BattleItemTargets(g.State.Inventory.FindIndex(i=>i.Id==9)).Contains(0)&&!g.BattleOrderTargets(0,0,0).Contains(PcSession.AllBattleTargets),"Next encounter has no leaked Launch group grant");
        }
        var knocked=Fixture();knocked.State.Party[0].Hp=1;knocked.State.Party[0].Bp=1;
        var survivor=PcFighter.Create(data,10,3,20);survivor.Hp=survivor.MaxHp=60000;survivor.Ki=survivor.MaxKi=200;survivor.Bp=2000;survivor.Status=255;knocked.State.Party.Add(survivor);
        var attacker=PcFighter.Create(data,1,2,20);attacker.FormationSlot=0;attacker.Hp=attacker.MaxHp=60000;attacker.Ki=attacker.MaxKi=200;attacker.Bp=1000;attacker.Attack=attacker.Defense=8;attacker.Style=1;
        knocked.State.Battle!.Enemies=[attacker];knocked.State.EnemyCardIdentities[0]=1;knocked.State.Hand[0]=knocked.State.Hand[1]=new(1,1,0);
        Step(knocked,x=>x.UseBattleItem(1,0));Step(knocked,x=>x.CommitRound([new(0,0,0,0),new(1,1,0,0)]));rounds++;
        Check(knocked.State.Party[0].Hp==0&&knocked.State.Party[1].Hp>0&&(knocked.State.Party[0].ToRecord(data).SlotFlags&16)!=0,"Real enemy group KO retains Launch on its dead physical body until exit");Drain(knocked);
        knocked.State.Party[1].Status=0;knocked.State.Party[1].Bp=1000000;knocked.State.Party[1].BattlePowerBackup=1000000;
        knocked.State.Battle.Enemies[0].Hp=1;knocked.State.Battle.Enemies[0].Bp=1;knocked.State.Battle.Enemies[0].Status=255;knocked.State.Hand[0]=new(8,8,0);
        Step(knocked,x=>x.CommitRound([new(1,0,0,0)]));rounds++;Check(knocked.State.Phase==PcPhase.Victory,"Surviving ally completes actual victory after KO");Drain(knocked);Step(knocked,x=>PcBattleDropChecks.FinishVictory(x));
        Check(knocked.State.Party[0].Hp==0&&(knocked.State.Party[0].ToRecord(data).SlotFlags&16)==0,"Battle exit clears Launch even for a KO slot without reviving it");
        File.WriteAllText(PcCapturePaths.State(content,output,"launch-ko-cleanup"),knocked.Save());
        // Reuse a retained native owner, not an Earth playthrough or ROM core.
        var local=PcCapturePaths.State(content,output,"ginyu-solo-first-planning");
        if(!File.Exists(local))
        {
            var previous=Environment.GetEnvironmentVariable("LOTSS_PC_RETAINED_CAPTURES")??JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"cards11945-full.json"))).GetProperty("CaptureDirectory").GetString()!;
            local=Path.Combine(previous,"ginyu-solo-first-planning.pcsave.json");
        }
        var switched=PcSession.Restore(content,File.ReadAllText(local));switched.State.TestAssisted=true;var hero=switched.State.Party[0];hero.Hp=hero.MaxHp=60000;hero.Bp=0x700000;hero.BattlePowerBackup=hero.Bp;hero.PowerCard=5;
        var foe=switched.State.Battle!.Enemies[0];foe.Hp=5;foe.Bp=1;foe.Attack=foe.Defense=1;foe.Style=0;switched.State.Hand[0]=new(8,8,0);switched.State.Inventory.Add(new(9,136));switched.State.AttackRandom=1;
        Step(switched,x=>x.UseBattleItem(x.State.Inventory.FindIndex(i=>i.Id==9),0));Step(switched,x=>x.CommitRound([new(0,0,0,0)]));rounds++;
        Check(switched.State.Story!.GinyuSolo!.BodyState==2&&(switched.State.Party[0].ToRecord(data).SlotFlags&16)==0&&(switched.State.Battle.Enemies[0].ToRecord(data).SlotFlags&16)!=0&&switched.State.Battle.Events.Any(e=>e.Kind==PcBattleEventKind.BodySwitch),"Actual Ginyu switch moves Launch with the physical body and removes it from the old owner");Drain(switched);
        File.WriteAllText(PcCapturePaths.State(content,output,"launch-ginyu-switched"),switched.Save());
        var full=Fixture();Step(full,x=>x.UseBattleItem(1,0));full.State.AttackRandom=0;Check(full.BattleItemTargets(1).Count==0&&full.CanAttemptLaunch(1),"No eligible ally does not reveal alternate availability in the item menu");var stableFull=Stable(full,false);Step(full,x=>x.UseBattleItem(1,-1));Check(Stable(full,false)==stableFull,"Alternate can consume without an ally and does not overwrite an existing group grant");
        var guard=Fixture();Refuse(guard,()=>guard.UseBattleItem(1,-1));Refuse(guard,()=>guard.UseBattleItem(1,99));Refuse(guard,()=>guard.UseBattleItem(-1,0));guard.State.AttackRandom=0;Refuse(guard,()=>guard.UseBattleItem(1,99));
        guard.State.Battle!.Events.Add(new(0,true,0,0,0,false,false));Refuse(guard,()=>guard.UseBattleItem(1,-1));
        var field=PcSession.New(content,skipOpening:true);field.State.Inventory=[new(9,136)];Refuse(field,()=>field.UseBattleItem(0,0));Refuse(field,()=>field.UseFieldUtility(0));
        return [$"Independent Launch card: {selectors} original latch/outcome cases, {effects} source flag/refusal cases, {rounds} native rounds including real body switch, {guards} atomic guards and {futures} exact saved futures; assisted components, not full campaign/presentation acceptance."];
    }
}
