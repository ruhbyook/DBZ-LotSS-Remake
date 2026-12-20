using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeCore.Content.Effects;
internal static class PcFirstFriezaChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var futures=0;var guards=0;var pages=0;var rounds=0;var ai=0;var movement=0;
        string Json(object x)=>JsonSerializer.Serialize(x);
        void Check(bool x,string why){if(!x)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action)
        {var save=g.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"First-Frieza canonical save");action(g);action(copy);Check(g.Save()==copy.Save(),"First-Frieza exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> edit)
        {var save=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(save);try{PcSession.Restore(content,Json(save));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed first-Frieza state accepted");}
        foreach(var attack in Enumerable.Range(1,9))foreach(var ki in new[]{0,1,2,5,20,100,360})foreach(var mode in new byte[]{0,5})foreach(var cursor in new byte[]{0,1,2,5})foreach(var latch in new byte[]{0,1})
        {
            var actor=data.CreateActor(53);actor.CurrentKi=ki;actor.CardAttack=(byte)attack;actor.Mode=mode;actor.ActionCursor=cursor;
            var actual=PcEnemyActions.Resolve(data,actor,latch);var expected=PcReferenceCombat.EnemyAction(rom,53,(byte)attack,mode,500,ki,cursor,latch,maxHp:500);
            Check((actual.ActionId,actual.Metadata,actual.Scale,actor.ActionCursor)==(expected.Action,expected.Metadata,expected.Scale,expected.Cursor),"Original Frieza53 cursor/affordability/expanded side data");Check(actual.ActionId is 0 or 2 or 3,"Original schedule never selects hidden SuperBlast/Transform directly");ai++;
        }
        for(var pose=0;pose<25;pose++)
        {
            var id=$"field/player/2/19/{pose}";var image=content.Image(id);var pixels=content.Pixels(id);var raster=new byte[256*224*4];
            for(var y=0;y<image.Height;y++)for(var x=0;x<image.Width;x++)pixels.AsSpan((y*image.Width+x)*4,4).CopyTo(raster.AsSpan(((112-image.OriginY+y)*256+128-image.OriginX+x)*4,4));
            Check(raster.SequenceEqual(PcDendeReference.Raster(rom,19,pose,family:2)),"Original Piccolo/19 OAM/palette pose");
        }
        var source=new OriginalEffectData(rom);var arrivalIndex=Convert.FromHexString("A900EBB9020B38E92185000A186500AAC220BFBA");
        for(var i=0;i<arrivalIndex.Length;i++)Check(source.ReadByte(0x03C58A+i)==arrivalIndex[i],"Original arrival index wraps before REP20 widens the accumulator");
        foreach(var level in Enumerable.Range(1,255))
        {var a=0x03C5BA+unchecked((byte)((level-33)*3));Check(data.FirstFrieza.ArrivalPower[level]==(source.ReadWord(a)|source.ReadByte(a+2)<<16),"Native35 original byte-indexed level/BP replacement table");}
        Check(data.FirstFrieza.ArrivalPower[37]==190000,"Original level37 arrival replaces active BP with190000");
        var initial=File.ReadAllText(PcCapturePaths.State(content,output,"dende-0-field"));
        for(var variant=0;variant<4;variant++)
        {
            var g=PcSession.Restore(content,initial);g.State.EncounterDelay=59;
            if(variant==1)
            {
                // Explicit unavailable stored-human components,constructed by
                // the unchanged source routine. No runtime missing-record fallback.
                for(var c=3;c<=6;c++){var original=PcGuruReference.Construct(rom,c,9);g.State.StoredParty.Add(new(){Curve=c,Id=original.Id,Level=original.Level,Hp=0,Ki=0,Bp=original.Bp,MaxHp=original.MaxHp,MaxKi=original.MaxKi,Experience=original.Xp,Unavailable=true});}
            }
            if(variant==2)g.State.StoredParty.Single(p=>p.Curve==2).MaxKi=143; // Explicit source-capture Ki component.
            var returnedOrder=new[]{1,3,4,5,6,7,11}.Where(c=>g.State.StoredParty.Any(p=>p.Curve==c&&p.ToRecord(data).SlotFlags>=192)).ToArray();
            var vegeta=Json(g.State.StoredParty.Single(p=>p.Curve==7));
            var arrivalKi=g.State.StoredParty.Single(p=>p.Curve==2).MaxKi;
            var items=Json(g.State.Inventory);var goku=Json(g.State.StoredParty.Single(p=>p.Curve==0));var nail=Json(g.State.StoredParty.Single(p=>p.Curve==8));var gravity=Json(g.State.StoredGravityWins!);var zeni=g.State.Zeni;var xp=g.State.Party.Select(p=>p.Experience).ToArray();
            void MoveTo(int x,int y,bool flying=true)
            {
                if(g.State.Flying!=flying)Step(g,s=>s.ToggleFlight());
                if(flying)
                {
                    // Plan around terrain; every returned control still runs
                    // through the real native movement/collision implementation.
                    var map=data.Map(g.State.Map);var start=(g.State.X,g.State.Y);
                    var goal=(x-((x-start.X)%4+4)%4,y-((y-start.Y)%4+4)%4);
                    var open=new PriorityQueue<(int X,int Y),int>();var cost=new Dictionary<(int,int),int>{{start,0}};
                    var parent=new Dictionary<(int,int),((int X,int Y) Previous,int Dx,int Dy)>();open.Enqueue(start,0);
                    bool Probe(int px,int py){var t=map.TerrainAt(px,py);return t!=2&&t!=0x10;}
                    bool Legal((int X,int Y) at,int dx,int dy)
                    {
                        for(var i=1;i<=4;i++){var nx=at.X+dx*i;var ny=at.Y+dy*i;if(nx<16||ny<16||nx>map.Width-16||ny>map.Height-16)return false;
                            if(dx!=0?!Probe(nx+dx*8,ny):!Probe(nx+4,ny+dy*4)||!Probe(nx-4,ny+dy*4))return false;}
                        return true;
                    }
                    while(open.TryDequeue(out var at,out _))
                    {
                        if(at==goal)break;
                        foreach(var (dx,dy) in new[]{(0,-1),(-1,0),(1,0),(0,1)})
                        {var next=(at.X+dx*4,at.Y+dy*4);var c=cost[at]+1;if(!Legal(at,dx,dy)||cost.TryGetValue(next,out var previous)&&previous<=c)continue;
                            cost[next]=c;parent[next]=(at,dx,dy);open.Enqueue(next,c+(Math.Abs(next.Item1-goal.Item1)+Math.Abs(next.Item2-goal.Item2))/4);}
                    }
                    Check(cost.ContainsKey(goal),$"Legal native flight route to{x},{y}");var controls=new List<(int Dx,int Dy)>();
                    for(var at=goal;at!=start;){var edge=parent[at];controls.Add((edge.Dx,edge.Dy));at=edge.Previous;}controls.Reverse();
                    foreach(var (dx,dy) in controls){g.State.EncounterDelay=59;Step(g,s=>s.Move(dx,dy,true));movement++;Check(g.State.Story is null&&g.State.Battle is null,"Legal flight retains ordinary control");}
                }
                for(var n=0;g.State.X!=x||g.State.Y!=y;n++)
                {
                    Check(n<3000,$"Ordinary first-Frieza/Piccolo movement stalled at {g.State.X},{g.State.Y}/flying{g.State.Flying}, target{x},{y}");var dx=Math.Sign(x-g.State.X);var dy=dx==0?Math.Sign(y-g.State.Y):0;var fast=flying&&Math.Abs(dx!=0?x-g.State.X:y-g.State.Y)>=4;
                    g.State.EncounterDelay=59;Step(g,s=>s.Move(dx,dy,fast));movement++;Check(g.State.Story is null&&g.State.Battle is null,$"Encounter-suppressed movement component at {g.State.Map}/{g.State.X},{g.State.Y}/flying{g.State.Flying}/story{g.State.Story?.Stage}/battle{g.State.Battle?.Encounter}");
                }
            }
            // The NPC is centred at896,548. X890 puts the left walking
            // probe on the adjacent83 diagonal cliff, even after legal landing.
            MoveTo(896,564);
            Step(g,s=>s.ToggleFlight());
            Check(!g.State.Flying,"Frieza approach lands on legal ground");
            for(var approach=0;g.State.Story is null;approach++)
            {
                Check(approach<20,$"Northern Frieza contact at{g.State.X},{g.State.Y}/flying{g.State.Flying}");
                var position=(g.State.X,g.State.Y);
                Step(g,s=>s.Move(0,-1));
                if(g.State.Story is null&&(g.State.X,g.State.Y)==position)
                {
                    File.WriteAllText(PcCapturePaths.State(content,output,$"first-frieza-{variant}-contact-stopped"),g.Save());
                    var map=data.Map(g.State.Map);
                    throw new InvalidOperationException($"Frieza contact made no progress at{g.State.X},{g.State.Y}, facing{g.State.Facing}; terrain probes{map.TerrainAt(g.State.X+4,g.State.Y-4):X2}/{map.TerrainAt(g.State.X-4,g.State.Y-4):X2}, pending{g.State.PendingFieldScript}, visibleNPCs{string.Join(',',g.VisibleNpcs.Select(n=>n.Id))}");
                }
            }
            Check(g.State.Story?.Frieza?.Phase==PcFirstFriezaPhase.Battle&&g.State.Battle?.Encounter==83&&g.State.Battle.Enemies.Single().Id==53,"Original northern NPC contact starts script36/encounter53");
            Reject(g,s=>s.FirstFriezaField!.OriginX=-1);Reject(g,s=>s.FirstFriezaField!.WaitingOrder=[1,1]);Reject(g,s=>s.FirstFriezaField!.Opponent=new(){Id=53,Hp=1,MaxHp=500});Reject(g,s=>s.Battle!.Round=3);
            Reject(g,s=>s.FirstFriezaField=null);Reject(g,s=>s.Story!.Stage=PcStoryStage.NamekDende);
            if(variant==0)
            {
                // Explicit Gohan-KO component: a living Dende cannot bypass
                // map22's required-Gohan defeat rule or trigger Piccolo arrival.
                var defeated=PcSession.Restore(content,g.Save());defeated.State.Party[0].Hp=0;
                Step(defeated,s=>s.CommitRound([new(1,0,0,0)]));
                Check(defeated.State.Phase==PcPhase.Defeat&&defeated.State.Party[1].Hp>0&&defeated.State.Story!.Frieza!.Phase==PcFirstFriezaPhase.Battle&&defeated.State.FirstFriezaField!.Opponent is null,"Gohan KO retains actual defeat before the first-round story switch");
                File.WriteAllText(PcCapturePaths.State(content,output,"first-frieza-required-gohan-defeat"),defeated.Save());
            }
            var waiting=g.State.Party.Select(p=>p.Curve!.Value).ToArray();var preHp=g.State.Party[0].Hp;
            var card=Enumerable.Range(0,5).OrderByDescending(i=>g.State.Hand[i].Defense).First();Step(g,s=>s.CommitRound([new(0,card,0,0)]));rounds++;
            while(g.State.Battle is{} b&&b.EventCursor<b.Events.Count)Step(g,s=>s.AdvanceEvent());
            Check(g.State.Phase==PcPhase.Field&&g.State.Story!.Frieza!.Phase==PcFirstFriezaPhase.CaptionFadeOut&&g.State.FirstFriezaField!.Opponent is{Id:53,Hp:>0},"First completed round requests Piccolo withliving Frieza,noXP");
            Check(g.State.Party[0].Hp>g.State.Party[0].MaxHp/2&&g.State.Party[0].Hp<=preHp&&g.State.Party.Select(p=>p.Experience).SequenceEqual(xp),"First-round switch is independent of lowHP andpreserves actual battle resources");
            var after=g.State.Party.Select(p=>new{p.Curve,p.Hp,p.Ki,p.Experience,p.Level}).ToArray();
            var seen=new HashSet<PcFirstFriezaPhase>();
            void StoryUntil(Func<bool> end)
            {
                for(var i=0;!end();i++)
                {
                    Check(i<1400,"Native first-Frieza chapter progresses");var n=g.State.Story!.Frieza!;
                    if(variant==0&&seen.Add(n.Phase))
                    {Reject(g,s=>s.Story!.Frieza!.Timer=999);Reject(g,s=>s.Story!.Frieza!.Frame=9999);File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),$"first-frieza-{n.Phase}.rgba"),PcEarlyStoryRenderer.Render(g));}
                    if(n.Phase==PcFirstFriezaPhase.Fusion)Check(PcEarlyStoryRenderer.Render(g).SequenceEqual(n.FusionCadence==1?data.FirstFrieza.FusionFilm!.Pictures[data.FirstFrieza.FusionFilm.Frames[n.Frame]]:content.Pixels(data.FirstFrieza.FusionFrames[n.Frame])),"Fixed Piccolo fusion frame order");
                    if(g.State.Dialogue is not null){Step(g,s=>s.AdvanceDialogue());pages++;}else{Check(g.StoryNeedsTicks,"Timed first-Frieza continuation available");Step(g,s=>s.TickStory());}
                }
            }
            StoryUntil(()=>g.State.Story is null);
            Check((g.State.Map,g.State.X,g.State.Y,g.State.WorldPlayerGroup)==(22,2240,1256,2)&&g.State.FirstFriezaField!.Arrived,"Caption22/script38 original Piccolo field spawn");
            Check(g.State.Party[0] is{Curve:2,Level:37,Hp:537,Bp:190000,Experience:201000}&&g.State.Party[0].Ki==arrivalKi,"Original Piccolo restoration/fullhealing andactive-only BP replacement");
            Check(g.State.Party.Select(p=>p.Curve!.Value).SequenceEqual(new[]{2}.Concat(variant==1?new[]{3,4,5,6}:Array.Empty<int>()))&&g.State.Party.All(p=>p.Hp==p.MaxHp&&p.Ki==p.MaxKi&&!p.Unavailable),"Only source-selected existing unavailable records revived andordered");
            Check(Json(g.State.StoredParty.Where(p=>waiting.Contains(p.Curve!.Value)).OrderBy(p=>p.Curve).Select(p=>new{p.Curve,p.Hp,p.Ki,p.Experience,p.Level}))==Json(after.OrderBy(p=>p.Curve)),"Gohan/Dende waiting resources stored before revival,nohealing");
            if(variant==0)
            {
                var battle=PcSession.Restore(content,g.Save());Step(battle,s=>s.BeginBattle(65));
                Check(battle.State.Story is null&&battle.State.Battle?.Encounter==65&&battle.State.Party[0].Curve==2,"Piccolo free field permits an ordinary saved battle");
            }
            File.WriteAllText(PcCapturePaths.State(content,output,$"first-frieza-{variant}-piccolo-field"),g.Save());
            g.State.EncounterDelay=59;MoveTo(628,1136);Step(g,s=>s.ToggleFlight());Step(g,s=>s.Move(0,-1));
            if(variant==2)
            {
                // Explicit no-Piccolo component verifies original message253.
                var p=g.State.Party[0];g.State.Party=[JsonSerializer.Deserialize<PcFighter>(Json(g.State.StoredParty.Single(p=>p.Curve==1)))!];
                Step(g,s=>s.Talk());Check(g.State.Dialogue?.Script==253,"Nail warns a party without Piccolo");StoryUntil(()=>g.State.Story is null);g.State.Party=[p];
            }
            if(variant==3)
            {
                g.State.EncounterDelay=59;MoveTo(584,656);Step(g,s=>s.ToggleFlight());MoveTo(584,652,false);Step(g,s=>s.Move(0,-1));
                Check(g.State.Dialogue?.Script==258,"Skipping Nail reaches original Piccolo meeting");StoryUntil(()=>g.State.Story?.Frieza?.Phase==PcFirstFriezaPhase.NextBattleRequest);
                Check(!g.State.FirstFriezaField!.Fused&&g.State.Party[0].Curve==2,"Original nonfusion meeting keeps Piccolo leading");
            }
            else
            {
                Step(g,s=>s.Talk());Check(g.State.Dialogue?.Script==254,"Nail fusion conversation starts byordinary Talk");
                StoryUntil(()=>g.State.Story?.Frieza?.Phase==PcFirstFriezaPhase.NextBattleRequest);
                Check(g.State.FirstFriezaField!.Fused&&g.QuestFlag(154)&&g.QuestFlag(28),"Nail fusion receipt andretained Piccolo support flag");
                var p=g.State.StoredParty.Single(p=>p.Curve==2);Check(p is{Level:43,Hp:627,Bp:1001000,Experience:300000}&&p.Ki==arrivalKi+25&&p.MaxKi==arrivalKi+25,"Native38 parameter5 grants six original levels andsource fusion stats");
                Check(g.State.Party.Select(p=>p.Curve!.Value).SequenceEqual(returnedOrder)&&g.State.WorldPlayerGroup==1&&(g.State.X,g.State.Y)==(576,648),$"Native3A variant{variant}: ready{string.Join(',',g.State.Party.Select(p=>p.Curve))}, waiting{string.Join(',',waiting)}, group{g.State.WorldPlayerGroup}, pos{g.State.X},{g.State.Y}");
            }
            Check(Json(g.State.StoredParty.Single(p=>p.Curve==7))==vegeta&&Json(g.State.Inventory)==items&&Json(g.State.StoredParty.Single(p=>p.Curve==0))==goku&&Json(g.State.StoredParty.Single(p=>p.Curve==8))==nail&&Json(g.State.StoredGravityWins!)==gravity&&g.State.Zeni==zeni,"Stored Goku,Nail,gravity,items andZeni retained acrossfirst Frieza/fusion");
            Check(g.StoryNeedsTicks&&g.State.Story?.Frieza?.Phase==PcFirstFriezaPhase.NextBattleRequest,"Following script3A encounter53 request remains explicit,not fake victory/XP");
            Reject(g,s=>s.Story!.Frieza!.Frame=variant==3?165:0);Reject(g,s=>s.FirstFriezaField!.Opponent!.Id=54);
            Reject(g,s=>s.FirstFriezaField!.WaitingOrder=[99]);Reject(g,s=>s.FirstFriezaField!.ReviveOrder=[0]);
            File.WriteAllText(PcCapturePaths.State(content,output,$"first-frieza-{variant}-next-battle-request"),g.Save());
        }
        return [$"Independent first-Frieza/Piccolo chapter:4 saved fusion/roster/warning/skip routes,{ai} pure-source Frieza AI cases,25 original OAM/palette rasters,{rounds} actual first rounds,{movement} encounter-suppressed field controls,{data.FirstFrieza.FusionFilm?.Frames.Length??data.FirstFrieza.FusionFrames.Length} fixed fusion frames,{pages} dialogue confirmations,{guards} malformed guards and{futures} exact saved futures pass. Caption22 revives/heals only selected stored records;fusion parameter5 grants six levels andreturns waiting resources.","Retained assisted ancestors,explicit unavailable-human/source-Ki/no-Piccolo/Gohan-KO components andencounter suppression arenot earned full-campaign acceptance. Original transformation animation/Piccolo intervention,the rare pre-menu first victory/rewards,full presentation/audio/clock,input/RNG,remaining campaign andall53 acceptance remain open. No new package/player files/windows/audio devices;runtime usesno ROM/core."];
    }
}
