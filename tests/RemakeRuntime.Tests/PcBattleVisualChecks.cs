using System.Text.Json;
using System.Reflection;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
internal static class PcBattleVisualChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        var bank=content.Data.BattleArtwork?.Motion;if(bank?.Visuals is not{} visuals)return ["Legacy content has no materialized impact/fade tracks; no acceptance claimed."];
        var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);var checks=0;var rasters=0;var fadeRasters=0;var impactRasters=0;var saved=0;var masks=new HashSet<byte>();
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);checks++;}
        var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;game.BeginBattle(74);
        foreach(var enemy in game.State.Battle!.Enemies){enemy.Hp=1;enemy.Bp=1;enemy.Ki=0;}for(var i=0;i<5;i++)game.State.Hand[i]=new(8,8,0);
        game.CommitRound(game.PlanningPlayers.Select((p,c)=>new PcOrder(p,c,0,0)).ToArray());var b=game.State.Battle!;var root=PcCapturePaths.Root(content,output);var captures=0;
        foreach(var t in bank.Tracks.DistinctBy(t=>(t.Clip,t.Visuals)))
        {
            var frames=visuals.Clips[t.Visuals!.Value].Frames;var reference=new PcBattleVisualReference();var palette=new PcBattlePaletteSampler(source);var sampled=new HashSet<int>();
            b.Presentation=null;b.Events[0]=b.Events[0] with {EnemyActor=t.Enemy,Missed=t.Result==0};b.EventCursor=0;
            b.PhysicalVisuals![0]=new(t.Effect,t.Result,t.Flags,t.Air,t.Strong,0,21);game.BeginBattlePresentation();
            PcPhysicalMotionReference.Build(source,t.Effect,t.Air,t.Enemy,t.Result,t.Flags,t.Strong,graphics,(frame,m,v,front,actors,back)=>
            {
                var f=frames[frame];var faded=f.LeftColumns!=255||f.RightColumns!=255;var impact=(m.ReadByte(0xB0)&2)!=0;
                if(!faded&&!impact)return;var category=faded?1000+f.LeftColumns*256+f.RightColumns:0;if(!sampled.Add(category))return;
                masks.Add(f.LeftColumns);masks.Add(f.RightColumns);b.Presentation!.Frame=frame;
                var active=t.Enemy?21:0;var oldStyle=visuals.PaletteStyles[active];
                var colors=palette.Current??Enumerable.Range(0,visuals.StyleCount).Select(_=>v.Cgram.Slice(64,64).ToArray()).ToArray();
                foreach(var style in impact?Enumerable.Range(0,visuals.StyleCount):new[]{(int)oldStyle})
                {
                    try
                    {
                        visuals.PaletteStyles[active]=(byte)style;var expected=reference.ReferenceScene(m,v,colors[style],f.Fills[style] is not null);var actual=PcBattleRenderer.Render(game,includeTerrain:false);
                        if(!actual.SequenceEqual(expected)){File.WriteAllBytes(Path.Combine(root,"failed-native.rgba"),actual);File.WriteAllBytes(Path.Combine(root,"failed-original.rgba"),expected);throw new InvalidOperationException("Native impact/fighter/fade depth composition differs from original:"+t+"/frame"+frame+"/style"+style+";captures:"+root);}
                        checks++;rasters++;if(faded)fadeRasters++;if(impact)impactRasters++;
                    }
                    finally{visuals.PaletteStyles[active]=oldStyle;}
                }
                if(captures<6&&impact)
                {
                    var before=game.Save();var copy=PcSession.Restore(content,before);Check(PcBattleRenderer.Render(game).SequenceEqual(PcBattleRenderer.Render(copy))&&before==game.Save(),"Impact/fade rendering is saved and presentation-only");saved++;
                    File.WriteAllBytes(Path.Combine(root,"native-impact-"+captures+".rgba"),PcBattleRenderer.Render(game));File.WriteAllText(Path.Combine(root,"native-impact-"+captures+".pcsave.json"),before);captures++;
                }
            },observeWrites:reference.Writes,observePalette:palette.Tick);
        }
        foreach(var id in Enumerable.Range(0,106))Check(visuals.PaletteStyles[id]==new PcBattlePaletteSampler(source).Style(id),"Fighter impact color selection is the actual original family/identity rule");
        var guardedRasters=0;
        foreach(var id in new[]{40,41,42,43,44,45})foreach(var t in bank.Tracks.Where(t=>visuals.Clips[t.Visuals!.Value].Frames.Any(f=>f.LeftGuarded||f.RightGuarded)).DistinctBy(t=>(t.Effect,t.Air,t.Enemy)).Take(8))
        {
            var reference=new PcBattleVisualReference();var sampled=new HashSet<int>();
            b.Presentation=null;b.Events[0]=b.Events[0] with {EnemyActor=t.Enemy,Missed=t.Result==0};b.EventCursor=0;b.PhysicalVisuals![0]=new(t.Effect,t.Result,t.Flags,t.Air,t.Strong,0,id);game.BeginBattlePresentation();
            var original=PcPhysicalMotionReference.Build(source,t.Effect,t.Air,t.Enemy,t.Result,t.Flags,t.Strong,graphics,(frame,m,v,front,actors,back)=>
            {
                var f=visuals.Clips[t.Visuals!.Value].Frames[frame];if(!f.LeftGuarded&&!f.RightGuarded||!sampled.Add(f.LeftColumns*256+f.RightColumns))return;
                b.Presentation!.Frame=frame;var expected=reference.ReferenceScene(m,v,v.Cgram.Slice(64,64).ToArray(),f.Fills[visuals.PaletteStyles[t.Enemy?id:0]] is not null);var actual=PcBattleRenderer.Render(game,includeTerrain:false);
                Check(actual.SequenceEqual(expected),"Source guarded-family fades/shadows match actual enemy identity"+id+"/"+t+"/"+frame);guardedRasters++;
            },observeWrites:reference.Writes,enemyIdentity:id);
            Check(original.Frames.SequenceEqual(bank.Clips[t.Clip].Frames),"Guarded-family fade behavior preserves the source movement clock");
        }
        var validate=typeof(PcBattleMotionData).GetMethod("Validate",BindingFlags.Static|BindingFlags.NonPublic)!;var rejected=0;
        void Bad(Action change,Action restore)
        {
            try{change();try{validate.Invoke(null,[content.Data]);}catch(TargetInvocationException ex)when(ex.InnerException is InvalidDataException){rejected++;return;}throw new InvalidOperationException("Malformed native visual content accepted");}finally{restore();}
        }
        var keptStyles=visuals.PaletteStyles;Bad(()=>visuals.PaletteStyles=[],()=>visuals.PaletteStyles=keptStyles);
        var first=bank.Tracks[0];var keptIndex=first.Visuals;Bad(()=>first.Visuals=-1,()=>first.Visuals=keptIndex);Bad(()=>first.Visuals=null,()=>first.Visuals=keptIndex);
        var clip0=visuals.Clips[0];var keptFrames=clip0.Frames;Bad(()=>clip0.Frames=[],()=>clip0.Frames=keptFrames);
        var frame0=clip0.Frames[0];Bad(()=>clip0.Frames[0]=frame0 with {Overlays=["missing"]},()=>clip0.Frames[0]=frame0);
        var actor=content.Data.Images.First(i=>i.Id.StartsWith("actors/",StringComparison.Ordinal));var imageIndex=content.Data.Images.IndexOf(actor);Bad(()=>content.Data.Images[imageIndex]=actor with {Columns=null},()=>content.Data.Images[imageIndex]=actor);
        var placement=bank.Effects!.SelectMany(c=>c.Frames).SelectMany(f=>f.Front).First();var depth=placement.Depth;Bad(()=>placement.Depth=7,()=>placement.Depth=depth);
        Check(rejected==7,"Malformed visual catalogue/styles/clocks/overlays/fighter metadata/depth are rejected");
        Check(impactRasters>0&&fadeRasters>0,"Actual source impact and fade variants were exercised");
        return [$"Native impact/fade composition:{checks} checks,{rasters} exact unchanged original sprite/BG composites,{impactRasters} impact/{fadeRasters} fade style rasters,{saved} actual saved full-image checks,{guardedRasters} guarded-family rasters/seven malformed-content guards;column patterns:{string.Join(',',masks.Order())}. No original CPU,window,audio device or player writes. Specialized layouts,unqualified contexts,palette pulses/global timing and complete game acceptance remain open. Captures:{root}"];
    }
}
