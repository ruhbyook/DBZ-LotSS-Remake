using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcSpacecraftBackgroundChecks
{
    internal static object Run(PcContent content,string fixtures,string report)
    {
        var output=report+".files";Directory.CreateDirectory(output);
        var cases=new List<object>();var pictures=0;var futures=0;var transparentSky=0;var nearStars=0;var shipPixels=0;
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);}
        byte[] Render(PcSession g)=>g.State.Story!.GokuShip is null?PcNamekJourneyRenderer.Render(g):PcGokuShipRenderer.Render(g);
        void SavedPicture(PcSession g,string name)
        {
            var before=g.Save();var picture=Render(g);var restored=PcSession.Restore(content,before);
            Check(g.Save()==before,"Rendering must not change flight state");
            Check(Render(restored).AsSpan().SequenceEqual(picture),"Restored flight picture differs");
            for(var i=0;i<8;i++){g.TickStory();restored.TickStory();}
            Check(g.Save()==restored.Save(),"Restored flight continuation differs");futures++;
            // Keep the pre-tick checkpoint for installed resume checks.
            File.WriteAllBytes(Path.Combine(output,name+".rgba"),picture);
            File.WriteAllText(Path.Combine(output,name+".pcsave.json"),before);
            pictures++;
        }
        void Layers(PcSession g,string label)
        {
            var n=g.State.Story!;var isGoku=n.GokuShip is not null;
            var d=isGoku?n.GokuShip!.Motion!:n.Namek!.Motion!;
            var arrival=!isGoku&&n.Scene!.Kind==PcEarlySceneKind.NamekShipArrival;
            var groundId=isGoku?content.Data.GokuShip.DepartureGround:arrival?content.Data.NamekJourney.ArrivalImage:content.Data.NamekJourney.DepartureImage;
            var onGround=arrival?d.Landed:d.Stage<4;var image=Render(g);
            var ground=content.Image(groundId);var gp=content.Pixels(groundId);
            var near=content.Image(content.Data.NamekJourney.SpaceNearImage!);var np=content.Pixels(near.Id);
            var objects=isGoku?PcGokuShipRenderer.RenderShip(g,d):PcNamekJourneyRenderer.RenderShip(g);
            // Background assertions exclude the actual body and shadow masks.
            for(var y=0;y<224;y++)for(var x=0;x<256;x++)
            {
                var p=(y*256+x)*4;if(objects[p+3]!=0)continue;
                var q=(((y+1+d.FarY)%ground.Height)*ground.Width+(x+d.FarX)%ground.Width)*4;
                var s=(((y+1+d.NearY)%near.Height)*near.Width+(x+d.NearX)%near.Width)*4;
                if(onGround&&gp[q+3]==0&&(!arrival||np[s+3]==0))
                {Check(image.AsSpan(p,3).SequenceEqual(gp.AsSpan(0,3)),label+": transparent ground cell revealed black/stars");transparentSky++;}
                if(!onGround&&np[s+3]!=0)
                {Check(image.AsSpan(p,4).SequenceEqual(np.AsSpan(s,4)),label+": near star overwritten by far plane");nearStars++;}
            }
            var frame=isGoku&&content.Data.GokuShip.Frames.Length>0?content.Data.GokuShip.Frames[content.Data.GokuShip.FrameByWindow[d.Window>>1]]:null;
            var ship=content.Image(frame?.Image??content.Data.NamekJourney.ShipImage);var sp=content.Pixels(ship.Id);var anchorX=frame?.X??132;var anchorY=frame?.Y??100;
            for(var y=0;y<ship.Height;y++)for(var x=0;x<ship.Width;x++)
            {var p=(y*ship.Width+x)*4;if(sp[p+3]==0)continue;var at=((anchorY-ship.OriginY+y)*256+anchorX-ship.OriginX+x)*4;Check(image.AsSpan(at,4).SequenceEqual(sp.AsSpan(p,4)),label+": ship anchor changed");shipPixels++;}
        }
        PcSession GokuFixture()
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Map=9;g.State.X=336;g.State.Y=896;g.State.WorldPlayerGroup=1;
            g.State.Party=[PcFighter.Create(content.Data,9,1,20),new(){Id=84,Curve=12,RosterIdentity=12,Level=0,Hp=51,MaxHp=51,Ki=6,MaxKi=6,Bp=0}];
            g.State.StoredParty=[PcFighter.Create(content.Data,57,0,16)];
            g.State.StoryFlags.UnionWith(["quest:0","quest:3","quest:7","quest:24","quest:27","quest:29","quest:197"]);
            g.State.Story=new(){Stage=PcStoryStage.NamekDodoria,Dodoria=new(){Phase=PcNamekDodoriaPhase.AftermathBoundary,OriginX=336,OriginY=896},Scene=new(){Kind=PcEarlySceneKind.NamekDodoria,Frames=405}};
            g=PcSession.Restore(content,g.Save());var ticks=0;
            while(g.State.Story?.GokuShip?.Phase!=PcGokuShipPhase.CinematicLaunch)
            {Check(++ticks<1000,"Goku launch not reached");if(g.State.Dialogue is not null)g.AdvanceDialogue();else g.TickStory();}
            return g;
        }
        var first=PcSession.LoadSave(content,File.ReadAllText(Path.Combine(fixtures,"journey-NamekShipDeparture-2.pcsave.json")));first.State.TestAssisted=true;
        var goku=GokuFixture();
        foreach(var (route,g) in new[]{("namek",first),("goku",goku)})
        {
            foreach(var d in new[]{new PcShipMotionState{Stage=1,FarX=4,FarY=107,Window=47},new PcShipMotionState{Stage=2,FarY=64,Window=24},new PcShipMotionState{Stage=3,FarY=65535,Window=23},new PcShipMotionState{Stage=3,FarY=65512,Window=0},new PcShipMotionState{Stage=10,NearX=64,FarX=32,Window=0},new PcShipMotionState{Stage=14,NearX=65535,NearY=65535,FarX=65535,FarY=65535,Window=0}})
            {
                if(route=="goku")g.State.Story!.GokuShip!.Motion=d;else g.State.Story!.Namek!.Motion=d;
                var label=route+"-stage"+d.Stage+"-window"+d.Window;Layers(g,label);SavedPicture(g,label);
            }
        }
        foreach(var step in new[]{0,2,4})
        {
            var g=PcSession.LoadSave(content,File.ReadAllText(Path.Combine(fixtures,$"journey-NamekShipArrival-{step}.pcsave.json")));g.State.TestAssisted=true;
            var d=g.State.Story!.Namek!.Motion!;
            if(step!=4)Layers(g,"arrival"+step); // Step4 is the existing scene fade.
            SavedPicture(g,"arrival"+step);
        }
        // Play connected departure routes through their actual motion ticks;
        // sampled save boundaries above are declared component assistance.
        foreach(var (route,start) in new[]{("namek",PcSession.LoadSave(content,File.ReadAllText(Path.Combine(fixtures,"journey-NamekShipDeparture-2.pcsave.json")))),("goku",GokuFixture())})
        {
            var g=start;var ticks=0;var rendered=0;
            while(route=="goku"?g.State.Story?.GokuShip?.Motion is not null:g.State.Story?.Scene?.Kind==PcEarlySceneKind.NamekShipDeparture)
            {
                Check(++ticks<2500,"Flight did not reach next scene");
                if(ticks%16==0){_=Render(g);pictures++;rendered++;}
                if(g.State.Dialogue is not null)g.AdvanceDialogue();else g.TickStory();
            }
            cases.Add(new{Route=route,Ticks=ticks,Rendered=rendered,ReachedNextScene=true});
        }
        Check(transparentSky>0&&nearStars>0&&shipPixels>0,"Real content did not exercise holes/stars/ship");
        var result=new{Passed=true,Scope="Native flight background transparency/layering, source-qualified fixed ship anchor, read-only rendering and saved continuations. Assisted fixtures; not whole-film SNES pixel/audio parity or an earned campaign.",Cases=cases,Pictures=pictures,SavedFutures=futures,TransparentSkyPixels=transparentSky,NearStarPixels=nearStars,ShipPixels=shipPixels};
        File.WriteAllText(report,JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return result;
    }
}
