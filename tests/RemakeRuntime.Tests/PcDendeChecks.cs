using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
internal static class PcDendeChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var futures=0;var guards=0;var pages=0;var moviePages=0;var fullBags=0;var flightFrames=0;
        string Json(object x)=>JsonSerializer.Serialize(x);
        void Check(bool x,string why){if(!x)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action)
        {var save=g.Save();var clone=PcSession.Restore(content,save);Check(clone.Save()==save,"Dende canonical save");action(g);action(clone);Check(g.Save()==clone.Save(),"Exact Dende saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> change)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;change(s);try{PcSession.Restore(content,Json(s));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed Dende owner accepted");}
        var rasters=0;
        foreach(var group in new[]{17,19})
        {
            void Raster(string id,byte[] expected)
            {
                var image=content.Image(id);var pixels=content.Pixels(id);var actual=new byte[256*224*4];
                for(var yy=0;yy<image.Height;yy++)for(var xx=0;xx<image.Width;xx++)pixels.AsSpan((yy*image.Width+xx)*4,4).CopyTo(actual.AsSpan(((112-image.OriginY+yy)*256+128-image.OriginX+xx)*4,4));
                Check(actual.SequenceEqual(expected),"Dende player/streak/actor matches original OAM/palette raster:"+id);rasters++;
            }
            for(var pose=0;pose<25;pose++)foreach(var mirror in new[]{false,true})Raster(data.Dende.Player(group,pose,mirror),PcDendeReference.Raster(rom,group,pose,mirror));
            for(var facing=0;facing<4;facing++)Raster(data.Dende.Streak(group,facing),PcDendeReference.Raster(rom,group,0,streak:facing));
            if(group==17)for(var pose=0;pose<2;pose++)Raster(data.Dende.Actor(pose),PcDendeReference.Raster(rom,group,pose,actor:true));
        }
        // Unchanged pure source movement routines,not source CPU execution.
        foreach(var route in new[]{11,12})
        {
            var x=route==11?1920:1136;var y=route==11?888:2672;var facing=1;var cursor=new PcScriptedFlight();
            foreach(var expected in PcZarbonReturnReference.Route(rom,route,x,y,facing,0))
            {
                var done=cursor.Advance(data.Dende.Routes[route-11],out var dx,out var dy,out var next);x+=dx;y+=dy;if(next is{} f)facing=f;
                Check((x,y,facing,done)==(expected.X,expected.Y,expected.Facing,expected.Done)&&(done||(cursor.Stage,cursor.Segment,cursor.Remaining)==(expected.Stage,expected.Segments,expected.Remaining)),"Both Dende routes match original setup/movement/termination frames");flightFrames++;
            }
            Check((x,y)==(route==11?(1284,252):(1136,2480)),"Original Dende route destination");
        }
        foreach(var landing in new[]{false,true})foreach(var facing in Enumerable.Range(0,4))foreach(var parity in new[]{0,1})
        {
            var cursor=new PcFlightTransition{Landing=landing,Pose=data.StandingPoses[facing]};var tick=parity;
            foreach(var expected in PcZarbonReturnReference.Transition(rom,data,facing,landing,parity))
            {var done=cursor.Advance(data,facing,tick++);Check((cursor.Wait,cursor.Offset,cursor.Pose,done)==(expected.Wait,expected.Offset,expected.Pose,expected.Done)&&(done||cursor.Stage==expected.Stage),"Dende source takeoff/landing selectors and parity");flightFrames++;}
        }
        for(var variant=0;variant<11;variant++)
        {
            var g=PcSession.Restore(content,File.ReadAllText(PcCapturePaths.State(content,output,$"nail-{(variant>=9?1:Math.Min(variant,4))}-return-caption-request")));
            // Four explicit conversation components;these flag shapes are not
            // claimed as four earned whole-campaign playthroughs.
            if(variant>=5){g.State.Story!.Nail!.Prelude.OriginalRosterFlags=(g.State.Story.Nail.Prelude.OriginalRosterFlags&~8)|((variant&1)!=0?8:0);if((variant&1)!=0)g.State.StoryFlags.Add("quest:33");else g.State.StoryFlags.Remove("quest:33");if((variant&2)!=0)g.State.StoryFlags.Add("quest:7");else g.State.StoryFlags.Remove("quest:7");}
            if(variant==8){while(g.State.Inventory.Count<24)g.State.Inventory.Add(new(0,data.Items.Single(i=>i.Id==0).Attributes));}
            var bonus=g.QuestFlag(0);var clip=data.Dende.Variants[(bonus?1:0)|(g.QuestFlag(7)?2:0)];var full=variant==8;var beforeItems=g.State.Inventory.Select(i=>i.Id).ToList();var nail=Json(g.State.Story!.Nail!.Outcome!);var outcome=g.State.Story.Nail.Outcome!;var expectedOrder=g.State.Story.Nail.Prelude.ReadyOrder;
            var waiting=expectedOrder.Select(c=>JsonSerializer.Deserialize<PcFighter>(Json(g.State.StoredParty.Single(p=>(p.RosterIdentity??p.Curve)==c)))!).ToArray();
            foreach(var p in waiting){p.Status=p.StatusGate=p.ActionCursor=0;}
            var goku=Json(g.State.StoredParty.Single(p=>p.Curve==0));var gravity=Json(g.State.StoredGravityWins!);var hand=Json(g.State.Hand);var random=(g.State.AttackRandom,g.State.DefenseRandom);var zeni=g.State.Zeni;var timed=g.QuestFlag(152);var seen=new HashSet<PcDendePhase>();var frames=0;var pauses=0;
            Step(g,x=>x.TickStory());
            for(var steps=0;g.State.Story is not null;steps++)
            {
                Check(steps<3500,"Dende/Porunga returns ordinary field control");var n=g.State.Story.Dende!;
                if(variant==0&&seen.Add(n.Phase))
                {
                    Reject(g,s=>s.Story!.Dende!.Timer=999);Reject(g,s=>s.Story!.Dende!.Frame=9999);Reject(g,s=>s.X++);Reject(g,s=>s.Story!.Dende!.CardGranted=!n.CardGranted);Reject(g,s=>s.Story!.Dende!.Nail.RoundIndex=129);
                    File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),$"dende-{n.Phase}.rgba"),PcEarlyStoryRenderer.Render(g));
                }
                if(n.Phase==PcDendePhase.Talk)
                {var expected=g.QuestFlag(33)?g.QuestFlag(7)?313:311:g.QuestFlag(7)?312:250;Check(g.State.Dialogue?.Script==expected,"All four original Dende conversation branches");}
                if(n.Phase==PcDendePhase.Playback)
                {var picture=PcEarlyStoryRenderer.Render(g);
                    if(g.NamekStoryConfirmation&&data.Dende.SettledPages is{} complete&&complete.TryGetValue(clip.Frames[n.Frame],out var page))Check(picture.SequenceEqual(page),"Complete original Porunga page");
                    else Check(picture.AsSpan(0,256*224*4).SequenceEqual(content.Pixels(clip.Frames[n.Frame])),"Retained Porunga movie frame order");frames++;}
                if(g.State.Dialogue?.PendingGift is not null)
                {
                    Check(full&&n.Phase==PcDendePhase.Gift&&n.Frame==699&&!n.CardGranted,"Full bag retains the exact one-time Porunga receipt");
                    Reject(g,s=>s.Story!.Dende!.CardGranted=true);var slot=g.State.Inventory.FindIndex(i=>i.Id==0);Step(g,x=>x.ReplaceForGift(slot));beforeItems.RemoveAt(slot);fullBags++;
                }
                else if(g.State.Dialogue is not null){Step(g,x=>x.AdvanceDialogue());pages++;}
                else if(g.NamekStoryConfirmation){Check(!g.StoryNeedsTicks,"Complete Porunga pages wait for confirmation,including silent stage7");Step(g,x=>x.ContinueNamekStoryPage());moviePages++;pauses++;}
                else
                {
                    Check(g.StoryNeedsTicks,"Every non-dialogue Dende phase can progress");
                    if(steps%31==0||n.Transition is not null||n.Route?.Stage!=2)Step(g,x=>x.TickStory());else g.TickStory();
                }
                Check(Json(g.State.StoredParty.Single(p=>p.Curve==0))==goku&&Json(g.State.StoredGravityWins!)==gravity&&Json(g.State.Hand)==hand&&(g.State.AttackRandom,g.State.DefenseRandom)==random&&g.State.Zeni==zeni&&g.QuestFlag(0)==(g.State.Map==22?false:bonus),"Dende story preserves trained Goku,gravity,postfight hand/RNG,Zeni andNail bonus");
            }
            Check((g.State.Map,g.State.X,g.State.Y,g.State.Facing,g.State.Flying)==(22,1136,2480,1,false)&&g.State.PendingFieldScript is null,"Original map22/script35 ordinary field destination");
            Check(Json(g.State.Party)==Json(waiting),"Exact saved ready roster returns without healing or reconstructing fighters");
            Check(Json(g.State.StoredParty.Single(p=>p.Curve==8))==nail,"Scene-six prefix stores actual Nail victory/zero-HP defeat record");
            Check(g.State.Inventory.Select(i=>i.Id).SequenceEqual((bonus?beforeItems.Append(15):beforeItems))&&(!bonus||g.State.Inventory.Last().Attributes==(data.Items.Single(i=>i.Id==15).Attributes|1)),"Exactly one Porunga card,including original attributes andfullbag replacement");
            Check(Enumerable.Range(0,128).All(f=>g.QuestFlag(f)==(f is 25 or 26 or 27||f==29&&timed)),"Original scene-six quest bytes andtimed-cave memory");
            Check(pauses==clip.Pauses.Length&&frames==clip.Frames.Length,"All fixed cinematic frames andsixteen confirmations connected");
            File.WriteAllText(PcCapturePaths.State(content,output,$"dende-{variant}-field"),g.Save());_=PcSession.Restore(content,g.Save());
            var moved=g.Move(0,-1);Check(moved&&g.State.Story is null,"Native story releases ordinary field input");
        }
        return [$"Independent Dende/Porunga return:11 retained outcome/conditional/fullbag routes,{rasters} original sprite rasters,{flightFrames} pure-source movement frames,four conditional movies/9,11,14,16 pauses,{pages} dialogue confirmations,{moviePages} movie confirmations,{fullBags} fullbag replacement,{guards} malformed guards and{futures} exact saved futures pass. Native scene-six stores actual Nail result andrestores earned ready records;ordinary map22 field control returns.","The source-checked prior Dende fixture,controlled Nail outcomes andconversation flag components are assisted evidence,not earned full-campaign acceptance. No source CPU executes inPC checks/player. Global timing/audio/presentation,later Frieza/fusion/finale/endings andall53 acceptance remain unfinished;no new package orplayer files/windows/audio changes."];
    }
}
