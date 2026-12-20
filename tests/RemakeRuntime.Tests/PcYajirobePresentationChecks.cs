using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Battle.Damage;

internal static class PcYajirobePresentationChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output,string? audioPath=null,bool scenes=true)
    {
        var bank=content.Data.BattleArtwork!.Skills!;var tracks=bank.Tracks.Where(t=>t.Scene==4).ToArray();var checks=0;var rasters=0;var saves=0;var guards=0;var turns=0;var pcm=0;var invariants=0;
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);checks++;}
        Check(tracks.Length>0&&tracks.All(t=>t.Target is not null&&t.Actor==83&&t.Action==0&&!t.Enemy),"Native helper has an exact resolved recipient key");
        if(scenes)using(var parent=new PcRetainedContent(Path.Combine(output,"pc-gohan-support12898/game.pcdata")))
        {
            var old=parent.Data.BattleArtwork.Skills!;Check(bank.Tracks.Take(old.Tracks.Length).SequenceEqual(old.Tracks),"All previous ordinary/Raditz/Gohan owners remain exact");
            for(var i=0;i<old.Clips.Length;i++)Check(PcRetainedSkillClips.Matches(bank.Clips[i],old.Clips[i]),"Every previous animation/effect/layer/cue remains exact");
            foreach(var image in parent.Data.Images)Check(PcRetainedImages.Matches(content,parent,image),"Every earlier image/palette/priority remains exact");
            Check(content.Data.PreviousContentIdentities.Contains(parent.Identity),"All previous content identities remain accepted");
        }
        var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);var expected=Enumerable.Range(0,105).Where(i=>graphics.HasIdentity(i)&&graphics.PoseCount(i)>5).ToArray();
        Check(expected.SequenceEqual(tracks.Select(t=>t.Target!.Value).Distinct().Order()),"Every source identity with battle poses has native support coverage");
        foreach(var target in expected)foreach(var air in new[]{false,true})foreach(var flags in content.Data.BattleArtwork.MapFlags.Distinct())foreach(var result in Enumerable.Range(0,5))
            Check(bank.Find(83,0,false,air,flags,result,0,4,target) is not null,"Every target/flight/map/result support key exists");
        foreach(var t in tracks)Check(bank.Find(83,0,false,t.Air,t.Flags,t.Result,t.Context,4,t.Target)==t.Clip,"Every support owner resolves its exact keyed clip");
        Check(bank.Find(83,0,false,false,0,4,scene:4) is null,"Omitted recipient cannot select arbitrary baked body pixels");
        var tex=new HashSet<string>();
        string Texture(byte[] pixels,int size,byte[]? depth)
        {
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);hash.AppendData(pixels);if(depth is not null)hash.AppendData(depth);var id="battle/skills/"+Convert.ToHexString(hash.GetHashAndReset());
            if(tex.Add(id)){var im=content.Image(id);Check(im.Width==size&&im.Height==(depth is null?size:128)&&content.Pixels(id).SequenceEqual(pixels)&&((depth is null&&im.Priority is null)||(depth is not null&&im.Priority is not null&&depth.SequenceEqual(im.Priority))),"Source helper/recipient textures and priorities match native assets");}return id;
        }
        var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;game.BeginBattle(5);var b=game.State.Battle!;
        var checkedClips=0;
        foreach(var t in scenes?tracks.DistinctBy(t=>t.Clip):[])
        {
            b.Presentation=null;b.PhysicalVisuals=null;b.Events=[new(-1,false,0,0,0,t.Result==0,false,PcBattleEventKind.YajirobeSupport)];b.EventCursor=0;
            b.SkillVisuals=new(){[0]=new(0,t.Result,t.Flags,t.Air,83,t.Target!.Value){Scene=4,Context=t.Context}};game.BeginBattlePresentation();
            Check(b.Presentation!.SkillClip==t.Clip,"Native helper chooses exact target/result/staging owner");
            var (actual,_)=PcRaditzSceneReference.BuildSupport(source,graphics,83,t.Target.Value,t.Air,t.Flags,t.Result,t.Context,Texture,
                observe:(frame,m,v,layers)=>
                {
                    b.Presentation!.Frame=frame;var fill=bank.Clips[t.Clip].Visuals.Frames[frame].Fills[0] is not null;
                    Check(PcBattleRenderer.Render(game,includeTerrain:false).SequenceEqual(layers.Reference(m,v,actors:true,fill:fill)),"Actual native helper/recipient/sprite/layer ordering matches every source frame");rasters++;
                    Check(PcFixedSceneUpperChecks.MatchesSource(game,m,v,layers),"Fixed-scene upper foreground matches original drawing");
                });
            Check(PcRetainedSkillClips.Matches(actual,bank.Clips[t.Clip]),"Whole native helper motion/effect/layer/sound clock matches source");
            if(++checkedClips%20==0)Console.WriteLine($"Checked {checkedClips} distinct native support clips/{rasters} source composites.");
            foreach(var frame in new[]{0,b.Presentation!.Frames/2,b.Presentation.Frames-1})
            {
                b.Presentation.Frame=frame;var json=game.Save();var copy=PcSession.Restore(content,json);
                Check(copy.Save()==json&&PcBattleRenderer.Render(copy).SequenceEqual(PcBattleRenderer.Render(game)),"Helper scene restores exact recipient,clock and pixels");saves++;
            }
        }
        if(scenes)foreach(var t in tracks.Where(t=>!t.Air&&t.Flags==0&&(t.Target==4||t.Target==2&&t.Context==2)))
        foreach(var sample in new (int Hits,int Damage)[]{(1,0),(3,1),(16,65535),(255,0xFFFFFF)})
        {
            var result=new BattleResultState(t.Result==0?0:sample.Hits,t.Result==0?0:t.Result-1,sample.Damage);
            var (actual,_)=PcRaditzSceneReference.BuildSupport(source,graphics,83,t.Target!.Value,t.Air,t.Flags,t.Result,t.Context,Texture,outcome:result);
            Check(PcRetainedSkillClips.Matches(actual,bank.Clips[t.Clip]),"Support sprite/layer/cue clock is unchanged by actual hit count and 24-bit damage");invariants++;
        }
        var validator=typeof(PcSkillAnimationData).GetMethod("Validate",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)!;
        var atTrack=Array.FindIndex(bank.Tracks,t=>t.Scene==4);var original=bank.Tracks[atTrack];
        foreach(var malformed in new[]{original with{Target=null},original with{Target=-1},original with{Actor=0},original with{Action=1},original with{Enemy=true},original with{Context=1},original with{Scene=0}})
        {
            try{bank.Tracks[atTrack]=malformed;var refused=false;try{validator.Invoke(null,[content.Data]);}catch(System.Reflection.TargetInvocationException ex)when(ex.InnerException is InvalidDataException){refused=true;}Check(refused,"Production validator refuses malformed helper track");guards++;}finally{bank.Tracks[atTrack]=original;}
        }
        var audio=audioPath is null?null:new PcAudioBank(audioPath);var root=PcCapturePaths.Root(content,output);
        var retargetSeed=(ushort)Enumerable.Range(0,65536).First(i=>new PcYajirobeReference(rom).Card((ushort)i,1234).Attack<8);
        var cases=(from held in new[]{false,true} from seed in new ushort[]{0,17,65535} select (held,seed,retarget:false)).Append((false,retargetSeed,true));
        foreach(var (held,seed,retarget) in cases)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;
            if(held){var npc=g.VisibleNpcs.Single(n=>n.TriggerScript==1);g.State.X=npc.X;g.State.Y=npc.Y+npc.HalfHeight+7;g.Move(0,-1);}
            else{g.State.Party=[PcFighter.Create(content.Data,1,2,20)];g.BeginBattle(18);}
            foreach(var p in g.State.Party){p.Hp=40000;p.MaxHp=60000;p.Ki=p.MaxKi=200;p.Bp=100;p.Status=255;}
            var foe=g.State.Battle!.Enemies[0];foe.Hp=held?1:50000;foe.MaxHp=60000;foe.Bp=held?1:10;foe.Ki=foe.MaxKi=100;foe.Style=0;foe.Attack=1;foe.Defense=1;foe.Status=255;
            if(held){g.State.Battle.RaditzStage=PcRaditzStage.Held;g.State.Battle.Holder=0;g.State.Battle.GohanSupportFlags=48;}
            if(retarget)
            {
                // The chosen enemy dies before the helper wins selection.
                // Its sparse physical successor uses a different body/palette.
                var other=JsonSerializer.Deserialize<PcFighter>(JsonSerializer.Serialize(foe))!;other.Id=50;other.FormationSlot=4;foe.FormationSlot=1;
                g.State.Battle.Enemies.Add(other);g.State.EnemyCardIdentities[1]=foe.Id;g.State.EnemyCardIdentities[4]=other.Id;
                foe.Hp=1;g.State.Party[0].Status=0;g.State.Party[0].Bp=1000000;
            }
            g.State.Inventory=[new(18,128)];g.State.Hand[0]=retarget?new(8,8,0):new(1,8,5);g.State.AttackRandom=seed;g.State.DefenseRandom=1234;g.UseBattleItem(0,0);
            var copy=PcSession.Restore(content,g.Save());var orders=new[]{new PcOrder(held?1:0,0,0,0)};g.CommitRound(orders);copy.CommitRound(orders);Check(copy.Save()==g.Save(),"Actual support turn retains exact saved gameplay future");turns++;
            var battle=g.State.Battle!;var index=battle.Events.FindIndex(e=>e.Kind==PcBattleEventKind.YajirobeSupport);Check(index>=0&&battle.SkillVisuals![index].Scene==4&&battle.SkillVisuals[index].Context==(held?2:0),"Actual queued helper attaches correct staged native scene");
            if(retarget)Check(battle.Enemies[0].Hp==0&&battle.Events[index].Target==1&&battle.SkillVisuals![index].EnemyIdentity==50,"Actual sparse retarget snapshots the surviving recipient, not the initially selected body");
            battle.EventCursor=index;g.BeginBattlePresentation();
            while(battle.Presentation!.NativeHeader is not null)
            {
                if(g.NativeSelectionGate is {Kind:DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Confirmation or
                    DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Page})g.ConfirmNativeSelection();
                g.TickBattlePresentation();
            }
            if(retarget)Check(battle.Presentation!.EnemyIdentity==50,"Actual retarget playback retains the correct body and palette");
            battle.Presentation!.Frame=battle.Presentation.Frames/2;var saved=g.Save();copy=PcSession.Restore(content,saved);
            Check(PcBattleRenderer.Render(g).SequenceEqual(PcBattleRenderer.Render(copy)),"Actual mid-support save resumes full pixels");
            Check(PcBattleUiRenderer.Render(g,new(PcBattleUiMode.Playback,0,0,0,0,0,[])).SequenceEqual(
                PcBattleUiRenderer.Render(copy,new(PcBattleUiMode.Playback,0,0,0,0,0,[]))),"Saved fixed scene retains the complete upper drawing and UI");saves++;File.WriteAllText(Path.Combine(root,$"yajirobe-native-{held}-{retarget}-{seed}.pcsave.json"),saved);
            if(audio is not null && battle.Presentation.SkillClip is not null)
            {
                var mixer=new PcAudioMixer(audio){Volume=1};var play=new PcBattleAudioPlayback(audio,mixer);play.Synchronize(copy);var clip=bank.Clips[battle.Presentation.SkillClip!.Value].Motion;var key=PcBattleAudioPlayback.Key(clip);var cursor=battle.Presentation.Frame*32000/60;
                Check(play.ActiveCue==key&&play.SamplePosition==cursor,"Saved helper resumes exact finite PCM cursor");var samples=new short[512];mixer.Mix(samples);Check(samples.SequenceEqual(audio.Clip(key).Samples.AsSpan(cursor*2,512).ToArray()),"Saved helper PCM matches bundled source segment");pcm+=2;
            }
            void Reject(Action<JsonObject> mutate)
            {var json=JsonNode.Parse(saved)!.AsObject();mutate(json);try{_=PcSession.Restore(content,json.ToJsonString());}catch(Exception ex)when(ex is ArgumentException or InvalidDataException){guards++;return;}throw new InvalidOperationException("Accepted malformed helper scene");}
            Reject(j=>j["Battle"]!["SkillVisuals"]![index.ToString()]!["PlayerIdentity"]=1);
            Reject(j=>j["Battle"]!["SkillVisuals"]![index.ToString()]!["Context"]=1);
            Reject(j=>j["Battle"]!["SkillVisuals"]![index.ToString()]!["Scene"]=3);
            if (g.State.Battle!.Presentation!.NativeSkill is not null && audio is not null)
            {
                var nativeAudio=audio!;
                var liveMixer=new PcAudioMixer(nativeAudio){Volume=1};
                var loadedMixer=new PcAudioMixer(nativeAudio){Volume=1};
                new PcBattleAudioPlayback(nativeAudio,liveMixer).Synchronize(g);
                new PcBattleAudioPlayback(nativeAudio,loadedMixer).Synchronize(copy);
                var expectedPcm=new short[512];var actualPcm=new short[512];
                liveMixer.Mix(expectedPcm);loadedMixer.Mix(actualPcm);
                Check(expectedPcm.SequenceEqual(actualPcm),"Native helper sound matches saved continuation");pcm++;
            }
            var resources=JsonSerializer.Serialize(new{g.State.Party,g.State.Inventory,g.State.AttackRandom,g.State.DefenseRandom,Enemies=battle.Enemies});
            var remainingTicks=0;
            while(g.BattlePresentationActive)
            {
                if(g.NativeSelectionGate is {Kind:DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Confirmation or
                    DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Page})
                {g.ConfirmNativeSelection();copy.ConfirmNativeSelection();}
                g.TickBattlePresentation();copy.TickBattlePresentation();
                Check(g.Save()==copy.Save(),"Remaining saved helper event/resource future matches");
                if(++remainingTicks>6000)throw new InvalidDataException("Helper presentation did not complete.");
            }
            Check(resources==JsonSerializer.Serialize(new{g.State.Party,g.State.Inventory,g.State.AttackRandom,g.State.DefenseRandom,Enemies=battle.Enemies}),"Helper playback adds no damage,Ki,XP,items,party copyback or gameplay RNG");
        }
        return [$"Native Yajirobe support:{checks} checks/{rasters} exact source composites/{expected.Length} recipient identities/{invariants} hit/damage invariants/{turns} actual isolated turns/{saves} saved pixel owners/{guards} malformed-owner refusals/{pcm} saved PCM checks. No CPU/window/audio device/player writes or earned campaign credit. Captures:{root}"];
    }
}
