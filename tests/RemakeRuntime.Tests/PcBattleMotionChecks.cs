using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
internal static class PcBattleMotionChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        if(content.Data.BattleArtwork?.Motion is not{} bank)return ["Legacy content has no source physical motion catalogue; no movement/camera acceptance claimed."];
        var source=new OriginalEffectData(rom);var checks=0;var clocks=0;var choices=0;var rasters=0;
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);checks++;}
        foreach(var flags in content.Data.BattleArtwork.MapFlags.Distinct())foreach(var air in new[]{false,true})foreach(var level in new[]{1,6,7,24,47,48,60})for(var card=0;card<9;card++)foreach(var random in new[]{0,1,3,128,255})foreach(var power in new[]{100,20000,16000000})
        {
            var original=PcPhysicalMotionReference.Select(source,level,card,random,air,flags,power,power==100?200:1000);
            Check(bank.SelectEffect(level,card,random,air,flags,original.Power,original.OpposingPower)==original.Effect,"Native level/card/air/flags/power animation selector matches the qualified pure original selector without RNG draws");choices++;
        }
        var graphics=new OriginalBattleGraphics(rom);
        foreach(var t in bank.Tracks)
        {
            var original=PcPhysicalMotionReference.Build(source,t.Effect,t.Air,t.Enemy,t.Result,t.Flags,t.Strong,graphics);var native=bank.Clips[t.Clip];
            Check(native.Frames.SequenceEqual(original.Frames)&&native.Cues.SequenceEqual(original.Cues),"Resolved physical movement/pose/camera and sound-request frames match their full pure source producer");clocks+=native.Frames.Length;
            Check(bank.Find(t.Effect,t.Air,t.Enemy,t.Flags,t.Strong,t.Result)==t.Clip,"Physical context resolves its exact supported clip");
        }
        var pixels=new byte[256*128*4];
        for(var arena=0;arena<20;arena++)foreach(var mask in new[]{4,8,12})foreach(var scroll in new[]{0,239,65535})
        {
            var f=new PcMotionFrame(64,112,5,2,192,112,5,69,0,0,scroll,scroll,scroll+5,scroll+344,mask);
            PcBattleRenderer.RenderBackdrop(content,arena,f,pixels);var reference=PcPhysicalMotionReference.Backdrop(source,arena,f);
            Check(pixels.AsSpan().SequenceEqual(reference.AsSpan(40*256*4,128*256*4)),$"Native full planes retain source wrapping,transparency,palette and BG priority:arena{arena}/mask{mask}/scroll{scroll}");rasters++;
        }
        var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;game.BeginBattle(74);
        foreach(var e in game.State.Battle!.Enemies){e.Hp=1;e.Bp=1;e.Ki=0;}for(var i=0;i<5;i++)game.State.Hand[i]=new(8,8,0);
        game.CommitRound(game.PlanningPlayers.Select((p,c)=>new PcOrder(p,c,0,0)).ToArray());
        Check(game.State.Battle.PhysicalVisuals?.Count>0,"A committed native round retains its actual source physical choices");
        game.BeginBattlePresentation();Check(game.State.Battle.Presentation!.MotionClip.HasValue,"New ordinary physical events use source movement rather than generic staging");
        void Bad(Action<JsonNode> alter)
        {
            var json=JsonNode.Parse(game.Save())!;alter(json);
            try{PcSession.Restore(content,json.ToJsonString());}catch(InvalidDataException){checks++;return;}
            throw new InvalidOperationException("Invalid source motion save accepted");
        }
        Bad(j=>j["Battle"]!["Presentation"]!["MotionClip"]=int.MaxValue);
        Bad(j=>j["Battle"]!["Presentation"]!["PoseTimeline"]=true);
        Bad(j=>j["Battle"]!["PhysicalVisuals"]!["0"]!["Effect"]=99);
        var visual=game.State.Battle.PhysicalVisuals![game.State.Battle.EventCursor];
        var sourceLength=PcPhysicalMotionReference.Build(source,visual.Effect,visual.Air,game.State.Battle.Events[game.State.Battle.EventCursor].EnemyActor,visual.Result,visual.Flags,visual.Strong,graphics).Frames.Length;
        var copy=PcSession.Restore(content,game.Save());var before=game.Save();var reusable=new byte[256*128*4];
        Check(ReferenceEquals(PcBattleRenderer.Render(game,buffer:reusable),reusable)&&reusable.SequenceEqual(PcBattleRenderer.Render(copy))&&game.Save()==before,"The actual host can reuse its battle surface without changing state or pixels");
        var root=PcCapturePaths.Root(content,output);var frameCount=game.State.Battle.Presentation.Frames;
        for(var frame=0;game.BattlePresentationActive;frame++)
        {
            if(frame%12==0)File.WriteAllBytes(Path.Combine(root,$"source-motion-{frame:000}.rgba"),PcBattleRenderer.Render(game));
            var restored=PcSession.Restore(content,game.Save());Check(PcBattleRenderer.Render(game).SequenceEqual(PcBattleRenderer.Render(restored)),"Saved source motion resumes the same pixels");
            var a=game.TickBattlePresentation();var b=restored.TickBattlePresentation();Check(a==b&&game.Save()==restored.Save(),"Saved source motion resumes the same semantic future");
        }
        Check(frameCount==sourceLength,"The committed actual context uses its complete source timing rather than a fixed PC duration");
        return [$"Native source physical motion:{checks} checks,{choices} selector comparisons,{clocks} resolved source frames,{rasters} exact scrolling background rasters and actual native saved event playback. Source track actor motion/camera/poses and sound requests are connected; impact/marker/projectile graphics,attack sound playback,unresolved source contexts and full campaign acceptance remain incomplete. Capture directory:{root}"];
    }
}
