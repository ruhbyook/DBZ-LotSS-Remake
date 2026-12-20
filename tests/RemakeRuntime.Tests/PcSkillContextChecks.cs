using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
internal static class PcSkillContextChecks
{
    internal static string Run(PcContent content,byte[] rom,string output,bool scenes=true,bool gameplay=true)
    {
        var art=content.Data.BattleArtwork!;var bank=art.Skills!;var revised=bank.Tracks.Where(t=>t.Scene==0&&t.Context!=0).ToArray();var checks=0;var rasters=0;var saved=0;var rounds=0;
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);checks++;}
        Check(revised.Length>0,"Qualified target contexts exist");
        foreach(var group in revised.GroupBy(t=>(t.Actor,t.Action,t.Enemy,t.Air,t.Flags,t.Result)))Check(group.Select(t=>t.Context).Order().SequenceEqual(new[]{1,3,5,7}),"Every revised owner has all four native contexts");
        if(scenes)using(var parent=new PcContent(Path.Combine(output,"pc-common-beams12784/game.pcdata")))
        {
            var old=parent.Data.BattleArtwork!.Skills!;Check(bank.Tracks.Take(old.Tracks.Length).SequenceEqual(old.Tracks),"All old saved owners and indices remain exact");
            for(var i=0;i<old.Clips.Length;i++)Check(PcRetainedSkillClips.Matches(bank.Clips[i],old.Clips[i]),"Every old skill frame/effect/cue/visibility remains exact");
        }
        foreach(var target in new[]{0,1,2,9,14,15,21,40,46,50,57})foreach(var favorite in new[]{0,6})
            Check(PcSkillAnimationData.ContextFor(art,target,favorite)==(1|((art.LargeActors[target]&128)==0&&art.Poses!.Families[target] is 0 or 1 or 4 or 10 or 26 or 27?2:0)|(favorite==6?4:0)),"Native target and favorite classification");
        var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);
        var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;game.BeginBattle(74);var b=game.State.Battle!;
        foreach(var t in scenes?revised.DistinctBy(t=>t.Clip):[])
        {
            var recipient=(t.Context&2)!=0?0:21;var favorite=(t.Context&4)!=0?6:0;var pid=t.Enemy?recipient:t.Actor;var eid=t.Enemy?t.Actor:recipient;var clip=bank.Clips[t.Clip];var reference=new PcSkillLayerReference();var sampled=new HashSet<string>();
            b.Presentation=null;b.PhysicalVisuals=null;b.SkillVisuals=new(){[0]=new(t.Action,t.Result,t.Flags,t.Air,pid,eid){Context=t.Context}};b.Events=[new(0,t.Enemy,0,t.Action,100,t.Result==0,false,t.Action is 44 or 51?PcBattleEventKind.PowerBoost:PcBattleEventKind.Damage)];b.EventCursor=0;game.BeginBattlePresentation();
            Check(b.Presentation!.SkillClip==t.Clip,"Saved context selects exact native animation");
            var actual=PcPhysicalMotionReference.Build(source,t.Action+31,t.Air,t.Enemy,t.Result,t.Flags,graphics:graphics,skill:true,playerIdentity:pid,enemyIdentity:eid,playerFavorite:t.Enemy?0:favorite,enemyFavorite:t.Enemy?favorite:0,
                observeEffects:(frame,m,v,front,body,back)=>
                {
                    var f=clip.Visuals.Frames[frame];var pose=clip.Motion.Frames[frame];var key=string.Join('/',f.Overlays[0],f.Fills[0],f.LeftColumns,f.RightColumns,pose.LeftPose,pose.RightPose,pose.CameraX,pose.CameraY);
                    if(!sampled.Add(key))return;b.Presentation!.Frame=frame;
                    Check(PcBattleRenderer.Render(game,includeTerrain:false).SequenceEqual(reference.Reference(m,v,actors:true,fill:f.Fills[0] is not null)),"Target-context sprite/layer/visibility composition:"+t+"/frame"+frame);rasters++;
                },observeWrites:reference.Writes,observePalette:reference.Palette);
            Check(actual.Frames.SequenceEqual(clip.Motion.Frames)&&actual.Cues.SequenceEqual(clip.Motion.Cues),"Target-context complete geometry and sound clock");
            b.Presentation!.Frame=Math.Min(80,b.Presentation.Frames-1);var json=game.Save();var copy=PcSession.Restore(content,json);Check(copy.Save()==json&&PcBattleRenderer.Render(copy).SequenceEqual(PcBattleRenderer.Render(game)),"Context snapshot restores exact pixels and save");saved++;
        }
        if(scenes)File.WriteAllText(Path.Combine(output,"context-scene-phase-"+content.Identity+".json"),JsonSerializer.Serialize(new{Passed=true,Checks=checks,Rasters=rasters,SaveRoundTrips=saved,SourceClips=revised.Select(t=>t.Clip).Distinct().Count(),CpuExecuted=false,CampaignComplete=false}));
        // Real native turn resolution must capture the live favorite, before later roster changes.
        foreach(var encounter in gameplay?new[]{18,21}:[])foreach(byte favorite in new byte[]{0,6})
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Party=[PcFighter.Create(content.Data,0,0,20)];var p=g.State.Party[0];p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=200;p.Bp=10000;p.BattleFavorite=favorite;g.State.Hand[0]=new(8,8,5);g.BeginBattle(encounter);
            var foe=g.State.Battle!.Enemies[0];var recipient=foe.Id;foe.Hp=foe.MaxHp=60000;foe.Bp=1;foe.Ki=0;foe.Status=255;foe.Defense=1;
            var slot=content.Data.Actor(0).Skills.First(s=>s.Selector!=255&&content.Data.ResolveAction(0,s.Slot,8).ActionId==5).Slot;
            g.CommitRound([new(0,0,slot,0)]);var battle=g.State.Battle!;var index=battle.Events.FindIndex(e=>!e.EnemyActor&&e.Action==5&&e.Kind==PcBattleEventKind.Damage);Check(index>=0,"Actual native turn executes Kamehameha");
            p=g.State.Party[0];foe=battle.Enemies[0];var visual=battle.SkillVisuals![index];Check(visual.Context==PcSkillAnimationData.ContextFor(art,recipient,favorite),"Actual turn captures live target and favorite");rounds++;
            battle.EventCursor=index;g.BeginBattlePresentation();var before=g.Save();var copy=PcSession.Restore(content,before);var ki=p.Ki;var hp=foe.Hp;
            while(g.BattlePresentationActive)Check(g.TickBattlePresentation()==copy.TickBattlePresentation(),"Saved variant has the same remaining event future");
            Check(g.Save()==copy.Save()&&p.Ki==ki&&foe.Hp==hp,"Variant playback never repeats Ki, damage or RNG");saved++;
            var malformed=JsonNode.Parse(before)!;malformed["Battle"]!["SkillVisuals"]![index.ToString()]!["Context"]=visual.Context^2;
            try{PcSession.Restore(content,malformed.ToJsonString());throw new InvalidOperationException("Wrong-target saved context was accepted");}catch(InvalidDataException){checks++;}
        }
        return $"Native target contexts: {checks} checks/{rasters} exact source compositions/{rounds} actual isolated rounds/{saved} saved futures. Legacy owners preserved; no ROM/engine at PC playback, devices or player writes. Full campaign remains unproven.";
    }
}
