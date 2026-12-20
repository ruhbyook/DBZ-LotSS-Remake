using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcGohanPresentationChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output,string? audioPath=null,bool scenes=true)
    {
        var bank=content.Data.BattleArtwork!.Skills!;var tracks=bank.Tracks.Where(t=>t.Scene==3).ToArray();var checks=0;var rasters=0;var saves=0;var guards=0;
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);checks++;}
        Check(tracks.Length>0&&tracks.All(t=>t.Actor==9&&t.Action==61&&t.Result==4&&!t.Enemy&&t.Context==0),"Gohan has a separate transient source scene");
        if(scenes)using(var parent=new PcRetainedContent(Path.Combine(output,"pc-raditz-scenes12862/game.pcdata")))
        {
            var old=parent.Data.BattleArtwork.Skills!;Check(bank.Tracks.Take(old.Tracks.Length).SequenceEqual(old.Tracks),"All previous skill/held-Raditz owners remain exact");
            for(var i=0;i<old.Clips.Length;i++)Check(PcRetainedSkillClips.Matches(bank.Clips[i],old.Clips[i]),"Every previous animation/effect/layer/cue remains exact");
            foreach(var image in parent.Data.Images)Check(PcRetainedImages.Matches(content,parent,image),"Every parent image/palette/priority remains exact");
            Check(content.Data.PreviousContentIdentities.Contains(parent.Identity),"Previous content identity remains accepted");
        }
        var validator=typeof(PcSkillAnimationData).GetMethod("Validate",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)!;
        var trackIndex=Array.FindIndex(bank.Tracks,t=>t.Scene==3);var originalTrack=bank.Tracks[trackIndex];
        foreach(var malformed in new[]{originalTrack with{Actor=0},originalTrack with{Action=60},originalTrack with{Enemy=true},originalTrack with{Result=0},originalTrack with{Context=1},originalTrack with{Scene=4}})
        {
            try
            {
                bank.Tracks[trackIndex]=malformed;var refused=false;
                try{validator.Invoke(null,[content.Data]);}catch(System.Reflection.TargetInvocationException ex)when(ex.InnerException is InvalidDataException){refused=true;}
                Check(refused,"Production content validator rejects a malformed Gohan track");guards++;
            }
            finally{bank.Tracks[trackIndex]=originalTrack;}
        }
        var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);var textures=new HashSet<string>();
        string Texture(byte[] pixels,int size,byte[]? depth)
        {
            using var h=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);h.AppendData(pixels);if(depth is not null)h.AppendData(depth);var id="battle/skills/"+Convert.ToHexString(h.GetHashAndReset());
            if(textures.Add(id)){var im=content.Image(id);Check(im.Width==size&&im.Height==(depth is null?size:128)&&content.Pixels(id).SequenceEqual(pixels)&&((im.Priority is null&&depth is null)||(im.Priority is not null&&depth is not null&&im.Priority.SequenceEqual(depth))),"Source Gohan special palette and resolved sprite/layer pixels match native assets");}return id;
        }
        var fixture=PcSession.New(content,skipOpening:true);fixture.State.TestAssisted=true;fixture.BeginBattle(5);var b=fixture.State.Battle!;b.GohanSupportFlags=48;
        foreach(var t in scenes?tracks.DistinctBy(t=>t.Clip):[])
        {
            b.Presentation=null;b.PhysicalVisuals=null;b.Events=[new(-1,false,0,61,0,false,false,PcBattleEventKind.GohanSupport)];b.EventCursor=0;
            b.SkillVisuals=new(){[0]=new(61,4,t.Flags,t.Air,9,2){Scene=3}};fixture.BeginBattlePresentation();
            Check(b.Presentation!.SkillClip==t.Clip,"Transient Gohan event selects the source scene");
            var (actual,_)=PcRaditzSceneReference.BuildSupport(source,graphics,9,2,t.Air,t.Flags,4,0,Texture,
                observe:(frame,m,v,layers)=>
                {
                    b.Presentation!.Frame=frame;var fill=bank.Clips[t.Clip].Visuals.Frames[frame].Fills[0] is not null;
                    Check(PcBattleRenderer.Render(fixture,includeTerrain:false).SequenceEqual(layers.Reference(m,v,actors:true,fill:fill)),"Native Gohan and Raditz sprite ordering matches every source frame");rasters++;
                    Check(PcFixedSceneUpperChecks.MatchesSource(fixture,m,v,layers),"Fixed-scene upper foreground matches original drawing");
                });
            Check(PcRetainedSkillClips.Matches(actual,bank.Clips[t.Clip]),"Entire Gohan native motion/effect/layer/cue clock matches source");
            foreach(var frame in new[]{0,b.Presentation!.Frames/2,b.Presentation.Frames-1})
            {
                b.Presentation.Frame=frame;var saved=fixture.Save();var copy=PcSession.Restore(content,saved);
                Check(copy.Save()==saved&&PcBattleRenderer.Render(copy).SequenceEqual(PcBattleRenderer.Render(fixture)),"Saved transient helper retains exact pixels and owner");saves++;
            }
        }
        var profile=tracks.First(t=>!t.Air&&t.Flags==0);
        foreach(var result in new[]{0,1,2,3})foreach(var stage in new[]{0,1,2})
        {
            // This control-only intervention ignores unused ordinary result and
            // grab staging; it must not acquire a damage or skill-cost clock.
            var motion=PcPhysicalMotionReference.Build(source,0x5C,false,false,result,playerIdentity:9,enemyIdentity:2,supportActor:9,presentationCounter:stage);
            Check(JsonSerializer.Serialize(motion)==JsonSerializer.Serialize(bank.Clips[profile.Clip].Motion),"Gohan control scene ignores unused result and grab staging");
        }
        var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;
        var npc=game.VisibleNpcs.Single(n=>n.TriggerScript==1);game.State.X=npc.X;game.State.Y=npc.Y+npc.HalfHeight+7;game.Move(0,-1);
        foreach(var p in game.State.Party){p.Hp=40000;p.MaxHp=60000;p.Bp=1000;p.Ki=p.MaxKi=100;p.Status=255;}
        var enemy=game.State.Battle!.Enemies[0];enemy.Hp=50000;enemy.MaxHp=60000;enemy.Bp=100;enemy.Ki=0;enemy.Status=255;enemy.Attack=1;enemy.Defense=8;
        game.State.Hand[0]=new(8,8,5);game.State.Hand[1]=new(7,7,0);game.State.Inventory=[new(26,132)];game.UseBattleItem(0,-1);
        var restored=PcSession.Restore(content,game.Save());game.CommitRound([new(0,0,1,0),new(1,1,0,0)]);restored.CommitRound([new(0,0,1,0),new(1,1,0,0)]);
        Check(game.Save()==restored.Save(),"Actual queued Gohan support has an exact saved turn future");
        b=game.State.Battle!;var at=b.Events.FindIndex(e=>e.Kind==PcBattleEventKind.GohanSupport);Check(at>=0&&b.SkillVisuals![at].Scene==3&&game.State.Party.Count==2,"Actual round attaches helper scene without adding a party member");
        b.EventCursor=at;game.BeginBattlePresentation();
        while(b.Presentation!.NativeHeader is not null)
        {
            if(game.NativeSelectionGate is {Kind:DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Confirmation or
                DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Page})game.ConfirmNativeSelection();
            game.TickBattlePresentation();
        }
        b.Presentation!.Frame=109;var savedMid=game.Save();var resumed=PcSession.Restore(content,savedMid);
        Check(PcBattleRenderer.Render(game).SequenceEqual(PcBattleRenderer.Render(resumed)),"Actual mid-intervention save restores full pixels");
        Check(PcBattleUiRenderer.Render(game,new(PcBattleUiMode.Playback,0,0,0,0,0,[])).SequenceEqual(
            PcBattleUiRenderer.Render(resumed,new(PcBattleUiMode.Playback,0,0,0,0,0,[]))),"Saved fixed scene retains the complete upper drawing and UI");saves++;
        var root=PcCapturePaths.Root(content,output);File.WriteAllText(Path.Combine(root,"gohan-native-intervention.pcsave.json"),savedMid);
        var audioChecks=0;
        if(audioPath is not null && b.Presentation.SkillClip is not null)
        {
            var audio=new PcAudioBank(audioPath);var mixer=new PcAudioMixer(audio){Volume=1};var playback=new PcBattleAudioPlayback(audio,mixer);playback.Synchronize(resumed);
            var key=PcBattleAudioPlayback.Key(bank.Clips[b.Presentation.SkillClip!.Value].Motion);var cursor=109*32000/60;
            Check(playback.ActiveCue==key&&playback.SamplePosition==cursor,"Saved helper resumes exact finite PCM cursor");var samples=new short[512];mixer.Mix(samples);
            Check(samples.SequenceEqual(audio.Clip(key).Samples.AsSpan(cursor*2,512).ToArray()),"Saved Gohan PCM matches bundled source samples");audioChecks=2;
        }
        if (game.State.Battle!.Presentation!.NativeSkill is not null && audioPath is not null)
        {
            var nativeAudio=new PcAudioBank(audioPath!);
            var liveMixer=new PcAudioMixer(nativeAudio){Volume=1};
            var loadedMixer=new PcAudioMixer(nativeAudio){Volume=1};
            new PcBattleAudioPlayback(nativeAudio,liveMixer).Synchronize(game);
            new PcBattleAudioPlayback(nativeAudio,loadedMixer).Synchronize(resumed);
            var expected=new short[512];var actual=new short[512];
            liveMixer.Mix(expected);loadedMixer.Mix(actual);
            Check(expected.SequenceEqual(actual),"Native helper sound matches saved continuation");audioChecks++;
        }
        var resources=JsonSerializer.Serialize(new{game.State.Party,game.State.Inventory,game.State.AttackRandom,game.State.DefenseRandom,Enemies=b.Enemies});
        while(game.BattlePresentationActive){game.TickBattlePresentation();resumed.TickBattlePresentation();Check(game.Save()==resumed.Save(),"Actual remaining helper pixels/event future match saved continuation");}
        Check(resources==JsonSerializer.Serialize(new{game.State.Party,game.State.Inventory,game.State.AttackRandom,game.State.DefenseRandom,Enemies=b.Enemies}),"Presentation applies no damage,Ki,XP,stock,party change or gameplay RNG");
        void Reject(Action<JsonObject> mutate)
        {
            var json=JsonNode.Parse(savedMid)!.AsObject();mutate(json);try{_=PcSession.Restore(content,json.ToJsonString());}catch(Exception e)when(e is InvalidDataException or ArgumentException){guards++;return;}throw new InvalidOperationException("Accepted malformed helper display owner");
        }
        Reject(j=>j["Battle"]!["SkillVisuals"]![at.ToString()]!["Scene"]=2);
        Reject(j=>j["Battle"]!["SkillVisuals"]![at.ToString()]!["PlayerIdentity"]=0);
        Reject(j=>j["Battle"]!["SkillVisuals"]![at.ToString()]!["EnemyIdentity"]=21);
        Reject(j=>j["Battle"]!["SkillVisuals"]![at.ToString()]!["Result"]=0);
        return [$"Native Gohan intervention: {checks} checks/{rasters} exact source composites/{saves} saved pixel owners/{guards} malformed-owner refusals/{audioChecks} PCM checks. One actual isolated queued support turn; no CPU/window/audio device/player writes or earned campaign credit."];
    }
}
