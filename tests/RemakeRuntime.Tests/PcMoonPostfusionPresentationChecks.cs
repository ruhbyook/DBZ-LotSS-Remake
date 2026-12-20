using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcMoonPostfusionPresentationChecks
{
    // Both snapshots are exact native checkpoints from the declared-assisted
    // public held-Moon/contact/fusion route. No records or inventory are added.
    internal static object Run(PcContent content,string sourceProof,string equalityProof,string firstRecords,string postRecords,string audioPath,bool baseline=false)
    {
        using var source=JsonDocument.Parse(File.ReadAllText(sourceProof));using var equality=JsonDocument.Parse(File.ReadAllText(equalityProof));
        var checks=0;var futures=0;var rasters=0;var pcm=0;var ticks=0;var guards=0;var branches=new List<object>();
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        string Json(object value)=>JsonSerializer.Serialize(value);
        string Hash(byte[] value)=>Convert.ToHexString(SHA256.HashData(value));
        void Step(PcSession game,Action<PcSession> action)
        {
            var saved=game.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Exact pre/postfusion Moon canonical restore");
            action(game);action(copy);Check(game.Save()==copy.Save(),"Exact pre/postfusion Moon saved future");_=PcSession.Restore(content,game.Save());futures++;
        }
        void Reject(PcSession game,Action<PcSave> edit)
        {
            var state=JsonSerializer.Deserialize<PcSave>(game.Save())!;edit(state);
            try{_=PcSession.Restore(content,Json(state));}catch(InvalidDataException){guards++;return;}
            throw new InvalidOperationException("Wrong pre/postfusion Moon display owner accepted.");
        }
        Check(source.RootElement.GetProperty("Passed").GetBoolean()&&source.RootElement.GetProperty("DeterministicRepeat").GetBoolean(),"Qualified first-contact source recipe required");
        Check(equality.RootElement.GetProperty("Passed").GetBoolean()&&equality.RootElement.GetProperty("Scene15OwnerExtensionQualified").GetBoolean()&&
            equality.RootElement.GetProperty("Legacy14209GeometryHashesPreserved").GetBoolean()&&equality.RootElement.GetProperty("Comparisons").EnumerateArray().All(c=>c.GetProperty("Passed").GetBoolean())&&
            equality.RootElement.GetProperty("FirstNativeSnapshotSha256").GetString()==Hash(File.ReadAllBytes(firstRecords))&&equality.RootElement.GetProperty("PostNativeSnapshotSha256").GetString()==Hash(File.ReadAllBytes(postRecords)),"Both exact native checkpoint models have source-equal drawing state and436rasters");
        var hashes=source.RootElement.GetProperty("Observation").GetProperty("FrameHashes");Check(hashes.GetArrayLength()==436,"Exactly436 qualified transformation frames");
        var bank=content.Data.BattleArtwork!.Skills!;var track=bank.Tracks.Single(t=>t.Scene==15);var clip=bank.Clips[track.Clip];
        var audio=new PcAudioBank(audioPath);PcMoonPresentationAudio.ValidateBank(content.Data,audio);var cue=PcBattleAudioPlayback.Key(clip.Motion);
        Check(clip.Motion.Frames.Length==436&&clip.Motion.Cues.SequenceEqual(new[]{new PcMotionCue(208,27),new PcMotionCue(346,155)}),"Reuse the exact qualified Scene15 visuals and finite source sound");
        var missingPost=false;
        foreach(var postfusion in new[]{false,true})
        {
            var records=postfusion?postRecords:firstRecords;var recordBytes=File.ReadAllBytes(records);using var record=JsonDocument.Parse(recordBytes);var input=record.RootElement;
            var checkpoint=input.GetProperty("NativeCheckpoint").GetString()!;var inputBytes=File.ReadAllBytes(checkpoint);var inputHash=Hash(inputBytes);
            Check(inputHash==input.GetProperty("NativeCheckpointSha256").GetString(),"Unchanged exact native held-Moon checkpoint");
            var game=PcSession.Restore(content,Encoding.UTF8.GetString(inputBytes));var original=JsonSerializer.Deserialize<PcSave>(Encoding.UTF8.GetString(inputBytes))!;
            Check(Json(game.State)==Json(original)&&game.State.Content==original.Content,"Restore preserves exact checkpoint, content binding, positions, stock and fighter resources");
            var player=input.GetProperty("PlayerIndex").GetInt32();var battle=game.State.Battle!;
            Check(game.State.Map==22&&!game.State.Flying&&game.ScriptedBattleBackground==4&&battle is{Encounter:83}&&battle.Enemies is[{Id:53}]&&
                game.State.Story is{Stage:PcStoryStage.NamekFirstFrieza}&&game.State.Story.Frieza!.Phase==(postfusion?PcFirstFriezaPhase.PostFusionBattle:PcFirstFriezaPhase.Battle)&&
                (!postfusion||game.State.Story.Frieza.Combat?.Phase==PcFriezaCombatPhase.FirstBattle)&&game.State.FirstFriezaField is{TimedEncounter:false}&&
                game.State.Party[player] is{Id:66}&&game.State.Inventory.Count(i=>i.Id==20)==1&&player==(postfusion?1:0),"Exact source-qualified first/postfusion boundary and historical party index");
            var hero=game.State.Party[player];var hp=hero.Hp;var ki=hero.Ki;var bp=hero.Bp;var held=game.State.Inventory.Count(i=>i.Id==20);var slot=game.State.Inventory.FindIndex(i=>i.Id==20);
            Check(slot>=0&&game.CanUseMoon(slot),"Actually held Moon is usable through public item controls");
            Step(game,g=>g.UseBattleItem(slot,-1));battle=game.State.Battle!;Check(battle.MoonPending&&game.State.Inventory.Count(i=>i.Id==20)==held-1,"Public item confirmation consumes its actual held Moon");
            Step(game,g=>g.CommitRound([new(player,0,0,0)]));battle=game.State.Battle!;
            var index=battle.Events.FindIndex(e=>e.Kind==PcBattleEventKind.Transformation&&!e.EnemyActor&&e.Action==0);
            Check(index>=0&&battle.Events[index].Actor==player&&battle.Events[index].Target==player&&game.State.Party[player] is{Id:77}&&game.State.Party[player].Hp==hp&&game.State.Party[player].Ki==ki&&game.State.Party[player].Bp==(bp*10&0xFFFFFF),"Public Moon changes the actual body/BP and preserves HP/Ki");
            var visual=battle.SkillVisuals?.GetValueOrDefault(index);var owns=visual is{Scene:15,PlayerIdentity:66,EnemyIdentity:53};
            if(!owns)
            {
                Check(baseline&&postfusion,"Both real first/postfusion Moon events require Scene15 ownership");missingPost=true;
                branches.Add(new{Postfusion=true,Passed=false,Failure="PostfusionMissingScene15Owner",ActualPartyIndex=player,PublicMoonConsumed=1,TransformationEvent=index});
                Check(Hash(File.ReadAllBytes(checkpoint))==inputHash&&File.ReadAllBytes(records).SequenceEqual(recordBytes),"Negative baseline leaves actual checkpoint and record model read-only");continue;
            }
            for(var n=0;battle.EventCursor<index;n++){Check(n<100,"Finite actual pre-Moon event drain");game.AdvanceEvent();}
            Step(game,g=>g.BeginBattlePresentation());var p=battle.Presentation!;
            Check(p.SkillClip==track.Clip&&p.Frames==436&&p.PlayerIdentity==66&&p.EnemyIdentity==53&&p.ConfirmedGates==0,"Exact saved transformation owner reuses the existing finite clip");
            var contact=battle.Events[index];var before=battle.Hud!.Frames[index];var startRasters=rasters;
            Reject(game,s=>s.Battle!.SkillVisuals![index]=visual! with{PlayerIdentity=77});Reject(game,s=>s.Battle!.SkillVisuals![index]=visual! with{EnemyIdentity=54});
            Reject(game,s=>s.Map=23);Reject(game,s=>s.FirstFriezaField!.TimedEncounter=true);
            var mixer=new PcAudioMixer(audio){Volume=1};var playback=new PcBattleAudioPlayback(audio,mixer);var sample=0;
            for(var frame=0;frame<436;frame++)
            {
                var saved=game.Save();var pixels=PcBattleRenderer.Render(game,includeTerrain:true);var hud=game.BattleHud;var caption=game.MoonPresentationCaption;
                Check(Hash(pixels)==hashes[frame].GetString(),$"Exact first/postfusion Moon raster differs post{postfusion}/frame{frame}");rasters++;
                Check(game.MoonPresentationMessage==(frame<347?328:38)&&!string.IsNullOrWhiteSpace(caption)&&!caption!.Contains("{source}",StringComparison.Ordinal),"Live captions use the same actual source328/38 timing");
                Check(hud.Party[player].Id==(frame<204?66:77)&&hud.Party[player].Hp==before.Party[player].Hp&&hud.Party[player].Ki==before.Party[player].Ki&&
                    hud.Party[player].Bp==(frame<347?before.Party[player].Bp:before.Party[player].Bp*10&0xFFFFFF)&&hud.Enemies.SequenceEqual(before.Enemies)&&
                    hud.Party.Where((_,i)=>i!=player).SequenceEqual(before.Party.Where((_,i)=>i!=player)),"Actual slot/resources remain live while body and BP change at204/347");
                Check(game.Save()==saved,"Rendering, words and HUD getters preserve the saved model");
                playback.Synchronize(game);var end=(frame+1)*PcAudioBank.SampleRate/60;var samples=new short[(end-sample)*2];mixer.Mix(samples);
                Check(samples.AsSpan().SequenceEqual(audio.Clip(cue).Samples.AsSpan(sample*2,samples.Length)),"First/postfusion uses the same qualified finite PCM clock");sample=end;
                if(frame%53==0||frame is 203 or 204 or 208 or 346 or 347 or 435)
                {
                    var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved&&PcBattleRenderer.Render(copy,includeTerrain:true).SequenceEqual(pixels)&&Json(copy.BattleHud)==Json(hud)&&copy.MoonPresentationCaption==caption,"Saved branch restores exact436frame picture/caption/HUD continuation");
                    var restoredMixer=new PcAudioMixer(audio){Volume=1};var restoredPlayback=new PcBattleAudioPlayback(audio,restoredMixer);restoredPlayback.Synchronize(copy);var block=new short[128];restoredMixer.Mix(block);
                    Check(block.AsSpan().SequenceEqual(audio.Clip(cue).Samples.AsSpan(frame*PcAudioBank.SampleRate/60*2,block.Length)),"Saved branch restores exact source PCM position");pcm++;Step(game,g=>g.TickBattlePresentation());
                }
                else game.TickBattlePresentation();ticks++;
            }
            Check(!game.BattlePresentationActive&&game.MoonPresentationCaption is null&&game.MoonPresentationMessage is null&&battle.EventCursor==index+1,"436frame owner retires exactly once and releases native caption/HUD overrides");
            playback.Synchronize(game);var padding=new short[(audio.Clip(cue).Frames-sample)*2];mixer.Mix(padding);Check(padding.All(s=>s==0)&&mixer.EffectPosition(cue) is null,"All retained post-owner padding is silent and naturally retires");
            for(var n=0;game.State.Battle is{} next&&next.EventCursor<next.Events.Count;n++){Check(n<100,"Finite post-Moon public continuation");game.AdvanceEvent();}
            Check(game.State.Inventory.All(i=>i.Id!=20)&&game.State.Party[player].Id==(postfusion?77:66)&&
                (postfusion?game.State.Battle is{Encounter:83,Round:2}&&game.State.Story?.Frieza?.Combat?.Phase==PcFriezaCombatPhase.FirstBattle:game.State.Phase==PcPhase.Field&&game.State.Story?.Frieza is not null),"Actual first contact restores Gohan; postfusion keeps77 for its next public turn");
            Check(Hash(File.ReadAllBytes(checkpoint))==inputHash&&File.ReadAllBytes(records).SequenceEqual(recordBytes),"Actual native checkpoint and record model remain read-only");
            branches.Add(new{Postfusion=postfusion,Passed=true,ActualPartyIndex=player,SourceRasters=rasters-startRasters,PublicMoonConsumed=1,ContentRebound=false,StatsChanged=false,StockAdded=false,PositionChanged=false});
        }
        Check(!baseline||missingPost,"Old6B09 baseline specifically reproduces missing postfusionScene15 with working first-contact owner");
        return new{Passed=!baseline,Baseline=baseline,ExpectedNegative=baseline&&missingPost,Failure=missingPost?"PostfusionMissingScene15Owner":null,Checks=checks,SavedFutures=futures,SourceRasters=rasters,NativeTicks=ticks,SavedPcmRestores=pcm,WrongOwnerRefusals=guards,Branches=branches,ExactNativeCheckpoints=true,ContentRebound=false,StatsChanged=false,StockAdded=false,PositionChanged=false,AssetsChanged=false,Scene15SourceEqualityQualified=true,OriginalCpuExecuted=false,RuntimeRomRequired=false,PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false,CampaignComplete=false};
    }
}
