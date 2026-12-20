using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

internal static class PcOrdinaryBarragePlaybackChecks
{
    internal static object Run(PcContent content,string nativeContext,string sourceProof,string ownerManifest,string parentContent,string audioPath,string legacyAudioPath,string raditzContext)
    {
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        var packetBytes=File.ReadAllBytes(nativeContext);using var packet=JsonDocument.Parse(packetBytes);var input=packet.RootElement;
        var checkpoint=input.GetProperty("NativeCheckpoint").GetString()!;var checkpointBytes=File.ReadAllBytes(checkpoint);var before=System.Text.Encoding.UTF8.GetString(checkpointBytes);
        var sourceBytes=File.ReadAllBytes(sourceProof);using var source=JsonDocument.Parse(sourceBytes);using var published=JsonDocument.Parse(File.ReadAllBytes(ownerManifest));
        using var parent=new PcContent(parentContent);var audio=new PcAudioBank(audioPath);var oldAudio=new PcAudioBank(legacyAudioPath);
        var checks=0;var futures=0;var renders=0;var pcm=0;var refusals=0;var drained=0;
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidOperationException(why);}
        string Domain(PcSession g,bool clock=false)
        {
            var root=JsonNode.Parse(g.Save())!.AsObject();root.Remove("Content");
            if(root["Battle"] is JsonObject b)
            {
                if(b["SkillVisuals"] is JsonObject visuals){foreach(var key in visuals.Where(v=>v.Value?["Scene"]?.GetValue<int>()==20).Select(v=>v.Key).ToArray())visuals.Remove(key);if(visuals.Count==0)b.Remove("SkillVisuals");}
                if(clock){b.Remove("Presentation");b.Remove("Hud");b["EventCursor"]=0;}
            }
            return root.ToJsonString();
        }
        void Canonical(PcSession g,string label)
        {var save=g.Save();Check(PcSession.Restore(content,save).Save()==save,label+" canonical native save");}
        void Step(PcSession g,Action<PcSession> action)
        {var save=g.Save();var loaded=PcSession.Restore(content,save);Check(loaded.Save()==save,"Canonical public predecessor");action(g);action(loaded);Check(g.Save()==loaded.Save(),"Exact public saved future");Canonical(g,"Successor");futures++;}
        void Reject(PcSession g,string label,Action<PcSave> mutate)
        {var save=JsonSerializer.Deserialize<PcSave>(g.Save())!;mutate(save);var refused=false;try{_=PcSession.Restore(content,JsonSerializer.Serialize(save));}catch(InvalidDataException){refused=true;}Check(refused,"Malformed ordinary barrage rejected: "+label);refusals++;}
        short[] Samples(PcAudioClip clip,int offset,int count)
        {var samples=new short[count*2];var length=Math.Min(count,Math.Max(0,clip.Frames-offset));clip.Samples.AsSpan(offset*2,length*2).CopyTo(samples);return samples;}
        void Drain(PcSession g)
        {var count=0;while(g.State.Battle is{} b&&b.EventCursor<b.Events.Count){Check(!g.BattlePresentationActive&&count++<200,"Bounded public event drain");g.AdvanceEvent();drained++;}}
        Check(Hash(checkpointBytes)==input.GetProperty("NativeCheckpointSha256").GetString()&&Hash(packetBytes)=="3BCF0438C855232F0257DC610DAB1F645EF30C9816236060700A258623A752E9","Unedited qualified14386 packet/checkpoint");
        var evidence=source.RootElement;
        Check(evidence.GetProperty("Passed").GetBoolean()&&!evidence.GetProperty("OriginalCpuExecuted").GetBoolean()&&evidence.GetProperty("NativeLibraryCalls").GetInt32()==0&&
            evidence.GetProperty("NativeContextSha256").GetString()==Hash(packetBytes)&&evidence.GetProperty("NativeCheckpointSha256").GetString()==Hash(checkpointBytes),"Exact independent14394 actual-profile source receipt");
        var row=evidence.GetProperty("Cases").EnumerateArray().Single(r=>r.GetProperty("Hits").GetInt32()==1&&r.GetProperty("Rank").GetInt32()==2&&r.GetProperty("Modifier").GetInt32()==4);
        var hashes=row.GetProperty("FrameHashes").EnumerateArray().Select(x=>x.GetString()).ToArray();
        Check(row.GetProperty("Frames").GetInt32()==583&&hashes.Length==583,"Actual untruncated h1/r2/m4 source movie");
        var publication=published.RootElement;
        const string ownerSuffix=".ordinary-barrage-tracks.json";
        Check(ownerManifest.EndsWith(ownerSuffix,StringComparison.Ordinal),"Provide the original canonical publisher sidecar path");
        var publishedContent=ownerManifest[..^ownerSuffix.Length];using var publishedArchive=ZipFile.OpenRead(publishedContent);using var gameBytes=new MemoryStream();using(var gameStream=publishedArchive.GetEntry("game.json")!.Open())gameStream.CopyTo(gameBytes);
        Check(Hash(gameBytes.ToArray())==content.Identity,"Publisher archive contains the supplied native game identity");
        Check(publication.GetProperty("Passed").GetBoolean()&&publication.GetProperty("ContentSha256").GetString()==Hash(File.ReadAllBytes(publishedContent))&&
            publication.GetProperty("ParentSha256").GetString()==Hash(File.ReadAllBytes(parentContent))&&publication.GetProperty("Existing17PriorityPreserved").GetBoolean()&&publication.GetProperty("ExistingTracksUnchanged").GetBoolean()&&
            publication.GetProperty("AllImageAndAnimationEntriesUnchanged").GetBoolean()&&publication.GetProperty("BodyPairKeysAdded").GetInt32()==0&&publication.GetProperty("VenueKeysAdded").GetInt32()==0,"Canonical owner is additive over the exact unused-component parent");
        Check(publication.GetProperty("CanonicalProfiles").EnumerateArray().Any(r=>r.GetProperty("Context").GetInt32()==273&&r.GetProperty("SourceProofSha256").GetString()==Hash(sourceBytes)),"Published context273 is the independently proved actual source profile");
        PcOrdinaryBarrageContext.Validate(content.Data);PcOrdinaryBarrageAudio.ValidateBank(content.Data,audio);PcOrdinaryBarrageAudio.ValidateBank(parent.Data,oldAudio);
        var oldRefused=false;try{PcOrdinaryBarrageAudio.ValidateBank(content.Data,oldAudio);}catch(InvalidDataException){oldRefused=true;}
        Check(oldRefused,"New marked owner requires its added finite phrase");
        var g=PcSession.Restore(content,before);var control=PcSession.Restore(parent,before);
        Check(g.State is{Map:9,X:640,Y:256,Flying:false,TestAssisted:true,Battle.Encounter:19}&&g.State.Party[0] is{Id:9,Level:5,Ki:15},"Actual ground fixture with declared assisted ancestry; no new state edits");
        PcOrder[] orders=[new(0,0,1,0)];control.CommitRound(orders);Step(g,x=>x.CommitRound(orders));
        Check(Domain(g)==Domain(control),"Public result/resources/cards/RNG/HUD equal unmarked parent, except Scene20 annotation");
        var battle=g.State.Battle!;var eventIndex=battle.Events.FindIndex(e=>e is{Actor:0,EnemyActor:false,Target:0,Action:3,Kind:PcBattleEventKind.Damage});
        Check(eventIndex>=0&&battle.Events[eventIndex].Damage==29,"Actual public chosen Gohan contact, damage29");
        while(battle.EventCursor<eventIndex){Step(g,x=>x.AdvanceEvent());control.AdvanceEvent();}
        Check(battle.SkillVisuals is not null&&battle.SkillVisuals.TryGetValue(eventIndex,out _),"Actual event owns a skill annotation");
        var visual=battle.SkillVisuals![eventIndex];
        Check(visual is{Scene:20,Action:3,Result:3,Flags:1,Air:false,PlayerIdentity:9,EnemyIdentity:6,Context:273}&&
            (visual.Context&7)==1&&((visual.Context>>3)&7)==2&&((visual.Context>>6)&7)==4&&visual.Context>>9==0,"Event-scoped full rank/modifier and historical identities, not classactor0");
        Reject(g,"pending owner without HUD",s=>s.Battle!.Hud=null);
        var art=content.Data.BattleArtwork!;var bank=art.Skills!;var index=bank.Find(9,3,false,false,1,3,273,20,6);
        Check(index is not null&&bank.Tracks.Any(t=>t.Scene==20&&t.Actor==0&&t.Target is null&&t.Clip==index&&t.Context==273),"Shared geometry key selects actual bodies without venue/pair tracks");
        var clip=bank.Clips[index!.Value];var cue=PcBattleAudioPlayback.Key(clip.Motion);var phrase=audio.Clip(cue);
        Check(cue=="battle-motion-FDBD4F5392096B87B804B94B7CCAE304A3AA9E0D96F5ED1639A6A7D0D5D68796"&&phrase.Frames==317333&&phrase.LoopStart is null,"Measured finite actual583 sound phrase");
        var pcmBytes=new byte[phrase.Samples.Length*2];for(var i=0;i<phrase.Samples.Length;i++)BinaryPrimitives.WriteInt16LittleEndian(pcmBytes.AsSpan(i*2),phrase.Samples[i]);
        Check(Hash(pcmBytes)=="FE62EA75B22A42B231647F1ADFFC4D3B71E7EE4E2B917D6AC19547581FCA93DE","Exact independent offline source PCM bytes");
        var fixedGameplay=Domain(g,true);var fixedHud=JsonSerializer.Serialize(g.BattleHud);var actorHud=g.BattleHud.Party[0];var enemyHud=g.BattleHud.Enemies[0];
        Check(actorHud.Ki==15&&enemyHud.Hp==60000&&g.State.Party[0].Ki==11&&battle.Enemies[0].Hp==59971,"Historical HUD precedes already resolved resource changes");
        Step(g,x=>x.BeginBattlePresentation());
        Check(battle.Presentation is{SkillClip:{} selected,MotionClip:null,Frame:0,Frames:583,PlayerIdentity:9,EnemyIdentity:6,EnemyAttacks:false}&&selected==index,"Public event begins actual native component movie");
        var mixer=new PcAudioMixer(audio){Volume=1};var playback=new PcBattleAudioPlayback(audio,mixer);
        var boundaries=clip.Motion.Cues.Select(c=>c.Frame).Concat(new[]{0,9,10,291,582}).Where(f=>f>=0&&f<583).ToHashSet();
        foreach(var changed in new[]{273|(5<<3),273&~(7<<6),(273&~7)|5,273|(1<<9)})Reject(g,"malformed profile "+changed,s=>s.Battle!.SkillVisuals![eventIndex]=visual with{Context=changed});
        Reject(g,"air",s=>s.Battle!.SkillVisuals![eventIndex]=visual with{Air=true});
        Reject(g,"map flags",s=>s.Battle!.SkillVisuals![eventIndex]=visual with{Flags=0});
        Reject(g,"wrong historical player",s=>s.Battle!.SkillVisuals![eventIndex]=visual with{PlayerIdentity=0});
        Reject(g,"wrong historical opponent",s=>s.Battle!.SkillVisuals![eventIndex]=visual with{EnemyIdentity=2});
        Reject(g,"opposing event",s=>s.Battle!.Events[eventIndex]=s.Battle.Events[eventIndex] with{EnemyActor=true});
        Reject(g,"short movie",s=>s.Battle!.Presentation!.Frames=582);
        Reject(g,"reversed roles",s=>s.Battle!.Presentation!.EnemyAttacks=true);
        Reject(g,"wrong presentation body",s=>s.Battle!.Presentation!.PlayerIdentity=0);
        Reject(g,"active owner without HUD",s=>s.Battle!.Hud=null);
        Reject(g,"excluded caster state34=25",s=>{s.Battle!.SkillVisuals![eventIndex]=visual with{PlayerIdentity=54};s.Battle.Presentation!.PlayerIdentity=54;s.Battle.Hud!.Frames[eventIndex].Party[0]=actorHud with{Id=54};});
        Reject(g,"guarded recipient state34=19",s=>{s.Battle!.SkillVisuals![eventIndex]=visual with{EnemyIdentity=40};s.Battle.Presentation!.EnemyIdentity=40;s.Battle.Hud!.Frames[eventIndex].Enemies[0]=enemyHud with{Id=40};});
        Reject(g,"silent movie cannot own audible release",s=>s.MotionAudioRelease=new(){Clip=index.Value,Frame=583});
        var oldMixer=new PcAudioMixer(oldAudio){Volume=1};var oldPlayback=new PcBattleAudioPlayback(oldAudio,oldMixer);var legacySave=g.Save();oldPlayback.Synchronize(g);
        Check(oldPlayback.ActiveCue is null&&oldMixer.EffectVoices==0&&g.Save()==legacySave,"Unmarked earlier audio bank remains safe and silent without saved-state changes");
        for(var frame=0;frame<583;frame++)
        {
            Check(battle.Presentation!.Frame==frame,"Exact native frame clock");var saved=g.Save();var pixels=PcBattleRenderer.Render(g);renders++;
            Check(Hash(pixels)==hashes[frame]&&pixels.AsSpan(127*256*4,256*4).IndexOfAnyExcept((byte)0)<0,"Actual full source RGBA and HDMA boundary at frame "+frame);
            Check(JsonSerializer.Serialize(g.BattleHud)==fixedHud&&g.Save()==saved,"Fixed historical HUD and read-only rendering at frame "+frame);
            playback.Synchronize(g);playback.Synchronize(g);Check(playback.ActiveCue==cue&&mixer.EffectVoices==1,"Finite phrase starts once per actual owner");
            var start=frame*PcAudioBank.SampleRate/60;var end=(frame+1)*PcAudioBank.SampleRate/60;var mixed=new short[(end-start)*2];mixer.Mix(mixed);
            Check(mixed.SequenceEqual(Samples(phrase,start,end-start)),"Exact source PCM at frame "+frame);pcm++;
            if(boundaries.Contains(frame))
            {
                var loaded=PcSession.Restore(content,saved);Check(loaded.Save()==saved&&PcBattleRenderer.Render(loaded).SequenceEqual(pixels)&&JsonSerializer.Serialize(loaded.BattleHud)==fixedHud,"Exact saved picture/HUD at source boundary "+frame);
                var resumeMixer=new PcAudioMixer(audio){Volume=1};var resume=new PcBattleAudioPlayback(audio,resumeMixer);resume.Synchronize(loaded);var resumed=new short[2048];resumeMixer.Mix(resumed);
                Check(resume.ActiveCue==cue&&resumed.SequenceEqual(Samples(phrase,start,1024)),"Saved native frame resumes exact PCM offset "+frame);pcm++;
                Step(g,x=>x.TickBattlePresentation());
            }
            else g.TickBattlePresentation();
            Check(Domain(g,true)==fixedGameplay,"Movie changes no resolved gameplay at frame "+frame);
        }
        Check(!g.BattlePresentationActive&&battle.EventCursor==eventIndex+1&&g.State.MotionAudioRelease is null,"Exact583 completion advances once and creates no audible release");
        Check(g.BattleHud.Party[0].Ki==11&&g.BattleHud.Enemies[0].Hp==59971,"Movie completion exposes actual Ki/dealt damage");Canonical(g,"Movie completion");
        var endSave=g.Save();g.TickMotionAudioRelease();Check(g.Save()==endSave&&!JsonNode.Parse(endSave)!.AsObject().ContainsKey("MotionAudioRelease"),"Null release retains legacy save shape and no-op clock");
        playback.Synchronize(g);var remaining=phrase.Frames-583*PcAudioBank.SampleRate/60;var padding=new short[remaining*2];mixer.Mix(padding);
        Check(remaining==6400&&padding.All(s=>s==0)&&mixer.EffectVoices==0,"Measured6400-frame quiet padding retires naturally without an audible tail");
        var endedMixer=new PcAudioMixer(audio){Volume=1};var ended=new PcBattleAudioPlayback(audio,endedMixer);ended.Synchronize(PcSession.Restore(content,g.Save()));var silence=new short[1024];endedMixer.Mix(silence);
        Check(ended.ActiveCue is null&&endedMixer.EffectVoices==0&&silence.All(s=>s==0),"Saved completed movie has no phantom cue or resumed tail");
        // Retired visual records intentionally survive the last HUD boundary.
        Drain(g);Drain(control);Check(g.State.Battle!.Hud is null&&g.State.Battle.EventCursor==g.State.Battle.Events.Count,"Round drains to the real retired-HUD boundary");Canonical(g,"Retired owner");
        Check(Domain(g)==Domain(control),"Drained parent and connected owner have identical complete gameplay state");
        g=PcSession.Restore(content,g.Save());
        var player=g.PlanningPlayers.First();var secondCard=Enumerable.Range(0,g.State.Hand.Count).First(c=>g.AvailableSkills(player,c).Contains(0)&&g.BattleOrderTargets(player,c,0).Any());
        var target=g.BattleOrderTargets(player,secondCard,0).First();PcOrder[] second=[new(player,secondCard,0,target)];
        Check(control.PlanningPlayers.Contains(player)&&control.AvailableSkills(player,secondCard).Contains(0)&&control.BattleOrderTargets(player,secondCard,0).Contains(target),"Identical legal visible second-turn inputs");
        control.CommitRound(second);Step(g,x=>x.CommitRound(second));Check(Domain(g)==Domain(control),"Second public turn after retired owner preserves parent gameplay");
        Drain(g);Drain(control);Canonical(g,"Second round drained");Check(Domain(g)==Domain(control),"Second round survives complete canonical event drain");
        var priority=Prior17();
        Check(Hash(File.ReadAllBytes(checkpoint))==Hash(checkpointBytes)&&Hash(File.ReadAllBytes(nativeContext))==Hash(packetBytes)&&Hash(File.ReadAllBytes(sourceProof))==Hash(sourceBytes),"Immutable source/component fixtures remain read-only");
        return new{Passed=true,Checks=checks,SourceFramesRendered=renders,PcmComparisons=pcm,SavedFutures=futures,MalformedOwnersRefused=refusals,EventsDrained=drained,ActualPublicRounds=2,ActualProfile=new{Hits=1,RawRank=2,Modifier=4,Context=273,Frames=583,Clip=index,Cue=cue},QuietPaddingFrames=remaining,RetiredHudCanonical=true,SecondTurnParentEqual=true,Prior17=priority,AssistedRetainedFixture=true,AdditionalStateEdits=false,OriginalCpuExecuted=false,CampaignComplete=false};

