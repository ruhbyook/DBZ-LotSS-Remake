using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;

internal static class PcEarthPartyChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var futures=0;var recruited=0;
        void Check(bool ok,string name){if(!ok)throw new InvalidOperationException(name);}
        void Reject(Action action,string name){try{action();}catch(Exception e)when(e is InvalidOperationException or InvalidDataException or ArgumentException){return;}throw new InvalidOperationException("Accepted "+name);}
        void Step(PcSession game,Action<PcSession> action)
        {var saved=game.Save();var copy=PcSession.Restore(content,saved);Check(saved==copy.Save(),"Canonical Earth party save");action(game);action(copy);Check(game.Save()==copy.Save(),"Saved Earth party future");futures++;}
        PcSession Fixture()
        {
            var g=PcSession.New(content,skipOpening:true);g.State.Map=5;g.State.X=data.Map(5).SpawnX;g.State.Y=data.Map(5).SpawnY;g.State.Facing=2;g.State.WorldPlayerGroup=2;
            g.State.Party=[PcFighter.Create(data,9,1,9),PcFighter.Create(data,1,2,8)];
            var goku=PcFighter.Create(data,0x39,0,9);goku.Hp=3;goku.Ki=1;goku.Experience+=73;goku.Status=2;goku.ActionCursor=5;
            g.State.StoredParty=[goku];foreach(var p in g.State.Party)g.State.StoredParty.Add(JsonSerializer.Deserialize<PcFighter>(JsonSerializer.Serialize(p))!);
            for(var curve=3;curve<=6;curve++)g.State.StoredParty.Add(PcFighter.Create(data,data.EarthReturn.HumanActors[curve-3],curve,9));
            g.State.StoryFlags.Add("chapter:saiyan-earth");foreach(var id in new[]{9,10,25,26,27,28,208})g.State.StoryFlags.Add($"quest:{id}");
            g.State.Zeni=73;g.State.KingKaiCardsUsed=15;return g;
        }
        bool Same(PcFighter p,PcReferenceEarth.Fighter q)=>p.Id==q.Identity&&p.Curve==q.Curve&&p.Level==q.Level&&p.Hp==q.Hp&&p.Ki==q.Ki&&p.MaxHp==q.MaxHp&&p.MaxKi==q.MaxKi&&p.Bp==q.Bp&&p.Experience==q.Experience;
        foreach(var full in new[]{false,true})
        {
            var game=Fixture();var stored=JsonSerializer.Serialize(game.State.StoredParty.Single(p=>p.Curve==0));
            if(full)while(game.State.Party.Count<9)game.State.Party.Add(PcFighter.Create(data,9,1,9));
            game.State.StoryFlags.Add("quest:33");game.State.PendingFieldScript=10;var before=JsonSerializer.Serialize(game.State.Hand);
            Step(game,g=>Check(g.ContinuePendingStory(),"Actual pending script10 starts"));
            var pages=new List<int>();var imageHashes=new HashSet<string>();var ticks=0;
            while(game.State.Story is not null&&ticks++<2000)
            {
                if(game.State.Dialogue is {} dialogue){pages.Add(dialogue.Script);Step(game,g=>g.AdvanceDialogue());}
                else
                {
                    var scene=game.State.Story.Scene!;
                    if(!full&&scene.Step==1)
                    {
                        var pixels=PcEarlyStoryRenderer.Render(game);imageHashes.Add(Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(pixels)));
                        if(scene.Frames is 1 or 40 or 80)File.WriteAllBytes(Path.Combine(output,$"pc-goku-approach-{scene.Frames}.rgba"),pixels);
                    }
                    Step(game,g=>g.TickStory());
                }
            }
            Check(game.State.Story is null&&pages.SequenceEqual(new[]{142,142,142,143,144,145,145}),"Goku sensing/son/apology/greeting source dialogue order");
            Check(JsonSerializer.Serialize(game.State.StoredParty.Single(p=>p.Curve==0))==stored,"Stored earned Goku unchanged by arrival");
            if(!full)
            {
                var cleaned=JsonSerializer.Deserialize<PcFighter>(stored)!;cleaned.Status=0;cleaned.ActionCursor=0;
                Check(JsonSerializer.Serialize(game.State.Party.Single(p=>p.Curve==0))==JsonSerializer.Serialize(cleaned)&&imageHashes.Count>6,"Goku retains wounded HP/Ki/XP while field return clears battle status/cursor");
            }
            else Check(game.State.Party.Count==9&&!game.State.Party.Any(p=>p.Curve==0),"Source full physical roster skips insertion");
            Check(game.State.WorldPlayerGroup==0&&game.State.Facing==2&&game.State.StoryFlags.Contains("goku:earth-arrival")&&game.QuestFlag(33)&&game.QuestFlag(208),"Goku field appearance and original flags retained");
            Check(JsonSerializer.Serialize(game.State.Hand)==before&&game.State.Zeni==73,"Goku arrival preserves cards/Zeni");
            File.WriteAllBytes(Path.Combine(output,full?"pc-goku-full-roster.rgba":"pc-goku-field.rgba"),PcFieldRenderer.Render(game));
            game.State.PendingFieldScript=10;var saved=game.Save();Reject(()=>game.ContinuePendingStory(),"duplicate Goku arrival");Check(saved==game.Save(),"Duplicate arrival rejects before mutation");
        }
        var ko=Fixture();ko.State.Party[0].Hp=0;ko.State.Party[0].Status=2;ko.State.PendingFieldScript=10;ko.ContinuePendingStory();
        for(var tick=0;ko.State.Story is not null&&tick<1000;tick++)
        {if(ko.State.Dialogue is not null)Step(ko,g=>g.AdvanceDialogue());else Step(ko,g=>g.TickStory());}
        Check(ko.State.Story is null&&ko.State.Party.Select(p=>p.Curve).SequenceEqual(new int?[]{2,0})&&ko.State.StoredParty.Single(p=>p.Curve==1).Hp==0&&ko.State.StoredParty.Single(p=>p.Curve==1).Status==0,"Source field return stores KO Gohan and compacts active roster without healing");
        void Pages(PcSession game,bool replace)
        {
            for(var n=0;game.State.Dialogue is not null&&n<30;n++)
            {
                if(game.State.Dialogue.PendingGift is not null)
                {
                    Check(replace,"Unexpected full inventory");var saved=game.Save();Reject(()=>game.ReplaceForGift(0),"protected recruitment discard");Check(game.Save()==saved,"Protected discard atomic");
                    Step(game,g=>g.ReplaceForGift(1));
                }
                else Step(game,g=>g.AdvanceDialogue());
            }
            Check(game.State.Dialogue is null&&game.State.Story is null,"Recruitment finishes");
        }
        foreach(var npcId in new[]{50,51,52,53})foreach(var full in new[]{false,true})
        {
            var game=Fixture();if(full){game.State.Inventory.Add(new(0x16,64));for(var i=1;i<24;i++)game.State.Inventory.Add(new(0,data.Items.Single(x=>x.Id==0).Attributes));}
            var recruit=data.EarthParty.Recruits.Single(r=>r.Npc==npcId);var npc=game.VisibleNpcs.Single(n=>n.Id==npcId);
            game.State.X=npc.X;game.State.Y=npc.Y+npc.HalfHeight+7;game.State.Facing=1;
            Step(game,g=>g.Talk());Check(game.State.Story?.Stage==PcStoryStage.EarthRecruitment&&game.State.Dialogue?.Script==recruit.Messages[0],"Actual Talk event17 starts recruit instead of stale caption");
            Pages(game,full);
            foreach(var curve in recruit.Curves)
            {Check(Same(game.State.Party.Single(p=>p.Curve==curve),PcReferenceEarth.Construct(rom,curve,8)),"Recruit construction matches pure original source");Check(game.State.StoredParty.Single(p=>p.Curve==curve).Level==9,"Recruit construction does not overwrite retained field store");recruited++;}
            Check(recruit.Flags.All(game.QuestFlag)&&!game.VisibleNpcs.Any(n=>recruit.Flags.Contains(n.HiddenFlag??-1)),"Recruited NPCs disappear together");
            foreach(var item in recruit.Items.Where(i=>i>=0))Check(game.State.Inventory.Any(i=>i.Id==item&&i.Attributes==data.Items.Single(d=>d.Id==item).Attributes),"Recruitment gift retains its original item-specific attributes");
            var count=game.State.Party.Count;var inventory=JsonSerializer.Serialize(game.State.Inventory);Step(game,g=>g.Talk());Pages(game,false);
            Check(game.State.Party.Count==count&&JsonSerializer.Serialize(game.State.Inventory)==inventory,"Repeated talk gives no duplicate recruit/reward");
        }
        var all=Fixture();
        foreach(var id in new[]{51,53,50}){var n=all.VisibleNpcs.Single(n=>n.Id==id);all.State.X=n.X;all.State.Y=n.Y+n.HalfHeight+7;all.State.Facing=1;all.Talk();Pages(all,false);}
        Check(all.State.Party.Count==6&&all.State.Party.Select(p=>p.Curve).Distinct().Count()==6,"All four recruits join through real separate NPC conversations");
        var battle=Fixture();battle.State.Party.Add(Clone(battle.State.StoredParty.Single(p=>p.Curve==0)));
        foreach(var curve in new[]{3,4,5,6})battle.State.Party.Add(PcFighter.Create(data,data.EarthReturn.HumanActors[curve-3],curve,8));
        foreach(var p in battle.State.Party){p.Hp=p.MaxHp=60000;p.Status=0;p.Bp=100;}
        battle.BeginBattle(8);foreach(var e in battle.State.Battle!.Enemies){e.Hp=e.MaxHp=60000;e.Bp=100;}
        var repeated=battle.Save();Reject(()=>battle.CommitRound([new(2,0,0,0),new(2,1,0,0)]),"repeated fighter");Check(battle.Save()==repeated,"Duplicate fighter rejects atomically");
        Reject(()=>battle.CommitRound([]),"empty voluntary order set");Check(battle.Save()==repeated,"Empty order set rejects atomically");
        Step(battle,g=>g.CommitRound([new(2,0,0,0),new(3,1,0,0),new(4,2,0,0),new(5,3,0,0),new(6,4,0,0)]));
        Check(battle.State.Battle.Events.Where(e=>!e.EnemyActor).All(e=>e.Actor>=2),"Unassigned fighters never act in five-card seven-member round");
        while(battle.State.Battle.EventCursor<battle.State.Battle.Events.Count)Step(battle,g=>g.AdvanceEvent());
        Check(battle.State.Phase==PcPhase.Battle,"Seven-member subset round returns to planning");
        Step(battle,g=>g.CommitRound([new(6,0,0,0)]));Check(battle.State.Battle.Events.Where(e=>!e.EnemyActor).All(e=>e.Actor==6),"Single late-roster fighter may act while other living members wait");
        PcFighter Clone(PcFighter p)=>JsonSerializer.Deserialize<PcFighter>(JsonSerializer.Serialize(p))!;
        var corrupt=Fixture();corrupt.State.PendingFieldScript=10;corrupt.ContinuePendingStory();corrupt.State.Story!.Scene!.Step=99;
        Reject(()=>PcSession.Restore(content,corrupt.Save()),"corrupt Goku phase");
        return [$"Independent Goku arrival/recruitment pass {futures} canonical saved futures and {recruited} pure source recruit constructions.",
            "Original Goku sensing/approach/greetings restore earned wounded stats without healing,clear battle status/cursors and compact KOs; full roster skip,world appearance,five-card seven-member subset planning,repeat rejection and paired full-inventory recruitment gifts pass.",
            "Full Nappa/Vegeta story/AI/combat,arrival effects/mosaic/audio/frame RNG,nested training panels,remaining campaign and PC parity remain open."];
    }
}
