using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeDataCompiler;
internal static class PcSwappedPartyAiChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var checks=0;var vectors=0;var turns=0;var futures=0;
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);checks++;}
        var oldReport=JsonNode.Parse(File.ReadAllText(Path.Combine(output,"held12867-full.json")))!;
        var root=oldReport["CaptureDirectory"]!.GetValue<string>();var data=content.Data;
        PcSession Fixture(string name)=>PcSession.Restore(content,File.ReadAllText(Path.Combine(root,name+".pcsave.json")));
        var basis=Fixture("ginyu-party-first-planning").State.Party[0].ToRecord(data);
        Check(data.Combat.BodyRescans.Length==26,"Qualified party-body AI uses resolved coefficients for all26 source aliases");
        var ids=new[]{0,1,9,10,11,12,13,14,15,16,17,43,46,49,57,58,66,67,71,72,73,74,77,79,80,98};
        void Compare(int id,byte attack,byte mode,int ki,byte cursor,int formation,int hp,int maxHp,int maxKi,byte flags,int enemies,byte rescan=0,byte latch=1)
        {
            var players=Enumerable.Range(0,2).Select(_=>BattleRecordSnapshot.FromRecord(basis).ToRecord()).ToArray();
            foreach(var p in players){p.CurrentHp=hp;p.MaxHp=maxHp;p.MaxKi=maxKi;}
            var actor=BattleRecordSnapshot.FromRecord(basis).ToRecord();actor.CardId=(byte)id;actor.CardAttack=attack;actor.Mode=mode;actor.CurrentKi=ki;actor.ActionCursor=cursor;actor.Control=0;
            var body=new PcPartyBodyState{AdaptiveFlags=flags,RescanKey=rescan};
            var expected=PcReferenceCombat.EnemyAction(rom,id,attack,mode,actor.CurrentHp,ki,cursor,latch,maxHp:actor.MaxHp,players:players,adaptiveFlags:flags,formation:formation,enemyCount:enemies,rescanKey:rescan);
            var found=PcGinyuPartyAi.Resolve(data,actor,players,latch,formation,body,enemies);
            Check((found.ActionId,found.Metadata,found.Scale,actor.ActionCursor,actor.Control,body.AdaptiveFlags,body.RescanKey)==(expected.Action,expected.Metadata,expected.Scale,expected.Cursor,expected.Control,expected.ResolverFlags,expected.RescanKey),
                $"Exact swapped body source AI:{id}/{attack}/{mode}/{ki}/{cursor}/slot{formation}/HP{hp}/{maxHp}/KiMax{maxKi}/flags{flags}/count{enemies};actual{JsonSerializer.Serialize(new{found.ActionId,found.Metadata,found.Scale,actor.ActionCursor,actor.Control,body.AdaptiveFlags,body.RescanKey})};source{JsonSerializer.Serialize(expected)}");vectors++;
        }
        foreach(var id in ids)foreach(var attack in new byte[]{1,5,8})foreach(var mode in new byte[]{0,5})foreach(var ki in new[]{0,5,100})foreach(var cursor in new byte[]{0,2,5})foreach(var formation in new[]{1,2})
            Compare(id,attack,mode,ki,cursor,formation,10,100,240,0,2);
        foreach(var id in new[]{10,11,13,71,73,74,80})foreach(var attack in new byte[]{3,6})foreach(var hp in new[]{9,10,11,255,256})foreach(var formation in new[]{0,1,2})foreach(var count in new[]{2,4})
        foreach(var ki in new[]{0,Math.Max(0,data.Actions.Single(a=>a.Id==(id==10?18:id is 11 or 71?20:id is 13 or 73?27:29)).KiCost-1),100}.Distinct())
            Compare(id,attack,5,ki,2,formation,hp,100,240,0,count);
        foreach(var flags in new byte[]{0,128,192,224,240})foreach(var ki in new[]{0,1,29,30,31,120,121})foreach(var formation in new[]{1,2})
            Compare(74,8,5,ki,0,formation,11,100,240,flags,2);
        foreach(var id in new[]{43,46,49,57,58,66,67,71,72,73,74,80,98})foreach(var key in new byte[]{0,255,0xB8})foreach(var attack in new byte[]{1,8})
            Compare(id,attack,5,100,2,1,10,100,240,0,2,key);
        foreach(var latch in new byte[]{0,1})foreach(var attack in new byte[]{3,5,8})foreach(var ki in new[]{0,5,6,10,100})
            Compare(14,attack,5,ki,2,1,10,100,240,0,2,0,latch);
        var saves=PcCapturePaths.Root(content,output);
        foreach(var curve in new[]{2,3,4,5,6})
        {
            // Isolated source-valid roster variants, not earned campaign saves.
            var start=Fixture("ginyu-party-burter-plain-request");var save=JsonSerializer.Deserialize<PcSave>(start.Save())!;var id=data.Guru.PoweredIdentities[curve];if(id==0)id=new OriginalEffectData(rom).ReadByte(0x008AE5+curve);
            var fighter=PcFighter.Create(data,id,curve,20);fighter.Hp=fighter.MaxHp=60000;fighter.Bp=200000;fighter.BattlePowerBackup=200000;
            save.StoredParty.RemoveAll(p=>p.Curve==curve);save.StoredParty.Add(fighter);
            save.Story!.GinyuSolo!.Arrival.WaitingOrder=[1,curve];
            save.Party=[save.StoredParty.Single(p=>p.Curve==1),fighter];save.TestAssisted=true;
            var g=PcSession.Restore(content,JsonSerializer.Serialize(save));g.TickStory();g.State.Ticks=(g.State.Ticks&~7L)|4;g.State.Inventory.RemoveAll(i=>i.Id==24);
            foreach(var p in g.State.Party){p.Hp=p.MaxHp=60000;p.Bp=50000;p.BattlePowerBackup=p.Bp;}
            g.State.Party[1].Bp=200000;g.State.Party[1].BattlePowerBackup=200000;g.State.Hand[0]=new(1,1,0);g.State.Hand[1]=new(1,1,0);
            var b=g.State.Battle!;b.Enemies[0].Hp=198;b.Enemies[0].Bp=150000;b.Enemies[0].Style=5;b.Enemies[0].Attack=b.Enemies[0].Defense=8;b.Enemies[1].Style=0;b.Enemies[1].Attack=b.Enemies[1].Defense=1;b.Enemies[1].Bp=150000;b.Enemies[1].Status=0x81;
            var found=false;
            for(var seed=0;seed<1024;seed++)
            {
                g.State.AttackRandom=(ushort)seed;var preview=PcSession.Restore(content,g.Save());preview.CommitRound([new(0,0,0,1),new(1,1,0,1)]);
                if(preview.State.Story!.GinyuParty!.Body is{State:2,Player:1,Enemy:0}&&preview.State.Party[1].Hp==10){found=true;break;}
            }
            Check(found,"Source seed isolates a living swapped party body");g.CommitRound([new(0,0,0,1),new(1,1,0,1)]);turns++;
            Check(g.State.Battle!.Enemies[0].Id==id&&g.State.Party[1].Id==49,"Actual Body Switch carries the selected party identity into Ginyu's slot");
            while(g.State.Battle.EventCursor<g.State.Battle.Events.Count)g.AdvanceEvent();
            foreach(var p in g.State.Party){p.Hp=p.MaxHp=60000;}
            g.State.Hand[0]=new(1,1,0);g.State.Hand[1]=new(1,1,0);b=g.State.Battle!;b.Enemies[0].Hp=b.Enemies[0].MaxHp=60000;b.Enemies[0].Ki=100;b.Enemies[0].Style=5;b.Enemies[0].Attack=b.Enemies[0].Defense=8;b.Enemies[1].Status=0x81;
            g.State.Battle!.Enemies[0].ActionCursor=0;
            var beforeActor=g.State.Battle!.Enemies[0].ToRecord(data);
            var sourceCursor=PcReferenceCombat.EnemyAction(rom,id,beforeActor.CardAttack,beforeActor.Mode,beforeActor.CurrentHp,beforeActor.CurrentKi,beforeActor.ActionCursor,1,maxHp:beforeActor.MaxHp,players:g.State.Party.Select(p=>p.ToRecord(data)).ToArray(),adaptiveFlags:g.State.Story!.GinyuParty!.Body.AdaptiveFlags,formation:1,enemyCount:g.State.Battle.Enemies.Count(e=>e.Hp>0&&e.BattlePresent)).Cursor;
            if(id==1)
            {
                // Status skip makes the action terminal, preventing a valid
                // same-round card refresh from obscuring initial AI selection.
                var once=PcSession.Restore(content,g.Save());once.State.Battle!.Enemies[0].Status=0x81;
                once.CommitRound([new(0,0,0,1),new(1,1,0,1)]);turns++;
                Check(once.State.Battle!.Events.Any(e=>e.EnemyActor&&e.Actor==0&&e.Kind==PcBattleEventKind.StatusSkipped)&&once.State.Battle.Enemies[0].ActionCursor==sourceCursor,
                    "Piccolo's source cursor advances once at planning,with no duplicate legacy skill selection");
            }
            var before=g.Save();var copy=PcSession.Restore(content,before);g.CommitRound([new(0,0,0,1),new(1,1,0,1)]);copy.CommitRound([new(0,0,0,1),new(1,1,0,1)]);turns++;
            Check(g.Save()==copy.Save()&&g.State.Battle!.Events.Count>0,"Next round with stolen body resolves and restores exact cursor/actions/resources");futures++;
            while(g.State.Battle!.EventCursor<g.State.Battle.Events.Count){g.AdvanceEvent();copy.AdvanceEvent();Check(g.Save()==copy.Save(),"Stolen-body remaining event future matches after restore");futures++;}
            File.WriteAllText(Path.Combine(saves,$"ginyu-swapped-ai-{id}.pcsave.json"),g.Save());
            Console.WriteLine($"Checked source AI and actual following round for stolen identity{id}.");
        }
        return [$"Swapped party-body AI:{checks} checks/{vectors} source cursor/action/metadata/control/alias vectors/{turns} actual isolated switch/following rounds/{futures} saved futures. No ROM/CPU at runtime,window,audio device,player writes,human Ki or earned campaign credit. Captures:{saves}"];
    }
}
