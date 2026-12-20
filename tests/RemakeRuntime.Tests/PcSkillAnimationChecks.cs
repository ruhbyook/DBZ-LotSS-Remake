using System.Reflection;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
internal static class PcSkillAnimationChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output,bool scenes=true)
    {
        if(content.Data.BattleArtwork?.Skills is not{} bank)return ["No native skill animation bank in legacy content; no skill acceptance claimed."];
        var sourceTracks=PcSkillTestContexts.SourceTracks(bank);
        if(scenes&&bank.Tracks.Any(t=>t.Context!=0)&&!sourceTracks.Select(t=>(t.Actor,t.Action)).ToHashSet().SetEquals(bank.Tracks.Where(t=>t.Scene==0).Select(t=>(t.Actor,t.Action))))throw new InvalidOperationException("Full skill qualification requires revised contexts for every retained caster/action owner; use focused context checks for partial batches.");
        var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);var checks=0;var rasters=0;var saves=0;var rounds=0;var invariants=0;var captures=0;var root=PcCapturePaths.Root(content,output);
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);checks++;}
        var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;game.BeginBattle(74);var b=game.State.Battle!;
        foreach(var t in scenes?sourceTracks.DistinctBy(t=>t.Clip):[])
        {
            var recipient=PcSkillTestContexts.Recipient(t);var favorite=PcSkillTestContexts.Favorite(t);var pid=t.Enemy?recipient:t.Actor;var eid=t.Enemy?t.Actor:recipient;var clip=bank.Clips[t.Clip];var reference=new PcSkillLayerReference();var samples=new HashSet<string>();
            b.Presentation=null;b.PhysicalVisuals=null;b.SkillVisuals=new(){[0]=new(t.Action,t.Result,t.Flags,t.Air,pid,eid){Context=t.Context}};b.Events=[new(0,t.Enemy,0,t.Action,100,t.Result==0,false,t.Action is 44 or 51?PcBattleEventKind.PowerBoost:PcBattleEventKind.Damage)];b.EventCursor=0;
            game.BeginBattlePresentation();Check(b.Presentation!.SkillClip==t.Clip&&b.Presentation.MotionClip is null,"A saved exact caster/action/result selects the native skill clock");
            var original=PcPhysicalMotionReference.Build(source,t.Action+31,t.Air,t.Enemy,t.Result,t.Flags,graphics:graphics,skill:true,playerIdentity:pid,enemyIdentity:eid,playerFavorite:t.Enemy?0:favorite,enemyFavorite:t.Enemy?favorite:0,
                observeEffects:(frame,m,v,front,body,back)=>
                {
                    // Cover changing source palettes/layers, poses, fades and camera without repeating holds.
                    var f=clip.Visuals.Frames[frame];var pose=clip.Motion.Frames[frame];var key=string.Join('/',f.Overlays[0],f.Fills[0],f.LeftColumns,f.RightColumns,pose.LeftPose,pose.RightPose,pose.CameraX,pose.CameraY);
                    if(!samples.Add(key))return;b.Presentation!.Frame=frame;
                    var actual=PcBattleRenderer.Render(game,includeTerrain:false);var expected=reference.Reference(m,v,actors:true,fill:f.Fills[0] is not null);
                    if(!actual.SequenceEqual(expected)){File.WriteAllBytes(Path.Combine(root,"skill-failed-native.rgba"),actual);File.WriteAllBytes(Path.Combine(root,"skill-failed-original.rgba"),expected);throw new InvalidOperationException("Native skill source composition differs:"+t+"/frame"+frame+";captures:"+root);}checks++;rasters++;
                    if(captures<8&&f.Overlays[0] is not null&&frame>60)
                    {var saved=game.Save();var copy=PcSession.Restore(content,saved);Check(PcBattleRenderer.Render(game).SequenceEqual(PcBattleRenderer.Render(copy))&&game.Save()==saved,"Mid-skill save restores exact full pixels and changes no gameplay");saves++;File.WriteAllBytes(Path.Combine(root,"native-skill-"+captures+".rgba"),PcBattleRenderer.Render(game));captures++;}
                },observeWrites:reference.Writes,observePalette:reference.Palette);
            Check(original.Frames.SequenceEqual(clip.Motion.Frames)&&original.Cues.SequenceEqual(clip.Motion.Cues),"Entire native skill geometry/camera/pose and source sound requests match unchanged producers");
        }
        // Damage numbers and multi-hit counts are gameplay outcomes, not catalogue guesses.
        foreach(var t in scenes?sourceTracks.Where(t=>t.Flags==0&&!t.Air).DistinctBy(t=>(t.Actor,t.Action,t.Enemy,t.Result,t.Context)):[])
        {
            var expected=bank.Clips[t.Clip].Motion;var actual=PcPhysicalMotionReference.Build(source,t.Action+31,t.Air,t.Enemy,t.Result,t.Flags,graphics:graphics,skill:true,playerIdentity:t.Enemy?PcSkillTestContexts.Recipient(t):t.Actor,enemyIdentity:t.Enemy?t.Actor:PcSkillTestContexts.Recipient(t),playerFavorite:t.Enemy?0:PcSkillTestContexts.Favorite(t),enemyFavorite:t.Enemy?PcSkillTestContexts.Favorite(t):0,resultOverride:new BattleResultState(t.Result==0?0:7,t.Result==0?0:t.Result-1,59999));
            Check(actual.Frames.SequenceEqual(expected.Frames)&&actual.Cues.SequenceEqual(expected.Cues),"Actual beam clock/cues do not depend on damage value or nonzero hit count");invariants++;
        }
        foreach(var t in scenes?sourceTracks.Where(t=>t.Flags==0&&!t.Air&&t.Result is 0 or 4).DistinctBy(t=>(t.Actor,t.Action,t.Enemy,t.Result,t.Context)):[])
        foreach(var recipient in new[]{0,1,2,9,14,15,21,40,46,50,57}.Where(id=>PcSkillTestContexts.Matches(content.Data.BattleArtwork!,t,id)))
        {
            var expected=bank.Clips[t.Clip].Motion;var actual=PcPhysicalMotionReference.Build(source,t.Action+31,t.Air,t.Enemy,t.Result,t.Flags,graphics:graphics,skill:true,playerIdentity:t.Enemy?recipient:t.Actor,enemyIdentity:t.Enemy?t.Actor:recipient,playerFavorite:t.Enemy?0:PcSkillTestContexts.Favorite(t),enemyFavorite:t.Enemy?PcSkillTestContexts.Favorite(t):0);
            Check(actual.Frames.SequenceEqual(expected.Frames)&&actual.Cues.SequenceEqual(expected.Cues),"Ordinary beam geometry/cues retain the actual recipient identity:"+t+"/recipient"+recipient);
        }
        foreach(var pair in new[]{(Actor:0,Action:5),(Actor:1,Action:9),(Actor:9,Action:17),(Actor:15,Action:29)})
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Party=[PcFighter.Create(content.Data,pair.Actor,pair.Actor switch{0=>0,1=>2,9=>1,_=>7},20)];var p=g.State.Party[0];p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=200;p.Bp=10000;g.State.Hand[0]=new(8,8,5);g.BeginBattle(18);
            var foe=g.State.Battle!.Enemies[0];foe.Hp=foe.MaxHp=60000;foe.Bp=1;foe.Ki=0;foe.Status=255;foe.Defense=1;
            var slot=content.Data.Actor(pair.Actor).Skills.First(s=>s.Selector!=255&&content.Data.ResolveAction(pair.Actor,s.Slot,8).ActionId==pair.Action).Slot;var cost=g.SkillCost(0,0,slot);var prior=g.Save();var copy=PcSession.Restore(content,prior);
            g.CommitRound([new(0,0,slot,0)]);copy.CommitRound([new(0,0,slot,0)]);rounds++;p=g.State.Party[0];Check(g.Save()==copy.Save(),"Actual beam round restores exact saved gameplay future");var spent=g.State.Battle!.Events.Where(e=>!e.EnemyActor&&e.Kind==PcBattleEventKind.Damage).Sum(e=>content.Data.Actions.Single(a=>a.Id==e.Action).KiCost);Check(spent>=cost&&p.Ki==200-spent,$"Actual source turn progress debits every executed action once:actor{pair.Actor}/ki{p.Ki}/spent{spent}");var remainingKi=p.Ki;
            var battle=g.State.Battle!;var index=battle.Events.FindIndex(e=>e.Action==pair.Action&&e.Kind==PcBattleEventKind.Damage&&!e.EnemyActor);Check(index>=0&&battle.SkillVisuals?.ContainsKey(index)==true,"Actual committed beam captures its caster/result before roster mutation");
            battle.EventCursor=index;g.BeginBattlePresentation();Check(battle.Presentation!.SkillClip is not null,"Actual gameplay uses the native skill clock");battle.Presentation.Frame=Math.Min(80,battle.Presentation.Frames-2);var saved=g.Save();var resumed=PcSession.Restore(content,saved);var cursor=battle.EventCursor;
            while(g.BattlePresentationActive){Check(g.TickBattlePresentation()==resumed.TickBattlePresentation(),"Restored beam has the same remaining event future");if(!g.BattlePresentationActive||battle.Presentation!.Frame%37==0)Check(g.Save()==resumed.Save(),"Restored beam has the exact saved state future");}
            Check(battle.EventCursor==cursor+1&&p.Ki==remainingKi,"The whole animation finishes exactly one event without debiting Ki again");saves++;
        }
        var last=game.State.Battle!;last.Presentation=null;var valid=bank.Tracks[0];last.PhysicalVisuals=null;last.SkillVisuals=new(){[0]=new(valid.Action,valid.Result,valid.Flags,valid.Air,valid.Enemy?0:valid.Actor,valid.Enemy?valid.Actor:21)};last.Events=[new(0,valid.Enemy,0,valid.Action,100,valid.Result==0,false)];last.EventCursor=0;game.BeginBattlePresentation();
        void BadSave(Action<JsonNode> alter){var json=JsonNode.Parse(game.Save())!;alter(json);try{PcSession.Restore(content,json.ToJsonString());}catch(InvalidDataException){checks++;return;}throw new InvalidOperationException("Malformed skill save accepted");}
        BadSave(j=>j["Battle"]!["Presentation"]!["SkillClip"]=int.MaxValue);BadSave(j=>j["Battle"]!["Presentation"]!["MotionClip"]=0);BadSave(j=>j["Battle"]!["Presentation"]!["Frames"]=42);BadSave(j=>j["Battle"]!["SkillVisuals"]!["0"]!["Action"]=64);
        var validate=typeof(PcSkillAnimationData).GetMethod("Validate",BindingFlags.Static|BindingFlags.NonPublic)!;var rejected=0;
        void Bad(Action change,Action restore){try{change();try{validate.Invoke(null,[content.Data]);}catch(TargetInvocationException ex)when(ex.InnerException is InvalidDataException){rejected++;return;}throw new InvalidOperationException("Malformed skill content accepted");}finally{restore();}}
        var c=bank.Clips[0];var old=c.Effects;Bad(()=>c.Effects=[],()=>c.Effects=old);var f0=c.Visuals.Frames[0];Bad(()=>c.Visuals.Frames[0]=f0 with {TerrainMask=3},()=>c.Visuals.Frames[0]=f0);var tracks=bank.Tracks;Bad(()=>bank.Tracks=[tracks[0],tracks[0]],()=>bank.Tracks=tracks);
        if(content.Data.Format is "lotss-pc-content-53" or "lotss-pc-content-54" or "lotss-pc-content-55")Bad(()=>c.Visuals.Frames[0]=f0 with {Overlays=[f0.Overlays[0],f0.Overlays[0]],Fills=[f0.Fills[0],f0.Fills[0]]},()=>c.Visuals.Frames[0]=f0);
        Check(rejected==(content.Data.Format is "lotss-pc-content-53" or "lotss-pc-content-54" or "lotss-pc-content-55"?4:3),"Malformed skill clocks,terrain owners,duplicate contexts and single-style shape are rejected");
        return [$"Native ordinary beams:{checks} checks,{rasters} exact source sprite/dynamic-background composites,{invariants} damage/hit-count clock invariants,{rounds} actual committed isolated skill rounds,{saves} saved image/semantic futures and {rejected} content guards. {bank.Tracks.Where(t=>t.Scene==0).Select(t=>(t.Actor,t.Action)).Distinct().Count()} qualified caster/action pairs;unqualified identities,group/large/training andother special staging remain with prior owners; fixed Raditz staging is checked separately when present. No CPU,window,audio device or player writes. Full game acceptance remains open. Captures:{root}"];
    }
}
