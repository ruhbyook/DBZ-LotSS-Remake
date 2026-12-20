using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Random;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeRuntime;

internal static class PcPartySelectionStateChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var vectors=0;var expanded=0;var rounds=0;var futures=0;
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);}
        foreach(var id in new[]{1,14,49,57,58,66,67,71,72,74,80})foreach(ushort seed in Enumerable.Range(0,32).Select(i=>(ushort)i))foreach(byte sticky in new byte[]{0,57,185,255})
        {
            var actor=data.CreateActor(66,1,20);actor.CardId=(byte)id;actor.FavoriteCardStyle=(byte)data.Actor(id).Favorite;actor.CurrentKi=200;actor.MaxKi=1000;actor.ActionCursor=(byte)(seed%6);actor.Control=192;actor.SlotFlags=208;
            var expected=PcReferenceSpiritBomb.Refresh(rom,actor,[],seed,seed^0xA537,0,sticky,false);
            var rng=new OriginalRandomState(seed,(ushort)(seed^0xA537));var body=new PcPartyBodyState{RescanKey=sticky};
            var charge=(byte)0;var key=sticky;
            var action=id==58?PcSpiritBombRules.Refresh(data,actor,[],rng,ref charge,ref key,false):id==74?PcVegetaSupport.Refresh(data,actor,rng):PcPlayerCardRefresh.Refresh(data,actor,rng);
            if(id==58)body.RescanKey=key;else PcPartyBodyRules.RecordSelection(body,action);
            Check((action.ActionId,action.Metadata,action.Scale,actor.CardAttack,actor.CardDefense,actor.Mode,actor.ActionCursor,actor.Control,actor.SlotFlags,body.RescanKey,rng.Attack,rng.Defense)==
                (expected.Action,expected.Metadata,expected.Scale,expected.Attack,expected.Defense,expected.Mode,expected.Cursor,expected.Control,expected.Flags,expected.Rescan,expected.AttackRng,expected.DefenseRng),$"Player/helper refresh shared selector differs from source:{id}/{seed}/{sticky}");
            if(action.SelectorKey is >=0x38 and <=0x3E)expanded++;
            foreach(var enemyId in new[]{57,58})
            {
                var enemy=data.CreateActor(enemyId,0,20);enemy.Mode=5;enemy.CardAttack=8;enemy.CurrentKi=0;enemy.Control=0;
                var source=PcReferenceCombat.EnemyAction(rom,enemyId,8,5,enemy.CurrentHp,0,0,rng.AttackByte,maxHp:enemy.MaxHp,players:[actor],formation:1,enemyCount:2,rescanKey:expected.Rescan);
                var next=PcGinyuPartyAi.Resolve(data,enemy,[actor],rng.AttackByte,1,body,2);
                Check((next.ActionId,next.Metadata,next.Scale,body.RescanKey)==(source.Action,source.Metadata,source.Scale,source.RescanKey),"Following opposing-Goku rescan uses the shared player/helper selector");
            }
            vectors++;
        }
        Check(expanded>20,"Refresh source vectors must actually exercise expanded selector writes");
        var report=JsonNode.Parse(File.ReadAllText(Path.Combine(output,"held12867-full.json")))!;var oldRoot=report["CaptureDirectory"]!.GetValue<string>();
        var request=JsonSerializer.Deserialize<PcSave>(File.ReadAllText(Path.Combine(oldRoot,"ginyu-party-burter-plain-request.pcsave.json")))!;
        var krillin=PcFighter.Create(data,67,3,20);request.StoredParty.RemoveAll(p=>p.Curve==3);request.StoredParty.Add(krillin);request.Story!.GinyuSolo!.Arrival.WaitingOrder=[1,3];request.Party=[request.StoredParty.Single(p=>p.Curve==1),krillin];request.TestAssisted=true;
        var initial=PcSession.Restore(content,JsonSerializer.Serialize(request));initial.TickStory();
        foreach(var p in initial.State.Party){p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=200;p.Bp=1;p.BattlePowerBackup=1;}
        foreach(var e in initial.State.Battle!.Enemies){e.Hp=e.MaxHp=60000;e.Bp=1;e.Ki=0;e.Style=0;e.Attack=1;e.Defense=8;e.Status=129;}
        initial.State.Hand[0]=new(8,8,5);initial.State.Hand[1]=new(8,8,5);
        var a=PcSession.Restore(content,initial.Save());var b=PcSession.Restore(content,initial.Save());
        var orders=new[]{new PcOrder(0,0,1,0),new PcOrder(1,1,4,0)};
        a.CommitRound(orders);b.CommitRound(orders.AsEnumerable().Reverse().ToArray());rounds+=2;
        Check(a.Save()==b.Save(),"Equivalent manually assigned orders materialize in physical roster order,independent of API list order");futures++;
        var automatic=PcSession.Restore(content,initial.Save());automatic.State.Inventory.Add(new(19,128));automatic.UseBattleItem(automatic.State.Inventory.Count-1,-1);
        while(automatic.State.Battle!.EventCursor<automatic.State.Battle.Events.Count)automatic.AdvanceEvent();
        var helper=automatic.State.Party.Single(p=>p.Id==74);helper.Hp=helper.MaxHp=60000;helper.Ki=helper.MaxKi=200;helper.Bp=1;helper.BattlePowerBackup=1;helper.ActionCursor=1;
        var capture=PcCapturePaths.Root(content,output);var found=false;
        for(ushort seed=0;seed<64&&!found;seed++)
        {
            var g=PcSession.Restore(content,automatic.Save());g.State.Hand[0]=new(8,8,0);g.State.Hand[1]=new(8,8,0);g.State.AttackRandom=seed;g.State.Story!.GinyuParty!.Body.RescanKey=0;
            var copy=PcSession.Restore(content,g.Save());var physical=new[]{new PcOrder(0,0,0,0),new PcOrder(1,1,0,0)};
            g.CommitRound(physical);copy.CommitRound(physical);rounds++;
            Check(g.Save()==copy.Save(),"Automatic refresh round has an exact saved gameplay future");
            if(g.State.Story!.GinyuParty!.Body.RescanKey==0)continue;
            Check(g.State.Story.GinyuParty.Body.RescanKey is >=0xB8 and <=0xBE&&g.State.Battle!.Events.Count(e=>!e.EnemyActor&&e.Kind==PcBattleEventKind.Damage)>2,"Only an actual additional player action wrote the retained expanded selector");
            var saved=g.Save();Check(PcSession.Restore(content,saved).Save()==saved,"Automatic selector state survives saved continuation");
            File.WriteAllText(Path.Combine(capture,"party-automatic-selector.pcsave.json"),saved);futures++;found=true;
            Console.WriteLine($"Actual automatic selector owner isolated at seed{seed},key{g.State.Story.GinyuParty.Body.RescanKey:X2}.");
        }
        Check(found,"Actual source-valid party round must exercise the automatic selector handoff");
        return [$"Shared party selection:{vectors} player/helper refresh and following-Goku source chains/{expanded} expanded selections/{rounds} isolated rounds/{futures} saved or equivalent-order futures. No CPU,window,audio device,player writes or earned campaign credit. Captures:{capture}"];
    }
}
