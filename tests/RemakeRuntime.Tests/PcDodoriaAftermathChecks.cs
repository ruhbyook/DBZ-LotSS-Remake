using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeDataCompiler;

internal static class PcDodoriaAftermathChecks
{
    internal static object Run(PcContent content,byte[] rom,string audioPath,string report)
    {
        var checks=0;var futures=0;var pictures=0;var sourcePixels=0L;
        var output=report+".files";Directory.CreateDirectory(output);var source=new OriginalEffectData(rom);
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidOperationException(why);}
        PcSession Fixture(bool aftermath)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Map=9;g.State.X=384;g.State.Y=944;g.State.WorldPlayerGroup=1;
            g.State.Party=[PcFighter.Create(content.Data,9,1,20),new(){Id=84,Curve=12,RosterIdentity=12,Level=0,Hp=51,MaxHp=51,Ki=6,MaxKi=6,Bp=0}];
            g.State.StoredParty=[PcFighter.Create(content.Data,57,0,16)];
            g.State.StoryFlags.UnionWith(["quest:0","quest:3","quest:7","quest:24","quest:27","quest:29","quest:197"]);
            g.State.Story=new(){Stage=PcStoryStage.NamekDodoria,Dodoria=new(){Phase=aftermath?PcNamekDodoriaPhase.AftermathBoundary:PcNamekDodoriaPhase.EntryFade,OriginX=384,OriginY=944},Scene=new(){Kind=PcEarlySceneKind.NamekDodoria,Frames=aftermath?405:0}};
            return PcSession.Restore(content,g.Save());
        }
        var bank=new PcAudioBank(audioPath,deferSamples:true);PcAudioCues.ValidateGameBank(bank);
        var added=content.Data.FieldFlightAudioByMusic!["music-0-0C"].Commands.Single(c=>c.Command==14);
        var clip=bank.Clip(added.Parts.Single().Cue);Check(clip.Samples.Any(s=>s!=0)&&clip.LoopStart is null,"Original field explosion is audible finite PCM");
        var expectedCues=new[]{new PcMotionCue(0,128),new(66,46),new(126,174),new(134,49)};
        void Checkpoint(PcSession g,string name)
        {
            var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Canonical scene save:"+name);
            if(g.State.Story?.Dodoria is{Phase:PcNamekDodoriaPhase.Beam})
            {
                var legacy=JsonSerializer.Deserialize<PcSave>(saved)!;legacy.Story!.Dodoria!.BeamAudio=null;
                Check(PcSession.Restore(content,JsonSerializer.Serialize(legacy)).Save()==saved,"Old silent beam save acquires the original sound clock");
            }
            var image=PcEarlyStoryRenderer.Render(g);Check(PcEarlyStoryRenderer.Render(copy).AsSpan().SequenceEqual(image),"Saved picture:"+name);pictures++;
            var a=new PcAudioMixer(bank);var b=new PcAudioMixer(bank);var pa=new PcBattleAudioPlayback(bank,a);var pb=new PcBattleAudioPlayback(bank,b);
            a.SetMusic(PcAudioCues.ForSession(g));b.SetMusic(PcAudioCues.ForSession(copy));pa.Synchronize(g);pb.Synchronize(copy);
            var sa=new short[2048];var sb=new short[2048];a.Mix(sa);b.Mix(sb);Check(sa.AsSpan().SequenceEqual(sb),"Restored scene PCM:"+name);
            if(name is "beam-66" or "beam-134" or "post-blast")
            {
                var isolated=new PcAudioMixer(bank);var isolatedPlayback=new PcBattleAudioPlayback(bank,isolated);isolatedPlayback.Synchronize(g);
                var effectOnly=new short[2048];isolated.Mix(effectOnly);Check(effectOnly.Any(s=>s!=0),"Audible effect without background music:"+name);
            }
            if(g.State.Dialogue is null){var future=PcSession.Restore(content,saved);future.TickMotionAudioRelease();copy.TickMotionAudioRelease();future.TickStory();copy.TickStory();Check(future.Save()==copy.Save(),"Saved future:"+name);futures++;}
            File.WriteAllText(Path.Combine(output,name+".pcsave.json"),saved);File.WriteAllBytes(Path.Combine(output,name+".rgba"),image);
        }
        var blast=Fixture(false);var beamFrames=0;var explosionRequests=0;
        for(var frame=0;frame<389;frame++)
        {
            var n=blast.State.Story!.Dodoria!;
            if(n.Phase==PcNamekDodoriaPhase.Beam)
            {
                Check(n.BeamAudio is{ }&&n.BeamAudio.Frame==n.Timer&&n.BeamAudio.Runs.Single().Cues.SequenceEqual(expectedCues),"Beam requests follow original frame queue");
                Check(PcAudioCues.ForSession(blast)==(n.Timer==194?null:"music-2-01"),"Beam score and original stop");beamFrames++;
                if(n.Timer is 0 or 66 or 126 or 134 or 194){Checkpoint(blast,"beam-"+n.Timer);}
            }
            if(n.Phase==PcNamekDodoriaPhase.Explosions)Check(PcAudioCues.ForSession(blast)=="music-0-0C","Field music restored after program2 beam");
            blast.TickMotionAudioRelease();blast.TickStory();
        }
        Check(blast.State.Story!.Dodoria!.Phase==PcNamekDodoriaPhase.Dialogue,"Blast reaches its original returned dialogue");
        explosionRequests=blast.State.FieldFlightAudio!.History.Runs.SelectMany(r=>r.Cues).Count(c=>c.Command==14);
        Check(explosionRequests==16,"All16 source field explosions request program0/0E");Checkpoint(blast,"post-blast");
        var catchup=Fixture(false);for(var frame=0;frame<389;frame++)catchup.TickStory();
        var catchupRequests=catchup.State.FieldFlightAudio!.History.Runs.Where(r=>r.Cues.Any(c=>c.Command==14)).Select(r=>r.StartFrame).ToArray();
        Check(catchupRequests.Length==16&&catchupRequests.Zip(catchupRequests.Skip(1),(a,b)=>b-a).All(d=>d==8),"Catch-up picture ticks retain original eight-frame explosion spacing");
        var g=Fixture(true);var guard=0;
        while(g.State.Story!.GokuShip!.Phase!=PcGokuShipPhase.PlayerExit)
        {Check(++guard<500,"Bounded aftermath dialogue");if(g.State.Dialogue is not null)g.AdvanceDialogue();else g.TickStory();}
        var origin=g.State.Story.GokuShip!;var camera=PcFieldRenderer.Camera(g);var startY=g.State.Y;
        var clock=(int)(g.State.Ticks+(g.State.FrameCounterOffset??0));var route=PcGokuShipVisualReference.Exit(source,clock);
        for(var frame=0;frame<83;frame++)
        {
            g.TickStory();Check(g.State.Y==startY+route[frame].Y-896,"Original Gohan exit displacement");
            if(g.State.Story!.GokuShip!.Phase!=PcGokuShipPhase.PlayerExit)continue;
            Check(PcFieldRenderer.Camera(g)==camera,"Gohan exits a fixed shot");
            if(frame>=2)
            {
                var expected=PcSession.Restore(content,g.Save());expected.State.Story!.GokuShip!.Phase=PcGokuShipPhase.Pause;
                expected.State.LastMovedTick=(route[frame].Pose&1)==0?0:8;
                Check(PcFieldRenderer.Render(expected).AsSpan().SequenceEqual(PcFieldRenderer.Render(g)),"Source four-tick scripted walking pose");
            }
            if(frame is 7 or 31 or 79)Checkpoint(g,"gohan-exit-"+frame);
        }
        Check(g.State.Story!.GokuShip!.Phase==PcGokuShipPhase.CinematicOpening,"Exit connects to Goku departure");
        foreach(var window in Enumerable.Range(0,73))foreach(var farY in new[]{0,64,65535})
        {
            var d=new PcShipMotionState{Window=window,FarY=farY};var actual=PcGokuShipRenderer.RenderShip(g,d);var expected=PcGokuShipVisualReference.Ship(source,window,farY);
            if(!actual.AsSpan().SequenceEqual(expected)){File.WriteAllBytes(Path.Combine(output,"bad-actual.rgba"),actual);File.WriteAllBytes(Path.Combine(output,"bad-source.rgba"),expected);}
            Check(actual.AsSpan().SequenceEqual(expected),$"Original Goku OBJ pixels/window{window}/farY{farY}");sourcePixels+=256*224;
        }
        var departureViews=new HashSet<string>();
        guard=0;while(g.State.Story?.GokuShip?.Phase!=PcGokuShipPhase.ShipDialogue)
        {
            Check(++guard<2000,"Departure reaches Goku ship interior");
            if(g.State.Dialogue is not null)g.AdvanceDialogue();else g.TickStory();
            if(g.State.Story?.GokuShip is{} ship)
            {
                var label=$"goku-viewport-{ship.Phase}-{(ship.Phase==PcGokuShipPhase.CinematicLaunch?ship.Motion!.Stage:0)}";
                if(departureViews.Add(label))Checkpoint(g,label);
            }
        }
        Check(g.State.Map==62&&g.State.Party.Single().Curve==0,"Goku enters his own ship");Checkpoint(g,"goku-ship-interior");
        var result=new{Passed=true,Checks=checks,SavedFutures=futures,Pictures=pictures,BeamFramesObserved=beamFrames,ExplosionRequests=explosionRequests,SourceSpritePixels=sourcePixels,AssistedComponentFixtures=true,FullEarnedCampaign=false,NoGameWindow=true,NoAudioDevice=true};
        File.WriteAllText(report,JsonSerializer.Serialize(result));return result;
    }
}
