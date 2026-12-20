using System.Reflection;
using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
internal static class PcBattleEffectChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var bank=content.Data.BattleArtwork?.Motion;
        if(bank?.Effects is not{} effects)return ["Legacy content has no physical effect textures; no effect acceptance claimed."];
        var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);var checks=0;var rasters=0;var frontFrames=0;var backFrames=0;
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);checks++;}
        foreach(var t in bank.Tracks.DistinctBy(t=>(t.Clip,t.Effects)))
        {
            var doneFront=false;var doneBack=false;var doneShadow=false;var chosen=effects[t.Effects!.Value];
            var original=PcPhysicalMotionReference.Build(source,t.Effect,t.Air,t.Enemy,t.Result,t.Flags,t.Strong,graphics,(frame,m,v,frontEnd,actorEnd,backEnd)=>
            {
                var f=chosen.Frames[frame];if(f.Front.Length>0)frontFrames++;if(f.Back.Length>0)backFrames++;
                void Raster(PcEffectSprite[] sprites,int begin,int end,string lane)
                {
                    var expected=PcBattleEffectReference.Layer(v,begin,end);var actual=new byte[256*128*4];PcBattleRenderer.RenderEffects(content,sprites,actual);
                    Check(actual.AsSpan().SequenceEqual(expected.AsSpan(40*256*4,128*256*4)),"Native physical texture layer matches original sprite priority,palette,flips,clipping and wrap:"+lane+"/"+t+"/"+frame);rasters++;
                }
                if(!doneShadow&&bank.Shadows is not null&&f.Shadows is{} shadow&&m.ReadWord(0x55)>backEnd)
                {
                    var expected=PcBattleEffectReference.Layer(v,backEnd,m.ReadWord(0x55));var actual=new byte[256*128*4];PcBattleRenderer.RenderShadows(content,bank.Clips[t.Clip].Frames[frame],shadow,0,21,actual);
                    Check(actual.AsSpan().SequenceEqual(expected.AsSpan(40*256*4,128*256*4)),"Native shadows match their original frame,source altitude and actor visibility:"+t+"/"+frame);rasters++;doneShadow=true;
                }
                if(!doneFront&&frontEnd>0){Raster(f.Front,0,frontEnd,"front");doneFront=true;}
                if(!doneBack&&backEnd>actorEnd){Raster(f.Back,actorEnd,backEnd,"back");doneBack=true;}
            });
            Check(original.Frames.SequenceEqual(bank.Clips[t.Clip].Frames)&&original.Cues.SequenceEqual(bank.Clips[t.Clip].Cues),"Materialized effects retain the motion/sound clock");
        }
        if(bank.Shadows is not null)for(var id=0;id<106;id++)foreach(var air in new[]{false,true})foreach(var distance in new[]{-8,0,8,16,24,32})
        {
            var f=new PcMotionFrame(64,112-distance,5,2,192,112,5,69,0,0,0,0,0,344,air?24:28);var actual=new byte[256*128*4];PcBattleRenderer.RenderShadows(content,f,new(true,true,false),id,21,actual);
            var expected=PcBattleEffectReference.ShadowAt(source,id,air,distance,64);
            Check(actual.AsSpan().SequenceEqual(expected.AsSpan(40*256*4,128*256*4)),"Native shadow style/altitude matches source for actor"+id+"/"+air+"/"+distance);rasters++;
        }
        Check(rasters>0&&frontFrames>0,"Source physical hit effects are exercised,not merely an empty optional catalogue");
        var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;game.BeginBattle(74);
        foreach(var enemy in game.State.Battle!.Enemies){enemy.Hp=1;enemy.Bp=1;enemy.Ki=0;}for(var i=0;i<5;i++)game.State.Hand[i]=new(8,8,0);
        game.CommitRound(game.PlanningPlayers.Select((p,c)=>new PcOrder(p,c,0,0)).ToArray());game.BeginBattlePresentation();
        var b=game.State.Battle;var p=b.Presentation!;var visual=b.PhysicalVisuals![p.Event];var tNow=bank.FindTrack(visual.Effect,visual.Air,p.EnemyAttacks,visual.Flags,visual.Strong,visual.Result)!;
        var track=effects[tNow.Effects!.Value];var visible=Array.FindIndex(track.Frames,f=>f.Front.Length+f.Back.Length>0);Check(visible>=0,"Actual committed battle has source hit effect placements");p.Frame=visible;
        var saved=game.Save();var restored=PcSession.Restore(content,saved);var pixels=PcBattleRenderer.Render(game);
        Check(pixels.SequenceEqual(PcBattleRenderer.Render(restored))&&game.Save()==saved,"An actual mid-effect save restores identical full battle pixels without changing gameplay");
        var retained=track.Frames[visible];try{track.Frames[visible]=new([],[]);Check(!pixels.SequenceEqual(PcBattleRenderer.Render(game)),"The actual host battle compositor visibly draws the materialized effects");}finally{track.Frames[visible]=retained;}
        Check(game.TickBattlePresentation()==restored.TickBattlePresentation()&&game.Save()==restored.Save(),"Mid-effect save resumes the same semantic future without applying damage twice");
        var root=PcCapturePaths.Root(content,output);File.WriteAllBytes(Path.Combine(root,"native-physical-hit.rgba"),pixels);File.WriteAllText(Path.Combine(root,"native-physical-hit.pcsave.json"),saved);
        var validate=typeof(PcBattleMotionData).GetMethod("Validate",BindingFlags.Static|BindingFlags.NonPublic)!;
        void Bad(Action alter,Action restore)
        {
            try{alter();try{validate.Invoke(null,[content.Data]);}catch(TargetInvocationException ex)when(ex.InnerException is InvalidDataException){checks++;return;}throw new InvalidOperationException("Malformed physical effects accepted");}finally{restore();}
        }
        var index=tNow.Effects;Bad(()=>tNow.Effects=-1,()=>tNow.Effects=index);Bad(()=>tNow.Effects=null,()=>tNow.Effects=index);
        var frames=track.Frames;Bad(()=>track.Frames=[],()=>track.Frames=frames);
        var sourceFrame=track.Frames[visible];var placement=sourceFrame.Front.FirstOrDefault()??sourceFrame.Back.First();
        Bad(()=>track.Frames[visible]=new([placement with {Image="missing"}],[]),()=>track.Frames[visible]=sourceFrame);
        Bad(()=>track.Frames[visible]=new([placement with {Image=null!}],[]),()=>track.Frames[visible]=sourceFrame);
        Bad(()=>track.Frames[visible]=new([placement with {X=65535}],[]),()=>track.Frames[visible]=sourceFrame);
        Bad(()=>track.Frames[visible]=new([placement with {Y=-1}],[]),()=>track.Frames[visible]=sourceFrame);
        if(bank.Shadows is{} shadows)
        {
            var styles=shadows.Styles;Bad(()=>shadows.Styles=[],()=>shadows.Styles=styles);
            var texture=shadows.Textures[0];Bad(()=>shadows.Textures[0]=texture with {OriginX=int.MaxValue},()=>shadows.Textures[0]=texture);
            var shadow=track.Frames[visible].Shadows;Bad(()=>track.Frames[visible].Shadows=null,()=>track.Frames[visible].Shadows=shadow);
        }
        return [$"Native physical effects:{checks} checks,{rasters} exact original sprite-layer rasters,{frontFrames} foreground/{backFrames} background frames,visible actual battle hit,saved full pixels/semantic futures and malformed effect/shadow-content guards. No CPU,audio device,window or player writes. Actor palette/fades,BG impact/projectile effects and complete battle/campaign acceptance remain open. Captures:{root}"];
    }
}
