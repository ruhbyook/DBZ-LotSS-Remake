using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcRaditzSceneChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output,string? audioPath=null,bool scenes=true)
    {
        var bank=content.Data.BattleArtwork!.Skills!;var tracks=bank.Tracks.Where(t=>t.Scene is 1 or 2).ToArray();var checks=0;var rasters=0;var saves=0;var rounds=0;
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);checks++;}
        Check(tracks.Any(t=>t.Scene==1)&&tracks.Any(t=>t.Scene==2),"Both actual Raditz scenes are present");
        if(scenes)using(var parent=new PcRetainedContent(Path.Combine(output,"pc-target-context12819/game.pcdata")))
        {
            var old=parent.Data.BattleArtwork.Skills!;Check(bank.Tracks.Take(old.Tracks.Length).SequenceEqual(old.Tracks),"All ordinary context/saved clip owners remain exact");
            for(var i=0;i<old.Clips.Length;i++)Check(PcRetainedSkillClips.Matches(bank.Clips[i],old.Clips[i]),"Every previous animation/effect/layer/cue is exact");
            foreach(var image in parent.Data.Images)Check(PcRetainedImages.Matches(content,parent,image),"Every previous image and metadata remains exact");
            Check(content.Data.PreviousContentIdentities.Contains(parent.Identity),"Prior content identity remains accepted");
        }
        var audio=audioPath is null?null:new PcAudioBank(audioPath);var audioCursors=0;
        var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);var seenTextures=new HashSet<string>();
        string Texture(byte[] pixels,int size,byte[]? depth)
        {
            using var h=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);h.AppendData(pixels);if(depth is not null)h.AppendData(depth);var id="battle/skills/"+Convert.ToHexString(h.GetHashAndReset());
            if(seenTextures.Add(id)){var image=content.Image(id);Check(image.Width==size&&image.Height==(depth is null?size:128)&&content.Pixels(id).SequenceEqual(pixels)&&((image.Priority is null&&depth is null)||(image.Priority is not null&&depth is not null&&image.Priority.SequenceEqual(depth))),"Source sprite/layer pixels and priorities match native asset");}
            return id;
        }
        var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.BeginBattle(5);var b=g.State.Battle!;
        foreach(var t in scenes?tracks.DistinctBy(t=>t.Clip):[])
        {
            b.Presentation=null;b.PhysicalVisuals=null;b.Events=[new(0,false,0,t.Action,0,false,false,t.Scene==1?PcBattleEventKind.Grab:PcBattleEventKind.Damage)];b.EventCursor=0;
            b.SkillVisuals=new(){[0]=new(t.Action,4,t.Flags,t.Air,t.Actor,2){Scene=t.Scene,Context=t.Context}};g.BeginBattlePresentation();
            Check(b.Presentation!.SkillClip==t.Clip,"Native scene owner selects the exact fixed-actor clip");
            var (actual,proof)=PcRaditzSceneReference.Build(source,graphics,t.Action,t.Air,t.Flags,(t.Context&4)!=0?6:0,4,Texture,
                observe:(frame,m,v,layers)=>
                {
                    b.Presentation!.Frame=frame;var fill=bank.Clips[t.Clip].Visuals.Frames[frame].Fills[0] is not null;
                    Check(PcBattleRenderer.Render(g,includeTerrain:false).SequenceEqual(layers.Reference(m,v,actors:true,fill:fill)),"Actual PC sprite/layer order matches every source frame, including auxiliary Goku");rasters++;
                    Check(PcFixedSceneUpperChecks.MatchesSource(g,m,v,layers),"Fixed-scene upper foreground matches original drawing");
                });
            Check(PcRetainedSkillClips.Matches(actual,bank.Clips[t.Clip]),"Whole staged motion/effect/visibility/sound clock matches source");
            Check(t.Scene!=2||proof.AuxiliaryFrames>0,"Goku is rendered in the held-beam scene");
            foreach(var frame in new[]{0,Math.Min(80,b.Presentation!.Frames-1),b.Presentation.Frames-1})
            {
                b.Presentation.Frame=frame;var json=g.Save();var restored=PcSession.Restore(content,json);Check(restored.Save()==json&&PcBattleRenderer.Render(g).SequenceEqual(PcBattleRenderer.Render(restored)),"Constructed staged scene saves retain exact pixels and owner");saves++;
            }
        }
        // Grab is a control action. Establish that its source animation does not
        // acquire a different clock from the otherwise unused ordinary result.
        var grab=tracks.First(t=>t.Scene==1&&!t.Air&&t.Flags==0);var expected=bank.Clips[grab.Clip];
        foreach(var result in new[]{0,1,2,3})
        {
            var (actual,_)=PcRaditzSceneReference.Build(source,graphics,60,false,0,0,result,Texture);
            Check(PcRetainedSkillClips.Matches(expected,actual),"Grab control-action animation is independent of unused damage result");
        }
        PcSession Fixture()
        {
            var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;var npc=game.VisibleNpcs.Single(n=>n.TriggerScript==1);
            game.State.X=npc.X;game.State.Y=npc.Y+npc.HalfHeight+7;game.Move(0,-1);
            foreach(var p in game.State.Party){p.Hp=40000;p.MaxHp=60000;p.Bp=1000;p.Ki=p.MaxKi=100;p.Status=0;}
            var enemy=game.State.Battle!.Enemies[0];enemy.Hp=50000;enemy.MaxHp=60000;enemy.Bp=100;enemy.Ki=0;enemy.Status=255;enemy.Attack=1;enemy.Defense=8;
            game.State.Hand[0]=new(8,8,5);game.State.Inventory=[new(26,132)];game.UseBattleItem(0,-1);return game;
        }
        void Round(PcSession game,PcOrder[] orders)
        {
            var copy=PcSession.Restore(content,game.Save());game.CommitRound(orders);copy.CommitRound(orders);Check(game.Save()==copy.Save(),"Actual Raditz turn retains exact saved gameplay future");rounds++;
        }
        var root=PcCapturePaths.Root(content,output);
        void Resume(PcSession game,int index,int scene,string name)
        {
            var battle=game.State.Battle!;battle.EventCursor=index;game.BeginBattlePresentation();Check(battle.SkillVisuals![index].Scene==scene&&battle.Presentation!.SkillClip is not null,"An actual committed action uses the staged native scene");
            battle.Presentation!.Frame=80;var json=game.Save();File.WriteAllText(Path.Combine(root,name+".pcsave.json"),json);var copy=PcSession.Restore(content,json);
            Check(PcBattleRenderer.Render(game).SequenceEqual(PcBattleRenderer.Render(copy)),"Actual mid-scene save restores exact full pixels");
            Check(PcBattleUiRenderer.Render(game,new(PcBattleUiMode.Playback,0,0,0,0,0,[])).SequenceEqual(
                PcBattleUiRenderer.Render(copy,new(PcBattleUiMode.Playback,0,0,0,0,0,[]))),"Saved fixed scene retains the complete upper drawing and UI");
            if(audio is not null)
            {
                var mixer=new PcAudioMixer(audio){Volume=1};var sound=new PcBattleAudioPlayback(audio,mixer);sound.Synchronize(copy);
                var key=PcBattleAudioPlayback.Key(bank.Clips[battle.Presentation!.SkillClip!.Value].Motion);var cursor=80*32000/60;
                Check(sound.ActiveCue==key&&sound.SamplePosition==cursor,"Actual saved Raditz scene resumes its exact source PCM cursor");
                var samples=new short[512];mixer.Mix(samples);Check(samples.SequenceEqual(audio.Clip(key).Samples.AsSpan(cursor*2,512).ToArray()),"Saved staged effect plays the exact exported PCM segment");
                var position=sound.SamplePosition;sound.Synchronize(copy);Check(sound.SamplePosition==position&&mixer.EffectVoices==1,"Staged audio polling never duplicates the effect");
                mixer.Paused=true;mixer.Mix(samples);Check(samples.All(n=>n==0)&&sound.SamplePosition==position,"Pause freezes staged PCM");mixer.Paused=false;mixer.EffectSpeed=5;mixer.Mix(samples);
                Check(sound.SamplePosition==position+256*5&&copy.Save()==json,"Tab speeds staged PCM without altering the saved game");audioCursors++;
            }
            var resources=JsonSerializer.Serialize(new{game.State.Party,battle.Enemies,game.State.Inventory,game.State.Hand,game.State.AttackRandom,game.State.DefenseRandom});
            while(game.BattlePresentationActive)Check(game.TickBattlePresentation()==copy.TickBattlePresentation(),"Saved staged scene has the same remaining event future");
            Check(game.Save()==copy.Save()&&battle.EventCursor==index+1,"Staged playback completes exactly one event");
            Check(resources==JsonSerializer.Serialize(new{game.State.Party,battle.Enemies,game.State.Inventory,game.State.Hand,game.State.AttackRandom,game.State.DefenseRandom}),"Playback never repeats damage, sacrifice, Ki, stock or RNG");saves++;
            foreach(var value in new[]{3,scene==1?2:1})
            {
                var invalid=JsonNode.Parse(json)!;invalid["Battle"]!["SkillVisuals"]![index.ToString()]!["Scene"]=value;var rejected=false;
                try{PcSession.Restore(content,invalid.ToJsonString());}catch(InvalidDataException){rejected=true;}Check(rejected,"Malformed or mismatched staged scene is refused");
            }
        }
        foreach(var favorite in new[]{0,6})
        {
            var game=Fixture();Round(game,[new(0,0,PcSession.GrabSkill,0)]);var battle=game.State.Battle!;var index=battle.Events.FindIndex(e=>e.Kind==PcBattleEventKind.Grab);
            Check(index>=0&&battle.RaditzStage==PcRaditzStage.Held,"Actual confirmed support enables Goku's grab");Resume(game,index,1,"raditz-grab-"+favorite);
            while(battle.EventCursor<battle.Events.Count)game.AdvanceEvent();game.State.Party[1].BattleFavorite=(byte)favorite;game.State.Hand[0]=new(8,8,5);
            var slot=content.Data.Actor(1).Skills.First(s=>s.Selector!=255&&content.Data.ResolveAction(1,s.Slot,8).ActionId==9).Slot;var beforeKi=game.State.Party[1].Ki;var cost=game.SkillCost(1,0,slot);
            Round(game,[new(1,0,slot,0)]);battle=game.State.Battle!;index=battle.Events.FindIndex(e=>e.Action==9&&e.Kind==PcBattleEventKind.Damage);
            Check(index>=0&&battle.Enemies[0].Hp==0&&game.State.Party[0].Hp==0&&game.State.Party[1].Ki==beforeKi-cost,"Actual held cannon kills Raditz and sacrifices Goku with one Ki debit");
            Check(battle.SkillVisuals![index].Context==PcSkillAnimationData.ContextFor(content.Data.BattleArtwork!,2,favorite),"Held scene snapshots live card affinity");Resume(game,index,2,"raditz-held-cannon-"+favorite);
        }
        return [$"Native Raditz staging: {checks} checks/{rasters} exact source composites/{rounds} actual isolated turns/{saves} saved pixel/event/resource futures/{audioCursors} actual saved PCM cursors. Goku grab and three-character held cannon use native sprites and finite sound-cue clocks. Retained ordinary assets are exact. No CPU/window/audio device or player writes; these fixtures do not establish earned full-campaign acceptance. Captures:{root}"];
    }
}
