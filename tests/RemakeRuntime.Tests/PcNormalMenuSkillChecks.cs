using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

internal static class PcNormalMenuSkillChecks
{
    private static string Domain(PcSession game)
    {
        var node=JsonNode.Parse(game.Save())!;node.AsObject().Remove("Content");node.AsObject().Remove("MotionAudioRelease");
        if(node["Battle"]?["SkillVisuals"] is JsonObject visuals)
        {
            foreach(var key in visuals.Where(v=>v.Value?["Scene"]?.GetValue<int>()==17).Select(v=>v.Key).ToArray())visuals.Remove(key);
            if(visuals.Count==0)node["Battle"]!.AsObject().Remove("SkillVisuals");
        }
        return node.ToJsonString();
    }
    private static string WithoutPartyHp(PcSession game)
    {
        var node=JsonNode.Parse(Domain(game))!;foreach(var fighter in node["Party"]!.AsArray()){fighter!.AsObject().Remove("Hp");fighter.AsObject().Remove("MaxHp");}return node.ToJsonString();
    }
    private static void BufferPartyHp(PcSession game)
    {
        // Declared component-test assistance; never written to the retained
        // fixture. Both real required partners must survive initiative long
        // enough to display the selected source skill.
        foreach(var fighter in game.State.Party)fighter.Hp=fighter.MaxHp=60000;
    }
    // Kept separate from Run so this method can execute against the older
    // schema16 runtime. It must not reference any new Scene17 CLR types.
    internal static object Baseline(PcContent content,string sourceProof,string nativeContext)
    {
        using var source=JsonDocument.Parse(File.ReadAllText(sourceProof));using var packet=JsonDocument.Parse(File.ReadAllText(nativeContext));var input=packet.RootElement;
        var bytes=File.ReadAllBytes(input.GetProperty("NativeCheckpoint").GetString()!);var inputJson=System.Text.Encoding.UTF8.GetString(bytes);var branches=new List<object>();var checks=0;
        string Json(object value)=>JsonSerializer.Serialize(value);string Hash(byte[] b)=>Convert.ToHexString(SHA256.HashData(b));
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        Check(source.RootElement.GetProperty("Passed").GetBoolean()&&source.RootElement.GetProperty("NativeContextSha256").GetString()==Hash(File.ReadAllBytes(nativeContext))&&Hash(bytes)==input.GetProperty("NativeCheckpointSha256").GetString(),"Exact assisted public-contact fixture and18case source evidence");
        foreach(var (actor,action,skill,profileAttack) in new[]{(0,1,1,8),(0,3,2,8),(1,7,1,5)})
        {
            var game=PcSession.Restore(content,inputJson);var player=game.State.Party.FindIndex(p=>p.Id==actor);
            Check(game.State.Content==input.GetProperty("ContentIdentity").GetString()&&game.State.Party.Select(p=>p.Id).SequenceEqual(new[]{0,1})&&game.State is{Map:0,Flying:false,Story.Stage:PcStoryStage.RaditzBattle,Battle:{Encounter:5,RaditzStage:PcRaditzStage.Free}},"Baseline uses the exact compatibleparent checkpoint, not a manual content rebind");
            var originalHp=game.State.Party.Select(p=>new{p.Hp,p.MaxHp}).ToArray();var nonHp=WithoutPartyHp(game);BufferPartyHp(game);Check(WithoutPartyHp(game)==nonHp&&game.State.Party.All(p=>p.Hp==60000&&p.MaxHp==60000),"Baseline changes only declared shared partyHP/maxHP before the legal card profile");
            var resources=Json(game.State.Party);var stock=Json(game.State.Inventory);var random=(game.State.AttackRandom,game.State.DefenseRandom,game.State.Ticks);
            var card=Enumerable.Range(0,game.State.Hand.Count).FirstOrDefault(i=>game.AvailableSkills(player,i).Contains(skill)&&game.Data.ResolveAction(actor,skill,game.State.Hand[i].Attack).ActionId==action,-1);var assistedCard=card<0;
            if(assistedCard){var prior=game.State.Hand[0];game.State.Hand[0]=prior with{Style=5,Attack=(byte)profileAttack};card=0;}
            Check(Json(game.State.Party)==resources&&Json(game.State.Inventory)==stock&&random==(game.State.AttackRandom,game.State.DefenseRandom,game.State.Ticks)&&game.AvailableSkills(player,card).Contains(skill)&&game.Data.ResolveAction(actor,skill,game.State.Hand[card].Attack).ActionId==action,"Baseline changes only declared necessary cardfaces");
            var inputGameplayHash=Hash(System.Text.Encoding.UTF8.GetBytes(Domain(game)));var fighterHash=Hash(System.Text.Encoding.UTF8.GetBytes(Json(game.State.Party)));var handHash=Hash(System.Text.Encoding.UTF8.GetBytes(Json(game.State.Hand)));var storyHash=Hash(System.Text.Encoding.UTF8.GetBytes(Json(game.State.Story!)));
            game.CommitRound([new(player,card,skill,0)]);var battle=game.State.Battle!;var index=battle.Events.FindIndex(e=>e.Kind==PcBattleEventKind.Damage&&!e.EnemyActor&&e.Actor==player&&e.Target==0&&e.Action==action);
            Check(index>=0,$"Baseline public cast must execute actor{actor}/action{action};phase{game.State.Phase},events{Json(battle.Events)}");
            Check(battle.SkillVisuals?.GetValueOrDefault(index)?.Scene!=17,"The older content/runtime has no exact normal-menu owner");
            while(battle.EventCursor<index)game.AdvanceEvent();game.BeginBattlePresentation();Check(battle.Presentation is{SkillClip:null,MotionClip:null,Frames:42},"Baseline exposes the actual generic42frame visible fallback");
            branches.Add(new{Actor=actor,Action=action,PartyIndex=player,Failure="MissingNormalMenuSkillOwner",GenericFrames=battle.Presentation!.Frames,InputGameplaySha256=inputGameplayHash,InputFightersSha256=fighterHash,InputHandSha256=handHash,InputStorySha256=storyHash,OriginalPartyHp=originalHp,AssistedPartyHp=60000,AssistedPartyMaxHp=60000,HpAssistance=true,StatsEdited=true,NonHpFieldsPreserved=true,AssistedCardFace=assistedCard,InputContentIdentity=input.GetProperty("ContentIdentity").GetString(),RuntimeContentIdentity=content.Identity,ManualContentRebind=false});
        }
        Check(Hash(File.ReadAllBytes(input.GetProperty("NativeCheckpoint").GetString()!))==Hash(bytes),"Baseline fixture remains read-only");
        return new{Passed=false,Baseline=true,ExpectedNegative=true,Failure="MissingNormalMenuSkillOwner",Checks=checks,Branches=branches,DeclaredAssistedNativeContact=true,DeclaredCardFaceAndPartyHpAssistance=true,HpAssistance=true,RosterEdited=false,StatsEdited=true,NonHpStatsPreserved=true,StockEdited=false,CountersEdited=false,ManualContentRebind=false,OriginalCpuExecuted=false,GameWindowOpened=false,AudioDeviceOpened=false,PlayerFilesTouched=false,CampaignComplete=false};
    }
    internal static object Run(PcContent content,string sourceProof,string conversionProof,string parentContent,string nativeContext,string audioPath,string oldAudioPath)
    {
        using var parent=new PcContent(parentContent);using var source=JsonDocument.Parse(File.ReadAllText(sourceProof));using var conversion=JsonDocument.Parse(File.ReadAllText(conversionProof));using var contextDocument=JsonDocument.Parse(File.ReadAllText(nativeContext));var input=contextDocument.RootElement;
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));string Json(object value)=>JsonSerializer.Serialize(value);
        var checkpoint=input.GetProperty("NativeCheckpoint").GetString()!;var bytes=File.ReadAllBytes(checkpoint);var checkpointHash=Hash(bytes);var contextHash=Hash(File.ReadAllBytes(nativeContext));
        var checks=0;var futures=0;var pcm=0;var rasters=0;var refusals=0;var branches=new List<object>();var actualPromotions=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        void Step(PcSession game,Action<PcSession> action)
        {
            var saved=game.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Canonical normal-menu owner restore");action(game);action(copy);Check(game.Save()==copy.Save(),"Exact normal-menu saved future");_=PcSession.Restore(content,game.Save());futures++;
        }
        void Reject(PcSession game,Action<PcSave> edit)
        {
            var state=JsonSerializer.Deserialize<PcSave>(game.Save())!;edit(state);try{_=PcSession.Restore(content,Json(state));}catch(InvalidDataException){refusals++;return;}throw new InvalidOperationException("Wrong actual normal-menu owner accepted.");
        }
        Check(checkpointHash==input.GetProperty("NativeCheckpointSha256").GetString()&&source.RootElement.GetProperty("Passed").GetBoolean()&&source.RootElement.GetProperty("SourceCases").GetInt32()==42&&source.RootElement.GetProperty("NativeContextSha256").GetString()==contextHash&&
            conversion.RootElement.GetProperty("Passed").GetBoolean()&&conversion.RootElement.GetProperty("SourceComparisons").GetArrayLength()==42&&conversion.RootElement.GetProperty("NativeContextSha256").GetString()==contextHash&&conversion.RootElement.GetProperty("NativeCheckpointSha256").GetString()==checkpointHash,"Exact native assisted contact and independent42legalprofile source preflight required");
        var bank=content.Data.BattleArtwork!.Skills!;Check(bank.Tracks.Count(t=>t.Scene==17)==78&&parent.Data.BattleArtwork!.Skills!.Tracks.All(t=>t.Scene!=17),"Only78 actual free-Raditz selectors appended");
        var audio=new PcAudioBank(audioPath);var oldAudio=new PcAudioBank(oldAudioPath);PcNormalMenuSkillAudio.ValidateBank(content.Data,audio);PcNormalMenuSkillAudio.ValidateBank(parent.Data,oldAudio);
        var releaseControls=PcMotionAudioReleaseChecks.Run(content,audio);
        var missingRefused=false;try{PcNormalMenuSkillAudio.ValidateBank(content.Data,oldAudio);}catch(InvalidDataException){missingRefused=true;refusals++;}Check(missingRefused,"Marked native scene refuses an earlier bank without required finite phrases");
        foreach(var (actor,action,skill,profileAttack) in new[]{(0,1,1,8),(0,3,2,8),(1,7,1,5)})
        {
            var game=PcSession.Restore(content,System.Text.Encoding.UTF8.GetString(bytes));var old=PcSession.Restore(parent,System.Text.Encoding.UTF8.GetString(bytes));
            Check(Domain(game)==Domain(old)&&game.State is{Map:0,RoomDoor:null,Flying:false,Story.Stage:PcStoryStage.RaditzBattle,Battle:{Encounter:5,RaditzStage:PcRaditzStage.Free,Round:1}}&&
                game.State.Party.Select(p=>p.Id).SequenceEqual(new[]{0,1})&&game.State.Battle.Enemies is[{Id:2}]&&game.ScriptedBattleBackground is null,"Exact public-contact fixture has actual source-qualified party/foe/story/header");
            var player=game.State.Party.FindIndex(p=>p.Id==actor);var terrain=game.Data.Map(0).TerrainAt(game.State.X,game.State.Y);Check(game.Data.BattleArtwork.MapFlags[0]==0&&game.Data.BattleArtwork.BackgroundIndex(0,terrain)==input.GetProperty("BackgroundIndex").GetInt32(),"Use actual field terrain and arena selector");
            var originalHp=game.State.Party.Select(p=>new{p.Hp,p.MaxHp}).ToArray();var nonHp=WithoutPartyHp(game);BufferPartyHp(game);BufferPartyHp(old);
            Check(WithoutPartyHp(game)==nonHp&&WithoutPartyHp(old)==nonHp&&game.State.Party.All(p=>p.Hp==60000&&p.MaxHp==60000),"Both paired copies change only the same declared partyHP/maxHP buffer");
            var initialResources=Json(game.State.Party);var initialInventory=Json(game.State.Inventory);var initialCounters=(game.State.AttackRandom,game.State.DefenseRandom,game.State.Ticks);
            var card=Enumerable.Range(0,game.State.Hand.Count).FirstOrDefault(i=>game.AvailableSkills(player,i).Contains(skill)&&game.Data.ResolveAction(actor,skill,game.State.Hand[i].Attack).ActionId==action,-1);var assistedCard=card<0;
            if(assistedCard)
            {
                // Separate exact-fixture copy: only the required card's style
                // and attack face change. No fighter/stat/stock/RNG edits.
                foreach(var owner in new[]{game,old}){var prior=owner.State.Hand[0];owner.State.Hand[0]=prior with{Style=5,Attack=(byte)profileAttack};}card=0;
            }
            Check(Json(game.State.Party)==initialResources&&Json(game.State.Inventory)==initialInventory&&initialCounters==(game.State.AttackRandom,game.State.DefenseRandom,game.State.Ticks)&&Domain(game)==Domain(old),"Declared face-only assistance preserves actual records, stock, counters and gameplay input");
            Check(game.AvailableSkills(player,card).Contains(skill)&&game.SkillName(player,card,skill)==game.Data.Actions.Single(a=>a.Id==action).Name&&game.BattleOrderTargets(player,card,skill).Contains(0),"Actual normal menu publicly offers the requested skill and Raditz target");
            var beforeOrder=game.Save();var inputGameplayHash=Hash(System.Text.Encoding.UTF8.GetBytes(Domain(game)));var fighterHash=Hash(System.Text.Encoding.UTF8.GetBytes(Json(game.State.Party)));var handHash=Hash(System.Text.Encoding.UTF8.GetBytes(Json(game.State.Hand)));var storyHash=Hash(System.Text.Encoding.UTF8.GetBytes(Json(game.State.Story!)));
            Step(game,g=>g.CommitRound([new(player,card,skill,0)]));old.CommitRound([new(player,card,skill,0)]);
            Check(Domain(game)==Domain(old),"Typed animation preserves public damage, resources, statuses, progression and RNG");
            var battle=game.State.Battle!;var index=battle.Events.FindIndex(e=>e.Kind==PcBattleEventKind.Damage&&!e.EnemyActor&&e.Actor==player&&e.Target==0&&e.Action==action);
            Check(index>=0,$"Actual legal menu cast executed actor{actor}/action{action};phase{game.State.Phase},events{Json(battle.Events)},beforeSha{Hash(System.Text.Encoding.UTF8.GetBytes(beforeOrder))}");
            Check(battle.SkillVisuals?.GetValueOrDefault(index) is{Scene:17}&&old.State.Battle!.SkillVisuals?.Values.Any(v=>v.Scene==17)!=true,"New actual damage owns Scene17 while old content retains the generic baseline");
            var visual=battle.SkillVisuals![index];var hits=visual.Context&7;var rank=visual.Context>>3&1;var modifier=visual.Context>>4;
            Check(visual.PlayerIdentity==actor&&visual.EnemyIdentity==2&&visual.Flags==0&&!visual.Air&&visual.Action==action&&rank is 0 or 1,"Historical source body and legal free-Raditz result context");
            var mapping=conversion.RootElement.GetProperty("Contexts").EnumerateArray().Single(r=>r.GetProperty("Actor").GetInt32()==actor&&r.GetProperty("Action").GetInt32()==action&&r.GetProperty("Hits").GetInt32()==hits&&r.GetProperty("Rank").GetInt32()==rank&&r.GetProperty("Modifier").GetInt32()==modifier);
            var sourceHits=mapping.GetProperty("SourceHits")[0].GetInt32();var sourceRow=source.RootElement.GetProperty("Cases").EnumerateArray().Single(r=>r.GetProperty("Actor").GetInt32()==actor&&r.GetProperty("Action").GetInt32()==action&&r.GetProperty("Hits").GetInt32()==sourceHits&&r.GetProperty("Rank").GetInt32()==rank&&r.GetProperty("Modifier").GetInt32()==modifier);var hashes=sourceRow.GetProperty("FrameHashes");
            for(var n=0;battle.EventCursor<index;n++){Check(n<100,"Finite public event drain before normal menu cast");game.AdvanceEvent();}Step(game,g=>g.BeginBattlePresentation());var presentation=battle.Presentation!;
            Check(presentation.SkillClip is not null&&presentation.PlayerIdentity==actor&&presentation.EnemyIdentity==2&&presentation.Frames==hashes.GetArrayLength(),"The actual event acquires its complete finite source owner");
            var e=battle.Events[index];Reject(game,s=>s.Battle!.SkillVisuals![index]=visual with{Context=(visual.Context&15)|(7<<4)});Reject(game,s=>s.Battle!.Events[index]=e with{Actor=1-player});Reject(game,s=>s.Battle!.SkillVisuals![index]=visual with{PlayerIdentity=57});Reject(game,s=>s.Battle!.SkillVisuals![index]=visual with{EnemyIdentity=3});Reject(game,s=>s.Map=1);Reject(game,s=>s.Battle!.RaditzStage=PcRaditzStage.Held);
            var clip=bank.Clips[presentation.SkillClip.Value];var cue=PcBattleAudioPlayback.Key(clip.Motion);var mixer=new PcAudioMixer(audio){Volume=1};var playback=new PcBattleAudioPlayback(audio,mixer);var sample=0;var hud=Json(game.BattleHud);var branchRasters=0;
            for(var frame=0;frame<presentation.Frames;frame++)
            {
                var saved=game.Save();var pixels=PcBattleRenderer.Render(game,includeTerrain:true);Check(Hash(pixels)==hashes[frame].GetString(),$"Actual normal-menu raster differs actor{actor}/action{action}/frame{frame}");rasters++;branchRasters++;
                Check(game.Save()==saved&&Json(game.BattleHud)==hud,"Actual damaged HUD and rendering are read-only");
                playback.Synchronize(game);var end=(frame+1)*PcAudioBank.SampleRate/60;var block=new short[(end-sample)*2];mixer.Mix(block);Check(block.AsSpan().SequenceEqual(audio.Clip(cue).Samples.AsSpan(sample*2,block.Length)),"Exact finite source sound follows the saved normal-menu clock");sample=end;
                if(frame==0||frame==presentation.Frames/2||frame==presentation.Frames-1)
                {
                    var restored=PcSession.Restore(content,saved);Check(restored.Save()==saved&&PcBattleRenderer.Render(restored,includeTerrain:true).SequenceEqual(pixels)&&Json(restored.BattleHud)==hud,"Saved normal-menu picture/HUD restoration");
                    var restoredMixer=new PcAudioMixer(audio){Volume=1};var restoredPlayback=new PcBattleAudioPlayback(audio,restoredMixer);restoredPlayback.Synchronize(restored);var shortBlock=new short[128];restoredMixer.Mix(shortBlock);Check(shortBlock.AsSpan().SequenceEqual(audio.Clip(cue).Samples.AsSpan(frame*PcAudioBank.SampleRate/60*2,shortBlock.Length)),"Saved normal-menu PCM restores its exact offset");pcm++;Step(game,g=>{g.TickMotionAudioRelease();g.TickBattlePresentation();});
                }
                else{game.TickMotionAudioRelease();game.TickBattlePresentation();}
            }
            Check(!game.BattlePresentationActive&&battle.EventCursor==index+1,"Finite source clip releases its actual event once");var hasRelease=PcMotionAudioReleaseData.HasAudibleRelease(clip.Motion);var voices=mixer.EffectVoices;playback.Synchronize(game);
            Check(mixer.EffectVoices==voices&&mixer.EffectPosition(cue)==sample,"Movie-end promotion preserves the live voice without replay or cutting");
            object nextOwner;
            if(hasRelease)
            {
                Check(game.State.MotionAudioRelease is{} release&&release.Clip==presentation.SkillClip&&release.Frame==presentation.Frames&&game.MotionAudioReleasePosition==sample,"The actual source movie promotes its canonical finite sound remainder");actualPromotions++;
                var tail=new short[128];mixer.Mix(tail);Check(tail.AsSpan().SequenceEqual(audio.Clip(cue).Samples.AsSpan(sample*2,tail.Length)),"Actual live promotion preserves the next source PCM samples");
                nextOwner=PcMotionAudioReleaseChecks.NextOwner(game,audio);
            }
            else
            {
                Check(game.State.MotionAudioRelease is null,"Already-settled movie needs no new save owner");var padding=new short[(audio.Clip(cue).Frames-sample)*2];mixer.Mix(padding);Check(padding.All(s=>s==0),"Only genuinely quiet padding follows settled profiles");nextOwner=new{Observed=false,Reason="Already settled source phrase"};
            }
            foreach(var owner in new[]{game,old})for(var n=0;owner.State.Battle is{} b&&b.EventCursor<b.Events.Count;n++){Check(n<100,"Finite post-skill public continuation");owner.AdvanceEvent();}
            Check(Domain(game)==Domain(old),"Complete source animation preserves actual Raditz continuation");
            branches.Add(new{Actor=actor,Action=action,PartyIndex=player,SourceRasters=branchRasters,ActualHits=hits,ActualRank=rank,ActualModifier=modifier,SourceHits=sourceHits,FiniteCue=cue,ActualAudibleReleasePromoted=hasRelease,NextOwner=nextOwner,InputGameplaySha256=inputGameplayHash,InputFightersSha256=fighterHash,InputHandSha256=handHash,InputStorySha256=storyHash,InputContentIdentity=input.GetProperty("ContentIdentity").GetString(),RuntimeContentIdentity=content.Identity,SupportedAliasMigration=content.Identity!=input.GetProperty("ContentIdentity").GetString(),ManualContentRebind=false,OriginalPartyHp=originalHp,AssistedPartyHp=60000,AssistedPartyMaxHp=60000,HpAssistance=true,NonHpFieldsPreserved=true,AssistedCardFace=assistedCard,InitialPublicCardAvailable=!assistedCard,FightersEdited=true,StockEdited=false,StatsEdited=true,NonHpStatsPreserved=true,CountersEdited=false});
        }
        Check(Hash(File.ReadAllBytes(checkpoint))==checkpointHash&&Hash(File.ReadAllBytes(nativeContext))==contextHash,"Exact source fixture and record packet remain read-only");
        return new{Passed=true,Checks=checks,SavedFutures=futures,SourceRasters=rasters,SavedPcmRestores=pcm,WrongOwnerAndAudioRefusals=refusals,Branches=branches,ActualAudibleReleasePromotions=actualPromotions,FiniteReleaseControls=releaseControls,AudioOnlyDomainField="MotionAudioRelease",SourceCases=42,ActualFreeRaditzEncounter=true,DeclaredAssistedNativeContact=true,DeclaredCardFaceAndPartyHpAssistance=true,HpAssistance=true,StatsEdited=true,NonHpStatsPreserved=true,OriginalDamageAndRngOwnersPreserved=true,GroupedCastsQualified=false,Goku57Qualified=false,OriginalCpuExecuted=false,RuntimeRomRequired=false,PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false,EarnedCampaignCheckpoint=false,CampaignComplete=false};
    }
}
