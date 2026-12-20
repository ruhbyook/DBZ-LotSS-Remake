using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

internal static class PcMoonPresentationChecks
{
    private static string Domain(PcSession game)
    {
        var node=JsonNode.Parse(game.Save())!;node.AsObject().Remove("Content");
        if(node["Battle"]?["SkillVisuals"] is JsonObject visuals)
        {
            foreach(var key in visuals.Where(p=>p.Value?["Scene"]?.GetValue<int>()==15).Select(p=>p.Key).ToArray())visuals.Remove(key);
            if(visuals.Count==0)node["Battle"]!.AsObject().Remove("SkillVisuals");
        }
        return node.ToJsonString();
    }
    internal static object Run(PcContent content,string sourceProof,string conversionProof,string parentPath,string fieldInput,string audioPath,string oldAudioPath)
    {
        using var parent=new PcContent(parentPath);using var source=JsonDocument.Parse(File.ReadAllText(sourceProof));using var converted=JsonDocument.Parse(File.ReadAllText(conversionProof));
        var input=File.ReadAllBytes(fieldInput);var inputHash=Convert.ToHexString(SHA256.HashData(input));var checks=0;var futures=0;var guards=0;var rasters=0;var pcm=0;var ticks=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        string Json(object value)=>JsonSerializer.Serialize(value);
        void Step(PcSession game,Action<PcSession> action)
        {
            var saved=game.Save();var copy=PcSession.Restore(game.Content,saved);Check(copy.Save()==saved,"Canonical Moon owner restore");
            action(game);action(copy);Check(game.Save()==copy.Save(),"Moon owner has an exact saved future");_=PcSession.Restore(game.Content,game.Save());futures++;
        }
        void Reject(PcSession game,Action<PcSave> edit)
        {
            var state=JsonSerializer.Deserialize<PcSave>(game.Save())!;edit(state);
            try{_=PcSession.Restore(game.Content,Json(state));}catch(InvalidDataException){guards++;return;}
            throw new InvalidOperationException("Malformed Moon owner accepted.");
        }
        PcSession Contact(PcContent data)
        {
            var game=PcSession.Restore(data,System.Text.Encoding.UTF8.GetString(input));game.State.TestAssisted=true;
            Check(game.State.Map==22&&game.State.Phase==PcPhase.Field&&game.State.Story is null&&!game.State.Flying&&game.State.Inventory.Count(i=>i.Id==20)==1,"Retained reward field holds its actual Moon card");
            Check(game.State.Party.Select(p=>p.Id).SequenceEqual(new[]{66,97})&&game.CanSwapPartyOrderRows(0,1),"Actual Guru Gohan and Dende can be reordered through normal status controls");
            Step(game,g=>g.ReorderParty([1,0]));Check(game.State.Party[1].Id==66,"Public reorder places Gohan in nonzero slot1");
            game.State.Party[1].Hp=Math.Max(1,game.State.Party[1].Hp/2);game.State.Party[1].Ki=Math.Max(1,game.State.Party[1].Ki/2);
            // Bounded assisted location, not an earned flight or campaign run.
            // The next inputs invoke the real map NPC/script36 battle owner.
            game.State.X=890;game.State.Y=564;game.State.EncounterDelay=59;
            // The west north-facing foot probe at886,560 is slope83.
            // Two ordinary east steps reach clear probes888/896,560.
            for(var n=0;n<2;n++)Step(game,g=>Check(g.Move(1,0),"Public east step clears the actual Frieza approach slope"));
            Check(game.State.X==892&&game.State.Y==564,"Public controls reach the clear Frieza approach");
            for(var n=0;game.State.Story is null;n++)
            {
                Check(n<20,$"Public Frieza contact is finite: map{game.State.Map} at{game.State.X},{game.State.Y}, facing{game.State.Facing}, flying{game.State.Flying}, phase{game.State.Phase}, pending{game.State.PendingFieldScript}, dialogue{game.State.Dialogue?.Script}, NPCs{string.Join(',',game.VisibleNpcs.Select(p=>$"{p.Id}@{p.X}/{p.Y}:script{p.TriggerScript}"))}");
                Step(game,g=>g.Move(0,-1));
            }
            Check(game.State.Story is{Stage:PcStoryStage.NamekFirstFrieza,Frieza.Phase:PcFirstFriezaPhase.Battle}&&game.State.Battle is{Encounter:83}&&game.State.Battle.Enemies is[{Id:53}]&&game.ScriptedBattleBackground==4&&game.State.FirstFriezaField is{TimedEncounter:false},"Public script36 owns actual first-Frieza53/arena4");
            // Skip unrelated contacts while preserving each retained actor,
            // inventory and resource value. No Moon is inserted by this test.
            foreach(var p in game.State.Party)p.Status=255;game.State.Battle!.Enemies[0].Status=255;
            return PcSession.Restore(data,game.Save());
        }
        Check(source.RootElement.GetProperty("Passed").GetBoolean()&&source.RootElement.GetProperty("DeterministicRepeat").GetBoolean()&&converted.RootElement.GetProperty("Passed").GetBoolean()&&converted.RootElement.GetProperty("OldAnimationPayloadPreserved").GetBoolean(),"Qualified pure source and additive conversion required");
        var row=source.RootElement.GetProperty("Observation");var hashes=row.GetProperty("FrameHashes");Check(hashes.GetArrayLength()==436&&row.GetProperty("InputGates").GetArrayLength()==0,"Moon has exactly436 source frames and no invented input gate");
        var bank=content.Data.BattleArtwork!.Skills!;var track=bank.Tracks.Single(t=>t.Scene==15);var clip=bank.Clips[track.Clip];
        Check(PcMoonPresentationContext.Valid(track.Actor,track.Target,track.Enemy,track.Air,track.Flags,track.Action,track.Result,track.Context)&&clip.Motion.Frames.Length==436,"One exact66->77/53 grounded track");
        Check(parent.Data.BattleArtwork!.Skills!.Tracks.All(t=>t.Scene!=15)&&bank.Tracks.Length==parent.Data.BattleArtwork.Skills.Tracks.Length+1&&bank.Clips.Length==parent.Data.BattleArtwork.Skills.Clips.Length+1,"Old typed selectors retained with one bounded scene append");
        Check(bank.Find(9,0,false,false,1,4,0,15,53) is null&&bank.Find(66,0,false,true,1,4,0,15,53) is null&&bank.Find(66,0,false,false,1,4,0,15,54) is null,"No unqualified9/16, airborne or other Frieza alias");
        var audio=new PcAudioBank(audioPath);var oldAudio=new PcAudioBank(oldAudioPath);PcMoonPresentationAudio.ValidateBank(content.Data,audio);PcMoonPresentationAudio.ValidateBank(parent.Data,oldAudio);
        var missingRefused=false;try{PcMoonPresentationAudio.ValidateBank(content.Data,oldAudio);}catch(InvalidDataException){guards++;missingRefused=true;}
        Check(missingRefused,"New Moon scene refuses a bank without its required finite phrase");
        var game=Contact(content);var old=Contact(parent);Check(Domain(game)==Domain(old),"Presentation append preserves the actual contact state");
        var held=game.State.Inventory.Count(i=>i.Id==20);var originalHp=game.State.Party[1].Hp;var originalBp=game.State.Party[1].Bp;
        foreach(var owner in new[]{game,old})
        {
            var slot=owner.State.Inventory.FindIndex(i=>i.Id==20);Check(slot>=0&&owner.CanUseMoon(slot),"Actually held Moon is publicly selectable");
            Step(owner,g=>g.UseBattleItem(slot,-1));Check(owner.State.Battle!.MoonPending&&owner.State.Inventory.Count(i=>i.Id==20)==held-1,"Confirm consumes the held card and queues the source Moon support");
            Step(owner,g=>g.CommitRound([new(1,0,0,0)]));
        }
        Check(Domain(game)==Domain(old),"Moon presentation does not change gameplay, resources, inventory or RNG");
        var battle=game.State.Battle!;var moon=battle.Events.FindIndex(e=>e.Kind==PcBattleEventKind.Transformation&&!e.EnemyActor&&e.Action==0);
        Check(moon>=0&&battle.Events[moon].Actor==1&&battle.Events[moon].Target==1&&game.State.Party[1] is{Id:77}&&game.State.Party[1].Hp==originalHp&&game.State.Party[1].Bp==(originalBp*10&0xFFFFFF),"Actual Moon selects nonzero Gohan, multiplies24-bit BP and does not heal");
        Check(battle.SkillVisuals?.GetValueOrDefault(moon) is{Scene:15,PlayerIdentity:66,EnemyIdentity:53},"Actual public Moon event records the historical66 body and real53 foe");
        Check(old.State.Battle!.SkillVisuals?.Values.Any(v=>v.Scene==15)!=true,"Old content retains its supported generic Moon path");
        while(battle.EventCursor<moon)game.AdvanceEvent();Step(game,g=>g.BeginBattlePresentation());
        var presentation=battle.Presentation!;Check(presentation.SkillClip==track.Clip&&presentation.PlayerIdentity==66&&presentation.EnemyIdentity==53&&presentation.Frames==436&&presentation.ConfirmedGates==0,"Source Moon owns its exact native saved clock");
        var e=battle.Events[moon];var v=battle.SkillVisuals![moon];
        Reject(game,s=>s.Battle!.Events[moon]=e with{Actor=0,Target=0});Reject(game,s=>s.Battle!.SkillVisuals![moon]=v with{PlayerIdentity=77});
        Reject(game,s=>s.Battle!.SkillVisuals![moon]=v with{PlayerIdentity=9});Reject(game,s=>s.Battle!.Presentation!.Frame=436);Reject(game,s=>s.Map=23);
        var before=battle.Hud!.Frames[moon];var cue=PcBattleAudioPlayback.Key(clip.Motion);Check(cue==converted.RootElement.GetProperty("FiniteCueKey").GetString(),"Playback uses the source-qualified finite phrase key");
        var sceneSamples=436*PcAudioBank.SampleRate/60;var padding=audio.Clip(cue).Frames-sceneSamples;
        Check(padding>=0&&audio.Clip(cue).Samples.Skip(sceneSamples*2).All(s=>s==0),"All source sound releases within436; retained post-scene padding is exactly silent");
        var mixer=new PcAudioMixer(audio){Volume=1};var playback=new PcBattleAudioPlayback(audio,mixer);var sample=0;
        for(var frame=0;frame<436;frame++)
        {
            var saved=game.Save();var pixels=PcBattleRenderer.Render(game,includeTerrain:true);var hud=game.BattleHud;var caption=game.MoonPresentationCaption;
            Check(Convert.ToHexString(SHA256.HashData(pixels))==hashes[frame].GetString(),$"Actual Moon source raster differs at frame{frame}");rasters++;
            Check(game.MoonPresentationMessage==(frame<347?328:38)&&!string.IsNullOrWhiteSpace(caption)&&!caption!.Contains("{source}",StringComparison.Ordinal),"Source battle text changes at the actual result boundary");
            Check(hud.Party[1].Id==(frame<204?66:77)&&hud.Party[1].Hp==before.Party[1].Hp&&hud.Party[1].Ki==before.Party[1].Ki&&hud.Party[1].Bp==(frame<347?before.Party[1].Bp:before.Party[1].Bp*10&0xFFFFFF)&&hud.Party[0]==before.Party[0]&&hud.Enemies.SequenceEqual(before.Enemies),"Live HUD keeps actual values and source body/BP timing");
            Check(game.Save()==saved,"Render, caption and HUD getters do not mutate saved gameplay");
            playback.Synchronize(game);var end=(frame+1)*PcAudioBank.SampleRate/60;var samples=new short[(end-sample)*2];mixer.Mix(samples);
            Check(samples.AsSpan().SequenceEqual(audio.Clip(cue).Samples.AsSpan(sample*2,samples.Length)),"Moon finite PCM follows its actual native clock");sample=end;
            if(frame==210)
            {
                var paused=new PcAudioMixer(audio){Volume=1,Paused=true};var pausedPlayback=new PcBattleAudioPlayback(audio,paused);pausedPlayback.Synchronize(game);
                var offset=frame*PcAudioBank.SampleRate/60;var silence=new short[128];paused.Mix(silence);Check(silence.All(s=>s==0)&&paused.EffectPosition(cue)==offset,"Pause holds Moon PCM without advancing its cue");
                paused.Paused=false;pausedPlayback.Synchronize(game);paused.Mix(silence);Check(silence.AsSpan().SequenceEqual(audio.Clip(cue).Samples.AsSpan(offset*2,silence.Length)),"Unpause resumes Moon PCM without retrigger");
                var muted=new PcAudioMixer(audio){Volume=1,Muted=true};var mutedPlayback=new PcBattleAudioPlayback(audio,muted);mutedPlayback.Synchronize(game);var mutedBlock=new short[128];muted.Mix(mutedBlock);
                Check(mutedBlock.All(s=>s==0)&&muted.EffectPosition(cue)==offset+64,"Mute preserves Moon cue progression");muted.Muted=false;mutedPlayback.Synchronize(game);muted.Mix(mutedBlock);
                Check(mutedBlock.AsSpan().SequenceEqual(audio.Clip(cue).Samples.AsSpan((offset+64)*2,mutedBlock.Length)),"Unmute does not restart the source request");
            }
            if(frame%53==0||frame is 7 or 16 or 17 or 203 or 204 or 208 or 209 or 346 or 347 or 354 or 355 or 366 or 367 or 427 or 435)
            {
                var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved&&PcBattleRenderer.Render(copy,includeTerrain:true).SequenceEqual(pixels)&&Json(copy.BattleHud)==Json(hud)&&copy.MoonPresentationCaption==caption,"Saved Moon restores exact arena, words and dynamic HUD");
                var restoredMixer=new PcAudioMixer(audio){Volume=1};var restoredPlayback=new PcBattleAudioPlayback(audio,restoredMixer);restoredPlayback.Synchronize(copy);var shortBlock=new short[128];restoredMixer.Mix(shortBlock);
                var position=frame*PcAudioBank.SampleRate/60*2;Check(shortBlock.AsSpan().SequenceEqual(audio.Clip(cue).Samples.AsSpan(position,shortBlock.Length)),"Saved Moon restores the exact finite sound position");pcm++;
                Step(game,g=>g.TickBattlePresentation());
            }
            else game.TickBattlePresentation();ticks++;
        }
        Check(!game.BattlePresentationActive&&game.MoonPresentationMessage is null&&game.MoonPresentationCaption is null,"Finite Moon releases its event and both live text/HUD overrides");
        playback.Synchronize(game);var quietRelease=new short[padding*2];mixer.Mix(quietRelease);
        Check(quietRelease.All(s=>s==0)&&mixer.EffectPosition(cue) is null,"Only retained silent padding follows the saved Moon owner and it retires naturally");
        while(old.State.Battle is{} oldBattle&&oldBattle.EventCursor<oldBattle.Events.Count)old.AdvanceEvent();
        while(game.State.Battle is{} next&&next.EventCursor<next.Events.Count)game.AdvanceEvent();
        Check(Domain(game)==Domain(old),"Exact Moon playback preserves real first-Frieza return and later form restoration");
        Check(game.State.Phase==PcPhase.Field&&game.State.Story?.Frieza is not null&&game.State.Party[1].Id==66&&game.State.Inventory.Count(i=>i.Id==20)==held-1,"Public first-contact continuation restores Gohan and retains the consumed Moon");
        Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(fieldInput)))==inputHash,"Held-Moon source fixture remains read-only");
        return new{Passed=true,Checks=checks,SavedFutures=futures,MalformedOwnerAndAudioRefusals=guards,SourceRasters=rasters,NativeTicks=ticks,SavedPcmRestores=pcm,PublicMoonItems=1,PublicStoryContacts=1,ActualPartyIndex=1,Frames=436,FormFrame=204,ResultFrame=347,InputGates=0,PostScenePaddingSamples=padding,PostScenePaddingSilent=true,HeldMoonFixtureSha256=inputHash,AssistedNearContactBoundary=true,AssistedDamagedPartyAndStatusIsolation=true,RuntimeRomRequired=false,RuntimeEmulatorCoreRequired=false,AudioDeviceOpened=false,GameWindowOpened=false,PlayerFilesTouched=false,CampaignComplete=false};
    }
}
