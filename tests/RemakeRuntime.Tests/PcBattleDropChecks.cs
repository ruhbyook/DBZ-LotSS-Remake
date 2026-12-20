using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
internal static class PcBattleDropChecks
{
    internal static void FinishVictory(PcSession game)
    {game.CompleteVictory();while(game.State.Battle?.RewardReceipt is not null)game.AdvanceEvent();}
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var source=new OriginalEffectData(rom);var selections=0;var components=0;var futures=0;var guards=0;var receipts=0;var fullBags=0;
        void Check(bool x,string why){if(!x)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action)
        {var save=g.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Drop canonical save");action(g);action(copy);Check(g.Save()==copy.Save(),"Drop exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> edit)
        {var save=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(save);try{PcSession.Restore(content,JsonSerializer.Serialize(save));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed receipt accepted");}
        foreach(var encounter in data.Encounters)foreach(var roll in Enumerable.Range(0,16))
        {
            var reward=encounter.Slots.Where(s=>s.HasValue).Sum(s=>data.Actor(s!.Value).Experience);var expected=new List<int>();var value=roll;var at=0x1D934E+encounter.Id*4;
            if(reward>0)
            {
                for(var i=0;i<4;i+=2){var threshold=source.ReadByte(at+i);if(threshold>value){expected.Add(source.ReadByte(at+i+1));value=15;}else value-=threshold;}
                if(encounter.Id==54&&expected.Count==0)expected.Add(2);else if(encounter.Id==104)expected.Add(11);
                Check(expected.SequenceEqual(PcReferenceRewards.SelectDrops(rom,encounter.Id,roll)),"Corrected original reward owner matches IDA strict branch and special slots");
            }
            Check(data.BattleDropChoices[encounter.Id][roll].SequenceEqual(expected),"All resolved source encounter/roll item choices,including empty zero-XP rows");selections++;
        }
        foreach(var group in new[]{83,85,86})Check(data.BattleDropChoices[group].All(items=>items.Length==0),"Empty Frieza source row cannot grant Senzu on equality");
        var retained=File.ReadAllText(PcCapturePaths.State(content,output,"guards-0-outcome"));
        foreach(var group in data.Map(24).Regions.SelectMany(r=>r.Groups).Distinct().Concat(new[]{54,104}))foreach(var roll in Enumerable.Range(0,16))foreach(var bag in new[]{0,23,24})
        {
            var g=PcSession.Restore(content,retained);g.State.Inventory=Enumerable.Range(0,bag).Select(_=>new PcInventoryItem(28,0)).ToList();g.BeginBattle(group);
            // Declared defeated-opponent/latch/bag component; actual earned
            // round coverage comes from the separate native battle below.
            foreach(var e in g.State.Battle!.Enemies)e.Hp=0;g.State.Phase=PcPhase.Victory;g.State.AttackRandom=(ushort)roll;
            var xp=g.State.Party.Select(p=>p.Experience).ToArray();var random=(g.State.AttackRandom,g.State.DefenseRandom);var reward=g.State.Battle.Enemies.Sum(e=>data.Actor(e.Id).Experience);var expected=data.BattleDropChoices[group][roll].Take(24-bag).ToArray();
            Step(g,x=>x.CompleteVictory());var received=0;
            while(g.State.Battle?.RewardReceipt is{} owner)
            {
                Check(g.State.Party.Select(p=>p.Experience).SequenceEqual(xp),"Drop receipt precedes XP/level healing");Check(g.State.Inventory.Count==bag+received+1&&g.State.Inventory[^1]==new PcInventoryItem(expected[received],0),"Only the current original card is inserted,without stacking/replacement");
                if(components==0||group==104&&roll==0&&bag==0)
                {
                    Reject(g,s=>s.Battle!.RewardReceipt!.Cursor=0);Reject(g,s=>s.Battle!.RewardReceipt!.Experience++);Reject(g,s=>s.Battle!.RewardReceipt!.Roll=16);Reject(g,s=>s.Battle!.RewardReceipt!.Drops=null!);Reject(g,s=>s.Battle!.RewardReceipt!.Drops[0]=29);Reject(g,s=>s.Inventory.RemoveAt(s.Inventory.Count-1));Reject(g,s=>s.Battle!.Events[^1]=s.Battle.Events[^1] with{Damage=29});Reject(g,s=>s.Battle!.RewardReceipt=null);Reject(g,s=>s.Phase=PcPhase.Battle);Reject(g,s=>s.Battle!.Encounter=112);Reject(g,s=>s.Battle!.Enemies[0].FormationSlot=5);
                }
                var saved=g.Save();try{g.CompleteVictory();throw new InvalidOperationException("Repeated collection accepted");}catch(InvalidOperationException ex)when(ex.Message!="Repeated collection accepted"){}Check(g.Save()==saved,"Duplicate collection is atomic");
                if(group==104&&roll==0&&bag==0)File.WriteAllText(PcCapturePaths.State(content,output,$"drop-three-receipt-{received}"),g.Save());
                Step(g,x=>x.AdvanceEvent());received++;receipts++;
            }
            Check(received==expected.Length&&g.State.Phase==PcPhase.Field&&g.State.Battle is null,"Receipt sequence returns to native map24 exactly once");
            Check(g.State.Inventory.Count==bag+expected.Length&&g.State.Inventory.Skip(bag).Select(i=>i.Id).SequenceEqual(expected),"Full/one-slot bag admits only available source drops");
            Check((g.State.AttackRandom,g.State.DefenseRandom)==random,"Drop selection reads existing latch without RNG advancement");
            for(var i=0;i<g.State.Party.Count;i++)Check(g.State.Party[i].Experience==xp[i]+(g.State.Party[i].Hp>0&&!g.State.Party[i].Unavailable&&g.State.Party[i].Curve.HasValue&&g.State.Party[i].Id!=74?reward:0),"Original reward awarded once after last receipt");
            if(bag==24)fullBags++;components++;
        }
        var zero=PcSession.Restore(content,retained);zero.BeginBattle(89);foreach(var enemy in zero.State.Battle!.Enemies)enemy.Hp=0;zero.State.Phase=PcPhase.Victory;
        var student=zero.State.Party.First(p=>p.Curve==1);student.Experience=data.Curves.Single(c=>c.Id==1).Levels.Last().Experience;
        var noScan=JsonSerializer.Serialize(zero.State.Party.Select(p=>new{p.Level,p.Experience,p.Hp,p.Ki}));var noDrops=JsonSerializer.Serialize(zero.State.Inventory);Step(zero,g=>g.CompleteVictory());
        Check(zero.State.Phase==PcPhase.Field&&JsonSerializer.Serialize(zero.State.Party.Select(p=>new{p.Level,p.Experience,p.Hp,p.Ki}))==noScan&&JsonSerializer.Serialize(zero.State.Inventory)==noDrops,"Zero-XP ordinary victory skips drop andlevel scans even with declared over-threshold XP");
        var actual=PcSession.Restore(content,retained);actual.BeginBattle(74);foreach(var enemy in actual.State.Battle!.Enemies){enemy.Hp=1;enemy.Bp=1;enemy.Ki=0;}actual.State.Hand=Enumerable.Repeat(new PcCard(8,8,0),5).ToList();
        Step(actual,g=>g.CommitRound(g.PlanningPlayers.Take(5).Select((p,i)=>new PcOrder(p,i,0,0)).ToArray()));while(actual.State.Battle!.EventCursor<actual.State.Battle.Events.Count)Step(actual,g=>g.AdvanceEvent());Check(actual.State.Phase==PcPhase.Victory,"Actual small-foe native victory for drop integration");actual.State.AttackRandom=0;Step(actual,g=>g.CompleteVictory());while(actual.State.Battle?.RewardReceipt is not null)Step(actual,g=>g.AdvanceEvent());Check(actual.State.Phase==PcPhase.Field,"Actual native battle/drop/XP/field continuation");File.WriteAllText(PcCapturePaths.State(content,output,"drop-actual-victory"),actual.Save());
        return [$"Independent battle drops: {selections} original encounter/roll choices,{components} declared native victory/bag components,{receipts} pre-XP item receipts,{fullBags} full-bag skips,{guards} malformed receipt guards and{futures} exact saved futures;one actual small-foe native round/victory. Strict equality rejects empty Frieza drops;no CPU,player files or earned whole-campaign claim."];
    }
}
