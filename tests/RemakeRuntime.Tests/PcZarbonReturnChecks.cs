using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
internal static class PcZarbonReturnChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var data=content.Data;var futures=0;var transitions=0;var routes=0;var pixels=0;
        void Check(bool v,string why){if(!v)throw new InvalidOperationException(why);}
        void Step(PcSession g,Action<PcSession> action)
        {var save=g.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Return canonical save");action(g);action(copy);Check(copy.Save()==g.Save(),"Return exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> edit)
        {var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(s);try{PcSession.Restore(content,JsonSerializer.Serialize(s));}catch(InvalidDataException){return;}throw new InvalidOperationException("Malformed Zarbon return accepted");}
        void Until(PcSession g,Func<bool> done,int limit=4096)
        {var i=0;while(!done()){Check(++i<limit,"Zarbon return did not terminate");if(g.State.Dialogue is not null)Step(g,x=>x.AdvanceDialogue());else Step(g,x=>x.TickStory());}}
        string Resources(PcSession g)=>JsonSerializer.Serialize(new{g.State.Party,g.State.StoredParty,g.State.Inventory,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom});
        foreach(var facing in Enumerable.Range(0,4))foreach(var landing in new[]{false,true})foreach(var clock in new[]{0,1,8,16})
        {
            var actual=new PcFlightTransition{Landing=landing,Pose=data.StandingPoses[facing]};var expected=PcZarbonReturnReference.Transition(rom,data,facing,landing,clock);
            for(var i=0;i<expected.Length;i++)
            {var done=actual.Advance(data,facing,clock+i);var e=expected[i];Check(done==e.Done&&actual.Wait==e.Wait&&actual.Offset==e.Offset&&actual.Pose==e.Pose&&(done||actual.Stage==e.Stage),$"Native takeoff/landing exact stage/wait/pose/offset facing{facing}/landing{landing}/clock{clock}/frame{i}");transitions++;}
        }
        var g=PcSession.Restore(content,File.ReadAllText(PcCapturePaths.State(content,output,"zarbon-return-flight-request")));Check(g.StoryNeedsTicks&&g.State.Story?.Zarbon?.Phase==PcZarbonPhase.FlightRequest,"Saved actual post-Zarbon request resumes independently");
        var resources=Resources(g);var originX=g.State.X;var originY=g.State.Y;var originFacing=g.State.Facing;
        Until(g,()=>g.State.Story!.Zarbon!.Return?.Phase==PcZarbonReturnPhase.FirstTakeoff);
        Check(g.State.X==originX&&g.State.Y==originY&&!g.State.Flying&&Resources(g)==resources&&g.State.Story!.Zarbon!.Return!.FirstObjectRemoved,"Sixteen-tick wait removes only source first field object");
        Reject(g,s=>s.Story!.Zarbon!.Return!.Timer=1);Reject(g,s=>s.Story!.Zarbon!.Return!.FirstObjectRemoved=false);Reject(g,s=>s.Story!.Zarbon!.Return!.Transition!.Stage=3);Reject(g,s=>s.Flying=true);
        Until(g,()=>g.State.Story!.Zarbon!.Return!.Phase==PcZarbonReturnPhase.FirstFlight);
        Check(g.State.X==originX&&g.State.Y==originY&&g.State.Flying&&Resources(g)==resources,"Native09 takeoff preserves actual player position and all resources");
        void Flight(int index)
        {
            var beforeDispatch=(g.State.X,g.State.Y,g.State.Facing);
            while(g.State.Story!.Zarbon!.Return!.DispatchTicks>0)Step(g,x=>x.TickStory());
            Check((g.State.X,g.State.Y,g.State.Facing)==beforeDispatch,"Flight dispatcher retains the prepared player before reading the route");
            var expected=PcZarbonReturnReference.Route(rom,index==0?8:9,g.State.X,g.State.Y,g.State.Facing,(int)g.State.Ticks);
            for(var i=0;i<expected.Length;i++)
            {
                Step(g,x=>x.TickStory());var e=expected[i];var path=g.State.Story!.Zarbon!.Return!.Route;
                Check((g.State.X,g.State.Y,g.State.Facing)==(e.X,e.Y,e.Facing),"Every actual flight-route player position/facing matches unchanged source segment routine");
                Check(e.Done?path is null:path is not null&&(path.Stage,path.Segment,path.Remaining)==(e.Stage,e.Segments,e.Remaining),"Every actual flight-route stage/segment/countdown matches source");routes++;
                if(index==0&&g.State.X==1500&&path is not null)
                {
                    var savedClock=g.State.Ticks;
                    foreach(var clock in new[]{0,1,8,9,16,17})
                    {
                        g.State.Ticks=clock;var actual=PcFieldRenderer.Render(g);var source=PcZarbonReturnReference.PlayerField(rom,data,g.State,unchecked((byte)clock));
                        for(var y=56;y<152;y++)for(var x=104;x<152;x++)
                        {
                            if(actual.AsSpan((y*256+x)*4,4).SequenceEqual(source.AsSpan((y*256+x)*4,4)))continue;
                            var root=PcCapturePaths.Root(content,output);File.WriteAllBytes(Path.Combine(root,"flight-pixel-actual.rgba"),actual);File.WriteAllBytes(Path.Combine(root,"flight-pixel-reference.rgba"),source);File.WriteAllText(Path.Combine(root,"flight-pixel.pcsave.json"),g.Save());
                            throw new InvalidOperationException($"Actual flight raster mismatch clock{clock}/pixel{x},{y}/actual{Convert.ToHexString(actual.AsSpan((y*256+x)*4,4))}/source{Convert.ToHexString(source.AsSpan((y*256+x)*4,4))}/capture{root}");
                        }
                        pixels++;
                    }
                    g.State.Ticks=savedClock;File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),"zarbon-return-flight.rgba"),PcFieldRenderer.Render(g));
                }
            }
        }
        Reject(g,s=>s.Story!.Zarbon!.Return!.Route!.Segment=6);Reject(g,s=>s.X++);Flight(0);
        Check(g.State.X==originX+1820&&g.State.Y==originY+1688&&g.State.Story!.Zarbon!.Return!.Phase==PcZarbonReturnPhase.Landing,"Actual path08 reaches source2676/2672 before landing");
        Until(g,()=>g.State.Story!.Zarbon!.Return!.BulmaOpeningTicks==1);
        Check(g.State.Dialogue is null&&g.StoryNeedsTicks&&!g.State.Flying,"Landing retains the message dispatcher before opening Bulma's window");
        Reject(g,s=>s.Story!.Zarbon!.Return!.BulmaOpeningTicks=13);
        Reject(g,s=>s.Story!.Zarbon!.Return!.DispatchTicks=1);
        Until(g,()=>g.State.Dialogue?.Script==238);
        Check(!g.State.Flying&&Resources(g)==resources,"Actual native0A landing/Bulma238 preserves earned stats/items/RNG");File.WriteAllText(PcCapturePaths.State(content,output,"zarbon-bulma"),g.Save());File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),"zarbon-bulma.rgba"),PcFieldRenderer.Render(g));
        Reject(g,s=>s.Dialogue!.Script=237);Reject(g,s=>s.Story!.Zarbon!.Return!.SilentTravel=true);
        Until(g,()=>g.State.Story!.Zarbon!.Return!.Phase==PcZarbonReturnPhase.BeforeSecondFlight);Check(g.State.Story!.Zarbon!.Return!.SilentTravel&&Resources(g)==resources,"Actual Bulma acknowledgment sets only the source silent-travel latch");
        Until(g,()=>g.State.Story!.Zarbon!.Return!.Phase==PcZarbonReturnPhase.SecondFlight);Flight(1);
        Check(g.State.X==originX+1820&&g.State.Y==originY+1908&&!g.State.Flying&&Enumerable.Range(24,8).All(g.QuestFlag)&&Resources(g)==resources,"Actual path09 adds220Y,writes source173FF and clears flight without touching resources");
        File.WriteAllText(PcCapturePaths.State(content,output,"zarbon-relocation-request"),g.Save());Reject(g,s=>s.StoryFlags.Remove("quest:31"));
        Until(g,()=>g.State.Story!.Zarbon!.Return!.Phase==PcZarbonReturnPhase.FieldFade);
        Check(g.State.Map==16&&g.State.X==2176&&g.State.Y==896&&g.State.WorldPlayerGroup==1&&!g.State.Flying,"Native26 scene00 relocation includes actual active-script player-high-byte increment");
        var afterReload=Resources(g);Reject(g,s=>s.X=1920);Reject(g,s=>s.Story!.Zarbon!.Return!.Timer=33);
        Until(g,()=>g.State.Story!.Zarbon!.Return!.Phase==PcZarbonReturnPhase.PodFlight);
        for(var i=1;i<=96;i++)
        {
            Step(g,x=>x.TickStory());Check(g.State.Story!.Zarbon!.Return!.PodOffset==i*2&&Resources(g)==afterReload,"Native27 moves all five pods two pixels per frame without changing party/resources");
            if(i==48)File.WriteAllBytes(Path.Combine(PcCapturePaths.Root(content,output),"zarbon-five-pods.rgba"),PcFieldRenderer.Render(g));
        }
        Check(g.State.Story!.Zarbon!.Return!.Phase==PcZarbonReturnPhase.ArrivalSceneRequest&&g.StoryNeedsTicks&&g.State.Map==16,"Actual center pod896 threshold requests scene08/tag08 without skipping playback");
        Reject(g,s=>s.Story!.Zarbon!.Return!.PodOffset=190);File.WriteAllText(PcCapturePaths.State(content,output,"namek-five-pod-scene-request"),g.Save());
        var pod=content.Image(data.Zarbon.Return.Pod);var bytes=content.Pixels(pod.Id);var canvas=new byte[256*224*4];
        for(var y=0;y<pod.Height;y++)for(var x=0;x<pod.Width;x++){var at=(y*pod.Width+x)*4;if(bytes[at+3]!=0)bytes.AsSpan(at,4).CopyTo(canvas.AsSpan(((112-pod.OriginY+y)*256+128-pod.OriginX+x)*4,4));}
        Check(canvas.SequenceEqual(PcZarbonReference.ActorPixels(rom,5,2,1,pod:true)),"Actual pod image matches unchanged pure source layout/OAM decoder");
        return [$"Independent Zarbon aftermath:{transitions} source takeoff/landing frames,{routes} source route frames,{pixels} player/streak/shadow raster samples and{futures} canonical saved futures pass. Actual wait/object removal,two flights,landing/Bulma238,173FF,source relocation/field cleanup and five-pod native27 reach the real scene08 request.","Assisted predecessor/component fixtures do not establish earned uninterrupted campaign acceptance. Scene08 playback/return,following ship/day/Ginyu story,exact global fade/camera/input/audio/RNG/clock cadence,other venues/combat/items,later Namek/finale/endings and PC parity remain unfinished."];
    }
}
