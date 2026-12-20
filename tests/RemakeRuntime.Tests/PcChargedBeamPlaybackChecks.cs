using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

internal static class PcChargedBeamPlaybackChecks
{
    internal static object Run(PcContent content,string configuration)
    {
        static string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        using var configDocument=JsonDocument.Parse(File.ReadAllBytes(configuration));var config=configDocument.RootElement;
        var checks=0;var futures=0;var renders=0;var seeks=0;var refusals=0;var phaseCases=new List<object>();
        var installedSaves=new List<object>();
        var installedSaveDirectory=config.TryGetProperty("InstalledSaveDirectory",out var savedDirectory)?savedDirectory.GetString():null;
        if(installedSaveDirectory is not null)
        {
            if(Directory.Exists(installedSaveDirectory))throw new IOException("Preserve earlier installed-save fixtures.");
            Directory.CreateDirectory(installedSaveDirectory);
        }
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidOperationException(why);}
        byte[] Pin(string name)
        {var bytes=File.ReadAllBytes(config.GetProperty(name).GetString()!);Check(Hash(bytes)==config.GetProperty(name+"Sha256").GetString(),"Exact charged public pin "+name);return bytes;}
        var indexed = new PcIndexedSkillPlaybackEvidence(content, config, Check);
        var packetBytes=Pin("NativeContext");using var packet=JsonDocument.Parse(packetBytes);var input=packet.RootElement;
        var sourceBytes=Pin("SourceProof");using var source=JsonDocument.Parse(sourceBytes);var proof=source.RootElement;
        var nativeBytes=Pin("NativePulseProof");using var native=JsonDocument.Parse(nativeBytes);var nativeProof=native.RootElement;
        using var micro=JsonDocument.Parse(Pin("PaletteMicroProof"));
        Check((input.GetProperty("ContentIdentity").GetString()==content.Identity||content.Data.PreviousContentIdentities.Contains(input.GetProperty("ContentIdentity").GetString()!))&&proof.GetProperty("Passed").GetBoolean()&&
            proof.GetProperty("NativeContextSha256").GetString()==Hash(packetBytes)&&proof.GetProperty("NativeLibraryCalls").GetInt32()==0&&!proof.GetProperty("OriginalCpuExecuted").GetBoolean(),
            "Actual charged source uses this unchanged resolved content and exact observed packet");
        Check(nativeProof.GetProperty("Passed").GetBoolean()&&nativeProof.GetProperty("StrictNativeSourceFrames").GetInt32()==543&&
            nativeProof.GetProperty("IsolatedBodyRgbaComparisons").GetInt32()==1086&&nativeProof.GetProperty("SourcePoseOffsetComparisons").GetInt32()==1086&&
            nativeProof.GetProperty("SourceProofSha256").GetString()==Hash(sourceBytes)&&nativeProof.GetProperty("NativeContextSha256").GetString()==Hash(packetBytes)&&
            nativeProof.GetProperty("NativeClip").GetInt32()==5460&&nativeProof.GetProperty("PalettePhase").GetInt32()==4,
            "Pinned full543 charged source/native body/offset proof");
        Check(micro.RootElement.GetProperty("Passed").GetBoolean()&&micro.RootElement.GetProperty("ColourComparisons").GetInt32()==25165824&&
            micro.RootElement.GetProperty("PixelComparisons").GetInt32()==393228&&micro.RootElement.GetProperty("InitialPhases").GetInt32()==8&&!micro.RootElement.GetProperty("OriginalCpuExecuted").GetBoolean(),
            "Pinned independent all-colour/all-kind/eight-phase helper proof");
        var beforePath=input.GetProperty("NativeCheckpoint").GetString()!;var beforeBytes=File.ReadAllBytes(beforePath);
        var afterPath=input.GetProperty("AfterCheckpoint").GetString()!;var afterBytes=File.ReadAllBytes(afterPath);
        var item=input.GetProperty("PublicBpCard");var preItemPath=item.GetProperty("PreItemCheckpoint").GetString()!;var preItemBytes=File.ReadAllBytes(preItemPath);
        Check(Hash(beforeBytes)==input.GetProperty("NativeCheckpointSha256").GetString()&&Hash(afterBytes)==input.GetProperty("AfterCheckpointSha256").GetString()&&
            Hash(preItemBytes)==item.GetProperty("PreItemCheckpointSha256").GetString()&&item.GetProperty("Item").GetInt32()==6,"Immutable actual held6 before-item/before-cast/after-cast saves");
        var expected=JsonSerializer.Deserialize<PcSave>(afterBytes)!;
        var row=proof.GetProperty("Cases").EnumerateArray().Single();var hashes=row.GetProperty("FrameHashes").EnumerateArray().Select(h=>h.GetString()).ToArray();
        Check(row.GetProperty("Actor").GetInt32()==61&&row.GetProperty("Target").GetInt32()==38&&row.GetProperty("Action").GetInt32()==7&&row.GetProperty("RawHits").GetInt32()==1&&
            row.GetProperty("Rank").GetInt32()==2&&row.GetProperty("Modifier").GetInt32()==1&&row.GetProperty("RawDamage").GetInt32()==635&&row.GetProperty("Latch").GetInt32()==144&&
            row.GetProperty("Staged").GetInt32()==0&&hashes.Length==543,"Exact actual charged contact and independent source film");
        using(var stream=File.OpenRead(config.GetProperty("Audio").GetString()!))Check(Convert.ToHexString(SHA256.HashData(stream))==config.GetProperty("AudioSha256").GetString(),"Exact retained audio archive");
        var audio=new PcAudioBank(config.GetProperty("Audio").GetString()!);PcOrdinaryBarrageAudio.ValidateBank(content.Data,audio);
        const int clipIndex=5460;const string cue="battle-motion-F8E728F6CD67DCD04E5A7DD38D8218555E69ED2190813A3958A7C22D35018A8A";
        var clip=content.Data.BattleArtwork!.Skills!.Clips[clipIndex];var phrase=audio.Clip(cue);
        Check(PcBattleAudioPlayback.Key(clip.Motion)==cue&&clip.Motion.Frames.Length==543&&phrase.Frames==296000&&!PcMotionAudioReleaseData.HasAudibleRelease(clip.Motion),"Pulse reuses the original finite543 picture/sound clock");
        var pcm=new byte[phrase.Samples.Length*2];for(var i=0;i<phrase.Samples.Length;i++)BinaryPrimitives.WriteInt16LittleEndian(pcm.AsSpan(i*2),phrase.Samples[i]);
        Check(Hash(pcm)=="CF631BDB462C65946EC8D1AA15F5A5C23A6492C9AEEF3E24D669B894C41E2ACC","Source PCM remains byte-identical");
        string Domain(PcSession session,bool display=false,bool clock=false)
        {
            var node=JsonNode.Parse(session.Save())!.AsObject();node.Remove("Content");if(clock){node.Remove("Ticks");node.Remove("FrameCounterOffset");}
            if(node["Battle"] is JsonObject battle)
            {
                if(battle["SkillVisuals"] is JsonObject visuals)
                {foreach(var key in visuals.Where(v=>v.Value?["Scene"]?.GetValue<int>()==20&&v.Value?["Action"]?.GetValue<int>()==7).Select(v=>v.Key).ToArray())visuals.Remove(key);if(visuals.Count==0)battle.Remove("SkillVisuals");}
                if(display){battle.Remove("Presentation");battle.Remove("Hud");battle["EventCursor"]=0;}
            }
            return node.ToJsonString();
        }
        void Canonical(PcSession session)
        {var save=session.Save();Check(PcSession.Restore(content,save).Save()==save,"Canonical pulse metadata/phase save");}
        void Step(PcSession session,Action<PcSession> action)
        {var before=session.Save();var copy=PcSession.Restore(content,before);Check(copy.Save()==before,"Canonical pulse predecessor");action(session);action(copy);Check(session.Save()==copy.Save(),"Exact pulse saved future");Canonical(session);futures++;}
        void Reject(PcSession session,string label,Action<PcSave> edit)
        {var state=JsonSerializer.Deserialize<PcSave>(session.Save())!;edit(state);var refused=false;try{PcSession.Restore(content,JsonSerializer.Serialize(state));}catch(InvalidDataException){refused=true;}Check(refused,"Malformed pulse owner refused: "+label);refusals++;}
        void Drain(PcSession session)
        {var count=0;while(session.State.Battle is{} b&&b.EventCursor<b.Events.Count){Check(!session.BattlePresentationActive&&count++<200,"Bounded public remaining-event drain");session.AdvanceEvent();}Canonical(session);}
        short[] Samples(int position,int count)
        {var result=new short[count*2];var take=Math.Min(count,Math.Max(0,phrase.Frames-position));phrase.Samples.AsSpan(position*2,take*2).CopyTo(result);return result;}
        var game=PcSession.Restore(content,System.Text.Encoding.UTF8.GetString(preItemBytes));
        var stockSlot=game.State.Inventory.FindIndex(i=>i.Id==6);Check(stockSlot>=0&&game.BattleItemTargets(stockSlot).Contains(0),"Actually held6 is publicly usable");
        Step(game,s=>s.UseBattleItem(stockSlot,0));
        Check(game.Save()==PcSession.Restore(content,System.Text.Encoding.UTF8.GetString(beforeBytes)).Save(),"Public held6 use reaches the exact observed charged checkpoint without further edits");
        var plain=PcSession.Restore(content,game.Save());var resumed=PcSession.Restore(content,game.Save());PcOrder[] orders=[new(0,0,1,1)];
        plain.CommitRound(orders);var contacts=game.CommitRoundWithKiTrace(orders);var replay=resumed.CommitRoundWithKiTrace(orders);
        Check(game.Save()==plain.Save()&&game.Save()==resumed.Save()&&contacts.SequenceEqual(replay)&&contacts.Count==1,"Public plain/traced/restored charged resolution is exact");Canonical(game);futures++;
        var contact=contacts[0];
        Check(contact is{Actor:0,Target:1,CasterIdentity:61,TargetIdentity:38,Action:7,RawHits:1,Rank:2,Modifier:1,RawDamage:635,Latch:144,Staged:0}&&
            contact.PlayerRecordsJson==input.GetProperty("ActualTrace").GetProperty("PlayerRecordsJson").GetString()&&contact.EnemyRecordsJson==input.GetProperty("ActualTrace").GetProperty("EnemyRecordsJson").GetString(),"Exact pre-PostDamage source working rows and observed result retained");
        Check(Domain(game)==Domain(PcSession.Restore(content,System.Text.Encoding.UTF8.GetString(afterBytes))),"HP/Ki/cards/stock/status/RNG equal immutable pre-pulse-resolution outcome");
        var battle=game.State.Battle!;var eventIndex=contact.EventIndex;var visual=battle.SkillVisuals![eventIndex];
        Check(visual is{Scene:20,Action:7,Context:1105,PlayerIdentity:61,EnemyIdentity:38,PlayerPalettePulse:3,EnemyPalettePulse:0},"Recorded pre-contact charged kind3 belongs to the actual selected caster");
        while(battle.EventCursor<eventIndex)Step(game,s=>s.AdvanceEvent());var pending=game.Save();
        Check(unchecked((ushort)game.State.Ticks)==input.GetProperty("FrameCounter").GetInt32()&&game.State.Ticks==19636,"Actual source $004F palette clock is retained until presentation entry");
        var preHud=expected.Battle!.Hud!.Frames[eventIndex];var postBeamHud=expected.Battle.Hud.Frames[eventIndex+1];var followUp=expected.Battle.Events[eventIndex+1];
        Check(battle.Events[eventIndex].Damage==635&&followUp is{Kind:PcBattleEventKind.FollowUp,Damage:618,Target:1,Actor:0,EnemyActor:false}&&
            expected.Battle.Enemies[1].Hp==60000-635-618&&game.State.Party[0].Ki==expected.Party[0].Ki&&JsonSerializer.Serialize(game.BattleHud)==JsonSerializer.Serialize(preHud),
            "Historical HUD/full resolved resources derive from actual635 beam plus618 physical follow-up");
        var phase51=game.FrameCounter&255;
        var correctedRow=indexed.SourceCase(61,7,1,2,1,4,phase51,Hash(packetBytes));
        hashes=correctedRow.GetProperty("FrameHashes").Deserialize<string[]>()!;
        var clockPairs=PcSkillPaletteClockPairChecks.Run(content,pending,eventIndex,clipIndex,3);
        Step(game,s=>s.BeginBattlePresentation());
        PcIndexedSkillPlaybackEvidence.VerifyCapturedPhases(game,Check);
        Check(battle.Presentation is{SkillClip:clipIndex,Frame:0,Frames:543,PalettePhase:4}&&battle.Presentation.Event==eventIndex,"Public charged event captures actual phase4 into its existing clip owner");
        Reject(game,"negative effect phase",s=>s.Battle!.Presentation!.EffectPalettePhase=-1);
        Reject(game,"effect phase256",s=>s.Battle!.Presentation!.EffectPalettePhase=256);
        Reject(game,"orphan effect phase",s=>s.Battle!.Presentation!.SkillClip=null);
        Reject(game,"missing charged phase",s=>s.Battle!.Presentation!.PalettePhase=null);
        Reject(game,"phase8",s=>s.Battle!.Presentation!.PalettePhase=8);
        Reject(game,"negative phase",s=>s.Battle!.Presentation!.PalettePhase=-1);
        Reject(game,"unknown left kind",s=>s.Battle!.SkillVisuals![eventIndex]=visual with{PlayerPalettePulse=4});
        Reject(game,"unknown right kind",s=>s.Battle!.SkillVisuals![eventIndex]=visual with{EnemyPalettePulse=255});
        Reject(game,"kind1 on non-Goku caster",s=>s.Battle!.SkillVisuals![eventIndex]=visual with{PlayerPalettePulse=1});
        Reject(game,"pulse on other scene",s=>s.Battle!.SkillVisuals![eventIndex]=visual with{Scene=17});
        Reject(game,"pulse on raw3",s=>s.Battle!.SkillVisuals![eventIndex]=visual with{Action=3});
        var sourceComponents=correctedRow.GetProperty("DrawComponents").EnumerateArray().ToArray();
        bool Visible(int frame)=>sourceComponents[frame].GetProperty("Components").GetProperty("BodyOnly").EnumerateArray().Single(b=>b.GetProperty("Lane").GetInt32()==0).GetProperty("OpaquePixels").GetInt32()>0;
        var brightVisible=Enumerable.Range(0,543).First(f=>Visible(f)&&PcActorPalettePulse.IsBright(4,f));var baseVisible=Enumerable.Range(0,543).First(f=>Visible(f)&&!PcActorPalettePulse.IsBright(4,f));
        var boundaries=clip.Motion.Cues.Select(c=>c.Frame).Concat(Enumerable.Range(0,16)).Concat(new[]{brightVisible,baseVisible,271,542}).Where(f=>f>=0&&f<543).ToHashSet();
        var fixedDomain=Domain(game,true);var fixedHud=JsonSerializer.Serialize(game.BattleHud);
        var resetControl=PcSession.Restore(content,game.Save());PcBattleCompletionClockControl.Apply(resetControl);
        var resetDomain=Domain(resetControl,true);
        for(var frame=0;frame<543;frame++)
        {
            Check(battle.Presentation is{PalettePhase:4}&&battle.Presentation.EffectPalettePhase==phase51&&battle.Presentation.Frame==frame,"Exact saved phase4/movie clock");
            if(boundaries.Contains(frame))
            {
                PcIndexedSkillPlaybackEvidence.VerifyPicture(game,correctedRow,frame,Check);
                PcIndexedSkillPlaybackEvidence.VerifyLegacy(game,frame,Check);
                var saved=game.Save();var image=PcBattleRenderer.Render(game);renders++;
                Check(Hash(image)==hashes[frame]&&game.Save()==saved&&JsonSerializer.Serialize(game.BattleHud)==fixedHud,"Representative actual charged full-source RGBA/read-only HUD");
                var loaded=PcSession.Restore(content,saved);Check(loaded.Save()==saved&&PcBattleRenderer.Render(loaded).SequenceEqual(image),"Exact charged saved picture");
                var mixer=new PcAudioMixer(audio){Volume=1};var playback=new PcBattleAudioPlayback(audio,mixer);playback.Synchronize(loaded);playback.Synchronize(loaded);var samples=new short[2048];mixer.Mix(samples);
                Check(playback.ActiveCue==cue&&mixer.EffectVoices==1&&samples.SequenceEqual(Samples(frame*PcAudioBank.SampleRate/60,1024)),"Pulse metadata does not alter finite PCM saved seek");seeks++;
                Step(game,s=>s.TickBattlePresentation());
            }
            else game.TickBattlePresentation();
            Check(Domain(game,true)==(game.BattlePresentationActive?fixedDomain:resetDomain),"Palette presentation retains resolved gameplay and its exact completion clock transition");
        }
        Check(!game.BattlePresentationActive&&battle.EventCursor==eventIndex+1&&game.State.MotionAudioRelease is null&&JsonSerializer.Serialize(game.BattleHud)==JsonSerializer.Serialize(postBeamHud),"Natural charged543 completion exposes the original pre-follow-up HUD with no audible release");Canonical(game);
        PcBattleCompletionClockControl.Apply(plain);
        Step(game,s=>Check(s.AdvanceEvent()==followUp,"Actual next event is the original618 physical follow-up"));
        Check(JsonSerializer.Serialize(game.BattleHud)==JsonSerializer.Serialize(expected.Battle.Hud.Frames[eventIndex+2])&&battle.Enemies[1].Hp==58747,"Follow-up boundary retains original final58747 HP and Ki");
        var completedAudio=new PcAudioMixer(audio){Volume=1};var completedPlayback=new PcBattleAudioPlayback(audio,completedAudio);completedPlayback.Synchronize(PcSession.Restore(content,game.Save()));var silence=new short[2048];completedAudio.Mix(silence);
        Check(completedPlayback.ActiveCue is null&&completedAudio.EffectVoices==0&&silence.All(v=>v==0)&&phrase.Samples.Skip(543*PcAudioBank.SampleRate/60*2).All(v=>v==0),"Completed pulse movie has no phantom PCM restart and retains quiet source padding");
        for(var phase=0;phase<8;phase++)Phase(phase);
        Drain(game);Drain(plain);Check(Domain(game)==Domain(plain)&&battle.Hud is null,"Retired pulse owner saves without rebinding current roster/HUD");
        var player=game.PlanningPlayers.First();var card=Enumerable.Range(0,game.State.Hand.Count).First(c=>game.AvailableSkills(player,c).Contains(0)&&game.BattleOrderTargets(player,c,0).Count>0);
        var target=game.BattleOrderTargets(player,card,0).First();PcOrder[] next=[new(player,card,0,target)];plain.CommitRound(next);Step(game,s=>s.CommitRound(next));
        Check(Domain(game)==Domain(plain),"Next legal normal combat round preserves exact domain/resources");Drain(game);Drain(plain);Check(Domain(game)==Domain(plain),"Next normal event drain is canonical");
        Check(Hash(File.ReadAllBytes(beforePath))==Hash(beforeBytes)&&Hash(File.ReadAllBytes(afterPath))==Hash(afterBytes)&&Hash(File.ReadAllBytes(preItemPath))==Hash(preItemBytes)&&
            Hash(File.ReadAllBytes(config.GetProperty("NativeContext").GetString()!))==Hash(packetBytes),"All retained inputs remain unchanged");
        return new{Passed=true,Checks=checks,ActualHeldCardUses=1,ActualChargedCastBranches=1,PlainControlExecutions=1,RestoredTraceExecutions=1,NextNormalRounds=1,
            PinnedFullNativeFrames=543,PinnedBodyAndOffsetComparisons=1086,NewPublicFramesRendered=renders,FinitePcmSavedSeeks=seeks,SavedFutures=futures,MalformedOwnersRefused=refusals,
            ClockPairComponentChecks=clockPairs,PrefixSavedFrames=16,EffectPaletteClock="source0051",GeometryAndBodyClock="source004F",
            SourceEffectEntryAfterHeader=true,PlayerPalettePulse=3,EnemyPalettePulse=0,ActualPalettePhase=4,EightSavedPhaseCases=phaseCases,InstalledSaveExports=installedSaves,BeamDamage=635,FollowUpDamage=618,FinalTargetHp=58747,
            ExistingClip=clipIndex,NewMediaProduced=false,NewDirectStateEdits=false,AdditionalBattleResolutionForPhaseCases=false,OriginalCpuExecuted=false,CampaignComplete=false};

