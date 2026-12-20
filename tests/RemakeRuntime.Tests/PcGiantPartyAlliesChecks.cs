using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

internal static class PcGiantPartyAlliesChecks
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
    internal static object Run(PcContent content,string sourceProof,string conversionProof,string parentPath,string audioPath)
    {
        using var parent=new PcContent(parentPath);using var source=JsonDocument.Parse(File.ReadAllText(sourceProof));using var conversion=JsonDocument.Parse(File.ReadAllText(conversionProof));
        var checks=0;var futures=0;var rasters=0;var ticks=0;var pcm=0;var rounds=0;var transformations=0;var refusals=0;var mixed=0;int[] allies=[1,9,10,11,12,13];var observed=new HashSet<(int Ally,bool Enemy)>();var slots=new HashSet<int>();
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        void Step(PcSession game,Action<PcSession> action)
        {
            var saved=game.Save();var copy=PcSession.Restore(game.Content,saved);Check(copy.Save()==saved,"Survivor story save is canonical");action(game);action(copy);Check(game.Save()==copy.Save(),"Survivor public saved future matches");futures++;
        }
        void Drain(PcSession game){while(game.State.Battle is{} b&&b.EventCursor<b.Events.Count)game.AdvanceEvent();}
        void Reject(PcSession game,Action<PcSave> change)
        {
            var save=JsonSerializer.Deserialize<PcSave>(game.Save())!;change(save);
            try{_=PcSession.Restore(content,JsonSerializer.Serialize(save));}catch(InvalidDataException){refusals++;return;}
            throw new InvalidOperationException("Corrupt survivor display owner accepted.");
        }
        PcSession Joined(PcContent data)
        {
            var game=PcSession.New(data,skipOpening:true);game.State.TestAssisted=true;game.State.Map=5;game.State.X=1896;game.State.Y=1866;game.State.WorldPlayerGroup=0;game.State.Facing=1;
            var goku=PcFighter.Create(data.Data,57,0,20);goku.Hp=goku.MaxHp=60000;goku.Ki=goku.MaxKi=500;goku.Bp=200;goku.BattleRage=0;game.State.Party=[goku];
            game.BeginBattle(21);var battle=game.State.Battle!;battle.Round=2;var foe=battle.Enemies[0];foe.Hp=foe.MaxHp=60000;foe.Bp=100;foe.Ki=foe.MaxKi=100;
            var waiting=new List<PcFighter>();foreach(var row in new[]{(Id:9,Curve:1),(1,2),(10,3),(12,5),(11,4),(13,6)})
            {var fighter=PcFighter.Create(data.Data,row.Item1,row.Item2,9);fighter.Hp=fighter.MaxHp=60000;fighter.Ki=fighter.MaxKi=200;fighter.Bp=200;fighter.BattleRage=0;waiting.Add(fighter);}
            game.State.StoredParty=new[]{goku}.Concat(waiting).Select(Clone).ToList();
            game.State.Story=new(){Stage=PcStoryStage.SaiyanCampaign,Saiyan=new(){Phase=PcSaiyanPhase.VegetaSoloReturnBoundary,SourceStage=10,OriginalOrder=[0,1,2,3,5,4,6],
                Vegeta=new(){OriginX=1312,OriginY=1178,RouteClock=PcVegetaRoute.Frames.Count,Survivors=waiting,RetainedBattle=battle,EnemyCards=game.State.EnemyCardIdentities.ToArray()}}};
            game.State.Battle=null;game.State.Phase=PcPhase.Field;foreach(var flag in new[]{7,8,16,17,18,19,25,26,27,28,30})game.State.StoryFlags.Add($"quest:{flag}");game.State.StoryFlags.Add("goku:earth-arrival");
            Step(game,g=>g.TickStory());for(var i=0;game.State.Dialogue is not null&&i<30;i++)Step(game,g=>g.AdvanceDialogue());
            Check(game.State.SaiyanField?.Phase==PcSaiyanPhase.VegetaRejoinField,"Retained duel releases actual six-survivor field");game.State.X=2176;game.State.Y=1888;Step(game,g=>g.Move(0,0));
            Check(game.State.Story?.Saiyan is{Phase:PcSaiyanPhase.VegetaRejoinedBattle,SourceStage:11}&&game.State.Party.Select(p=>p.Id).SequenceEqual(new[]{57,9,1,10,12,11,13}),"Public proximity restores actual survivor order behind Goku");
            Check(game.State.Map==5&&!game.State.Flying&&game.Data.BattleArtwork!.MapFlags[5]==0&&game.Data.BattleArtwork.BackgroundIndex(5,game.Data.Map(5).TerrainAt(game.State.X,game.State.Y))==7,"Actual survivor owner uses grounded Earth arena7");return game;
        }
        Check(source.RootElement.GetProperty("Passed").GetBoolean()&&source.RootElement.GetProperty("SourceCases").GetInt32()==72&&conversion.RootElement.GetProperty("Passed").GetBoolean()&&conversion.RootElement.GetProperty("SourceComparisons").GetArrayLength()==72&&conversion.RootElement.GetProperty("OldAnimationPayloadPreserved").GetBoolean(),"Complete independent body/raster preflight required");
        var bank=content.Data.BattleArtwork!.Skills!;var prior=parent.Data.BattleArtwork!.Skills!;var giantKeys=bank.Tracks.Where(t=>t.Scene==12).ToHashSet();
        foreach(var old in prior.Tracks.Where(t=>t.Scene==12))Check(giantKeys.Contains(old),"Existing0/57/58 display selectors remain intact");
        var additions=bank.Tracks.Where(t=>t.Scene==12&&allies.Contains(t.Enemy?t.Target??-1:t.Actor)).ToArray();
        Check(additions.Length==480&&bank.Tracks.Length==prior.Tracks.Length+480&&additions.All(t=>t.Flags==0&&!t.Air),"Only480 actual grounded survivor display selectors added");
        foreach(var row in conversion.RootElement.GetProperty("Contexts").EnumerateArray())
            Check(bank.Find(row.GetProperty("Actor").GetInt32(),0,row.GetProperty("Enemy").GetBoolean(),false,0,row.GetProperty("Result").GetInt32(),row.GetProperty("Context").GetInt32(),12,row.GetProperty("Target").GetInt32())==row.GetProperty("Clip").GetInt32(),"Every scoped survivor selector chooses its source-qualified movie");
        var packets=source.RootElement.GetProperty("SourcePackets").EnumerateArray().ToArray();var audio=new PcAudioBank(audioPath);PcGiantPhysicalAudio.ValidateBank(content.Data,audio);PcSession? mixedBase=null;
        foreach(var ally in allies)
        {
            var game=Joined(content);var oldGame=Joined(parent);var partyIndex=game.State.Party.FindIndex(p=>p.Id==ally);Check(partyIndex>0,"Actual ally occupies a nonzero party index");slots.Add(partyIndex);
            for(var round=0;round<3&&(!observed.Contains((ally,false))||!observed.Contains((ally,true)));round++)
            {
                foreach(var g in new[]{game,oldGame}){g.State.Hand[0]=new(1,8,0);g.State.AttackRandom=(ushort)(0x1234+round);var foe=g.State.Battle!.Enemies[0];foe.Status=0;foe.Attack=1;foe.Defense=8;foe.BattleRage=255;foe.Style=(byte)(foe.Id==15?5:0);foe.Ki=foe.Id==15?25:0;foe.ActionCursor=0;}
                Check(game.AvailableSkills(partyIndex,0).Contains(0),"Actual survivor has ordinary physical order");Step(game,g=>g.CommitRound([new(partyIndex,0,0,0)]));oldGame.CommitRound([new(partyIndex,0,0,0)]);rounds++;
                Check(Domain(game)==Domain(oldGame),"Survivor presentation preserves public gameplay/resources/RNG");var battle=game.State.Battle!;
                if(battle.Events.Any(e=>e.EnemyActor&&e.Kind==PcBattleEventKind.Transformation&&e.Action==30))transformations++;
                Check(battle.Enemies[0].Id==17,"Public Vegeta action produces Oozaru17");
                while(battle.EventCursor<battle.Events.Count)
                {
                    var eventIndex=battle.EventCursor;var e=battle.Events[eventIndex];
                    if(battle.SkillVisuals is not{} visuals||!visuals.TryGetValue(eventIndex,out var visual)||visual.Scene!=12||visual.PlayerIdentity!=ally||!observed.Add((ally,e.EnemyActor))){game.AdvanceEvent();continue;}
                    Check((e.EnemyActor?e.Target:e.Actor)==partyIndex&&visual.EnemyIdentity==17,"Public source event records the actual nonzero ally index/body");
                    var sourcePath=packets.Single(p=>p.GetProperty("Ally").GetInt32()==ally&&p.GetProperty("EnemyAttacks").GetBoolean()==e.EnemyActor).GetProperty("Path").GetString()!;
                    using var child=JsonDocument.Parse(File.ReadAllText(sourcePath));var hits=PcGiantPhysicalContext.Hits(visual.Context);var rank=PcGiantPhysicalContext.Rank(visual.Context);
                    var row=child.RootElement.GetProperty("Cases").EnumerateArray().First(r=>r.GetProperty("Hits").GetInt32()==(hits==0?0:1)&&r.GetProperty("Rank").GetInt32()==(hits==0?0:rank));var hashes=row.GetProperty("FrameHashes");
                    Step(game,g=>g.BeginBattlePresentation());var clock=battle.Presentation!;Check(clock.PlayerIdentity==ally&&clock.Frames==hashes.GetArrayLength(),"Nonzero survivor owns its correct finite source movie");
                    Reject(game,s=>s.Battle!.SkillVisuals![eventIndex]=visual with{PlayerIdentity=57});
                    Reject(game,s=>s.Battle!.Events[eventIndex]=e.EnemyActor?e with{Target=0}:e with{Actor=0});
                    var clip=bank.Clips[clock.SkillClip!.Value];var cue=PcBattleAudioPlayback.Key(clip.Motion);var mixer=new PcAudioMixer(audio){Volume=1};var playback=new PcBattleAudioPlayback(audio,mixer);var sample=0;var total=clock.Frames;var hud=JsonSerializer.Serialize(game.BattleHud);
                    for(var frame=0;frame<total;frame++)
                    {
                        var pixels=PcBattleRenderer.Render(game,includeTerrain:true);Check(Convert.ToHexString(SHA256.HashData(pixels))==hashes[frame].GetString(),$"Survivor source raster differs ally{ally}/party{partyIndex}/enemy{e.EnemyActor}/frame{frame}");rasters++;
                        playback.Synchronize(game);var end=(frame+1)*PcAudioBank.SampleRate/60;var sound=new short[(end-sample)*2];mixer.Mix(sound);Check(sound.AsSpan().SequenceEqual(audio.Clip(cue).Samples.AsSpan(sample*2,sound.Length)),"Actual survivor event uses exact finite PCM");sample=end;
                        if(frame==0||frame==total/2||frame==total-1)
                        {
                            var saved=game.Save();var copy=PcSession.Restore(content,saved);Check(game.Save()==saved&&PcBattleRenderer.Render(copy,includeTerrain:true).SequenceEqual(pixels)&&JsonSerializer.Serialize(game.BattleHud)==hud,"Saved nonzero survivor restores exact pixels/HUD without mutation");
                            var reloadMixer=new PcAudioMixer(audio){Volume=1};var reload=new PcBattleAudioPlayback(audio,reloadMixer);reload.Synchronize(copy);var soundCopy=new short[128];reloadMixer.Mix(soundCopy);var offset=frame*PcAudioBank.SampleRate/60*2;
                            Check(soundCopy.AsSpan().SequenceEqual(audio.Clip(cue).Samples.AsSpan(offset,soundCopy.Length)),"Saved nonzero survivor restores exact finite PCM cursor");pcm++;Step(game,g=>g.TickBattlePresentation());
                        }
                        else game.TickBattlePresentation();ticks++;
                    }
                    Check(battle.Presentation is null&&battle.EventCursor==eventIndex+1,"Survivor source movie releases its own event exactly once");
                }
                Drain(oldGame);Check(Domain(game)==Domain(oldGame),"Full survivor movie preserves public round continuation");
            }
            Check(observed.Contains((ally,false))&&observed.Contains((ally,true)),"Both public source directions reached the correct nonzero survivor");mixedBase??=game;
        }
        // The HUD is retired after all messages. Earlier57 contacts must remain
        // valid when a later public Kaio-Ken event has changed that same body58.
        var historical=PcSession.Restore(content,mixedBase!.Save());historical.State.Hand[0]=new(1,8,5);historical.State.Party[0].BattleRage=0;var giant=historical.State.Battle!.Enemies[0];giant.Style=0;giant.Ki=0;giant.BattleRage=255;giant.Status=0;
        Step(historical,g=>g.CommitRound([new(0,0,6,0)]));var history=historical.State.Battle!;var boost=history.Events.FindIndex(e=>!e.EnemyActor&&e.Actor==0&&e.Kind==PcBattleEventKind.PowerBoost&&e.Action==51);
        Check(historical.State.Party[0].Id==58&&boost>=0&&history.SkillVisuals!.Any(p=>p.Key<boost&&p.Value.Scene==12&&p.Value.PlayerIdentity==57),"Public round records prior57 contact before later Kaio-Ken58");
        Drain(historical);Check(history.Hud is null&&PcSession.Restore(content,historical.Save()).Save()==historical.Save(),"Retired HUD preserves source-proven same-slot historical forms");mixed++;
        Check(observed.Count==12&&slots.SetEquals(new[]{1,2,3,4,5,6})&&transformations>=6,"All six legal nonzero survivor slots and both source directions covered");
        return new{Passed=true,Checks=checks,SourceCases=72,ActualAllies=allies,ActualPartyIndices=slots.Order().ToArray(),PublicRounds=rounds,PublicVegetaTransformations=transformations,Directions=observed.Count,RasterSamples=rasters,PresentationTicks=ticks,CanonicalFutures=futures,SavedPcmRestores=pcm,WrongOwnerRefusals=refusals,HistoricalKaiokenCases=mixed,StoryMap=5,Flags=0,Arena=7,AssistedRetainedBoundary=true,OriginalCpuExecuted=false,FullEarthPartyPresentationComplete=false,CampaignComplete=false};
    }
}
