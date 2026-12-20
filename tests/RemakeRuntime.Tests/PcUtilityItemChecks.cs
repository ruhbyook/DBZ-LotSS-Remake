using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeRuntime;
internal static class PcUtilityItemChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var hands=0;var lifetime=0;var increments=0;var scans=0;var futures=0;var guards=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> command)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Utility canonical save");command(g);command(copy);Check(g.Save()==copy.Save(),"Utility exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Refuse(PcSession g,Action action)
        {var saved=g.Save();try{action();}catch(Exception e)when(e is ArgumentException or InvalidDataException or InvalidOperationException){Check(g.Save()==saved,"Utility rejection atomic");guards++;return;}throw new InvalidOperationException("Invalid utility accepted");}
        string Stable(PcSession g)
        {var s=JsonNode.Parse(g.Save())!;foreach(var name in new[]{"Hand","Inventory","AttackRandom","DefenseRandom"})s[name]=null;return s.ToJsonString();}
        foreach(var battle in new[]{false,true})foreach(var seed in Enumerable.Range(0,64).Select(i=>(ushort)(i*997)).Concat(new ushort[]{0,1,65535}))
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;if(battle)g.BeginBattle(18);
            g.State.Inventory=[new(0,200),new(13,208),new(20,128)];g.State.AttackRandom=seed;g.State.DefenseRandom=(ushort)(65535-seed);
            var expected=PcUtilityReference.Hand(rom,g.State.AttackRandom,g.State.DefenseRandom);var stable=Stable(g);
            Step(g,x=>{if(battle)x.UseBattleItem(1,-1);else x.UseFieldUtility(1);});
            Check(g.State.Hand.SelectMany(c=>new int[]{c.Attack,c.Defense,c.Style}).SequenceEqual(expected.Cards)&&g.State.AttackRandom==expected.Attack&&g.State.DefenseRandom==expected.Defense,"Original five-card draw physical order,style7 retry and both RNG streams");
            Check(Stable(g)==stable&&g.State.Inventory.Select(i=>i.Id).SequenceEqual(new[]{0,20}),"Oolong consumes once and leaves characters,round,events,ticks,money,flags andother stock untouched");hands++;
        }
        foreach(var item in new[]{16,17})foreach(var counter in Enumerable.Range(0,256))
        {Check(PcScouterRules.Advance(item,(byte)counter)==PcUtilityReference.Advance(item,(byte)counter),"Original encounter lifetime byte/wrap/expiry");lifetime++;}
        var powers=new[]{0L,1,5,10,22,44,1023,1024,5119,5120,9983,9984,15000,17000,21999,22000,22001,49919,49920,65535,65536,131071,131072,299999,300000,300001,524287,524288,983039,983040,4980735,4980736,0xFFFFFF};
        foreach(var power in powers){Check(PcScouterRules.Increment(power)==PcUtilityReference.Increment(rom,power),"Original high/middle-byte increment threshold and source table");increments++;}
        foreach(var item in new[]{16,17})Check(PcScouterRules.Limit(item)==PcUtilityReference.Limit(rom,item),"Original strict scanner limits");
        PcSession Scanner(int item,long power)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Inventory=[new(item,64),new(13,208)];
            var tick=g.State.Ticks;var a=g.State.AttackRandom;var d=g.State.DefenseRandom;Step(g,x=>x.UseFieldUtility(0));
            Check(g.State.Scouter is{Counter:129}&&g.State.Scouter.Item==item&&g.State.Inventory.Single().Id==13&&g.State.Ticks==tick&&g.State.AttackRandom==a&&g.State.DefenseRandom==d,"Field activation consumes one and completes original80->81 without combat/RNG changes");
            g.BeginBattle(18);Check(g.State.Scouter!.Counter==130&&g.ScouterScanning,"Ordinary encounter advances lifetime and creates scanner");
            g.State.Battle!.Enemies[0].Bp=power;return g;
        }
        foreach(var item in new[]{16,17})foreach(var power in powers)
        {
            var g=Scanner(item,power);var battle=g.State.Battle!;var party=JsonSerializer.Serialize(g.State.Party);var enemies=JsonSerializer.Serialize(battle.Enemies);var a=g.State.AttackRandom;var d=g.State.DefenseRandom;var stock=JsonSerializer.Serialize(g.State.Inventory);var round=battle.Round;
            Refuse(g,()=>g.CommitRound([new(0,0,0,0)]));Refuse(g,()=>g.UseBattleItem(0,-1));
            Check(!g.CanOpenBattleItems&&!g.CanOpenCharacterTools&&g.BattleOrderTargets(0,0,0).Count==0,"Scan blocks planning,items and character edits");
            for(var i=0;i<48;i++){if(i%17==0)Step(g,x=>x.TickScouter());else g.TickScouter();}
            Check(g.State.Battle!.ScouterScan is{Phase:PcScouterPhase.Counting,Reading:0}&&g.State.Battle.ScouterScan.Targets.Single().Power==power,"Opening snapshots final materialized occupied enemy");
            if(item==17&&power==17000)File.WriteAllText(PcCapturePaths.State(content,output,"scouter-counting"),g.Save());
            long reading=0;var count=0;var limit=PcUtilityReference.Limit(rom,item);
            while(g.State.Battle.ScouterScan!.Phase==PcScouterPhase.Counting)
            {
                Check(++count<5000,"Bounded source scanner");var next=reading+PcUtilityReference.Increment(rom,power);reading=Math.Min(power,next);var overload=reading>limit;if(overload)reading=limit-1;
                if(count%17==0)Step(g,x=>x.TickScouter());else g.TickScouter();
                var scan=g.State.Battle.ScouterScan!;Check(scan.Reading==reading&&scan.Phase==(overload?PcScouterPhase.Overload:next>power?PcScouterPhase.Reading:PcScouterPhase.Counting),"Every native count follows source strict greater-than completion and overload");
            }
            if(item==17&&power==17000)File.WriteAllText(PcCapturePaths.State(content,output,"scouter-reading"),g.Save());
            if(item==17&&power==300001)File.WriteAllText(PcCapturePaths.State(content,output,"scouter-overload"),g.Save());
            var broken=power>limit;
            if(broken)
            {
                Check(g.State.Battle.ScouterScan is{Phase:PcScouterPhase.Overload,Remaining:96},"Overload enters original96 timer");
                for(var i=0;i<96;i++){if(i%31==0)Step(g,x=>x.TickScouter());else g.TickScouter();}
                Check(g.State.Battle.ScouterScan is{Phase:PcScouterPhase.Broken}&&g.ScouterActive,"Broken message precedes explicit completion");
                if(item==17&&power==300001)File.WriteAllText(PcCapturePaths.State(content,output,"scouter-broken"),g.Save());
                Step(g,x=>x.ConfirmBrokenScouter());Check(g.State.Scouter is null&&!g.ScouterScanning,"Break clears both effect identity and active byte");
            }
            else
            {
                Check(g.State.Battle.ScouterScan is{Phase:PcScouterPhase.Reading,Remaining:48},"Completed reading holds original48 timer");
                for(var i=0;i<48;i++){if(i%17==0)Step(g,x=>x.TickScouter());else g.TickScouter();}
                Check(!g.ScouterScanning&&g.State.Scouter is{Counter:130}&&g.CanOpenBattleItems,"Normal scan returns to planning and retains effect");
            }
            Check(party==JsonSerializer.Serialize(g.State.Party)&&enemies==JsonSerializer.Serialize(g.State.Battle.Enemies)&&stock==JsonSerializer.Serialize(g.State.Inventory)&&g.State.Battle.Round==round&&g.State.Battle.Events.Count==0&&g.State.AttackRandom==a&&g.State.DefenseRandom==d,"Scan changes no character/enemy stats,stock,round,events or RNG");scans++;
            if(power is 22000 or 22001 or 300000 or 300001)File.WriteAllText(PcCapturePaths.State(content,output,$"scouter-{item}-{power}-result"),g.Save());
        }
        var sparse=Scanner(17,15000);var original=sparse.State.Battle!.Enemies.Single();var clone=JsonSerializer.Deserialize<PcFighter>(JsonSerializer.Serialize(original))!;
        original.FormationSlot=3;original.Bp=17000;clone.FormationSlot=1;clone.Bp=15000;sparse.State.Battle.Enemies=[original,clone];sparse.State.EnemyCardIdentities[1]=clone.Id;sparse.State.EnemyCardIdentities[3]=original.Id;
        var seen=new List<long>();var ticks=0;
        while(sparse.ScouterScanning)
        {var scan=sparse.State.Battle.ScouterScan!;if(scan.Phase==PcScouterPhase.Reading&&scan.Remaining==48)seen.Add(scan.Reading);Check(++ticks<2000,"Sparse scanner bounded");if(ticks%29==0)Step(sparse,x=>x.TickScouter());else sparse.TickScouter();}
        Check(seen.SequenceEqual(new long[]{15000,17000}),"Sparse slots scan in physical order;stale empty slot0 is never read");scans++;File.WriteAllText(PcCapturePaths.State(content,output,"scouter-sparse-result"),sparse.Save());
        foreach(var item in new[]{16,17})
        {
            var g=PcSession.New(content,skipOpening:true);g.State.Scouter=new(){Item=item,Counter=(byte)(item==16?131:134)};g.BeginBattle(18);
            Check(g.State.Scouter is{Counter:0}&&g.State.Scouter.Item==item&&!g.ScouterScanning,"Natural expiry retains item identity and skips scan");Step(g,x=>x.CommitRound([new(0,0,0,0)]));
        }
        var scripted=PcSession.New(content,skipOpening:true);scripted.State.Scouter=new(){Item=17,Counter=129};var npc=scripted.VisibleNpcs.Single(n=>n.TriggerScript==1);scripted.State.X=npc.X;scripted.State.Y=npc.Y+npc.HalfHeight+7;scripted.Move(0,-1);
        Check(scripted.State.Battle is{Encounter:5}&&scripted.State.Scouter.Counter==129&&scripted.ScouterScanning,"Scripted encounter scans without spending a random-encounter lifetime event");
        var guard=Scanner(17,17000);Refuse(guard,()=>guard.ConfirmBrokenScouter());Refuse(guard,()=>guard.UseFieldUtility(0));
        foreach(var mutate in new Action<PcSession>[] {g=>g.State.Scouter!.Item=99,g=>g.State.Scouter!.Counter=128,g=>g.State.Scouter!.Counter=135,g=>g.State.Scouter!.Counter=137,g=>g.State.Phase=PcPhase.Victory,g=>g.State.Scouter=null,g=>g.State.Battle!.ScouterScan!.Phase=(PcScouterPhase)99,g=>g.State.Battle!.ScouterScan!.Remaining=0,g=>g.State.Battle!.ScouterScan!.Cursor=1,g=>g.State.Battle!.ScouterScan!.Reading=1})
        {var invalid=PcSession.Restore(content,guard.Save());mutate(invalid);Refuse(invalid,()=>PcSession.Restore(content,invalid.Save()));}
        var field=PcSession.New(content,skipOpening:true);field.State.Inventory=[new(13,208),new(16,64)];Refuse(field,()=>field.UseBattleItem(0,-1));Refuse(field,()=>field.UseFieldUtility(99));field.BeginBattle(18);Refuse(field,()=>field.UseBattleItem(1,-1));
        var hostChecks=0;
        foreach(var name in new[]{"scouter-counting","scouter-reading","scouter-overload","scouter-broken"})
        {
            var input=PcCapturePaths.State(content,output,name);var saved=File.ReadAllBytes(input);var report=Path.Combine(PcCapturePaths.Root(content,output),name+"-host-check.json");
            DbzLotss.RemakePc.PcInstallVerification.Saved(content,input,report);var result=JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(report));
            Check(result.GetProperty("Passed").GetBoolean()&&result.GetProperty("ScouterTicks").GetInt32()>0&&saved.SequenceEqual(File.ReadAllBytes(input)),"Actual saved-install helper completes scanner read-only without ROM/runtime/window/audio");hostChecks++;
        }
        return [$"Independent Oolong/Scouters: {hands} original five-card/RNG comparisons, {lifetime} original lifetime bytes, {increments} source increment thresholds, {scans} complete native scans, {guards} invalid guards and {futures} exact saved futures and {hostChecks} read-only saved-host-helper continuations. Sparse slots,strict caps,overload,expiry,scripted lifetime and command locks pass. Assisted components;full source presentation/global timing/encounter variants and physical acceptance remain open."];
    }
}
