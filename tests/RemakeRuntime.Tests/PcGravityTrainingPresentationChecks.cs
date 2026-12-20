using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcGravityTrainingPresentationChecks
{
    internal static object Run(PcContent content,byte[] rom,string proofPath,string audioPath)
    {
        using var proof=JsonDocument.Parse(File.ReadAllText(proofPath));var evidence=proof.RootElement;
        if(!evidence.GetProperty("Passed").GetBoolean())throw new InvalidDataException("Expected qualified ship gravity content.");
        var data=content.Data;var source=new OriginalEffectData(rom);var bank=data.BattleArtwork!.Skills!;var audio=new PcAudioBank(audioPath);PcJumpTrainingAudio.ValidateBank(data,audio);
        var checks=0;var futures=0;var rasters=0;var pcmFrames=0;var refusals=0;var actualPresentations=0;
        var sourceSounds=new List<object>();
        var silentPresentations=0;var audiblePresentations=0;
        var planeMemory=new EffectVmMemory(new byte[0x20000]);
        var startWrites=new OriginalBattleEffectSetup(planeMemory).Start(0x70);
        var startPin=Convert.FromHexString("A9328D0B21");
        var benignStartReassert=startWrites.Count==1&&startWrites[0].Register==0x210B&&startWrites[0].Value==0x32&&startPin.Select((value,i)=>source.ReadByte(0x05C9DC+i)==value).All(ok=>ok);

        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        void Step(PcSession g,Action<PcSession> action)
        {
            var saved=g.Save();var restored=PcSession.Restore(content,saved);Check(restored.Save()==saved,"Canonical public gravity owner");
            action(g);action(restored);Check(g.Save()==restored.Save(),"Exact saved public gravity future");futures++;
        }
        void Reject(PcSession g,Action<PcSave> edit)
        {
            var s=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(s);
            try{_=PcSession.Restore(content,JsonSerializer.Serialize(s));}catch(InvalidDataException){refusals++;return;}
            throw new InvalidOperationException("Malformed ship gravity presentation accepted.");
        }
        Check(benignStartReassert,"Primary C98F only reasserts the existing BG1/2 tile bases; retained BG3/4 are untouched");
        Check(data.Map(61).Interior&&data.Rooms.Single(room=>room.Door==158).Map==61,"The qualified gravity venue is ship interior61/door158; its story owner supplies retained battle flags16");
        var portrait=PcGravityTrainingReference.Portrait(source,86);Check(portrait==(0x96,86),"Source gravity portrait resource96 does not replace the persistent opponent identity");
        foreach(var row in evidence.GetProperty("Contexts").EnumerateArray())
        {
            var target=row.GetProperty("Opponent").GetInt32();var enemy=row.GetProperty("Enemy").GetBoolean();var effect=row.GetProperty("Effect").GetInt32();var result=row.GetProperty("Result").GetInt32();
            Check(bank.Find(enemy?target:57,0,enemy,false,16,result,effect,PcJumpTrainingContext.Scene,enemy?57:target)==row.GetProperty("Clip").GetInt32(),"Every real machine target retains its keyed gravity clip");
            var setup=row.GetProperty("Setup");
            Check(setup.GetProperty("Phase").GetInt32()==(enemy?1:0)&&setup.GetProperty("Layers").GetInt32()==0x14&&setup.GetProperty("Range").GetInt32()==0&&
                  setup.GetProperty("PlayerY").GetInt32()==112&&setup.GetProperty("EnemyY").GetInt32()==112&&setup.GetProperty("PlayerFade").GetInt32()==0&&setup.GetProperty("EnemyFade").GetInt32()==15&&
                  setup.GetProperty("TierState").GetInt32()==2&&setup.GetProperty("AuxiliaryIdentity").GetInt32()==128,"Gravity retains its source side/low-Y/tier5 header, zero range and absent auxiliary actor");
            Check(row.GetProperty("TerrainMasks").EnumerateArray().Select(x=>x.GetInt32()).SequenceEqual(new[]{4})&&(!row.GetProperty("SourcePlanesChanged").GetBoolean()||benignStartReassert),"Gravity keeps the exact source BG3 mask; historical generic-write flag includes the proven idempotent210B=32 setup");
        }
        // Component fixture at the actual machine. All subsequent choices,
        // card resolution, playback and Stop return use the public APIs.
        var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Map=61;g.State.RoomDoor=158;g.State.X=128;g.State.Y=139;g.State.Facing=1;g.State.WorldPlayerGroup=0;
        g.State.Party=[PcFighter.Create(data,57,0,17)];g.State.Party[0].Hp=g.State.Party[0].MaxHp=60000;g.State.Party[0].Bp=100;
        g.State.StoredParty=[PcFighter.Create(data,9,1,20)];g.State.GokuShipField=new(){NamekOrder=[1]};g.State.PendingFieldScript=69;
        var inventory=JsonSerializer.Serialize(g.State.Inventory);var money=g.State.Zeni;var stored=JsonSerializer.Serialize(g.State.StoredParty);var xp=g.State.Party[0].Experience;
        Step(g,x=>Check(x.ContinuePendingStory(),"Machine contact starts the native gravity setup"));
        for(var i=0;i<3;i++)Step(g,x=>x.AdvanceDialogue());
        Check(g.State.Dialogue?.WaitTicks==97,"Actual gravity setup keeps its message countdown");for(var i=0;i<97;i++)Step(g,x=>x.TickDialogue());Step(g,x=>x.AdvanceDialogue());
        Check(g.State.Dialogue?.Choice==45&&g.SelectedGravity==10,"Actual public gravity selector reaches10x");Step(g,x=>x.ConfirmGravity());for(var i=0;i<66;i++)Step(g,x=>x.TickStory());
        Check(g.InGravityTraining&&g.State.Battle is{Encounter:91}&&g.State.Battle.Enemies[0].Id==86&&g.ScriptedBattleBackground==11,"Qualified ship owner enters arena11 with its real target86");
        var hp=g.State.Battle!.Enemies[0].Hp;var maxHp=g.State.Battle.Enemies[0].MaxHp;var ki=g.State.Party[0].Ki;var hand=g.State.Hand.ToArray();
        Step(g,x=>x.ChooseGravityCommand(0));Step(g,x=>x.CommitGravityCard(0));var b=g.State.Battle!;
        Check(g.State.Phase==PcPhase.Battle&&b.UsedCards.Contains(0)&&b.SkillVisuals?.Any(p=>p.Value.Scene==PcJumpTrainingContext.Scene&&p.Value.Flags==16)==true,"One actual public gravity Jump records its source scene and remains available for Stop");
        Check(!b.Events.Any(e=>e.Kind is PcBattleEventKind.FollowUp or PcBattleEventKind.Counterattack or PcBattleEventKind.Pursuit),"Source special gravity training adds no ordinary continuation hits");
        Check(g.State.Party[0].Ki==ki&&g.State.Party[0].Experience==xp&&inventory==JsonSerializer.Serialize(g.State.Inventory)&&money==g.State.Zeni,"Actual gravity Jump preserves Ki, XP, items and money");
        for(var index=0;index<b.Events.Count;index++)
        {
            var e=b.Events[index];
            if(b.SkillVisuals?.TryGetValue(index,out var visual)==true&&visual.Flags==16)
                Check(visual.Context==PcJumpTrainingContext.Select(hp,maxHp,visual.Context&2,e.EnemyActor),"Gravity effect uses pre-contact persistent enemy0 health for either attacking side");
            if(!e.EnemyActor&&e.Target==0)hp-=e.Damage;
        }
        while(b.EventCursor<b.Events.Count)
        {
            var index=b.EventCursor;if(b.SkillVisuals?.TryGetValue(index,out var visual)!=true||visual.Flags!=16){Step(g,x=>x.AdvanceEvent());continue;}
            Step(g,x=>x.BeginBattlePresentation());PcTrainingHandChecks.FinishCaption(g);var clock=b.Presentation!;var clip=bank.Clips[clock.SkillClip!.Value];actualPresentations++;
            Check(!clock.PoseTimeline&&clock.MotionClip is null&&clock.PlayerIdentity==57&&clock.EnemyIdentity==86,"Gravity retains real battle identities with complete source sprite ownership");
            var hashes=evidence.GetProperty("SourceFrameHashes").GetProperty(clock.SkillClip.Value.ToString());var cue=PcBattleAudioPlayback.Key(clip.Motion);
            var sourceMotion=PcPhysicalMotionReference.Build(source,visual.Context,false,b.Events[index].EnemyActor,visual.Result,16,observeEffects:(_f,_m,_v,_front,_actors,_back)=>{},playerIdentity:57,enemyIdentity:86,gravityTraining:true);
            var soundMatches=sourceMotion.Cues.SequenceEqual(clip.Motion.Cues)&&sourceMotion.Frames.Length==clock.Frames;
            var hasSound=sourceMotion.Cues.Length>0;
            var soundOwner=new{Event=index,Clip=clock.SkillClip.Value,Effect=visual.Context,visual.Result,Enemy=b.Events[index].EnemyActor,Frames=clock.Frames,SourceFrames=sourceMotion.Frames.Length,SourceCues=sourceMotion.Cues,NativeCues=clip.Motion.Cues,Cue=cue,SourceSilent=!hasSound};sourceSounds.Add(soundOwner);
            Check(soundMatches&&(!hasSound||audio.Contains(cue)),"Gravity Jump retains its source sound commands and finite clock: "+JsonSerializer.Serialize(soundOwner));
            if(hasSound)audiblePresentations++;else silentPresentations++;
            Reject(g,s=>s.Battle!.SkillVisuals![index]=visual with{Air=true});Reject(g,s=>s.Battle!.SkillVisuals![index]=visual with{EnemyIdentity=85});Reject(g,s=>s.Battle!.SkillVisuals![index]=visual with{Context=visual.Context^1});
            var mixer=new PcAudioMixer(audio){Volume=1};var playback=new PcBattleAudioPlayback(audio,mixer);var sample=0;var frames=clock.Frames;
            for(var frame=0;frame<frames;frame++)
            {
                var foreground=PcBattleRenderer.Render(g,includeTerrain:false);Check(Hash(foreground)==hashes[frame].GetString(),"Public gravity movie matches the qualified source sprite/effect frame");rasters++;
                var save=g.Save();var full=PcBattleRenderer.Render(g);Check(g.Save()==save,"Gravity rendering is read-only");
                if(frame==0)
                {
                    var terrain=new byte[full.Length];var f=clip.Motion.Frames[0];var vf=clip.Visuals.Frames[0];PcBattleRenderer.RenderBackdrop(content,11,f with{Layers=vf.TerrainMask},terrain);
                    Check(vf.TerrainMask==4&&Enumerable.Range(0,256*127).Count(at=>foreground[at*4+3]==0&&full.AsSpan(at*4,4).SequenceEqual(terrain.AsSpan(at*4,4)))>256,"Actual gravity playback keeps arena11 instead of ordinary arena7");
                }
                playback.Synchronize(g);var end=(frame+1)*PcAudioBank.SampleRate/60;var samples=new short[(end-sample)*2];mixer.Mix(samples);
                Check(hasSound?playback.ActiveCue==cue&&samples.AsSpan().SequenceEqual(audio.Clip(cue).Samples.AsSpan(sample*2,samples.Length)):
                    playback.ActiveCue is null&&playback.SamplePosition is null&&mixer.EffectVoices==0&&samples.All(value=>value==0),"Gravity source sound or silence follows the public animation frame: "+JsonSerializer.Serialize(soundOwner));sample=end;pcmFrames++;
                if(frame==0||frame==frames/2||frame==frames-1)
                {
                    var loaded=PcSession.Restore(content,save);Check(loaded.Save()==save&&PcBattleRenderer.Render(loaded).SequenceEqual(full),"Saved gravity playback resumes exact native pixels");
                    var upper = PcBattleRenderer.RenderContinuationUpper(g) ?? throw new InvalidDataException("Missing gravity upper rows.");
                    var selection = new PcBattleUiSelection(PcBattleUiMode.Playback, 0, 0, 0, 0, 0, []);
                    var picture = PcBattleUiRenderer.Render(g, selection);
                    Check(upper.Length == 40 * 256 * 4 && picture.AsSpan(0, upper.Length).SequenceEqual(upper),
                        "The normal gravity UI draws the ship background and complete upper sprites.");
                    Check(PcBattleUiRenderer.Render(loaded, selection).SequenceEqual(picture) && g.Save() == save,
                        "Saved gravity upper rows resume through the full UI without changing gameplay.");
                    var resumedMixer=new PcAudioMixer(audio){Volume=1};var resumed=new PcBattleAudioPlayback(audio,resumedMixer);resumed.Synchronize(loaded);var part=new short[128];resumedMixer.Mix(part);
                    Check(hasSound?resumed.ActiveCue==cue&&part.AsSpan().SequenceEqual(audio.Clip(cue).Samples.AsSpan(frame*PcAudioBank.SampleRate/60*2,part.Length)):
                        resumed.ActiveCue is null&&resumed.SamplePosition is null&&resumedMixer.EffectVoices==0&&part.All(value=>value==0),"Saved gravity source sound or silence resumes at the same frame: "+JsonSerializer.Serialize(soundOwner));Step(g,x=>x.TickBattlePresentation());
                }
                else g.TickBattlePresentation();
            }
            PcTrainingHandChecks.FinishCaption(g);Check(b.EventCursor==index+1&&b.Presentation is null,"Gravity movie retires exactly one real event");
        }
        var remainingHp=g.State.Party[0].Hp;Step(g,x=>x.ChooseGravityCommand(1));Step(g,x=>x.ConfirmGravityStop(true));for(var i=0;i<44;i++)Step(g,x=>x.TickStory());
        Check(g.State.Story is null&&g.State.Phase==PcPhase.Field&&g.State.Battle is null&&g.State.X==128&&g.State.Y==142&&g.State.RoomDoor==158,"Public Stop keeps the exact44-tick ship field return");
        Check(g.GokuTravelDays==0&&g.State.GokuShipField!.GravityWins.All(w=>w==0)&&g.State.Party[0].Experience==xp&&g.State.Party[0].Hp==remainingHp&&g.State.Party[0].Ki==ki,"Stop adds no day, win or XP and preserves actual remaining HP/Ki");
        Check(inventory==JsonSerializer.Serialize(g.State.Inventory)&&money==g.State.Zeni&&stored==JsonSerializer.Serialize(g.State.StoredParty.Where(p=>p.Curve!=0))&&g.State.Hand.Take(4).SequenceEqual(hand.Skip(1)),"Gravity Stop preserves held resources and survivor card order before the trailing refill");
        return new{Passed=true,Checks=checks,SavedFutures=futures,ActualPublicJumpRounds=1,ActualPresentations=actualPresentations,NativeRasters=rasters,PcmFrames=pcmFrames,SilentPresentations=silentPresentations,AudiblePresentations=audiblePresentations,SourceSoundOwnership=sourceSounds,MalformedRefusals=refusals,PublicStopReturn=true,StaticShipMapFlags=(int)data.BattleArtwork.MapFlags[61],RetainedGravityFlags=16,BenignStartPlaneReassert=benignStartReassert,OriginalCpuExecuted=false,GameWindowOpened=false,AudioDeviceOpened=false,CampaignComplete=false,Scope="Assisted component fixture uses actual public ship machine selection, gravity Jump, complete source display/audio, canonical saved futures and Stop return; existing victory/reward logic is unchanged. No paid or campaign training session consumed."};
    }
}