        void Phase(int wanted)
        {
            var session=PcSession.Restore(content,pending);var before=Domain(session,true,true);var ticks=0;
            while((session.State.Ticks&7)!=wanted){Check(++ticks<=7,"At most seven public clock ticks select a real phase");session.TickBattleClock();}
            Check(Domain(session,true,true)==before,"Phase alignment changes only the public battle clock");Step(session,s=>s.BeginBattlePresentation());
            Check(session.State.Battle!.Presentation!.PalettePhase==wanted,"Actual phase is captured at BeginBattlePresentation");
            if(installedSaveDirectory is not null&&wanted is 0 or 5)
            {
                var installedSave=Path.Combine(installedSaveDirectory,"charged-phase"+wanted+".pcsave.json");
                File.WriteAllText(installedSave,session.Save());
                installedSaves.Add(new{Phase=wanted,Path=Path.GetFullPath(installedSave),Sha256=Hash(File.ReadAllBytes(installedSave)),PublicClockTicks=ticks,AdditionalBattleResolution=false});
            }
            var firstBright=(4-wanted+8)&7;
            var visibleBright=Enumerable.Range(0,543).First(f=>Visible(f)&&PcActorPalettePulse.IsBright(wanted,f));
            var visibleBase=Enumerable.Range(0,543).First(f=>Visible(f)&&!PcActorPalettePulse.IsBright(wanted,f));
            var frames=new[]{Math.Max(0,firstBright-1),firstBright,firstBright+1,visibleBright,visibleBase}.Distinct().Order().ToArray();
            for(var frame=0;frame<=frames[^1];frame++)
            {
                if(frames.Contains(frame))
                {
                    var saved=session.Save();var image=PcBattleRenderer.Render(session);renders++;
                    var expectedImage=PcResolvedSkillRenderer.Render(content,clip,frame,61,38,input.GetProperty("BackgroundIndex").GetInt32(),true,3,0,wanted,content.Data.BattleArtwork!.Skills!.PaletteAnimations!.Frame(clipIndex,session.State.Battle!.Presentation!.EffectPalettePhase!.Value,frame,wanted));
                    Check(image.SequenceEqual(expectedImage)&&session.Save()==saved,"Public saved phase binds native pulse projection and clip frame");
                    var loaded=PcSession.Restore(content,saved);Check(loaded.Save()==saved&&PcBattleRenderer.Render(loaded).SequenceEqual(image),"Phase-specific picture restores exactly");
                    loaded.TickBattleClock();Check(loaded.State.Battle!.Presentation!.PalettePhase==wanted&&PcBattleRenderer.Render(loaded).SequenceEqual(image),"Later global clock ticks cannot rebind the saved palette phase");
                    if(frame==visibleBright)
                    {
                        var mixer=new PcAudioMixer(audio){Volume=1};var playback=new PcBattleAudioPlayback(audio,mixer);playback.Synchronize(loaded);var samples=new short[2048];mixer.Mix(samples);
                        Check(playback.ActiveCue==cue&&samples.SequenceEqual(Samples(frame*PcAudioBank.SampleRate/60,1024)),"Each saved phase keeps the same exact finite PCM offset after a global clock tick");seeks++;
                    }
                    Step(session,s=>s.TickBattlePresentation());
                }
                else session.TickBattlePresentation();
            }
            phaseCases.Add(new{Phase=wanted,PublicClockTicks=ticks,FirstBright=firstBright,VisibleBright=visibleBright,VisibleBase=visibleBase,SavedPictureFrames=frames,NoBattleReplayed=true});
        }
    }
}
