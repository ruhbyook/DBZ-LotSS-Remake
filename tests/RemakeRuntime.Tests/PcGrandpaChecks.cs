using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeRuntime;

internal static class PcGrandpaChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var comparisons=0;var rounds=0;var futures=0;var guards=0;
        void Check(bool value,string message){if(!value)throw new InvalidOperationException(message);}
        void Step(PcSession game,Action<PcSession> command)
        {
            var saved=game.Save();var other=PcSession.Restore(content,saved);Check(saved==other.Save(),"Grandpa canonical save");
            command(game);command(other);Check(game.Save()==other.Save(),"Grandpa exact saved future");_=PcSession.Restore(content,game.Save());futures++;
        }
        void Refuse(PcSession game,Action command)
        {
            var before=game.Save();try{command();}catch(Exception e)when(e is ArgumentException or InvalidDataException or InvalidOperationException)
            {Check(game.Save()==before,"Grandpa rejection must be atomic");guards++;return;}throw new InvalidOperationException("Invalid Grandpa command accepted");
        }
        PcSession Fixture()
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.BeginBattle(18);
            foreach(var p in g.State.Party){p.Hp=40000;p.MaxHp=60000;p.Ki=p.MaxKi=100;p.Bp=100;p.Status=255;}
            var e=g.State.Battle!.Enemies.Single();e.Hp=50000;e.MaxHp=60000;e.Bp=10;e.Ki=e.MaxKi=100;e.Style=0;e.Attack=1;e.Defense=8;e.ActionCursor=0;
            g.State.Inventory=[new(0,200),new(7,128),new(7,132),new(20,128)];g.State.Hand[0]=new(1,8,0);return g;
        }
        string Stable(PcSession g,int target)
        {
            var json=JsonNode.Parse(g.Save())!;json["Inventory"]=null;json["Battle"]!["Enemies"]![target]!["Status"]=null;return json.ToJsonString();
        }
        foreach(var previous in Enumerable.Range(0,256))
        {
            var game=Fixture();game.State.Battle!.Enemies[0].Status=(byte)previous;var stable=Stable(game,0);
            Check(PcSession.SupportedBattleItem(7)&&game.BattleItemTargetsEnemies(1)&&game.BattleItemTargets(1).SequenceEqual(new[]{0}),"Grandpa offers the living enemy side");
            PcBattleItemResult? result=null;Step(game,x=>{result=x.UseBattleItem(1,0);});
            Check(game.State.Battle.Enemies[0].Status==PcGrandpaReference.Status(rom,(byte)previous),"Original Grandpa status byte including 7F/FF wrap");
            Check(result==new PcBattleItemResult(7,0,0,0,0,0)&&Stable(game,0)==stable&&game.State.Inventory.Select(i=>(i.Id,(int)i.Attributes)).SequenceEqual(new[]{(0,200),(7,132),(20,128)}),"Only selected stock/status change; no HP,Ki,BP,XP,RNG,ticks,round,events or party side effects");comparisons++;
        }
        foreach(var cards in new[]{1,2})
        {
            var game=Fixture();game.State.Battle!.Enemies[0].Status=0;var enemyKi=game.State.Battle.Enemies[0].Ki;
            for(var i=0;i<cards;i++)Step(game,x=>x.UseBattleItem(1,0));
            File.WriteAllText(PcCapturePaths.State(content,output,$"grandpa-{cards}-pending"),game.Save());
            var skipped=0;var acted=false;
            for(var round=0;round<4;round++)
            {
                Step(game,x=>x.CommitRound([new(0,0,0,0)]));rounds++;
                foreach(var e in game.State.Battle!.Events.Where(e=>e.EnemyActor))
                {
                    if(e.Kind==PcBattleEventKind.StatusSkipped)skipped++;
                    else if(e.Kind is PcBattleEventKind.Damage or PcBattleEventKind.GroupAttack)acted=true;
                }
                if(round==0)Check(game.State.Battle.Events.Any(e=>e.EnemyActor&&e.Kind==PcBattleEventKind.StatusSkipped)&&game.State.Battle.Enemies[0].Ki==enemyKi,"Stopped action has no attack or Ki debit");
                while(game.State.Battle.EventCursor<game.State.Battle.Events.Count)Step(game,x=>x.AdvanceEvent());
            }
            Check(skipped==cards&&acted&&game.State.Battle.Enemies[0].Status==0,"One or two confirmed Grandpa cards stop exactly one or two actions, then expire");
            File.WriteAllText(PcCapturePaths.State(content,output,$"grandpa-{cards}-resumed"),game.Save());
        }
        var sparse=Fixture();var enemy=sparse.State.Battle!.Enemies[0];var second=JsonSerializer.Deserialize<PcFighter>(JsonSerializer.Serialize(enemy))!;
        enemy.FormationSlot=4;second.FormationSlot=1;enemy.Status=5;second.Status=6;sparse.State.Battle.Enemies=[enemy,second];
        sparse.State.EnemyCardIdentities[4]=enemy.Id;sparse.State.EnemyCardIdentities[1]=second.Id;
        Check(sparse.BattleItemTargets(1).SequenceEqual(new[]{0,1}),"Sparse formation offers both actual enemies");
        Step(sparse,x=>x.UseBattleItem(1,1));Check(sparse.State.Battle.Enemies[0].Status==5&&sparse.State.Battle.Enemies[1].Status==0x87,"Item index selects the intended enemy despite sparse physical formation");
        File.WriteAllText(PcCapturePaths.State(content,output,"grandpa-sparse-pending"),sparse.Save());
        sparse.State.Battle.Enemies[0].Hp=0;Check(sparse.BattleItemTargets(1).SequenceEqual(new[]{1}),"Dead enemy excluded");Refuse(sparse,()=>sparse.UseBattleItem(1,0));
        sparse.State.Battle.Enemies[1].Unavailable=true;Check(sparse.BattleItemTargets(1).Count==0,"Unavailable enemy excluded");Refuse(sparse,()=>sparse.UseBattleItem(1,1));
        sparse.State.Battle.Enemies[1].Unavailable=false;sparse.State.Battle.Enemies[1].BodyFlags=128;Check(sparse.BattleItemTargets(1).Count==0,"Nonpresent enemy excluded");Refuse(sparse,()=>sparse.UseBattleItem(1,1));
        var guard=Fixture();Refuse(guard,()=>guard.UseBattleItem(1,-1));Refuse(guard,()=>guard.UseBattleItem(1,1));Refuse(guard,()=>guard.UseBattleItem(-1,0));Refuse(guard,()=>guard.UseBattleItem(99,0));
        guard.State.Battle!.Events.Add(new(0,true,0,0,0,false,false));Refuse(guard,()=>guard.UseBattleItem(1,0));
        var field=PcSession.New(content,skipOpening:true);field.State.Inventory=[new(7,128)];Check(field.BattleItemTargets(0).Count==0,"Grandpa remains battle-only");Refuse(field,()=>field.UseBattleItem(0,0));
        var recovery=Fixture();recovery.State.Party[0].Hp=5;var enemyStatus=recovery.State.Battle!.Enemies[0].Status;
        Check(!recovery.BattleItemTargetsEnemies(0)&&recovery.BattleItemTargets(0).Contains(0),"Recovery card still offers ally targets");Step(recovery,x=>x.UseBattleItem(0,0));
        Check(recovery.State.Party[0].Hp==recovery.State.Party[0].MaxHp&&recovery.State.Battle.Enemies[0].Status==enemyStatus,"Recovery still heals ally without applying enemy status");
        return [$"Independent Grandpa card: {comparisons} original-handler status comparisons, {rounds} native rounds, sparse enemy targeting, {guards} atomic guards and {futures} exact saved futures; assisted components, not campaign or presentation acceptance."];
    }
}
