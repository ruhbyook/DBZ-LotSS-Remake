using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

internal static class PcGiantStoryFormsChecks
{
    private static PcFighter Clone(PcFighter fighter)=>JsonSerializer.Deserialize<PcFighter>(JsonSerializer.Serialize(fighter))!;
    private static string Domain(PcSession game)
    {
        var node=JsonNode.Parse(game.Save())!;node.AsObject().Remove("Content");
        if(node["Battle"]?["SkillVisuals"] is JsonObject visuals)
        {
            foreach(var key in visuals.Where(p=>p.Value?["Scene"]?.GetValue<int>()==12).Select(p=>p.Key).ToArray())visuals.Remove(key);
            if(visuals.Count==0)node["Battle"]!.AsObject().Remove("SkillVisuals");
        }
        return node.ToJsonString();
    }
    internal static object Run(PcContent content,string sourceProof,string parentPath,string audioPath)
    {
        using var parent=new PcContent(parentPath);using var source=JsonDocument.Parse(File.ReadAllText(sourceProof));var receipt=source.RootElement;
        var checks=0;var futures=0;var rasters=0;var ticks=0;var pcm=0;var rounds=0;var transformations=0;var kaioken=0;var observed=new HashSet<(int Form,bool Enemy)>();
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        void Step(PcSession game,Action<PcSession> action)
        {
            var saved=game.Save();var restored=PcSession.Restore(game.Content,saved);Check(restored.Save()==saved,"Earned-form story save is canonical");
            action(game);action(restored);Check(game.Save()==restored.Save(),"Earned-form story public saved future matches");futures++;
        }
        void Drain(PcSession game){while(game.State.Battle is{} b&&b.EventCursor<b.Events.Count)game.AdvanceEvent();}
        PcSession Joined(PcContent data)
        {
            // Assisted retained stage10 boundary, without replaying Earth.
            // Public A2/proximity continuation supplies the actual stage11 owner.
            var game=PcSession.New(data,skipOpening:true);game.State.TestAssisted=true;game.State.Map=5;game.State.X=1896;game.State.Y=1866;game.State.WorldPlayerGroup=0;game.State.Facing=1;
            var earned=PcFighter.Create(data.Data,57,0,20);earned.Hp=earned.MaxHp=60000;earned.Ki=earned.MaxKi=500;earned.Bp=100;earned.BattleRage=0;game.State.Party=[earned];
            game.BeginBattle(21);var battle=game.State.Battle!;battle.Round=2;var enemy=battle.Enemies[0];enemy.Hp=enemy.MaxHp=60000;enemy.Bp=100;enemy.Ki=enemy.MaxKi=100;
            var survivor=PcFighter.Create(data.Data,9,1,9);survivor.Hp=survivor.MaxHp=60000;
            game.State.StoredParty=[Clone(earned),Clone(survivor)];
            game.State.Story=new(){Stage=PcStoryStage.SaiyanCampaign,Saiyan=new(){Phase=PcSaiyanPhase.VegetaSoloReturnBoundary,SourceStage=10,OriginalOrder=[0,1],
                Vegeta=new(){OriginX=1312,OriginY=1178,RouteClock=PcVegetaRoute.Frames.Count,Survivors=[survivor],RetainedBattle=battle,EnemyCards=game.State.EnemyCardIdentities.ToArray()}}};
            game.State.Battle=null;game.State.Phase=PcPhase.Field;
            foreach(var flag in new[]{7,8,16,17,18,19,25,26,27,28,30})game.State.StoryFlags.Add($"quest:{flag}");game.State.StoryFlags.Add("goku:earth-arrival");
            Step(game,g=>g.TickStory());for(var i=0;game.State.Dialogue is not null&&i<30;i++)Step(game,g=>g.AdvanceDialogue());
            Check(game.State.SaiyanField?.Phase==PcSaiyanPhase.VegetaRejoinField,"Actual retained duel releases survivor field");
            game.State.X=2176;game.State.Y=1888;Step(game,g=>g.Move(0,0));
            Check(game.State.Story?.Saiyan is{Phase:PcSaiyanPhase.VegetaRejoinedBattle,SourceStage:11}&&game.State.Party[0] is{Id:57,Curve:0}&&game.State.Battle is{Encounter:21},"Public proximity rejoins earned body57 with actual Vegeta owner");
            Check(game.State.Map==5&&!game.State.Flying&&game.Data.BattleArtwork!.MapFlags[5]==0&&game.Data.BattleArtwork.BackgroundIndex(5,game.Data.Map(5).TerrainAt(game.State.X,game.State.Y))==7,"Actual story binds ground map5/flags0 arena7");
            return game;
        }
        Check(receipt.GetProperty("Passed").GetBoolean()&&receipt.GetProperty("Comparisons").GetArrayLength()==24,"Qualified full-raster earned-form aliases");
        var bank=content.Data.BattleArtwork!.Skills!;var prior=parent.Data.BattleArtwork!.Skills!;
        Check(bank.BinaryBank!.Sha256==prior.BinaryBank!.Sha256&&bank.Clips.Length==prior.Clips.Length&&content.Data.Images.Count==parent.Data.Images.Count,"Earned-form aliases reuse every prior native movie/picture payload");
        var giantKeys=bank.Tracks.Where(t=>t.Scene==12).ToHashSet();foreach(var old in prior.Tracks.Where(t=>t.Scene==12))Check(giantKeys.Contains(old),"Prior body0 physical motion keys remain unchanged");
        var additions=bank.Tracks.Where(t=>t.Scene==12&&(t.Enemy?t.Target is 57 or 58:t.Actor is 57 or 58)).ToArray();Check(bank.Tracks.Length==prior.Tracks.Length+160&&additions.Length==160&&additions.All(t=>t.Flags==0&&!t.Air),"Only actual grounded Earth Goku form aliases are added");
        var audio=new PcAudioBank(audioPath);PcGiantPhysicalAudio.ValidateBank(content.Data,audio);
        var packets=receipt.GetProperty("SourcePackets").EnumerateArray().ToArray();
        foreach(var form in new[]{57,58})
        {
            var game=Joined(content);var oldGame=Joined(parent);
            if(form==58)
            {
                foreach(var g in new[]{game,oldGame}){g.State.Hand[0]=new(8,8,5);g.State.Battle!.Enemies[0].Status=255;g.State.Battle.Enemies[0].Style=0;g.State.Battle.Enemies[0].Attack=1;g.State.Battle.Enemies[0].Defense=8;}
                Check(game.AvailableSkills(0,0).Contains(6),"Earned Goku can select public Kaio-Ken");
                Step(game,g=>g.CommitRound([new(0,0,6,0)]));oldGame.CommitRound([new(0,0,6,0)]);
                Check(game.State.Party[0] is{Id:58,Kaioken:{Active:true}}&&game.State.Battle!.Events.Any(e=>!e.EnemyActor&&e.Kind==PcBattleEventKind.PowerBoost&&e.Action==51),"Public Kaio-Ken produces body58 without manual identity replacement");kaioken++;
                Check(Domain(game)==Domain(oldGame),"Public Kaio-Ken gameplay matches parent");Drain(game);Drain(oldGame);
            }
            for(var round=0;round<3&&(!observed.Contains((form,false))||!observed.Contains((form,true)));round++)
            {
                foreach(var g in new[]{game,oldGame})
                {
                    g.State.Hand[0]=new(1,8,0);var foe=g.State.Battle!.Enemies[0];foe.Status=0;foe.Attack=1;foe.Defense=8;foe.BattleRage=255;
                    foe.Style=(byte)(foe.Id==15?5:0);foe.Ki=foe.Id==15?25:0;foe.ActionCursor=0;g.State.AttackRandom=(ushort)(0x1234+round);
                }
                Step(game,g=>g.CommitRound([new(0,0,0,0)]));oldGame.CommitRound([new(0,0,0,0)]);rounds++;
                Check(Domain(game)==Domain(oldGame),"Form presentation preserves actual story battle results/resources/RNG");
                var battle=game.State.Battle!;if(battle.Events.Any(e=>e.EnemyActor&&e.Kind==PcBattleEventKind.Transformation&&e.Action==30))transformations++;
                Check(battle.Enemies[0].Id==17,"Public source enemy action produces Oozaru17");
                while(battle.EventCursor<battle.Events.Count)
                {
                    var index=battle.EventCursor;var e=battle.Events[index];
                    if(battle.SkillVisuals is not{} visuals||!visuals.TryGetValue(index,out var visual)||visual.Scene!=12||visual.PlayerIdentity!=form||!observed.Add((form,e.EnemyActor))){game.AdvanceEvent();continue;}
                    Check(visual.EnemyIdentity==17&&visual.Flags==0&&!visual.Air,"Actual earned-form physical event owns its exact story display key");
                    var sourcePath=packets.Single(p=>p.GetProperty("Player").GetInt32()==form&&p.GetProperty("EnemyAttacks").GetBoolean()==e.EnemyActor).GetProperty("Path").GetString()!;
                    using var sourcePacket=JsonDocument.Parse(File.ReadAllText(sourcePath));var hits=PcGiantPhysicalContext.Hits(visual.Context);var rank=PcGiantPhysicalContext.Rank(visual.Context);
                    var sourceRow=sourcePacket.RootElement.GetProperty("Cases").EnumerateArray().First(r=>r.GetProperty("Hits").GetInt32()==(hits==0?0:1)&&r.GetProperty("Rank").GetInt32()==(hits==0?0:rank));
                    var hashes=sourceRow.GetProperty("FrameHashes");Step(game,g=>g.BeginBattlePresentation());var clock=battle.Presentation!;
                    Check(clock.Frames==hashes.GetArrayLength()&&clock.PlayerIdentity==form,"Actual story form selects its exact qualified movie");
                    var clip=bank.Clips[clock.SkillClip!.Value];var cue=PcBattleAudioPlayback.Key(clip.Motion);var mixer=new PcAudioMixer(audio){Volume=1};var playback=new PcBattleAudioPlayback(audio,mixer);var samples=0;var total=clock.Frames;
                    for(var frame=0;frame<total;frame++)
                    {
                        var pixels=PcBattleRenderer.Render(game,includeTerrain:true);Check(Convert.ToHexString(SHA256.HashData(pixels))==hashes[frame].GetString(),$"Earned story raster differs: form{form}/side{e.EnemyActor}/frame{frame}");rasters++;
                        playback.Synchronize(game);var end=(frame+1)*PcAudioBank.SampleRate/60;var sound=new short[(end-samples)*2];mixer.Mix(sound);
                        Check(sound.AsSpan().SequenceEqual(audio.Clip(cue).Samples.AsSpan(samples*2,sound.Length)),"Earned form reuses exact finite physical PCM");samples=end;
                        if(frame==0||frame==total/2||frame==total-1)
                        {
                            var saved=game.Save();var copy=PcSession.Restore(content,saved);Check(PcBattleRenderer.Render(copy,includeTerrain:true).SequenceEqual(pixels),"Saved earned story form restores exact opaque pixels");
                            var reloadMixer=new PcAudioMixer(audio){Volume=1};var reload=new PcBattleAudioPlayback(audio,reloadMixer);reload.Synchronize(copy);var output=new short[128];reloadMixer.Mix(output);var offset=frame*PcAudioBank.SampleRate/60*2;
                            Check(output.AsSpan().SequenceEqual(audio.Clip(cue).Samples.AsSpan(offset,output.Length)),"Saved earned story form restores finite PCM cursor");pcm++;
                            Step(game,g=>g.TickBattlePresentation());
                        }
                        else game.TickBattlePresentation();ticks++;
                    }
                    Check(battle.Presentation is null&&battle.EventCursor==index+1,"Earned physical movie releases its actual event once");
                }
                Drain(oldGame);Check(Domain(game)==Domain(oldGame),"Earned source movies preserve public round continuation");
            }
            Check(observed.Contains((form,false))&&observed.Contains((form,true)),"Both actual public earned-form attack directions reached scene12");
        }
        Check(transformations>=2&&kaioken==1,"Public Vegeta transformation and public Kaio-Ken are covered");
        return new{Passed=true,Checks=checks,CanonicalFutures=futures,ActualStoryForms=new[]{57,58},ActualStoryPhase="VegetaRejoinedBattle",StoryMap=5,Flags=0,Arena=7,PublicRounds=rounds,PublicVegetaTransformations=transformations,PublicKaiokenActivations=kaioken,Directions=observed.Count,RasterSamples=rasters,PresentationTicks=ticks,SavedPcmRestores=pcm,NewPictures=0,NewFiniteCues=0,AssistedRetainedBoundary=true,OriginalCpuExecuted=false,FullEarthPartyPresentationComplete=false,CampaignComplete=false};
    }
}