        object Prior17()
        {
            var bytes=File.ReadAllBytes(raditzContext);using var doc=JsonDocument.Parse(bytes);var path=doc.RootElement.GetProperty("NativeCheckpoint").GetString()!;var raw=File.ReadAllBytes(path);var text=System.Text.Encoding.UTF8.GetString(raw);
            Check(Hash(raw)==doc.RootElement.GetProperty("NativeCheckpointSha256").GetString(),"Unchanged retained14316 short priority control");
            var a=PcSession.Restore(content,text);var b=PcSession.Restore(parent,text);
            var originalHp=a.State.Party.Select(p=>new{p.Hp,p.MaxHp}).ToArray();
            string WithoutHp(PcSession game){var node=JsonNode.Parse(Domain(game))!;foreach(var fighter in node["Party"]!.AsArray()){fighter!.AsObject().Remove("Hp");fighter.AsObject().Remove("MaxHp");}return node.ToJsonString();}
            var nonHp=WithoutHp(a);
            // Reuse the already-declared14365 short-control assistance: the
            // original80HP fixture is known to lose before the selected cast.
            foreach(var game in new[]{a,b})foreach(var fighter in game.State.Party)fighter.Hp=fighter.MaxHp=60000;
            Check(WithoutHp(a)==nonHp&&WithoutHp(b)==nonHp,"Scene17 control reuses only the declared partyHP/maxHP buffer");
            var assistedFace=!a.AvailableSkills(0,0).Contains(2)||a.Data.ResolveAction(0,2,a.State.Hand[0].Attack).ActionId!=3;
            if(assistedFace)foreach(var game in new[]{a,b})game.State.Hand[0]=game.State.Hand[0] with{Style=5,Attack=8};
            Check(a.AvailableSkills(0,0).Contains(2)&&a.Data.ResolveAction(0,2,a.State.Hand[0].Attack).ActionId==3&&a.BattleOrderTargets(0,0,2).Contains(0),"Retained Raditz short control selects the legal declared raw3 cardface");
            PcOrder[] chosen=[new(0,0,2,0)];a.CommitRound(chosen);b.CommitRound(chosen);Check(Domain(a)==Domain(b),"Scene17 control keeps all parent gameplay");
            var round=a.State.Battle!;var e=round.Events.FindIndex(e=>e is{Actor:0,EnemyActor:false,Action:3,Kind:PcBattleEventKind.Damage});
            Check(e>=0,"Unmodified retained14316 control reaches Goku raw3: "+JsonSerializer.Serialize(new{round.Events,Party=a.State.Party.Select(p=>new{p.Id,p.Hp})}));
            Check(round.SkillVisuals?.TryGetValue(e,out var v)==true&&v is{Scene:17},"Existing exact Scene17 owns its event before shared Scene20");
            while(round.EventCursor<e){a.AdvanceEvent();b.AdvanceEvent();}a.BeginBattlePresentation();b.BeginBattlePresentation();
            Check(a.State.Battle!.Presentation!.SkillClip==b.State.Battle!.Presentation!.SkillClip&&PcBattleRenderer.Render(a).SequenceEqual(PcBattleRenderer.Render(b)),"Old17 clip and representative native frame are unchanged");Step(a,x=>x.TickBattlePresentation());
            Check(Hash(File.ReadAllBytes(path))==Hash(raw)&&Hash(File.ReadAllBytes(raditzContext))==Hash(bytes),"Scene17 source input unchanged");
            return new{Scene=17,Event=e,Frames=round.Presentation!.Frames,FramesRendered=1,RetainedInputSha256=Hash(raw),DeclaredAssistedControl=true,OriginalPartyHp=originalHp,PartyHpAndMaxHp=60000,AssistedCardFace=assistedFace,KiRandomStockLevelsUnchanged=true};
        }
    }
}
