using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcFriezaCombatDialogueChecks
{
    internal static object Run(PcContent content,string introFixture)
    {
        var checks=0;var futures=0;var rasters=0;var pages=0;var ticks=0;var rounds=0;var contexts=0;
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidOperationException(why);}
        string Json(object? value)=>JsonSerializer.Serialize(value);
        string Hash()=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(introFixture)));
        string Diagnostic(PcSession g)
        {
            var c=g.State.Story?.Frieza?.Combat;var b=g.State.Battle??c?.SuspendedBattle;
            return Json(new{g.State.Phase,Combat=c?.Phase,Round=b?.Round,EnemyHp=b?.Enemies.Select(p=>p.Hp),EnemyBp=b?.Enemies.Select(p=>p.Bp),
                InterventionComplete=c?.InterventionComplete,Events=b?.Events.Count,Cursor=b?.EventCursor,
                Party=g.State.Party.Select(p=>new{p.Id,p.Curve,p.RosterIdentity,p.Hp,p.Bp,p.Unavailable,Flags=p.ToRecord(content.Data).SlotFlags}),
                BenchPiccolo=g.State.StoredParty.Where(p=>(p.RosterIdentity??p.Curve)==2).Select(p=>new{p.Id,p.Curve,p.RosterIdentity,p.Hp,p.Unavailable,Flags=p.ToRecord(content.Data).SlotFlags})});
        }
        void Step(PcSession g,Action<PcSession> action)
        {
            var saved=g.Save();var restored=PcSession.Restore(content,saved);Check(restored.Save()==saved,"Canonical Frieza battle dialogue save");
            action(g);action(restored);Check(g.Save()==restored.Save(),"Exact saved Frieza battle dialogue continuation");
            Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"Frieza dialogue successor remains canonical");futures++;
        }
        byte[] ArenaOnField(byte[] arena)
        {
            var result=new byte[256*224*4];for(var i=3;i<result.Length;i+=4)result[i]=255;
            arena.CopyTo(result,256*PcBattleRenderer.FirstRow*4);return result;
        }
        void View(PcSession g,int script,byte[]? actualResumedArena=null)
        {
            Check(g.FriezaCombatDialogueActive&&g.State.Dialogue?.Script==script&&g.State.Phase==PcPhase.Field&&g.State.Battle is null&&g.State.Story!.Scene is null,"Validated suspended84 dialogue owns the battlefield without a dummy scene");
            Check(g.ScriptedBattleBackground==4,"Script3A retains explicit arena4 during each suspended dialogue");
            var c=g.State.Story!.Frieza!.Combat!;var retained=Json(c.SuspendedBattle);
            var saved=g.Save();var hud=g.FriezaCombatDialogueHud!;
            Check(hud.Party.Select(p=>(p.Id,p.Hp,p.MaxHp,p.Ki,p.MaxKi,p.Bp,p.Unavailable)).SequenceEqual(g.State.Party.Select(p=>(p.Id,p.Hp,p.MaxHp,p.Ki,p.MaxKi,p.Bp,p.Unavailable)))&&hud.Enemies.Select(p=>(p.Id,p.Hp,p.MaxHp,p.Ki,p.MaxKi,p.Bp)).SequenceEqual(c.SuspendedBattle!.Enemies.Select(p=>(p.Id,p.Hp,p.MaxHp,p.Ki,p.MaxKi,p.Bp))),"Dialogue HUD reads the actual current party and retained enemy resources");
            byte[] expected;
            if(actualResumedArena is not null)expected=ArenaOnField(actualResumedArena);
            else
            {
                // Independent presentation projection: same saved records,
                // ordinary battle renderer, no action or reward execution.
                var display=JsonSerializer.Deserialize<PcSave>(saved)!;display.TestAssisted=true;display.Phase=PcPhase.Battle;display.Dialogue=null;
                var combat=display.Story!.Frieza!.Combat!;display.Battle=combat.SuspendedBattle;combat.SuspendedBattle=null;combat.Phase=PcFriezaCombatPhase.SecondBattle;
                var normal=PcSession.Restore(content,Json(display));expected=ArenaOnField(PcBattleRenderer.Render(normal));
            }
            var actual=PcEarlyStoryRenderer.Render(g);
            Check(actual.SequenceEqual(expected),"Dialogue viewport exactly matches its actual ordinary battle arena,actors and source placement");
            Check(PcEarlyStoryRenderer.Render(g).SequenceEqual(actual)&&g.Save()==saved&&Json(c.SuspendedBattle)==retained,"Repeated rendering changes no fight,party,RNG,dialogue or saved field");rasters++;
            var restored=PcSession.Restore(content,saved);Check(PcEarlyStoryRenderer.Render(restored).SequenceEqual(actual)&&restored.Save()==saved,"Saved dialogue restores the exact live viewport");rasters++;contexts++;
            Check(!g.Move(1,0)&&g.Save()==saved&&!g.CanAttemptRun,"Suspended battlefield accepts no field movement or battle Run command");
        }
        void Acknowledge(PcSession g)
        {
            for(var i=0;g.State.Dialogue is not null;i++)
            {Check(i<1000,"Battle dialogue accepts its actual public acknowledgements");Step(g,x=>x.AdvanceDialogue());pages++;}
        }
        var hash=Hash();var source=PcSession.Restore(content,File.ReadAllText(introFixture));
        Check(source.State.Story?.Frieza?.Combat is{Phase:PcFriezaCombatPhase.SecondIntroduction,SuspendedBattle.Encounter:84,Victories:1}&&source.State.Dialogue?.Script==271,"Read-only retained native transformation ends at original message271");
        for(var variant=0;variant<3;variant++)
        {
            var g=PcSession.Restore(content,source.Save());
            if(variant>0)
            {
                // Explicit live-display components, not an earned battle.
                g.State.TestAssisted=true;
                if(variant==1)g.State.Party.Reverse();
                var p=g.State.Party[0];p.Hp=Math.Max(1,p.MaxHp-17-variant);p.Ki=Math.Max(0,p.MaxKi-3-variant);p.Bp=12345+variant;
                var foe=g.State.Story!.Frieza!.Combat!.SuspendedBattle!.Enemies[0];foe.Hp=111+variant;foe.Ki=7+variant;foe.Bp=54321+variant;
                g=PcSession.Restore(content,g.Save());
            }
            var suspended=Json(g.State.Story!.Frieza!.Combat!.SuspendedBattle);var resources=Json(new{g.State.Party,g.State.Inventory,g.State.StoredParty,g.State.Hand,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom});
            var resumed=PcSession.Restore(content,g.Save());Acknowledge(resumed);
            Check(!resumed.FriezaCombatDialogueActive&&resumed.FriezaCombatDialogueHud is null&&resumed.State.Battle is{Encounter:84,Round:1}&&Json(resumed.State.Battle)==suspended,"271 acknowledgement resumes the exact original second-form fight once");
            Check(resumed.ScriptedBattleBackground==4,"The actual resumed second-form fight keeps script3A arena4");
            View(g,271,PcBattleRenderer.Render(resumed));
            Acknowledge(g);Check(g.Save()==resumed.Save(),"Rendering cannot change the actual dialogue-to-battle future");
            Check(Json(new{g.State.Party,g.State.Inventory,g.State.StoredParty,g.State.Hand,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom})==resources,"271 display and acknowledgement grant no XP,healing,stock or random draws");
        }
        // Declared saved script3A boundary isolates the existing public first-
        // form entry. It reuses actual party/field records, not a dummy enemy.
        var first=PcSession.Restore(content,source.Save());first.State.TestAssisted=true;
        first.State.Dialogue=null;first.State.Story!.Frieza!.Combat=null;first.State.Story!.Frieza!.Transformation=null;
        first.State.Story!.Frieza!.Phase=PcFirstFriezaPhase.NextBattleRequest;first.State.Story!.Scene=new(){Kind=PcEarlySceneKind.NamekFirstFrieza};
        first=PcSession.Restore(content,first.Save());Step(first,x=>x.TickStory());
        Check(first.State.Battle is{Encounter:83,Round:1}&&first.ScriptedBattleBackground==4,"Actual script3A first-form entry uses source arena4 instead of terrain-derived0");
        var firstSave=first.Save();var firstArena=PcBattleRenderer.Render(first);
        var sourceBackdrop=content.Pixels(content.Data.BattleArtwork!.Backgrounds[4]).ToArray();
        Check(Enumerable.Range(0,PcBattleRenderer.Height).All(y=>firstArena.AsSpan(y*256*4,8*4).SequenceEqual(sourceBackdrop.AsSpan((y+PcBattleRenderer.FirstRow)*256*4,8*4)))&&first.Save()==firstSave,"Normal first-form backdrop reads explicit source artwork4 without rendering mutation");rasters++;
        // Reach273/272 through the real first completed second-form round.
        // Only survival stats are assisted; the battle/arrival owners run normally.
        var arrival=PcSession.Restore(content,source.Save());Acknowledge(arrival);arrival.State.TestAssisted=true;
        foreach(var p in arrival.State.Party){p.Hp=p.MaxHp=60000;p.Bp=10000;p.BattlePowerBackup=p.Bp;p.Status=0;}
        var enemy=arrival.State.Battle!.Enemies[0];enemy.Hp=enemy.MaxHp=60000;enemy.Bp=10000;enemy.Status=255;enemy.Ki=0;enemy.Attack=enemy.Defense=1;
        // Match both sides' BP: a one-BP defender can receive saturated
        // physical damage despite60000HP. This component must actually survive.
        arrival.State.Hand[0]=new(1,8,0);
        Step(arrival,x=>x.CommitRound([new(x.PlanningPlayers.First(),0,0,0)]));rounds++;
        for(var i=0;arrival.State.Battle is{} b&&b.EventCursor<b.Events.Count;i++)
        {Check(i<10000,"Public ordinary round drains its real presentation");Step(arrival,x=>x.AdvanceEvent());}
        Check(arrival.State.Story!.Frieza!.Combat!.Phase==PcFriezaCombatPhase.CallPiccolo,"Real surviving second-form round reaches273: "+Diagnostic(arrival));View(arrival,273);
        Acknowledge(arrival);
        for(var i=0;arrival.FriezaReinforcementActive;i++)
        {Check(i<200,"Existing reinforcement movie and return remain finite");Check(arrival.ScriptedBattleBackground==4,"Suspended reinforcement return keeps the same explicit source arena4");Step(arrival,x=>x.TickStory());ticks++;}
        Check(arrival.State.Story!.Frieza!.Combat!.Phase==PcFriezaCombatPhase.ArrivalDialogue,"Existing reinforcement return reaches272");View(arrival,272);
        var afterJoin=Json(arrival.State.Story!.Frieza!.Combat!.SuspendedBattle);Acknowledge(arrival);
        Check(!arrival.FriezaCombatDialogueActive&&arrival.FriezaCombatDialogueHud is null&&Json(arrival.State.Battle)==afterJoin&&arrival.State.Story!.Frieza!.Combat!.InterventionComplete,"272 acknowledgement resumes the same retained fight without duplicate arrival");
        Check(Hash()==hash,"Original retained native fixture is unchanged");
        var ordinary=PcSession.New(content,skipOpening:true);Check(!ordinary.FriezaCombatDialogueActive&&ordinary.FriezaCombatDialogueHud is null,"Ordinary field keeps its existing viewport routing");
        return new{Passed=true,Checks=checks,ExactSavedFutures=futures,BattleDialogueContexts=contexts,ViewportRasters=rasters,DialogueAcknowledgements=pages,ActualAssistedRounds=rounds,ExistingReinforcementTicks=ticks,
            Messages=new[]{271,273,272},LivePartyAndEnemy=true,NoDummyScene=true,NoRenderingMutation=true,RetainedFixtureUnchanged=true,AssistedDisplayAndSurvivalComponents=true,
            NewSaveFields=0,OriginalCpuExecuted=false,PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false,KiSessionsUsed=0,EarnedCampaignClaim=false,FullCampaignComplete=false};
    }
}
