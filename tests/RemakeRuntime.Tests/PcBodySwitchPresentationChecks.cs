using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Battle.Damage;

internal static class PcBodySwitchPresentationChecks
{
    internal static string[] Run(PcContent content,byte[] rom,string output,string? audioPath=null,bool scenes=true)
    {
        var bank=content.Data.BattleArtwork!.Skills!;var tracks=bank.Tracks.Where(t=>t.Scene==5).ToArray();
        var checks=0;var rasters=0;var saves=0;var guards=0;var turns=0;var pcm=0;
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);checks++;}
        Check(tracks.Length>0&&tracks.All(t=>t.Actor is 49 or 98&&t.Action==46&&t.Target is not null&&PcBodySwitchVisualContext.Valid(t.Context,t.Result)),"Body Switch owners preserve side,recipient,result and both affinity bits");
        if(scenes)using(var parent=new PcRetainedContent(Path.Combine(output,"pc-yajirobe-support12915/game.pcdata")))
        {
            var old=parent.Data.BattleArtwork.Skills!;
            Check(bank.Tracks.Take(old.Tracks.Length).SequenceEqual(old.Tracks),"Earlier native scene owner order remains exact");
            for(var i=0;i<old.Clips.Length;i++)Check(PcRetainedSkillClips.Matches(bank.Clips[i],old.Clips[i]),"Earlier full scene clip remains exact");
            foreach(var image in parent.Data.Images)Check(PcRetainedImages.Matches(content,parent,image),"Earlier source image/palette/depth remains exact");
            Check(content.Data.PreviousContentIdentities.Contains(parent.Identity),"Previous saved content identity remains accepted");
        }
        foreach(var t in tracks)Check(bank.Find(t.Actor,t.Action,t.Enemy,t.Air,t.Flags,t.Result,t.Context,t.Scene,t.Target)==t.Clip,"Body Switch owner resolves exact key");
        Check(bank.Find(49,46,true,false,0,4,1,5) is null,"Missing recipient cannot select arbitrary body pixels");
        var oldReport=JsonNode.Parse(File.ReadAllText(Path.Combine(output,"held12867-full.json")))!;
        var oldRoot=oldReport["CaptureDirectory"]!.GetValue<string>();
        PcSession Fixture(string name)=>PcSession.Restore(content,File.ReadAllText(Path.Combine(oldRoot,name+".pcsave.json")));
        var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);var textures=new HashSet<string>();
        string Texture(byte[] pixels,int size,byte[]? depth)
        {
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);hash.AppendData(pixels);if(depth is not null)hash.AppendData(depth);var id="battle/skills/"+Convert.ToHexString(hash.GetHashAndReset());
            if(textures.Add(id)){var im=content.Image(id);Check(im.Width==size&&im.Height==(depth is null?size:128)&&content.Pixels(id).SequenceEqual(pixels)&&((depth is null&&im.Priority is null)||(depth is not null&&im.Priority is not null&&depth.SequenceEqual(im.Priority))),"Native Body Switch texture/depth exactly matches source");}return id;
        }
        var rasterGame=Fixture("ginyu-party-first-planning");var rb=rasterGame.State.Battle!;var clipCount=0;
        foreach(var t in scenes?tracks.DistinctBy(t=>t.Clip):[])
        {
            var state=PcBodySwitchVisualContext.State(t.Context);var frog=state==128;
            rb.Presentation=null;rb.PhysicalVisuals=null;rb.Events=[new(0,t.Enemy,0,46,0,state==0,frog,frog?PcBattleEventKind.Frog:PcBattleEventKind.BodySwitch)];rb.EventCursor=0;
            rb.SkillVisuals=new(){[0]=new(46,t.Result,t.Flags,t.Air,t.Enemy?t.Target!.Value:t.Actor,t.Enemy?t.Actor:t.Target!.Value){Scene=5,Context=t.Context}};
            rasterGame.BeginBattlePresentation();Check(rb.Presentation!.SkillClip==t.Clip,"Native Body Switch selects source-resolved prepass identities");
            var result=new BattleResultState(t.Result==0?0:1,t.Result==0?0:t.Result-1,0);
            var (actual,_)=PcRaditzSceneReference.BuildBodySwitch(source,graphics,rb.Presentation.PlayerIdentity,rb.Presentation.EnemyIdentity,t.Enemy,t.Air,t.Flags,state,result,Texture,
                observe:(frame,m,v,layers)=>
                {
                    rb.Presentation!.Frame=frame;var fill=bank.Clips[t.Clip].Visuals.Frames[frame].Fills[0] is not null;
                    Check(PcBattleRenderer.Render(rasterGame,includeTerrain:false).SequenceEqual(layers.Reference(m,v,actors:true,fill:fill)),"Native Body Switch full ordered sprites/layers match source frame");rasters++;
                },playerFavorite:(t.Context&256)!=0?6:0,enemyFavorite:(t.Context&512)!=0?6:0);
            Check(PcRetainedSkillClips.Matches(actual,bank.Clips[t.Clip]),"Whole native Body Switch geometry,visibility,cues and layer clock match source");
            foreach(var frame in new[]{0,rb.Presentation!.Frames/2,rb.Presentation.Frames-1})
            {
                rb.Presentation.Frame=frame;var saved=rasterGame.Save();var copy=PcSession.Restore(content,saved);
                Check(copy.Save()==saved&&PcBattleRenderer.Render(copy).SequenceEqual(PcBattleRenderer.Render(rasterGame)),"Body Switch restores exact clock,prepass appearances and pixels");saves++;
            }
            if(++clipCount%20==0)Console.WriteLine($"Checked {clipCount} distinct Body Switch clips/{rasters} source composites.");
        }
        var validator=typeof(PcSkillAnimationData).GetMethod("Validate",System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.NonPublic)!;
        var at=Array.FindIndex(bank.Tracks,t=>t.Scene==5);var original=bank.Tracks[at];
        foreach(var malformed in new[]{original with{Target=null},original with{Target=-1},original with{Actor=0},original with{Action=0},original with{Context=2},original with{Context=1024},original with{Scene=0}})
        {
            try{bank.Tracks[at]=malformed;var refused=false;try{validator.Invoke(null,[content.Data]);}catch(System.Reflection.TargetInvocationException ex)when(ex.InnerException is InvalidDataException){refused=true;}Check(refused,"Production validator refuses malformed Body Switch owner");guards++;}finally{bank.Tracks[at]=original;}
        }
        var audio=audioPath is null?null:new PcAudioBank(audioPath);var root=PcCapturePaths.Root(content,output);
        void Drain(PcSession g){while(g.State.Battle is{} b&&b.EventCursor<b.Events.Count)g.AdvanceEvent();}
        void VerifyTurn(PcSession g,string name,int expectedPlayer,int expectedEnemy,bool enemy,int state)
        {
            var b=g.State.Battle!;var index=b.Events.FindIndex(e=>e.Kind is PcBattleEventKind.BodySwitch or PcBattleEventKind.Frog);
            Check(index>=0&&b.SkillVisuals?.TryGetValue(index,out _)==true,"Actual resolved Body Switch turn records a native display owner");
            var v=b.SkillVisuals![index];Check(v.Scene==5&&v.PlayerIdentity==expectedPlayer&&v.EnemyIdentity==expectedEnemy&&b.Events[index].EnemyActor==enemy&&PcBodySwitchVisualContext.State(v.Context)==state,"Actual completed prepass is captured before native body mutation");turns++;
            while(b.EventCursor<index)g.AdvanceEvent();g.BeginBattlePresentation();b.Presentation!.Frame=b.Presentation.Frames/2;
            var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved&&PcBattleRenderer.Render(copy).SequenceEqual(PcBattleRenderer.Render(g)),"Actual Body Switch middle save restores exact scene pixels");saves++;
            File.WriteAllText(Path.Combine(root,name+".pcsave.json"),saved);
            if(audio is not null)
            {
                var mixer=new PcAudioMixer(audio){Volume=1};var play=new PcBattleAudioPlayback(audio,mixer);play.Synchronize(copy);var clip=bank.Clips[b.Presentation.SkillClip!.Value].Motion;var key=PcBattleAudioPlayback.Key(clip);var cursor=b.Presentation.Frame*32000/60;
                Check(play.ActiveCue==key&&play.SamplePosition==cursor,"Saved Body Switch resumes finite PCM at exact sample cursor");var samples=new short[512];mixer.Mix(samples);Check(samples.SequenceEqual(audio.Clip(key).Samples.AsSpan(cursor*2,512).ToArray()),"Saved Body Switch PCM matches bundled source segment");pcm+=2;
            }
            void Reject(Action<JsonObject> mutate)
            {var json=JsonNode.Parse(saved)!.AsObject();mutate(json);try{_=PcSession.Restore(content,json.ToJsonString());}catch(Exception ex)when(ex is ArgumentException or InvalidDataException){guards++;return;}throw new InvalidOperationException("Accepted malformed Body Switch saved owner");}
            Reject(j=>j["Battle"]!["SkillVisuals"]![index.ToString()]!["Context"]=2);
            Reject(j=>j["Battle"]!["SkillVisuals"]![index.ToString()]!["Action"]=9);
            Reject(j=>j["Battle"]!["SkillVisuals"]![index.ToString()]!["Scene"]=0);
            var resources=JsonSerializer.Serialize(new{g.State.Party,g.State.Inventory,g.State.AttackRandom,g.State.DefenseRandom,Enemies=b.Enemies});
            while(g.BattlePresentationActive){g.TickBattlePresentation();copy.TickBattlePresentation();Check(g.Save()==copy.Save(),"Saved Body Switch remaining event and resource future match");}
            Check(resources==JsonSerializer.Serialize(new{g.State.Party,g.State.Inventory,g.State.AttackRandom,g.State.DefenseRandom,Enemies=b.Enemies}),"Body Switch playback does not repeat the swap,HP/Ki/XP,item consumption or gameplay RNG");Drain(g);Console.WriteLine("Checked actual Body Switch turn and saved future: "+name);
        }
        var solo=Fixture("ginyu-solo-first-planning");solo.State.TestAssisted=true;var p=solo.State.Party[0];p.Hp=p.MaxHp=60000;p.Bp=0x700000;p.BattlePowerBackup=p.Bp;p.PowerCard=5;solo.State.Hand[0]=new(8,8,0);var foe=solo.State.Battle!.Enemies[0];foe.Hp=5;foe.Bp=1;foe.Attack=foe.Defense=1;foe.Style=0;solo.State.Inventory.Add(new(24,0x84));
        solo.CommitRound([new(0,0,0,0)]);Check(solo.State.Party[0].Id==49&&solo.State.Party[0].Hp==10&&solo.State.Inventory.Any(i=>i.Id==24),"Forced solo switch retains original ten-HP body and ignores frog");VerifyTurn(solo,"body-switch-native-forced",57,49,true,1);
        solo.State.Hand[0]=new(8,8,5);foe=solo.State.Battle!.Enemies[0];foe.Bp=1;foe.Attack=foe.Defense=1;foe.Style=0;foe.Status=0x81;
        solo.CommitRound([new(0,0,4,0)]);VerifyTurn(solo,"body-switch-native-solo-repeat",49,49,false,1);
        foreach(var changed in new[]{"plain","swapped"})
        {
            var frog=Fixture($"ginyu-party-burter-{changed}-request");frog.TickStory();frog.State.TestAssisted=true;var b=frog.State.Battle!;var target=frog.State.Party[0].Id;
            foreach(var actor in frog.State.Party){actor.Hp=actor.MaxHp=60000;actor.Bp=200000;actor.BattlePowerBackup=actor.Bp;}
            for(var i=0;i<5;i++)frog.State.Hand[i]=new(1,1,0);
            b.Enemies[0].Hp=198;b.Enemies[0].Bp=100000;b.Enemies[0].Style=5;b.Enemies[0].Attack=b.Enemies[0].Defense=8;b.Enemies[1].Attack=b.Enemies[1].Defense=1;b.Enemies[1].Style=0;b.Enemies[1].Bp=0x700000;
            frog.State.Inventory.Add(new(24,0x84));frog.State.Inventory.Add(new(24,0x84));var count=frog.State.Inventory.Count(i=>i.Id==24);
            frog.CommitRound([new(0,0,0,1)]);Check(frog.State.Inventory.Count(i=>i.Id==24)==count-1&&frog.State.Battle!.Enemies[0].Hp==0,"Actual N.Frog consumes exactly one entry and KOs caster: "+JsonSerializer.Serialize(new{changed,Before=count,After=frog.State.Inventory.Count(i=>i.Id==24),EnemyHp=frog.State.Battle!.Enemies[0].Hp,frog.State.Battle.Events}));VerifyTurn(frog,"body-switch-native-frog-"+changed,target,changed=="swapped"?98:49,true,128);
        }
        var party=Fixture("ginyu-party-first-planning");party.State.TestAssisted=true;party.State.Inventory.RemoveAll(i=>i.Id==24);party.State.Ticks=(party.State.Ticks&~7L)|4;
        foreach(var actor in party.State.Party){actor.Hp=actor.MaxHp=60000;actor.Bp=50000;actor.BattlePowerBackup=actor.Bp;}
        party.State.Party[1].Bp=200000;party.State.Party[1].BattlePowerBackup=200000;party.State.Hand[0]=new(1,1,0);party.State.Hand[1]=new(1,1,0);
        var pb=party.State.Battle!;pb.Enemies[0].Hp=198;pb.Enemies[0].Bp=150000;pb.Enemies[0].Style=5;pb.Enemies[0].Attack=pb.Enemies[0].Defense=8;pb.Enemies[1].Style=0;pb.Enemies[1].Attack=pb.Enemies[1].Defense=1;pb.Enemies[1].Bp=150000;pb.Enemies[1].Status=0x81;
        var seedFound=false;
        for(var seed=0;seed<1024;seed++){party.State.AttackRandom=(ushort)seed;var preview=PcSession.Restore(content,party.Save());preview.CommitRound([new(0,0,0,1),new(1,1,0,1)]);if(preview.State.Story!.GinyuParty!.Body is{State:2,Player:1,Enemy:0}&&preview.State.Party[1].Hp==10){seedFound=true;break;}}
        Check(seedFound,"Controlled source seed isolates successful strongest-target Body Switch");party.CommitRound([new(0,0,0,1),new(1,1,0,1)]);VerifyTurn(party,"body-switch-native-party-strong",80,98,true,1);
        party.State.Hand[1]=new(8,8,5);foreach(var enemyActor in party.State.Battle!.Enemies){enemyActor.Style=0;enemyActor.Attack=enemyActor.Defense=1;enemyActor.Status=0x81;}
        party.CommitRound([new(1,1,4,1)]);VerifyTurn(party,"body-switch-native-party-repeat",49,49,false,1);
        return [$"Native Body Switch:{checks} checks/{rasters} exact source composites/{clipCount} distinct clips/{turns} actual isolated turns/{saves} saved pixel owners/{guards} malformed-owner refusals/{pcm} exact saved PCM checks. No CPU/window/audio device/player writes or earned campaign credit. Captures:{root}"];
    }
}
