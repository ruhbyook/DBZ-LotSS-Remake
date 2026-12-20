using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
internal static class PcVegetaReturnChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var futures=0;var edges=0;
        void Check(bool ok,string name){if(!ok)throw new InvalidOperationException(name);}
        void Step(PcSession g,Action<PcSession> action)
        {var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Returned Vegeta canonical save");action(g);action(copy);Check(g.Save()==copy.Save(),"Returned Vegeta saved future");futures++;}
        void Reject(PcSession g,Action<PcSave> change,string name)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;change(s);try{PcSession.Restore(content,JsonSerializer.Serialize(s));}catch(Exception e)when(e is InvalidDataException or InvalidOperationException or ArgumentException){return;}throw new InvalidOperationException("Accepted "+name);}
        string Stats(PcFighter p)=>JsonSerializer.Serialize(new{p.Id,p.Curve,p.Hp,p.Ki,p.MaxHp,p.MaxKi,p.Experience,p.Bp,p.Level});
        void Dialogue(PcSession g)
        {for(var i=0;g.State.Dialogue is not null&&i<30;i++)Step(g,x=>x.AdvanceDialogue());Check(g.State.Dialogue is null,"Return message releases field");}
        void Win(PcSession g)
        {foreach(var e in g.State.Battle!.Enemies)e.Hp=0;g.State.Battle.Events.Clear();g.State.Battle.NativeSkills=null;g.State.Battle.NativeActionCompletions=null;g.State.Battle.SkillVisuals=null;g.State.Battle.Hud=null;g.State.Battle.PhysicalVisuals=null;g.State.Battle.EventCursor=0;g.State.Phase=PcPhase.Victory;Step(g,x=>PcBattleDropChecks.FinishVictory(x));}
        PcSession Fixture(int survivors)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.Map=5;g.State.X=1896;g.State.Y=1866;g.State.WorldPlayerGroup=0;g.State.Facing=1;
            var goku=PcFighter.Create(data,0x39,0,9);goku.Hp=7;goku.Ki=3;goku.Experience+=73;g.State.Party=[goku];
            g.BeginBattle(21);var battle=g.State.Battle!;battle.Round=2;battle.Enemies[0].Hp=155;battle.Enemies[0].Ki=71;
            if(survivors==1){battle.Enemies[0].Id=17;battle.Enemies[0].Bp*=10;}
            var waiting=new List<PcFighter>();int[] ids=[9,10,11,12,13];
            for(var i=0;i<survivors;i++){var p=PcFighter.Create(data,ids[i],i==0?1:i+2,9);p.Hp=3+i;p.Ki=1;waiting.Add(p);}
            if(survivors==3)
            {
                var bp=goku.Bp;var factor=data.Combat.KaiokenFactors[7];goku.Id=58;
                goku.Kaioken=new(){BasePower=bp,Factor=factor,Active=true,PreviousActive=true};goku.Bp=(bp+bp*factor/2)&0xFFFFFF;
            }
            g.State.StoredParty=g.State.Party.Concat(waiting).Select(Clone).ToList();
            g.State.Story=new(){Stage=PcStoryStage.SaiyanCampaign,Saiyan=new(){Phase=PcSaiyanPhase.VegetaSoloReturnBoundary,SourceStage=10,
                Vegeta=new(){OriginX=1312,OriginY=1178,RouteClock=488,Survivors=waiting,RetainedBattle=battle,EnemyCards=g.State.EnemyCardIdentities.ToArray()}}};
            g.State.Battle=null;g.State.Phase=PcPhase.Field;
            foreach(var q in new[]{7,8,16,17,18,19,25,26,27,28,30})g.State.StoryFlags.Add($"quest:{q}");g.State.StoryFlags.Add("goku:earth-arrival");return g;
        }
        var source=PcReferenceCombat.VegetaReturnMessage(rom);Check(source.Message==162&&source.Phase==4,"Pure source returned messageA2 and waiting phase4");
        foreach(var count in new[]{0,1,3,5})
        {
            var g=Fixture(count);var gokuStats=Stats(g.State.Party[0]);var initialParty=g.State.Story!.Saiyan!.Vegeta!.Survivors.Select(Stats).ToArray();
            var foe=JsonSerializer.Serialize(g.State.Story.Saiyan.Vegeta.RetainedBattle);var cards=g.State.EnemyCardIdentities.ToArray();
            Step(g,x=>x.TickStory());Check(g.State.Dialogue?.Script==source.Message&&g.State.Party.Count==count&&g.State.Party.Select(Stats).SequenceEqual(initialParty)&&g.State.WorldPlayerGroup==1&&g.State.X==1312&&g.State.Y==1178,"Exact waiting survivors and original field coordinates return without healing");
            Check(Stats(g.State.Story!.Saiyan!.Vegeta!.WaitingGoku!)==gokuStats,"Bench Goku keeps damage/Ki/XP");Dialogue(g);
            Check(g.State.Story is null&&g.State.SaiyanField?.Phase==PcSaiyanPhase.VegetaRejoinField&&g.State.Party.Count==count,"Persistent quest releases ordinary field control");
            Check(g.VisibleNpcs.Take(2).Select(n=>n.Id).SequenceEqual(new[]{57,58})&&g.VisibleNpcs.First(n=>n.Id==58).Image=="field/vegeta-goku/0","Correct landing flags reveal relocated Vegeta/Goku pair");
            Reject(g,s=>s.SaiyanField!.Vegeta!.WaitingGoku!.Curve=2,"wrong Goku bench identity");Reject(g,s=>s.SaiyanField!.Vegeta!.RetainedBattle!.Enemies[0].Hp=0,"defeated retained foe");
            Reject(g,s=>s.SaiyanField!.Vegeta!.EnemyCards=[0,0,0,0,0],"wrong retained enemy card identities");Reject(g,s=>s.SaiyanField!.Phase=PcSaiyanPhase.NappaBattle,"wrong detached quest phase");
            Reject(g,s=>s.SaiyanField!.Vegeta!.WaitingGoku!.Hp=999999,"invalid waiting Goku HP");
            var free=PcSession.Restore(content,g.Save());Step(free,x=>x.ToggleFlight());Step(free,x=>x.Move(1,0,true));Check(free.State.X>1312&&free.State.SaiyanField is not null,"Waiting party has ordinary flight control");
            if(count>0)
            {
                // A separate real field encounter changes current player XP and
                // global enemy card slots, while the suspended duel stays intact.
                var before=g.State.Party[0].Experience;g.BeginBattle(18);Win(g);
                Check(g.State.Party[0].Experience>before&&JsonSerializer.Serialize(g.State.SaiyanField!.Vegeta!.RetainedBattle)==foe&&Stats(g.State.SaiyanField.Vegeta.WaitingGoku!)==gokuStats,"Field rewards do not overwrite retained duel/Goku");
            }
            var updatedParty=g.State.Party.Select(Stats).ToArray();
            foreach(var (x,y,near) in new[]{(2200,1888,true),(2201,1888,false),(2149,1888,true),(2148,1888,false),(2176,1860,false),(2176,1861,true),(2176,1944,true),(2176,1945,false),(2176,1920,true)})
            {
                var edge=PcSession.Restore(content,g.Save());edge.State.X=x;edge.State.Y=y;Step(edge,e=>e.Move(0,0));
                Check((edge.State.Story?.Saiyan?.Phase==PcSaiyanPhase.VegetaRejoinedBattle)==near,$"Source unsigned52 approach edge{x}/{y}");edges++;
            }
            g.State.X=2176;g.State.Y=1888;g.State.Flying=true;Step(g,x=>x.Move(0,0));Check(g.State.SaiyanField is not null,"Flying over actors cannot rejoin");
            // Stand at the source edge before neutral tick; no OS input or player save used.
            g.State.Flying=false;
            if(count==3){var path=Path.Combine(output,"vegeta-return10533-field.rgba");if(!File.Exists(path))File.WriteAllBytes(path,PcFieldRenderer.Render(g));}
            Step(g,x=>x.Move(0,0));Check(g.State.SaiyanField is null&&g.State.Story?.Saiyan?.SourceStage==11&&g.State.Phase==PcPhase.Battle&&g.State.Party.Count==count+1,"Proximity resumes retained stage11 duel");
            Check(Stats(g.State.Party[0])==gokuStats&&g.State.Party.Skip(1).Select(Stats).SequenceEqual(updatedParty)&&JsonSerializer.Serialize(g.State.Battle)==foe&&g.State.EnemyCardIdentities.SequenceEqual(cards),"Rejoin preserves current field gains,original Goku and exact Vegeta state");
            for(var round=0;round<2;round++)
            {
                foreach(var p in g.State.Party){p.Hp=p.MaxHp=60000;p.Bp=100;p.Ki=p.MaxKi=100;}
                var e=g.State.Battle!.Enemies[0];e.Hp=e.MaxHp=60000;e.Bp=100;e.Style=0;e.Attack=1;e.Defense=8;e.Ki=e.MaxKi=100;
                for(var i=0;i<5;i++)g.State.Hand[i]=new(1,8,0);
                var orders=g.State.Party.Take(5).Select((_,i)=>new PcOrder(i,i,0,g.BattleOrderTargets(i,i,0).First())).ToArray();Step(g,x=>x.CommitRound(orders));
                var n=g.State.Battle!.Events.Count;for(var i=0;i<n;i++)Step(g,x=>x.AdvanceEvent());
                Check(g.State.Phase==PcPhase.Battle&&g.State.Story!.Saiyan!.Phase==PcSaiyanPhase.VegetaRejoinedBattle&&!g.QuestFlag(31),"Rejoined rounds never repeat solo return");
            }
            Win(g);Check(g.State.Story!.Saiyan!.Phase==PcSaiyanPhase.VegetaVictoryBoundary&&g.State.Story.Saiyan.SourceStage==11,"Rejoined victory retains required cinematic owner");
            Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"Rejoined victory canonical save");
        }
        return [$"Independent Vegeta survivor field return/proximity rejoin passes {futures} canonical saved futures and {edges} source approach edge cases across0/1/3/5 waiting survivors.",
            "Pure return messageA2/phase4,source landing flags,ordinary field movement/rewards,bench Goku stats,retained normal/giant foe/cards,current party gains,stage11 rounds and victory saves pass. Format10 adds decoded Gohan field and returned Goku NPC poses.",
            "Fixtures alter stats and battle outcomes. Complete Vegeta action/form results,victory cinematic/full choreography/audio,remaining Earth/Namek/finale/endings and full campaign acceptance remain unfinished."];
    }
    private static PcFighter Clone(PcFighter p)=>JsonSerializer.Deserialize<PcFighter>(JsonSerializer.Serialize(p))!;
}
