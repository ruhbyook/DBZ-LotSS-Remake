using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcJumpTrainingPresentationChecks
{
    internal static object Run(PcContent content,byte[] rom,string proofPath,string audioPath)
    {
        using var proof=JsonDocument.Parse(File.ReadAllText(proofPath));var evidence=proof.RootElement;
        if(!evidence.GetProperty("Passed").GetBoolean())throw new InvalidDataException("Expected qualified Jump content.");
        var data=content.Data;var bank=data.BattleArtwork!.Skills!;var source=new OriginalEffectData(rom);var audio=new PcAudioBank(audioPath);
        PcJumpTrainingAudio.ValidateBank(data,audio);
        var checks=0;var futures=0;var rounds=0;var rendered=0;var sound=0;var vectors=0;var refusals=0;
        var sourceSounds=new List<object>();
        var silentPresentations=0;var audiblePresentations=0;
        var planeMemory=new EffectVmMemory(new byte[0x20000]);
        var startWrites=new OriginalBattleEffectSetup(planeMemory).Start(0x70);
        var startPin=Convert.FromHexString("A9328D0B21");
        var benignStartReassert=startWrites.Count==1&&startWrites[0].Register==0x210B&&startWrites[0].Value==0x32&&startPin.Select((value,i)=>source.ReadByte(0x05C9DC+i)==value).All(ok=>ok);

        var selectionHeader=Convert.FromHexString("A90F8D29148D6914");
        if(!selectionHeader.Select((value,index)=>source.ReadByte(0x0586EA+index)==value).All(ok=>ok))throw new InvalidDataException("Jump selected-actor fade header changed.");
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b));
        void Step(PcSession g,Action<PcSession> action)
        {
            var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Canonical Jump owner before public action");
            action(g);action(copy);Check(g.Save()==copy.Save(),"Exact saved public Jump future");futures++;
        }
        void Pages(PcSession g){for(var i=0;g.State.Dialogue is not null;i++){Check(i<25,"Bounded Jump dialogue");Step(g,x=>x.AdvanceDialogue());}}
        void Reject(PcSession g,Action<PcSave> edit)
        {
            var state=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(state);
            try{_=PcSession.Restore(content,JsonSerializer.Serialize(state));}catch(InvalidDataException){refusals++;return;}
            throw new InvalidOperationException("Malformed Jump display owner accepted.");
        }
        Check(benignStartReassert,"Primary C98F only reasserts the existing BG1/2 tile bases; retained BG3/4 are untouched");
        foreach(var hp in new[]{0,3,4,6,7,10,256,65535})foreach(var latch in new[]{0,1,2,3,254,255})foreach(var enemy in new[]{false,true})
        {
            var selected=PcJumpTrainingReference.Select(source,hp,10,latch,enemy);
            Check(PcJumpTrainingContext.Select(hp,10,latch,enemy)==selected.Effect,"Jump selection matches persistent-enemy quotient, low-byte wrap, latch bit1 and side");
            Check(selected.Latch==latch,"Jump selection retains the source latch");vectors++;
        }
        // Exact source stream regions, rather than bytes interpreted as commands
        // inside pose/coordinate operands. These contain08 result branches, not
        // a79 hit-count branch: hit1 andhit4 share their animation result owner.
        foreach(var span in new[]{(0x9EBF30,46),(0x9EBF5E,51),(0x9EBF91,118),(0x9EC007,49),(0x9EC038,65),(0x9EC079,77)})
        {
            var bytes=Enumerable.Range(0,span.Item2).Select(i=>source.ReadByte(span.Item1+i)).ToArray();
            for(var at=0;at<bytes.Length;)
            {
                var command=EffectCommandDecoder.Decode(bytes,at);Check(command.CommandId is not(0x79 or 0x2E or 0x2C or 0x32 or 0x3F),"Jump streams do not require a retained full-hit-count context");
                Check(command.CommandId is not(0x21 or 0x22 or 0x23 or 0x35),"Qualified training streams contain no sound-emitting marker, shared-object or explicit sound command");
                at+=command.EncodedLength??throw new InvalidDataException("Unknown Jump source command length.");
            }
        }
        foreach(var row in evidence.GetProperty("Contexts").EnumerateArray())
        {
            var player=row.GetProperty("Player").GetInt32();var enemy=row.GetProperty("Enemy").GetBoolean();var effect=row.GetProperty("Effect").GetInt32();
            var clip=bank.Find(enemy?85:player,0,enemy,row.GetProperty("Air").GetBoolean(),2,row.GetProperty("Result").GetInt32(),effect,PcJumpTrainingContext.Scene,enemy?player:85);
            Check(clip==row.GetProperty("Clip").GetInt32(),"Every actual Jump effect selects its keyed native clip");
            Check(row.GetProperty("TerrainMasks").EnumerateArray().Select(x=>x.GetInt32()).SequenceEqual(new[]{row.GetProperty("Air").GetBoolean()?8:12})&&(!row.GetProperty("SourcePlanesChanged").GetBoolean()||benignStartReassert),"Jump keeps the exact source BG3/4 mask; historical generic-write flag includes the proven idempotent210B=32 setup");
            var setup=row.GetProperty("Setup");Check(setup.GetProperty("Phase").GetInt32()==(enemy?1:0)&&setup.GetProperty("PlayerY").GetInt32()==112&&setup.GetProperty("EnemyY").GetInt32()==112&&setup.GetProperty("Training").GetInt32()==128&&setup.GetProperty("TierState").GetInt32()==2&&setup.GetProperty("PlayerFade").GetInt32()==0&&setup.GetProperty("EnemyFade").GetInt32()==15&&setup.GetProperty("PlayerX").GetInt32()==(effect<0x74?0x80:0x30)&&setup.GetProperty("AuxiliaryIdentity").GetInt32()==source.ReadByte(0x1D9522),"Jump entry retains source side phase and low actor Y");
        }
        PcSession Goku(int stage=0)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Map=7;g.State.X=128;g.State.Y=95;g.State.Facing=1;g.State.KingKaiStage=checked((byte)stage);
            g.State.Party=[PcFighter.Create(data,0,0,8)];g.State.StoredParty=[PcFighter.Create(data,9,1,9),PcFighter.Create(data,1,2,8)];g.State.StoryFlags.Add("chapter:king-kai");
            return g;
        }
        PcSession Piccolo()
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Map=61;g.State.RoomDoor=158;g.State.X=128;g.State.Y=142;g.State.Facing=1;g.State.WorldPlayerGroup=0;g.State.KingKaiStage=3;
            g.State.Party=[PcFighter.Create(data,57,0,27)];g.State.StoredParty=[PcFighter.Create(data,9,1,20),PcFighter.Create(data,1,2,6)];
            g.State.StoredParty[1].Hp=0;g.State.StoredParty[1].Ki=1;g.State.StoredParty[1].Unavailable=true;
            foreach(var c in Enumerable.Range(3,4))g.State.StoredParty.Add(PcFighter.Create(data,c==3?3:c==4?5:c==5?6:7,c,12));
            g.State.GokuShipField=new(){NamekOrder=[1,3,4,5,6]};g.State.GokuShipField.GravityWins[0]=5;
            g.State.StoryFlags.UnionWith(["quest:0","quest:8","quest:29","quest:64","quest:128","quest:130","quest:197"]);
            g.State.Story=new(){Stage=PcStoryStage.NamekGravitySetup,Gravity=new(){Phase=PcGravityPhase.PiccoloMapRequest,SceneRequested=true,StartDay=4,Won=true}};
            g=PcSession.Restore(content,g.Save());for(var i=0;i<81;i++)g.TickStory();
            for(var i=0;i<40;i++)g.Move(0,-1);for(var i=0;i<16;i++)g.Move(1,0);for(var i=0;i<10;i++)g.Move(0,-1);g.Move(1,0);
            return g;
        }
        foreach(var player in new[]{0,1})
        {
            var g=player==0?Goku():Piccolo();
            // Assisted component strength keeps the selected hero alive long
            // enough to perform Jump; these are not campaign-earned records.
            g.State.Party[0].Hp=g.State.Party[0].MaxHp=60000;g.State.Party[0].Bp=100000;
            Step(g,x=>x.Talk());Pages(g);
            if(player==1){for(var i=0;i<66;i++)Step(g,x=>x.TickStory());Pages(g);}
            Check(player==0?g.InKingKaiTraining:g.InPiccoloTraining,"Actual public talk enters the correct playable Jump owner");
            if(player==0)Step(g,x=>x.ChooseKingKaiCommand(0));else Step(g,x=>x.ChoosePiccoloTrainingCommand(0));
            var initialHp=g.State.Battle!.Enemies[0].Hp;var maxHp=g.State.Battle.Enemies[0].MaxHp;var stock=JsonSerializer.Serialize(g.State.Inventory);
            if(player==0)Step(g,x=>x.CommitKingKaiCard(0));else Step(g,x=>x.CommitPiccoloTrainingCard(0));rounds++;
            var b=g.State.Battle!;Check(b.SkillVisuals?.Any(v=>v.Value.Scene==PcJumpTrainingContext.Scene)==true,"An actual public Jump produces a source training clip");
            Check(!b.Events.Any(e=>e.Kind is PcBattleEventKind.FollowUp or PcBattleEventKind.Counterattack or PcBattleEventKind.Pursuit),"Source special training does not add ordinary follow-up or counter hits");
            Check(b.Events.Any(e=>!e.EnemyActor&&e.Action==0&&e.Kind==PcBattleEventKind.Damage),"The selected hero actually performs the public Jump action");
            Check(stock==JsonSerializer.Serialize(g.State.Inventory)&&b.UsedCards.Contains(0),"Jump consumes its real hand slot and preserves items");
            var hp=initialHp;
            for(var index=0;index<b.Events.Count;index++)
            {
                var e=b.Events[index];
                if(b.SkillVisuals?.TryGetValue(index,out var visual)==true&&visual.Scene==PcJumpTrainingContext.Scene)
                {
                    var expected=PcJumpTrainingContext.Select(hp,maxHp,visual.Context&2,e.EnemyActor);
                    Check(visual.Context==expected,$"Jump uses pre-contact enemy0 HP: player{player},event{index},side{e.EnemyActor},HP{hp}/{maxHp},effect{visual.Context:X2}/{expected:X2}");
                }
                if(!e.EnemyActor&&e.Target==0)hp-=e.Damage;
            }
            while(b.EventCursor<b.Events.Count)
            {
                var index=b.EventCursor;if(b.SkillVisuals?.TryGetValue(index,out var visual)!=true||visual.Scene!=PcJumpTrainingContext.Scene){Step(g,x=>x.AdvanceEvent());continue;}
                Step(g,x=>x.BeginBattlePresentation());PcTrainingHandChecks.FinishCaption(g);var clock=b.Presentation!;var clip=bank.Clips[clock.SkillClip!.Value];
                Check(clock.MotionClip is null&&!clock.PoseTimeline,"Jump uses its complete source display rather than generic approach poses");
                var hashes=evidence.GetProperty("SourceFrameHashes").GetProperty(clock.SkillClip.Value.ToString());
                var cue=PcBattleAudioPlayback.Key(clip.Motion);
                var sourceMotion=PcPhysicalMotionReference.Build(source,visual.Context,visual.Air,b.Events[index].EnemyActor,visual.Result,2,observeEffects:(_f,_m,_v,_front,_actors,_back)=>{},playerIdentity:visual.PlayerIdentity,enemyIdentity:85,jumpTraining:true);
                var soundMatches=sourceMotion.Cues.SequenceEqual(clip.Motion.Cues)&&sourceMotion.Frames.Length==clock.Frames;
                var hasSound=sourceMotion.Cues.Length>0;
                var soundOwner=new{Player=player,Event=index,Clip=clock.SkillClip.Value,Effect=visual.Context,visual.Result,Enemy=b.Events[index].EnemyActor,Frames=clock.Frames,SourceFrames=sourceMotion.Frames.Length,SourceCues=sourceMotion.Cues,NativeCues=clip.Motion.Cues,Cue=cue,SourceSilent=!hasSound};sourceSounds.Add(soundOwner);
                Check(soundMatches&&(!hasSound||audio.Contains(cue)),"Actual Jump retains its source sound commands and finite clock: "+JsonSerializer.Serialize(soundOwner));
                if(hasSound)audiblePresentations++;else silentPresentations++;
                Reject(g,s=>s.Battle!.SkillVisuals![index]=visual with{Context=visual.Context^1});
                Reject(g,s=>s.Battle!.SkillVisuals![index]=visual with{PlayerIdentity=player==0?1:0});
                Reject(g,s=>s.Battle!.Presentation!.Frames++);
                var mixer=new PcAudioMixer(audio){Volume=1};var playback=new PcBattleAudioPlayback(audio,mixer);var sample=0;var frames=clock.Frames;
                for(var frame=0;frame<frames;frame++)
                {
                    var foreground=PcBattleRenderer.Render(g,includeTerrain:false);
                    Check(Hash(foreground)==hashes[frame].GetString(),"Actual Jump display matches the qualified source frame");rendered++;
                    if(frame==0)
                    {
                        var full=PcBattleRenderer.Render(g);var terrain=new byte[full.Length];var f=clip.Motion.Frames[frame];var vf=clip.Visuals.Frames[frame];
                        Check(data.BattleArtwork.BackgroundIndex(g.State.Map,0,true)==10&&vf.TerrainMask>0,"King Kai and Piccolo Jump retain source arena10");
                        PcBattleRenderer.RenderBackdrop(content,10,f with{Layers=vf.TerrainMask},terrain);
                        var retained=Enumerable.Range(0,256*127).Count(at=>foreground[at*4+3]==0&&full.AsSpan(at*4,4).SequenceEqual(terrain.AsSpan(at*4,4)));
                        Check(retained>256&&!full.SequenceEqual(foreground),"Actual native Jump includes the retained training arena below the source sprites");
                    }
                    var save=g.Save();_=PcBattleRenderer.Render(g);Check(g.Save()==save,"Jump rendering is read-only");
                    playback.Synchronize(g);var end=(frame+1)*PcAudioBank.SampleRate/60;var pcm=new short[(end-sample)*2];mixer.Mix(pcm);
                    Check(hasSound?playback.ActiveCue==cue&&pcm.AsSpan().SequenceEqual(audio.Clip(cue).Samples.AsSpan(sample*2,pcm.Length)):
                        playback.ActiveCue is null&&playback.SamplePosition is null&&mixer.EffectVoices==0&&pcm.All(value=>value==0),"Jump source sound or silence follows its finite public presentation clock: "+JsonSerializer.Serialize(soundOwner));sample=end;sound++;
                    if(frame==0||frame==frames/2||frame==frames-1)
                    {
                        var restored=PcSession.Restore(content,save);Check(restored.Save()==save&&PcBattleRenderer.Render(restored).SequenceEqual(PcBattleRenderer.Render(g)),"Canonical Jump playback resumes exact pixels");
                        var upper = PcBattleRenderer.RenderContinuationUpper(g) ?? throw new InvalidDataException("Missing Jump upper rows.");
                        var selection = new PcBattleUiSelection(PcBattleUiMode.Playback, 0, 0, 0, 0, 0, []);
                        var picture = PcBattleUiRenderer.Render(g, selection);
                        Check(upper.Length == 40 * 256 * 4 && picture.AsSpan(0, upper.Length).SequenceEqual(upper),
                            "The normal Jump UI draws its complete upper background and sprites.");
                        Check(PcBattleUiRenderer.Render(restored, selection).SequenceEqual(picture) && g.Save() == save,
                            "Saved Jump upper rows resume through the full UI without changing gameplay.");
                        var resumedMixer=new PcAudioMixer(audio){Volume=1};var resumed=new PcBattleAudioPlayback(audio,resumedMixer);resumed.Synchronize(restored);
                        var part=new short[128];resumedMixer.Mix(part);Check(hasSound?resumed.ActiveCue==cue&&part.AsSpan().SequenceEqual(audio.Clip(cue).Samples.AsSpan(frame*PcAudioBank.SampleRate/60*2,part.Length)):
                            resumed.ActiveCue is null&&resumed.SamplePosition is null&&resumedMixer.EffectVoices==0&&part.All(value=>value==0),"Saved Jump source sound or silence resumes at the same frame: "+JsonSerializer.Serialize(soundOwner));
                        Step(g,x=>x.TickBattlePresentation());
                    }
                    else g.TickBattlePresentation();
                }
                PcTrainingHandChecks.FinishCaption(g);Check(b.EventCursor==index+1&&b.Presentation is null,"Jump presentation releases its event exactly once");
            }
        }
        var duel=Goku(3);duel.State.StoryFlags.Add("quest:0");duel.State.Party[0].Hp=duel.State.Party[0].MaxHp=60000;duel.State.Party[0].Bp=100000;Step(duel,x=>x.Talk());Pages(duel);Check(duel.State.Story?.Stage==PcStoryStage.KingKaiDuel&&duel.State.Battle?.Encounter==27&&!duel.InKingKaiTraining,"The public King Kai duel retains its ordinary owner");
        Step(duel,x=>x.CommitRound([new(0,0,0,x.BattleOrderTargets(0,0,0)[0])]));Check(duel.State.Battle!.PhysicalVisuals?.Count>0&&duel.State.Battle.SkillVisuals?.All(v=>v.Value.Scene!=PcJumpTrainingContext.Scene)!=false,"Ordinary duel physical recording stays on the existing motion path");
        return new{Passed=true,Checks=checks,SourceSelectionVectors=vectors,ActualPublicJumpRounds=rounds,SavedFutures=futures,RenderedFrames=rendered,SoundFrames=sound,SilentPresentations=silentPresentations,AudiblePresentations=audiblePresentations,SourceSoundOwnership=sourceSounds,MalformedRefusals=refusals,OrdinaryDuelControl=true,BenignStartPlaneReassert=benignStartReassert,OriginalCpuExecuted=false,GameWindowOpened=false,AudioDeviceOpened=false,GravityTrainingComplete=false,CampaignComplete=false,Scope="Assisted component fixtures enter actual King Kai/Piccolo Jump through public owners; source selection, finite complete display, saved pixels/audio and ordinary duel control. No training progress or earned campaign claim."};
    }
}
