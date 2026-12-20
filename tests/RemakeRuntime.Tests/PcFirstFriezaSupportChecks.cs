using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcFirstFriezaSupportChecks
{
    // Constructed late-Namek components exercise the actual contact, item,
    // event and chapter APIs. They do not establish earned campaign progress.
    internal static object Run(PcContent content,bool baseline=false)
    {
        var checks=0;var futures=0;var arrivals=0;var ticks=0;var pages=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        string Json(object value)=>JsonSerializer.Serialize(value);
        PcFighter Clone(PcFighter p)=>JsonSerializer.Deserialize<PcFighter>(Json(p))!;
        void Step(PcSession g,Action<PcSession> action)
        {
            var saved=g.Save();var copy=PcSession.Restore(content,saved);
            Check(copy.Save()==saved,"Canonical first-Frieza support save");
            action(g);action(copy);Check(g.Save()==copy.Save(),"Exact saved first-Frieza support future");
            Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"First-Frieza support result restores");futures++;
        }
        string FighterResources(PcFighter p)=>Json(new{p.Id,p.Curve,p.Level,p.Experience,p.Hp,p.Ki,p.MaxHp,p.MaxKi,p.Bp,p.Unavailable});
        PcSession Fixture(bool activeVegeta)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;
            g.State.Map=22;g.State.RoomDoor=null;g.State.WorldPlayerGroup=1;g.State.StoryFlags.Clear();
            g.State.Party=[PcFighter.Create(content.Data,66,1,28)];
            var piccolo=PcFighter.Create(content.Data,1,2,37);var vegeta=PcFighter.Create(content.Data,64,7,28);
            vegeta.Hp=Math.Max(1,vegeta.MaxHp-7);vegeta.Ki=Math.Max(0,vegeta.MaxKi-3);
            if(activeVegeta)g.State.Party.Add(Clone(vegeta));
            g.State.StoredParty=[Clone(g.State.Party[0]),piccolo,vegeta];
            g.State.Inventory=[new(19,content.Data.Items.Single(i=>i.Id==19).Attributes)];
            var npc=content.Data.Map(22).Npcs.Single(n=>n.TriggerScript==54);
            g.State.X=npc.X;g.State.Y=npc.Y+8;g.State.Facing=1;g.State.Flying=false;
            return PcSession.Restore(content,g.Save());
        }
        foreach(var activeVegeta in new[]{false,true})
        {
            var g=Fixture(activeVegeta);var earnedVegeta=FighterResources(g.State.StoredParty.Single(p=>p.Curve==7));
            var waiting=Json(g.State.Party.Select(FighterResources));var xp=g.State.Party.Select(p=>p.Experience).ToArray();
            Step(g,x=>x.Talk());Check(g.State.Battle is{Encounter:83,Round:1}&&g.State.Story?.Frieza?.Phase==PcFirstFriezaPhase.Battle,"Actual northern contact starts first Frieza");
            var opponent=Json(g.State.Battle!.Enemies.Single());var random=(g.State.AttackRandom,g.State.DefenseRandom);
            Step(g,x=>x.UseBattleItem(0,-1));
            Check(g.State.Inventory.Count==0&&g.State.Party.Count(p=>p.Id==74)==1&&g.State.Battle is{Round:2,VegetaSupportUsed:true},"Actual Vegeta item queues its consumed-turn arrival");
            Check(g.State.Battle!.Events[g.State.Battle.EventCursor].Kind==PcBattleEventKind.SupportArrival,"Temporary helper owns the queued arrival event");
            if(baseline)
            {
                g.AdvanceEvent();string? error=null;
                try{_=PcSession.Restore(content,g.Save());}catch(InvalidDataException ex){error=ex.Message;}
                return new{Baseline=true,Reproduced=error=="Temporary Vegeta outside battle.",RestoreError=error,Phase=g.State.Story?.Frieza?.Phase,TemporaryHelpers=g.State.Party.Count(p=>p.Id==74),AssistedFixtures=true};
            }
            Step(g,x=>x.AdvanceEvent());
            Check(g.State.Phase==PcPhase.Field&&g.State.Battle is null&&g.State.Story?.Frieza?.Phase==PcFirstFriezaPhase.CaptionFadeOut,"Arrival event resumes the existing Piccolo handoff");
            Check(g.State.Party.All(p=>p.Id!=74)&&Json(g.State.Party.Select(FighterResources))==waiting,"Temporary helper leaves while actual waiting fighters remain unchanged");
            Check(g.State.Party.Select(p=>p.Experience).SequenceEqual(xp)&&Json(g.State.FirstFriezaField!.Opponent!)==opponent&&(g.State.AttackRandom,g.State.DefenseRandom)==random,"The item-only handoff invents no battle damage,XP or random draws");
            var captures=new HashSet<PcFirstFriezaPhase>();
            for(var steps=0;g.State.Story is not null;steps++)
            {
                Check(steps<600,"First-Frieza support path reaches playable Piccolo field");
                captures.Add(g.State.Story.Frieza!.Phase);
                if(g.State.Dialogue is not null){Step(g,x=>x.AdvanceDialogue());pages++;}
                else{Check(g.StoryNeedsTicks,"Piccolo handoff has its timed continuation");Step(g,x=>x.TickStory());ticks++;}
            }
            Check(g.State.FirstFriezaField is{Arrived:true,Fused:false}&&g.State.Party is[{Curve:2,Id:1}],"Source arrival restores Piccolo without retaining or reviving the support helper");
            Check(FighterResources(g.State.StoredParty.Single(p=>p.Curve==7))==earnedVegeta,"Temporary helper cannot overwrite the earned stored Vegeta");
            Check(g.State.StoredParty.All(p=>p.Id!=74)&&g.State.Inventory.Count==0&&g.State.FirstFriezaField!.WaitingOrder.SequenceEqual(activeVegeta?new[]{1,7}:new[]{1}),"One spent card and original waiting order survive chapter restoration");
            Check(captures.Contains(PcFirstFriezaPhase.Caption)&&captures.Contains(PcFirstFriezaPhase.ArrivalDialogue),"Both original dialogue gates remain in the support continuation");arrivals++;
        }
        // The unchanged no-support route still completes one real combat round.
        var ordinary=Fixture(false);Step(ordinary,x=>x.Talk());
        // Assisted survival controls belong to the actual contact battle.
        // Match ordinary nonzero powers and skip the enemy's first action;
        // one-BP combat can hit the original arithmetic's damage ceiling.
        var player=ordinary.State.Party[0];player.Hp=player.MaxHp=60000;player.Bp=10000;player.BattlePowerBackup=10000;player.Status=0;
        var enemy=ordinary.State.Battle!.Enemies[0];enemy.Hp=enemy.MaxHp=60000;enemy.Bp=10000;enemy.Ki=0;enemy.Status=255;
        Step(ordinary,x=>x.CommitRound([new(0,0,0,0)]));
        while(ordinary.State.Battle is{} battle&&battle.EventCursor<battle.Events.Count)Step(ordinary,x=>x.AdvanceEvent());
        Check(ordinary.State.Phase==PcPhase.Field&&ordinary.State.Story?.Frieza?.Phase==PcFirstFriezaPhase.CaptionFadeOut&&ordinary.State.Party.Count==1,$"Normal completed-round handoff remains intact: {ordinary.State.Phase}/{ordinary.State.Story?.Frieza?.Phase}, playerHP={ordinary.State.Party[0].Hp}, enemyHP={ordinary.State.Battle?.Enemies[0].Hp}");
        return new{Passed=true,Checks=checks,ExactSavedFutures=futures,PlayablePiccoloArrivals=arrivals,StoryTicks=ticks,DialogueConfirmations=pages,OrdinaryRoundControls=1,AssistedFixtures=true,RuntimeRomAccessed=false,OriginalCpuExecuted=false,PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false,FullCampaignComplete=false};
    }
}
