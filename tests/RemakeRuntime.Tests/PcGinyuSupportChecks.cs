using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeCore.Battle;
internal static class PcGinyuSupportChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var checks=0;var futures=0;var vectors=0;var movies=0;var movieFrames=0;
        void Check(bool v,string why){checks++;if(!v)throw new InvalidOperationException(why);}
        string Json(object o)=>JsonSerializer.Serialize(o);
        object Prefix(BattleRecord r)=>new{r.SlotFlags,r.CardId,r.Level,r.CurrentHp,r.CurrentKi,r.BaseBattlePower,r.MaxHp,r.MaxKi,r.FavoriteCardStyle};
        BattleRecord Copy(BattleRecord r)=>BattleRecordSnapshot.FromRecord(r).ToRecord();
        void Step(PcSession g,Action<PcSession> action)
        {var save=g.Save();var cp=PcSession.Restore(content,save);Check(cp.Save()==save,"Support exchange canonical save");action(g);action(cp);Check(cp.Save()==g.Save(),"Support exchange exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        var p0=data.CreateActor(57,0,36);var support=data.CreateActor(74);support.SlotFlags=0xC0;support.OriginalRosterIndex=7;
        var foe=data.CreateActor(49);
        foreach(var staged in new[]{0,2})foreach(var previous in new[]{0,1})foreach(var selected in new[]{0,1})
        {
            var ps=new[]{Copy(p0),Copy(support)};var e=Copy(foe);
            if(staged==2)PcGinyuBodyRules.Stage(ps[previous],e);
            var expected=PcGinyuPartyReference.Repeat(rom,ps,new[]{e},selected,0,previous,scenario:81,bodyState:staged,executeSourceCpu:true);
            var state=new PcGinyuSoloState{BodyState=(byte)staged,BodyPlayer=previous};
            var working=PcGinyuBodyRules.PrepareExchange(ps,e,state,selected);
            PcGinyuBodyRules.CopyBody(working,ps[selected]);PcGinyuBodyRules.Stage(ps[selected],e);
            Check(Json(ps.Select(Prefix))==Json(expected.Players.Select(Prefix))&&Json(Prefix(e))==Json(Prefix(expected.Enemies[0])),"Solo source51 initial/repeated exchange uses the selected working slot and previous long slot");vectors++;
        }
        foreach(var bound in new[]{0,1})foreach(var selected in new[]{0,1})foreach(var ko in new[]{0,1,2})
        {
            var ps=new[]{Copy(p0),Copy(support)};var e=Copy(foe);var state=new PcGinyuSoloState{BodyState=2,BodyPlayer=bound,SavedEnemyId=e.CardId,SavedEnemyFavorite=e.FavoriteCardStyle};
            PcGinyuBodyRules.Stage(ps[bound],e);if(ko==1)ps[bound].CurrentHp=0;if(ko==2)e.CurrentHp=0;
            var expected=PcGinyuPartyReference.Complete(rom,ps,new[]{e},selected,0,bound,0,state.SavedEnemyId,state.SavedEnemyFavorite,scenario:81);
            PcGinyuBodyRules.RestoreKnockouts(ps[bound],e,state,selected==bound,true);
            Check(Json(ps.Select(Prefix))==Json(expected.Players.Select(Prefix))&&Json(Prefix(e))==Json(Prefix(expected.Enemies[0]))&&state.BodyState==expected.State,"Solo source51 KO restoration stays bound to its exchanged player");vectors++;
        }
        foreach(var attack in new byte[]{1,8,9})foreach(var ki in new[]{0,7,58})foreach(var flags in new byte[]{0,128,192,240})
        {
            var actor=data.CreateActor(74);actor.CardAttack=attack;actor.Mode=5;actor.CurrentKi=ki;actor.CurrentHp=123;
            var players=new[]{Copy(p0),Copy(support)};var body=new PcPartyBodyState{AdaptiveFlags=flags};
            var expected=PcReferenceCombat.EnemyAction(rom,74,attack,5,123,ki,0,1,maxHp:250,players:players,adaptiveFlags:flags,formation:0);
            var actual=PcGinyuPartyAi.Resolve(data,actor,players,1,0,body,1);
            Check((actual.ActionId,actual.Metadata,actual.Scale,actor.ActionCursor,actor.Control,body.AdaptiveFlags)==(expected.Action,expected.Metadata,expected.Scale,expected.Cursor,expected.Control,expected.ResolverFlags),"Borrowed support body retains original adaptive enemy resolver");vectors++;
        }
        var g=PcSession.Restore(content,File.ReadAllText(PcCapturePaths.State(content,output,"ginyu-solo-first-planning")));
        g.State.TestAssisted=true;g.State.Inventory.Add(new(19,0x84));g.UseBattleItem(g.State.Inventory.Count-1,-1);
        while(g.State.Battle!.EventCursor<g.State.Battle.Events.Count)g.AdvanceEvent();
        foreach(var player in g.State.Party){player.Hp=player.MaxHp=60000;player.Bp=player.Id==74?200000:10000;player.BattlePowerBackup=player.Bp;}
        var opponent=g.State.Battle!.Enemies[0];opponent.Hp=198;opponent.Attack=opponent.Defense=8;opponent.Style=5;
        g.State.Hand=Enumerable.Range(0,5).Select(_=>new PcCard(1,8,0)).ToList();g.State.AttackRandom=0;var supportRage=g.State.Party[1].ToRecord(data).PriorityValue;
        Step(g,x=>x.CommitRound([new(0,0,0,x.BattleOrderTargets(0,0,0).First())]));
        Check(g.State.Story!.GinyuSolo!.BodyPlayer==1&&g.State.Party[1] is{Id:49,Hp:10,BodyChangeOrigin:74}&&g.State.Battle!.Enemies[0].Id==74,"Voluntary solo Body Change can select stronger Vegeta support without changing Goku's body");
        Check(g.State.Party[0].Id==57&&g.State.Party[1].IsVegetaSupport&&g.PlanningPlayers.Contains(1)&&g.State.Party[1].BattleRage==supportRage,"Borrowed Ginyu body is controllable while its temporary support identity remains owned");
        File.WriteAllText(PcCapturePaths.State(content,output,"ginyu-support-switched"),g.Save());
        while(g.State.Battle is{} b&&b.EventCursor<b.Events.Count)
        {
            var index=b.EventCursor;var switching=b.Events[index].Kind==PcBattleEventKind.BodySwitch;
            g.BeginBattlePresentation();var frame=0;
            while(g.BattlePresentationActive)
            {
                Check(++frame<2400,"Support Body Change playback terminates");
                if(g.NativeSelectionGate is not null)g.ConfirmNativeSelection();
                void Tick(PcSession a){if(a.State.Phase==PcPhase.Battle)a.TickBattleClock();a.TickMotionAudioRelease();a.TickBattlePresentation();}
                if(frame%97==0||frame==1){Step(g,Tick);var image=PcBattleRenderer.Render(g,includeTerrain:true);if(switching)File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),$"support-body-frame-{frame}.rgba"),image);}else Tick(g);
            }
            if(switching){movies++;movieFrames+=frame;}
            Check(b.EventCursor>index,"Native exchange playback consumes exactly its event");
        }
        File.WriteAllText(PcCapturePaths.State(content,output,"ginyu-support-after-playback"),g.Save());
        var loss=PcSession.Restore(content,g.Save());loss.State.Party[0].Hp=1;loss.State.Hand=Enumerable.Range(0,5).Select(_=>new PcCard(1,1,0)).ToList();
        // Keep the exchanged support body at its source10HP; the normal round determines the result.
        Step(loss,x=>x.CommitRound([new(0,0,0,x.BattleOrderTargets(0,0,0).First())]));
        while(loss.State.Battle is{} b&&b.EventCursor<b.Events.Count)Step(loss,x=>x.AdvanceEvent());
        Check(loss.State.Story!.GinyuSolo!.Phase==PcGinyuSoloPhase.DefeatCleanup&&loss.State.Party.Count==1,"Solo loss removes exchanged temporary support before the waiting-party handoff");
        Step(loss,x=>x.TickStory());Step(loss,x=>x.TickStory());
        Check(loss.State.Story?.GinyuParty?.Phase==PcGinyuPartyPhase.Battle&&loss.State.Battle?.Encounter==79+(loss.State.Story.GinyuParty.Solo.Arrival.Survivor==43?1:0),"Support-target exchange reaches the original swapped-party boss");
        File.WriteAllText(PcCapturePaths.State(content,output,"ginyu-support-party-battle"),loss.Save());
        return [$"Independent solo support exchange:{checks} assertions,{vectors} source body/KO/AI vectors (eight raw-ROM prepass executions),{futures} saved futures,{movies} native exchange film/{movieFrames} frames,selected support body and normal solo-loss party handoff pass.","Controlled stats and1HP loss boundary are assisted diagnostic components. Full original-film synchronization and earned campaign ancestry are not claimed."];
    }
}
