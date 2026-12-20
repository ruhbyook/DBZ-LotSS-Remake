using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Random;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;

internal static class PcPlayerRunChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var probabilities=0;var rolls=0;var successes=0;var failures=0;var futures=0;var guards=0;var rounds=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> command)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Run canonical save");command(g);command(copy);Check(copy.Save()==g.Save(),"Run exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Refuse(PcSession g,Action command)
        {var saved=g.Save();try{command();}catch(Exception e)when(e is ArgumentException or InvalidDataException or InvalidOperationException){Check(g.Save()==saved,"Run refusal atomic");guards++;return;}throw new InvalidOperationException("Busy Run accepted");}
        void Drain(PcSession g){while(g.State.Battle is{} b&&b.EventCursor<b.Events.Count)Step(g,x=>x.AdvanceEvent());}
        PcSession Fixture()
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Party=[PcFighter.Create(data,1,2,20)];var p=g.State.Party[0];p.Hp=p.MaxHp;p.Ki=p.MaxKi;p.Bp=1000;
            g.BeginBattle(18);var foe=g.State.Battle!.Enemies[0];foe.Hp=foe.MaxHp=60000;foe.Bp=3000;foe.Ki=0;foe.Status=255;foe.Attack=foe.Defense=1;
            g.State.Inventory=[new(0,200),new(9,136),new(20,128)];g.State.Hand=[new(8,1,0),new(1,8,5),new(2,2,7),new(7,4,2),new(4,7,3)];return g;
        }
        string Stable(PcSession g)
        {var n=JsonNode.Parse(g.Save())!.AsObject();n.Remove("Hand");n.Remove("AttackRandom");n["Battle"]!.AsObject().Remove("RunFailureLatched");return n.ToJsonString();}
        PcPlayerRunReference.Check(rom);
        foreach(var player in new long[]{0,1,24,25,39,40,49,50,76,77,100,9999999,0xFFFFFF})foreach(var enemy in new long[]{0,1,24,25,40,50,77,100,0xFFFFFF})foreach(var shape in new[]{0,1,2})
        {
            BattleRecord[] players=[new(){SlotFlags=192,BaseBattlePower=player},new(){SlotFlags=shape==0?(byte)128:(byte)192,BaseBattlePower=player}];
            BattleRecord[] enemies=[new(){SlotFlags=64,BaseBattlePower=enemy},new(){SlotFlags=shape==2?(byte)0:(byte)64,BaseBattlePower=enemy}];
            Check(PcPlayerRunRules.Threshold(players,enemies)==PcPlayerRunReference.Threshold(rom,players,enemies),"Original24-bit aggregate/division/ready-player/total-enemy counts and strict BP threshold boundaries");probabilities++;
        }
        Check(PcPlayerRunRules.Threshold([new(){SlotFlags=192,BaseBattlePower=65536}],[new(){SlotFlags=64,BaseBattlePower=1}])==25,"Original high-word-first carry makes65536vs1 choose25,not ordinary77");
        Check(PcPlayerRunRules.Threshold([],[])==PcPlayerRunReference.Threshold(rom,[],[]),"Original zero-divisor projection is deterministic");
        for(var seed=0;seed<65536;seed++)
        {var random=new OriginalRandomState((ushort)seed,23456);var expected=PcPlayerRunReference.Roll(rom,(ushort)seed);var roll=PcPlayerRunRules.Roll(random);Check(roll==expected.Roll&&random.Attack==expected.Seed&&random.Defense==23456,"Original inclusive0..100 rejection draw and untouched defense stream");rolls++;}
        foreach(var seed in Enumerable.Range(0,64).Select(i=>(ushort)(i*997)).Concat(new ushort[]{0,1,2,65535}))
        {
            var g=Fixture();g.State.AttackRandom=seed;var p=g.State.Party[0];var stats=JsonSerializer.Serialize(g.State.Party);var coords=(g.State.Map,g.State.X,g.State.Y,g.State.Facing,g.State.Flying,g.State.RoomDoor);var stock=g.State.Inventory.ToArray();var xp=p.Experience;var zeni=g.State.Zeni;var flags=JsonSerializer.Serialize(g.State.StoryFlags);
            var before=Stable(g);var hand=g.State.Hand.ToArray();var expected=PcPlayerRunReference.Roll(rom,seed);var success=expected.Roll<PcPlayerRunReference.Threshold(rom,g.State.Party.Select(p=>p.ToRecord(data)).ToArray(),g.State.Battle!.Enemies.Select(p=>p.ToRecord(data)).ToArray());bool actual=false;
            Step(g,x=>actual=x.TryRun());Check(actual==success&&g.State.AttackRandom==expected.Seed,"Native Run follows original single draw and strict outcome");
            if(success)
            {
                Check(g.State.Phase==PcPhase.Field&&g.State.Battle is null&&g.State.EncounterDelay==59&&coords==(g.State.Map,g.State.X,g.State.Y,g.State.Facing,g.State.Flying,g.State.RoomDoor)&&g.State.Hand.SequenceEqual(hand)&&g.State.Party[0].Experience==xp&&g.State.Zeni==zeni&&JsonSerializer.Serialize(g.State.StoryFlags)==flags,"Successful Run returns same field position with no XP,drop,story flag,HP/Ki/hand change");
                Check(g.State.Inventory.Select(i=>i.Id).SequenceEqual(stock.Select(i=>i.Id))&&g.State.Inventory.All(i=>i.Attributes==(data.Items.Single(d=>d.Id==i.Id).Attributes|((data.Items.Single(d=>d.Id==i.Id).Attributes&192)==128?1:0))),"Successful Run refreshes ordinary field availability without consuming stock");successes++;
            }
            else
            {
                Check(g.State.Phase==PcPhase.Battle&&g.State.Battle!.RunFailureLatched&&g.State.Battle.Round==1&&g.State.Battle.Events.Count==0&&Stable(g)==before&&JsonSerializer.Serialize(g.State.Party)==stats&&g.State.Hand.SequenceEqual(hand.Select(c=>c with{Attack=(byte)Math.Max(1,c.Attack-1),Defense=(byte)Math.Max(1,c.Defense-1)})),"Failed Run changes only attack RNG,all hand attack/defense at floor1 and the retained failure bit;no enemy round or resource loss");failures++;
            }
        }
        Check(successes>0&&failures>0,"Both actual Run outcomes exercised");
        var retry=Fixture();retry.State.AttackRandom=2;Step(retry,x=>x.TryRun());Check(retry.State.Battle!.RunFailureLatched,"First failed Run latches");File.WriteAllText(PcCapturePaths.State(content,output,"run-failed"),retry.Save());
        retry.State.AttackRandom=0;Step(retry,x=>x.TryRun());Check(retry.State.Phase==PcPhase.Battle&&retry.State.Battle!.RunFailureLatched,"Favorable reroll cannot erase source failure bit before combat");
        Step(retry,x=>x.CommitRound([new(0,0,0,0)]));rounds++;Check(!retry.State.Battle!.RunFailureLatched,"Actual round restoration clears failed Run bit");Drain(retry);File.WriteAllText(PcCapturePaths.State(content,output,"run-retry-ready"),retry.Save());retry.State.AttackRandom=0;Step(retry,x=>x.TryRun());Check(retry.State.Phase==PcPhase.Field,"Run succeeds after a real round releases the latch");File.WriteAllText(PcCapturePaths.State(content,output,"run-retry-outcome"),retry.Save());
        foreach(var healedKo in new[]{false,true})
        {
            var g=Fixture();var p=g.State.Party[0];p.Bp=2500;p.BattlePowerBackup=2000;p.PowerCard=5;p.BodyFlags=208;p.Status=177;p.ActionCursor=3;
            var ko=PcFighter.Create(data,0,0,20);ko.Hp=healedKo?5:0;ko.BodyFlags=128;ko.Bp=99999;ko.BattlePowerBackup=12345;ko.Status=180;g.State.Party.Add(ko);
            var hp=p.Hp;var ki=p.Ki;g.State.AttackRandom=0;Step(g,x=>x.TryRun());
            Check(g.State.Phase==PcPhase.Field&&g.State.Party.Count==1&&g.State.Party[0].Bp==2000&&g.State.Party[0].Hp==hp&&g.State.Party[0].Ki==ki&&g.State.Party[0].PowerCard is null&&g.State.Party[0].BattlePowerBackup is null&&g.State.Party[0].Status==0&&g.State.Party[0].ActionCursor==0&&(g.State.Party[0].ToRecord(data).SlotFlags&0x30)==0,"Run removes temporary BP/group/status/action state without healing or permanent resource loss");
            Check(g.State.StoredParty.Single(p=>p.Curve==0) is{Bp:99999,Unavailable:true,Status:0,BattlePowerBackup:null} stored&&stored.Hp==ko.Hp,"Source80..BF body is stored/compacted;even HP-restored KO cannot restore a living-only BP backup");File.WriteAllText(PcCapturePaths.State(content,output,$"run-ko-{healedKo}"),g.Save());
        }
        var support=Fixture();support.State.Inventory=[new(19,128)];Step(support,x=>x.UseBattleItem(0,-1));Drain(support);support.State.AttackRandom=0;Step(support,x=>x.TryRun());Check(support.State.Phase==PcPhase.Field&&support.State.Party.All(p=>p.Id!=74)&&support.State.Inventory.Count==0,"Confirmed Vegeta support is removed on Run without refund");File.WriteAllText(PcCapturePaths.State(content,output,"run-support-outcome"),support.Save());
        var retained=PcCapturePaths.State(content,output,"raditz-support-False-pending");if(!File.Exists(retained)){var previous=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"wish11987-full.json"))).GetProperty("CaptureDirectory").GetString()!;retained=Path.Combine(previous,"raditz-support-False-pending.pcsave.json");}
        var boss=PcSession.Restore(content,File.ReadAllText(retained));var bossRng=(boss.State.AttackRandom,boss.State.DefenseRandom);var bossRound=boss.State.Battle!.Round;Step(boss,x=>x.TryRun());Check(boss.State.Phase==PcPhase.Battle&&boss.State.Battle!.RunFailureLatched&&bossRng==(boss.State.AttackRandom,boss.State.DefenseRandom)&&boss.State.Battle.Round==bossRound,"Original scripted40 gate refuses actual retained Raditz Run without drawing RNG or advancing the story/battle");File.WriteAllText(PcCapturePaths.State(content,output,"run-boss-refused"),boss.Save());
        var previousField=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(Path.Combine(output,"wish11987-full.json"))).GetProperty("CaptureDirectory").GetString()!;
        var namek=PcSession.Restore(content,File.ReadAllText(Path.Combine(previousField,"first-frieza-0-piccolo-field.pcsave.json")));namek.State.TestAssisted=true;
        var namekOrigin=(namek.State.Map,namek.State.X,namek.State.Y,namek.State.Facing,namek.State.Flying);var namekProgress=JsonSerializer.Serialize(new{namek.State.FirstFriezaField,namek.State.NamekField,namek.State.ChaseField,namek.State.StoryFlags});
        Step(namek,x=>x.BeginBattle(74));var scans=0;while(namek.ScouterScanning){Check(++scans<2000,"Namek scanner releases Run");Step(namek,x=>{if(x.State.Battle!.ScouterScan!.Phase==PcScouterPhase.Broken)x.ConfirmBrokenScouter();else x.TickScouter();});}
        namek.State.AttackRandom=0;Step(namek,x=>x.TryRun());Check(namek.State.Phase==PcPhase.Field&&namekOrigin==(namek.State.Map,namek.State.X,namek.State.Y,namek.State.Facing,namek.State.Flying)&&namekProgress==JsonSerializer.Serialize(new{namek.State.FirstFriezaField,namek.State.NamekField,namek.State.ChaseField,namek.State.StoryFlags}),"Actual retained late-Namek field ancestry survives ordinary battle Run without story completion or relocation");
        File.WriteAllText(PcCapturePaths.State(content,output,"run-namek-outcome"),namek.Save());
        var busy=Fixture();Step(busy,x=>x.CommitRound([new(0,0,0,0)]));Refuse(busy,()=>busy.TryRun());var field=PcSession.New(content,skipOpening:true);Refuse(field,()=>field.TryRun());Refuse(field,()=>field.UseBattleItem(0,-1));
        return [$"Independent player Run: {probabilities} original BP/count threshold cases,{rolls} exact source RNG rolls,{successes} native successes/{failures} failures,{rounds} real round/retry,{guards} atomic busy guards and{futures} saved futures. Failed-card floors/latch,scripted Raditz refusal,BP/group/KO/support cleanup and no-reward field return with retained late-Namek ancestry pass. Escape22 field relocation,broader scripted/initiative contexts,full animation/audio/global timing and earned campaign acceptance remain open."];
    }
}
