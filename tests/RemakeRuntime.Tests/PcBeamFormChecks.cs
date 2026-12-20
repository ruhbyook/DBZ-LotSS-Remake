using System.Text.Json;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
internal static class PcBeamFormChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output)
    {
        using var parent=new PcRetainedContent(Path.Combine(output,"pc-beams12714/game.pcdata"));var originalBank=parent.Data.BattleArtwork!.Skills!;var bank=content.Data.BattleArtwork!.Skills!;
        var checks=0;var scenes=0;var clocks=0;var actualRounds=0;var saved=0;
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);checks++;}
        Check(bank.Tracks.Take(originalBank.Tracks.Length).SequenceEqual(originalBank.Tracks),"Earlier exact contexts andsaved clip indices remain unchanged");
        foreach(var index in Enumerable.Range(0,originalBank.Clips.Length))Check(PcRetainedSkillClips.Matches(bank.Clips[index],originalBank.Clips[index]),"All earlier motion/effect/visual/sound clocks retain their saved index anddata");
        foreach(var image in parent.Data.Images)Check(PcRetainedImages.Matches(content,parent,image),"Every earlier image andits metadata/pixels remain exact");
        Check(content.Data.PreviousContentIdentities.Contains(parent.Identity),"The installed parent identity remains loadable");
        var earlier=originalBank.Tracks.Select(t=>(t.Actor,t.Action)).ToHashSet();var extra=PcSkillTestContexts.SourceTracks(bank).Where(t=>!earlier.Contains((t.Actor,t.Action))).ToArray();Check(extra.Length>0,"New actual caster/form owners are present");
        var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);var oldImages=parent.Data.Images.Select(i=>i.Id).ToHashSet();var sampled=new HashSet<string>();
        var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;game.BeginBattle(74);var b=game.State.Battle!;var root=PcCapturePaths.Root(content,output);var captured=new HashSet<int>();
        foreach(var t in extra.DistinctBy(t=>(t.Actor,t.Clip)))
        {
            var recipient=PcSkillTestContexts.Recipient(t);var favorite=PcSkillTestContexts.Favorite(t);var pid=t.Enemy?recipient:t.Actor;var eid=t.Enemy?t.Actor:recipient;var clip=bank.Clips[t.Clip];var reference=new PcSkillLayerReference();
            b.Presentation=null;b.PhysicalVisuals=null;b.SkillVisuals=new(){[0]=new(t.Action,t.Result,t.Flags,t.Air,pid,eid){Context=t.Context}};b.Events=[new(0,t.Enemy,0,t.Action,100,t.Result==0,false)];b.EventCursor=0;game.BeginBattlePresentation();
            Check(b.Presentation!.SkillClip==t.Clip,"An actual alternate identity chooses its own qualified saved clip");
            var expected=PcPhysicalMotionReference.Build(source,t.Action+31,t.Air,t.Enemy,t.Result,t.Flags,graphics:graphics,skill:true,playerIdentity:pid,enemyIdentity:eid,playerFavorite:t.Enemy?0:favorite,enemyFavorite:t.Enemy?favorite:0,
                observeEffects:(frame,m,v,front,body,back)=>
                {
                    var f=clip.Visuals.Frames[frame];var pose=clip.Motion.Frames[frame];var overlay=f.Overlays[0];
                    // Parent beam pixels already have exhaustive comparisons; test each new fighter pose/visibility/projection andevery new overlay.
                    var key=string.Join('/',t.Actor,t.Enemy,pose.LeftPose,pose.RightPose,pose.LeftFlags,pose.RightFlags,f.LeftColumns,f.RightColumns,f.Fills[0],overlay is not null&&!oldImages.Contains(overlay)?overlay:"retained",pose.LeftX>=56&&pose.LeftX<200&&pose.LeftY<192,pose.RightX>=56&&pose.RightX<200&&pose.RightY<192);
                    if(!sampled.Add(key))return;b.Presentation!.Frame=frame;var actual=PcBattleRenderer.Render(game,includeTerrain:false);var image=reference.Reference(m,v,actors:true,fill:f.Fills[0] is not null);
                    if(!actual.SequenceEqual(image)){File.WriteAllBytes(Path.Combine(root,"form-failed-native.rgba"),actual);File.WriteAllBytes(Path.Combine(root,"form-failed-original.rgba"),image);throw new InvalidOperationException("Alternate form differs from original composition:"+t+"/frame"+frame+";"+root);}scenes++;checks++;
                    if(!t.Enemy&&frame>60&&overlay is not null&&captured.Add(t.Actor))
                    {var json=game.Save();var copy=PcSession.Restore(content,json);Check(PcBattleRenderer.Render(game).SequenceEqual(PcBattleRenderer.Render(copy))&&game.Save()==json,"Alternate form restores exact full scene pixels");File.WriteAllText(Path.Combine(root,"native-form-"+t.Actor+".pcsave.json"),json);saved++;}
                },observeWrites:reference.Writes,observePalette:reference.Palette);
            Check(expected.Frames.SequenceEqual(clip.Motion.Frames)&&expected.Cues.SequenceEqual(clip.Motion.Cues),"Actual form movement,poses,camera andsound cues match the complete original clock");clocks+=expected.Frames.Length;
        }
        foreach(var (actor,curve) in new[]{(10,3),(12,5),(57,0),(59,0),(62,2),(63,1),(66,1),(67,3),(69,5),(80,7),(98,0)})
        {
            var action=bank.Tracks.First(t=>t.Actor==actor).Action;var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Party=[PcFighter.Create(content.Data,actor,curve,20)];var p=g.State.Party[0];p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=200;p.Bp=10000;g.State.Hand[0]=new(8,8,5);g.BeginBattle(18);
            var foe=g.State.Battle!.Enemies[0];foe.Hp=foe.MaxHp=60000;foe.Bp=1;foe.Ki=0;foe.Status=255;foe.Defense=1;
            if(actor==80)g.TickBattleClock(); // Choose the source no-transfer clock for this isolated one-fighter round.
            var slot=-1;
            for(byte attack=8;;attack--){g.State.Hand[0]=new(attack,8,5);slot=g.AvailableSkills(0,0).FirstOrDefault(s=>content.Data.ResolveAction(actor,s,attack).ActionId==action,-1);if(slot>=0||attack==0)break;}
            Check(slot>=0,"The tested form has an actually selectable beam card/skill combination");var before=g.Save();var copy=PcSession.Restore(content,before);g.CommitRound([new(0,0,slot,0)]);copy.CommitRound([new(0,0,slot,0)]);
            Check(g.Save()==copy.Save(),"Actual alternate-form round has an exact saved gameplay future");var battle=g.State.Battle!;var index=battle.Events.FindIndex(e=>e.Action==action&&!e.EnemyActor&&e.Kind==PcBattleEventKind.Damage);Check(index>=0&&battle.SkillVisuals?.ContainsKey(index)==true,"Actual alternate-form damage snapshots select qualified native animation");
            battle.EventCursor=index;g.BeginBattlePresentation();Check(battle.Presentation!.SkillClip is not null&&battle.Presentation.PlayerIdentity==actor,"Actual committed form retains its identity in native presentation");
            battle.Presentation.Frame=80;var state=g.Save();var resumed=PcSession.Restore(content,state);var ki=g.State.Party[0].Ki;
            while(g.BattlePresentationActive)Check(g.TickBattlePresentation()==resumed.TickBattlePresentation(),"Alternate form consumes the same remaining event");Check(g.Save()==resumed.Save()&&g.State.Party[0].Ki==ki,"Alternate form completes exactly once without resampling damage/RNG orspending Ki again");actualRounds++;saved++;
        }
        return [$"Native beam forms:{checks} checks,{extra.Select(t=>(t.Actor,t.Action)).Distinct().Count()} added caster/action owners,{clocks} exact source clock frames,{scenes} original fighter/dynamic-layer composites,{actualRounds} actual isolated alternate-form rounds,{saved} saved scene/future checks. All prior images/metadata/tracks/clip indices retained. Out-of-table poses,other skill types andspecial layouts remain unqualified;no CPU,window,audio device orplayer writes. Captures:{root}"];
    }
}
