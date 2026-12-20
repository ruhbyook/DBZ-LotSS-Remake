using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeRuntime;

internal static class PcMoonPhysicalChecks
{
    private static string Domain(PcSession game)
    {
        var node=JsonNode.Parse(game.Save())!;node.AsObject().Remove("Content");
        if(node["Battle"]?["SkillVisuals"] is JsonObject visuals)
        {
            foreach(var key in visuals.Where(p=>p.Value?["Scene"]?.GetValue<int>()==16).Select(p=>p.Key).ToArray())visuals.Remove(key);
            if(visuals.Count==0)node["Battle"]!.AsObject().Remove("SkillVisuals");
        }
        return node.ToJsonString();
    }
    // This route is explicitly a retained/assisted component. It does not
    // claim an earned campaign or add Moon stock, flags or a synthetic battle.
    internal static object Run(PcContent content,string sourceProof,string conversionProof,string parentPath,string fieldInput,string audioPath,string report)
    {
        using var parent=new PcContent(parentPath);using var source=JsonDocument.Parse(File.ReadAllText(sourceProof));using var conversion=JsonDocument.Parse(File.ReadAllText(conversionProof));
        var input=File.ReadAllBytes(fieldInput);var digest=Convert.ToHexString(SHA256.HashData(input));var captures=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(report))!,"moon-physical-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(captures);
        var checks=0;var futures=0;var rounds=0;var rasters=0;var pcm=0;var refusals=0;var seen=new HashSet<bool>();
        string Json(object value)=>JsonSerializer.Serialize(value);
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        void Step(PcSession game,Action<PcSession> action)
        {
            var saved=game.Save();var copy=PcSession.Restore(game.Content,saved);Check(copy.Save()==saved,"Canonical postfusion Moon save");action(game);action(copy);
            Check(game.Save()==copy.Save(),"Exact postfusion Moon saved future");_=PcSession.Restore(game.Content,game.Save());futures++;
        }
        void Reject(PcSession game,Action<PcSave> edit)
        {
            var save=JsonSerializer.Deserialize<PcSave>(game.Save())!;edit(save);
            try{_=PcSession.Restore(game.Content,Json(save));}catch(InvalidDataException){refusals++;return;}
            throw new InvalidOperationException("Malformed postfusion Moon physical owner accepted.");
        }
        void Drain(PcSession game){for(var i=0;game.State.Battle is{} battle&&battle.EventCursor<battle.Events.Count;i++){Check(i<100,"Finite public battle event drain");game.AdvanceEvent();}}
        void Story(PcSession game,Func<bool> complete)
        {
            for(var i=0;!complete();i++)
            {
                Check(i<1800,"Actual Piccolo/Nail story continuation is finite");
                if(game.State.Dialogue is not null)Step(game,g=>g.AdvanceDialogue());
                else if(i%53==0)Step(game,g=>g.TickStory());else game.TickStory();
            }
        }
        void Snapshot(PcSession game,string name)
        {
            var player=game.State.Party.FindIndex(p=>p.Curve==1);Check(player>=0&&game.State.Party[player].Id==66&&game.State.Battle is{Encounter:83}&&game.State.Battle.Enemies is[{Id:53}],"Exact native66/53 input to later source5A equality probe");
            var saved=game.Save();var savedPath=Path.Combine(captures,name+".pcsave.json");File.WriteAllText(savedPath,saved);
            File.WriteAllText(Path.Combine(captures,name+".records.json"),Json(new{NativeCheckpoint=savedPath,NativeCheckpointSha256=Convert.ToHexString(SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(saved))),Map=game.State.Map,Flags=game.Data.BattleArtwork!.MapFlags[game.State.Map],Air=game.State.Flying,BackgroundIndex=game.ScriptedBattleBackground,Encounter=game.State.Battle!.Encounter,StoryStage=game.State.Story!.Stage.ToString(),FriezaPhase=game.State.Story.Frieza!.Phase.ToString(),CombatPhase=game.State.Story.Frieza.Combat?.Phase.ToString(),PlayerIndex=player,Player=BattleRecordSnapshot.FromRecord(game.State.Party[player].ToRecord(game.Data)),Enemy=BattleRecordSnapshot.FromRecord(game.State.Battle.Enemies[0].ToRecord(game.Data)),HeldMoonCount=game.State.Inventory.Count(i=>i.Id==20),ExactNativeRecordModel=true,OriginalWramSnapshot=false,DeclaredAssistedBoundary=true}));
        }
        PcSession Joined(PcContent data,bool capture)
        {
            var game=PcSession.Restore(data,System.Text.Encoding.UTF8.GetString(input));game.State.TestAssisted=true;
            Check(game.State.Map==22&&!game.State.Flying&&game.State.Story is null&&game.State.Inventory.Count(i=>i.Id==20)==1,"Actual held reward Moon starts the public route");
            game.State.X=890;game.State.Y=564;game.State.EncounterDelay=59;
            for(var i=0;i<2;i++)Step(game,g=>Check(g.Move(1,0),"Legal east steps clear the northern contact slope"));
            for(var i=0;game.State.Story is null;i++)
            {
                Check(i<20,"Bounded public northern Frieza contact matches the qualified Moon route");
                Step(game,g=>g.Move(0,-1));
            }
            Check(game.State.Story?.Frieza?.Phase==PcFirstFriezaPhase.Battle&&game.State.Battle is{Encounter:83},"Actual NPC contact owns script36/first83");
            foreach(var p in game.State.Party)p.Status=255;game.State.Battle!.Enemies[0].Status=255;
            if(capture)Snapshot(game,"first-contact-pre-moon");
            var hero=game.State.Party.FindIndex(p=>p.Curve==1);Step(game,g=>g.CommitRound([new(hero,0,0,0)]));Drain(game);
            Check(game.State.Story?.Frieza?.Phase==PcFirstFriezaPhase.CaptionFadeOut&&game.State.Inventory.Count(i=>i.Id==20)==1,"Opening round leaves Moon unused and enters actual Piccolo arrival");
            Story(game,()=>game.State.Story is null);Check(game.State.FirstFriezaField is{Arrived:true,Fused:false}&&game.State.Party[0].Curve==2,"Actual caption and arrival restore Piccolo");
            game.State.X=632;game.State.Y=1136;game.State.EncounterDelay=59;Step(game,g=>g.Move(0,-1));Step(game,g=>g.Talk());
            Check(game.State.Story?.Frieza?.Phase==PcFirstFriezaPhase.FusionDialogue,"Actual Nail92 Talk enters fusion254");
            Story(game,()=>game.State.Story?.Frieza?.Phase==PcFirstFriezaPhase.NextBattleRequest);Step(game,g=>g.TickStory());
            Check(PcMoonPhysicalContext.Owner(game.State)&&game.State.FirstFriezaField is{Arrived:true,Fused:true}&&game.ScriptedBattleBackground==4&&(game.State.X,game.State.Y)==(576,648)&&game.State.Inventory.Count(i=>i.Id==20)==1,"Public fusion/rejoin/script3A preserves held Moon and creates actual postfusion83/arena4");
            hero=game.State.Party.FindIndex(p=>p.Curve==1);Check(hero>=0&&game.State.Party.Count>1,"Actual returned waiting roster includes Gohan and a legal swap partner");
            var order=Enumerable.Range(0,game.State.Party.Count).ToArray();(order[hero],order[1])=(order[1],order[hero]);
            Step(game,g=>g.ReorderParty(order));Check(game.State.Party[1].Id==66,"Public postfusion status reorder retains Gohan in slot1");
            foreach(var p in game.State.Party)p.Status=255;game.State.Battle!.Enemies[0].Status=255;
            if(capture)Snapshot(game,"postfusion-pre-moon");
            var slot=game.State.Inventory.FindIndex(i=>i.Id==20);Check(slot>=0&&game.CanUseMoon(slot),"Same actually-held Moon is publicly usable after fusion");Step(game,g=>g.UseBattleItem(slot,-1));Step(game,g=>g.CommitRound([new(1,0,0,0)]));Drain(game);
            Check(PcMoonPhysicalContext.Owner(game.State)&&game.State.Party[1].Id==77&&game.State.Battle is{Round:2}&&game.State.Inventory.All(i=>i.Id!=20),"Postfusion Moon survives its event drain and returns77 to real planning");return game;
        }
        Check(source.RootElement.GetProperty("Passed").GetBoolean()&&source.RootElement.GetProperty("SourceCases").GetInt32()==24&&conversion.RootElement.GetProperty("Passed").GetBoolean()&&conversion.RootElement.GetProperty("SourceComparisons").GetArrayLength()==24,"Independent source-native preflight is mandatory");
        var bank=content.Data.BattleArtwork!.Skills!;Check(bank.Tracks.Count(t=>t.Scene==16)==80&&parent.Data.BattleArtwork!.Skills!.Tracks.All(t=>t.Scene!=16),"Only the scoped new80 selectors are added");
        var audio=new PcAudioBank(audioPath);PcMoonPhysicalAudio.ValidateBank(content.Data,audio);var game=Joined(content,true);var old=Joined(parent,false);Check(Domain(game)==Domain(old),"Public item/fusion route is identical before physical presentation");
        for(var turn=0;turn<8&&seen.Count<2;turn++)
        {
            foreach(var owner in new[]{game,old})
            {
                // Declared assisted contacts isolate both real directions;
                // fighter identity, inventory, story and battle are preserved.
                foreach(var p in owner.State.Party){p.Status=255;p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=1000;}
                var hero=owner.State.Party[1];hero.Status=0;hero.Bp=10000;hero.BattleRage=255;owner.State.Hand[0]=new(1,8,0);owner.State.AttackRandom=(ushort)(0x1234+turn);
                var foe=owner.State.Battle!.Enemies[0];foe.Hp=foe.MaxHp=60000;foe.Ki=0;foe.Bp=10000;foe.Status=0;foe.Attack=1;foe.Defense=8;foe.Style=0;foe.ActionCursor=0;foe.BattleRage=255;
            }
            Step(game,g=>g.CommitRound([new(1,0,0,0)]));old.CommitRound([new(1,0,0,0)]);rounds++;Check(Domain(game)==Domain(old),"New display preserves public physical gameplay, resources and RNG");
            var battle=game.State.Battle!;
            while(battle.EventCursor<battle.Events.Count)
            {
                var index=battle.EventCursor;var e=battle.Events[index];
                if(battle.SkillVisuals?.TryGetValue(index,out var visual)!=true||visual.Scene!=16||!seen.Add(e.EnemyActor)){game.AdvanceEvent();continue;}
                Check((e.EnemyActor?e.Target:e.Actor)==1&&visual.PlayerIdentity==77&&visual.EnemyIdentity==53,"Both directions bind actual Gohan slot1 and actual foe53");
                var row=source.RootElement.GetProperty("Cases").EnumerateArray().Single(r=>r.GetProperty("EnemyAttacks").GetBoolean()==e.EnemyActor&&r.GetProperty("Strong").GetBoolean()==PcMoonPhysicalContext.Strong(visual.Context)&&r.GetProperty("Hits").GetInt32()==(PcMoonPhysicalContext.Hits(visual.Context)==0?0:1)&&r.GetProperty("Rank").GetInt32()==(PcMoonPhysicalContext.Hits(visual.Context)==0?0:PcMoonPhysicalContext.Rank(visual.Context)));
                var hashes=row.GetProperty("FrameHashes");Step(game,g=>g.BeginBattlePresentation());var p=battle.Presentation!;Check(p.SkillClip is not null&&p.PlayerIdentity==77&&p.EnemyIdentity==53&&p.Frames==hashes.GetArrayLength(),"Real postfusion physical has its finite source owner");
                Reject(game,s=>s.Battle!.Events[index]=e.EnemyActor?e with{Target=0}:e with{Actor=0});Reject(game,s=>s.Battle!.SkillVisuals![index]=visual with{PlayerIdentity=66});Reject(game,s=>s.Battle!.SkillVisuals![index]=visual with{EnemyIdentity=17});
                var clip=bank.Clips[p.SkillClip.Value];var cue=PcBattleAudioPlayback.Key(clip.Motion);var mixer=new PcAudioMixer(audio){Volume=1};var playback=new PcBattleAudioPlayback(audio,mixer);var sample=0;var hud=Json(game.BattleHud);var total=p.Frames;
                for(var frame=0;frame<total;frame++)
                {
                    var saved=game.Save();var pixels=PcBattleRenderer.Render(game,includeTerrain:true);Check(Convert.ToHexString(SHA256.HashData(pixels))==hashes[frame].GetString(),$"Actual77/53 source raster differs side{e.EnemyActor}/frame{frame}");rasters++;
                    playback.Synchronize(game);var end=(frame+1)*PcAudioBank.SampleRate/60;var block=new short[(end-sample)*2];mixer.Mix(block);Check(block.AsSpan().SequenceEqual(audio.Clip(cue).Samples.AsSpan(sample*2,block.Length)),"Actual physical follows the exact qualified finite PCM");sample=end;
                    Check(game.Save()==saved&&Json(game.BattleHud)==hud,"Rendering is read-only and preserves the actual damaged HUD");
                    if(frame==0||frame==total/2||frame==total-1)
                    {
                        var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved&&PcBattleRenderer.Render(copy,includeTerrain:true).SequenceEqual(pixels),"Saved actual77/53 owner restores exact raster");
                        var reloadMixer=new PcAudioMixer(audio){Volume=1};var reload=new PcBattleAudioPlayback(audio,reloadMixer);reload.Synchronize(copy);var samples=new short[128];reloadMixer.Mix(samples);Check(samples.AsSpan().SequenceEqual(audio.Clip(cue).Samples.AsSpan(frame*PcAudioBank.SampleRate/60*2,samples.Length)),"Saved actual77/53 owner restores exact PCM position");pcm++;Step(game,g=>g.TickBattlePresentation());
                    }
                    else game.TickBattlePresentation();
                }
                Check(!game.BattlePresentationActive&&battle.EventCursor==index+1,"Physical clip releases its real event once");
                playback.Synchronize(game);var padding=new short[(audio.Clip(cue).Frames-sample)*2];mixer.Mix(padding);Check(padding.All(s=>s==0),"Only qualified silent padding follows the physical owner");
            }
            Drain(old);Check(Domain(game)==Domain(old),"Complete source playback preserves next public planning state");
        }
        Check(seen.SetEquals(new[]{false,true}),"Both ordinary77-to53 and53-to77 physical directions reached actual play");
        Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(fieldInput)))==digest,"Actual held-Moon fixture remains read-only");
        return new{Passed=true,Checks=checks,SavedFutures=futures,PublicPhysicalRounds=rounds,Directions=seen.Count,SourceRasters=rasters,SavedPcmRestores=pcm,WrongOwnerRefusals=refusals,ActualPartyIndex=1,PublicOpeningRound=1,PublicNailFusion=true,HeldMoonConsumed=1,NativeRecordSnapshots=captures,AssistedNearContactAndNailBoundaries=true,AssistedStatusAndPhysicalStats=true,SourceInputSha256=digest,OriginalCpuExecuted=false,RuntimeRomRequired=false,AudioDeviceOpened=false,GameWindowOpened=false,PlayerFilesTouched=false,FullGiantPresentationComplete=false,CampaignComplete=false};
    }
}
