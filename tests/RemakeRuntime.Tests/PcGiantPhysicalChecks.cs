using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

internal static class PcGiantPhysicalChecks
{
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
    private static PcSession Fixture(PcContent content,bool strong,bool air,int seed)
    {
        var game=PcSession.New(content,skipOpening:true);game.State.TestAssisted=true;
        game.State.Map=5;game.State.X=game.State.Y=128;game.State.Flying=air;
        game.State.Party=[PcFighter.Create(content.Data,0,0,20)];
        var player=game.State.Party[0];player.Hp=player.MaxHp=60000;player.Ki=player.MaxKi=250;
        player.Bp=strong?12000:9000;player.BattleRage=0;game.State.Hand[0]=new(1,8,0);
        game.BeginBattle(21);var enemy=game.State.Battle!.Enemies[0];enemy.Id=17;
        enemy.Hp=enemy.MaxHp=60000;enemy.Ki=0;enemy.Bp=15000;enemy.BattleRage=255;
        enemy.Attack=1;enemy.Defense=8;enemy.Style=0;game.State.AttackRandom=(ushort)seed;
        return game;
    }
    internal static object Run(PcContent content,string proofPath,string parentPath,string audioPath,string? backdropPath=null)
    {
        using var proof=JsonDocument.Parse(File.ReadAllText(proofPath));var evidence=proof.RootElement;
        if(!evidence.GetProperty("Passed").GetBoolean())throw new InvalidDataException("Expected successful strict giant conversion.");
        using var parent=new PcContent(parentPath);var bank=content.Data.BattleArtwork!.Skills!;
        var audio=new PcAudioBank(audioPath);PcGiantPhysicalAudio.ValidateBank(content.Data,audio);
        var rows=evidence.GetProperty("Contexts").EnumerateArray().ToArray();
        var testedSides=rows.Select(r=>r.GetProperty("Enemy").GetBoolean()).ToHashSet();
        var directions=string.Join("/",testedSides.Order().Select(enemy=>enemy?"17->0":"0->17"));
        var checks=0;var rasters=0;var ticks=0;var futures=0;var rounds=0;var pcm=0;var tails=0;var refusals=0;var audibleReleases=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        string Hash(byte[] bytes)=>Convert.ToHexString(SHA256.HashData(bytes));
        using var backdropProof=backdropPath is null?null:JsonDocument.Parse(File.ReadAllText(backdropPath));
        if(backdropProof is not null)
        {
            var repair=backdropProof.RootElement;
            Check(repair.GetProperty("Passed").GetBoolean()&&repair.GetProperty("MetadataOnly").GetBoolean()&&repair.GetProperty("PriorPicturePayloadsPreserved").GetBoolean()&&repair.GetProperty("PriorMotionCuesAndEffectsPreserved").GetBoolean()&&repair.GetProperty("TracksUnchanged").GetBoolean()&&!repair.GetProperty("OriginalCpuExecuted").GetBoolean(),"Source-qualified metadata-only backdrop repair required");
            foreach(var index in rows.Select(row=>row.GetProperty("Clip").GetInt32()).Distinct())
            {
                var key=index.ToString();var legacy=evidence.GetProperty("SourceFrameHashes").GetProperty(key);
                var repeated=repair.GetProperty("SourceFrameHashes").GetProperty(key);
                Check(legacy.GetArrayLength()==repeated.GetArrayLength()&&legacy.EnumerateArray().Select(h=>h.GetString()).SequenceEqual(repeated.EnumerateArray().Select(h=>h.GetString())),"New source sampling exactly preserves every earlier transparent-reference hash");
            }
        }
        JsonElement RasterHashes(int index)
        {
            var key=index.ToString();
            if(backdropProof is not null)return backdropProof.RootElement.GetProperty("NativeFrameHashes").GetProperty(key);
            return (evidence.TryGetProperty("NativeFrameHashes",out var native)?native:evidence.GetProperty("SourceFrameHashes")).GetProperty(key);
        }

        void Step(PcSession game,Action<PcSession> action)
        {
            var saved=game.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Canonical native giant save");
            action(game);action(copy);Check(game.Save()==copy.Save(),"Exact saved giant public future");futures++;
        }
        void Reject(PcSession game,Action<PcSave> edit)
        {
            var state=JsonSerializer.Deserialize<PcSave>(game.Save())!;edit(state);
            try{_=PcSession.Restore(content,JsonSerializer.Serialize(state));}catch(InvalidDataException){refusals++;return;}
            throw new InvalidOperationException("Malformed giant scene owner accepted.");
        }
        foreach(var row in rows)
        {
            var selected=bank.Find(row.GetProperty("Actor").GetInt32(),0,row.GetProperty("Enemy").GetBoolean(),row.GetProperty("Air").GetBoolean(),row.GetProperty("Flags").GetInt32(),row.GetProperty("Result").GetInt32(),row.GetProperty("Context").GetInt32(),12,row.GetProperty("Target").GetInt32());
            Check(selected==row.GetProperty("Clip").GetInt32(),"Every converted giant context selects its native clip");
        }
        // Presentation fixtures exercise every distinct output clip without
        // pretending that their injected events were earned battle outcomes.
        foreach(var row in rows.GroupBy(r=>r.GetProperty("Clip").GetInt32()).Select(g=>g.First()))
        {
            var game=Fixture(content,row.GetProperty("Strong").GetBoolean(),row.GetProperty("Air").GetBoolean(),0);var battle=game.State.Battle!;
            var result=row.GetProperty("Result").GetInt32();var clip=row.GetProperty("Clip").GetInt32();
            battle.Events=[new(0,row.GetProperty("Enemy").GetBoolean(),0,0,result==0?0:100,result==0,false,PcBattleEventKind.Damage)];
            battle.SkillVisuals=new(){{0,new(0,result,row.GetProperty("Flags").GetInt32(),row.GetProperty("Air").GetBoolean(),0,17){Scene=12,Context=row.GetProperty("Context").GetInt32()}}};
            game.BeginBattlePresentation();var clock=battle.Presentation!;
            var hashes=RasterHashes(clip);
            Check(clock.SkillClip==clip&&clock.Frames==hashes.GetArrayLength(),"Native giant movie uses the qualified finite interval");
            foreach(var frame in new[]{0,Math.Min(10,clock.Frames-1),clock.Frames/2,clock.Frames-1}.Distinct())
            {
                clock.Frame=frame;Check(Hash(PcBattleRenderer.Render(game,includeTerrain:false))==hashes[frame].GetString(),"Native complete-OAM giant raster matches source-qualified producer");rasters++;
            }
        }
        foreach(var strong in new[]{false,true})foreach(var air in new[]{false,true})
        {
            PcSession? game=null;var usedSeed=-1;
            for(var seed=0;seed<32;seed++)
            {
                var candidate=Fixture(content,strong,air,seed);candidate.CommitRound([new(0,0,0,0)]);
                if(candidate.State.Battle!.SkillVisuals?.Any(p=>p.Value.Scene==12&&testedSides.Contains(candidate.State.Battle.Events[p.Key].EnemyActor))!=true)continue;
                game=candidate;usedSeed=seed;break;
            }
            Check(game is not null,"Actual public giant physical round supplies scene12");
            var original=Fixture(parent,strong,air,usedSeed);original.CommitRound([new(0,0,0,0)]);
            Check(Domain(game!)==Domain(original),"Giant presentation leaves actual battle results/resources/RNG unchanged from parent content");rounds++;
            var battle=game!.State.Battle!;var indices=battle.SkillVisuals!.Where(p=>p.Value.Scene==12&&testedSides.Contains(battle.Events[p.Key].EnemyActor)).Select(p=>p.Key).ToArray();
            foreach(var index in indices)
            {
                while(battle.EventCursor<index)Step(game,g=>g.AdvanceEvent());
                Step(game,g=>g.BeginBattlePresentation());var clock=battle.Presentation!;var visual=battle.SkillVisuals[index];
                var clip=bank.Clips[clock.SkillClip!.Value];var cue=PcBattleAudioPlayback.Key(clip.Motion);
                Check(audio.Contains(cue)&&clip.Motion.Cues.Length>0,"Actual giant event owns its finite sound timeline");
                Reject(game,s=>s.Battle!.SkillVisuals![index]=visual with{Context=7});
                Reject(game,s=>s.Battle!.SkillVisuals![index]=visual with{PlayerIdentity=1});
                Reject(game,s=>s.Battle!.Presentation!.Frames++);
                var hashes=RasterHashes(clock.SkillClip.Value);
                var hud=JsonSerializer.Serialize(game.BattleHud);var mixer=new PcAudioMixer(audio){Volume=1};var playback=new PcBattleAudioPlayback(audio,mixer);
                var audioCursor=0;var total=clock.Frames;
                if(Array.FindLastIndex(audio.Clip(cue).Samples,s=>s!=0)/2>=(long)total*PcAudioBank.SampleRate/60)audibleReleases++;
                for(var frame=0;frame<total;frame++)
                {
                    Check(Hash(PcBattleRenderer.Render(game,includeTerrain:false))==hashes[frame].GetString(),"Actual public giant presentation matches each qualified source frame");rasters++;
                    Check(JsonSerializer.Serialize(game.BattleHud)==hud,"Actual giant presentation holds its event HUD");
                    playback.Synchronize(game);var end=(frame+1)*PcAudioBank.SampleRate/60;var samples=new short[(end-audioCursor)*2];mixer.Mix(samples);
                    Check(samples.AsSpan().SequenceEqual(audio.Clip(cue).Samples.AsSpan(audioCursor*2,samples.Length)),"Continuous giant PCM follows the exact finite cue clock");audioCursor=end;
                    if(frame==0||frame==total/2||frame==total-1)
                    {
                        var saved=game.Save();var loaded=PcSession.Restore(content,saved);Check(PcBattleRenderer.Render(loaded).SequenceEqual(PcBattleRenderer.Render(game)),"Saved giant pixels resume exactly");
                        var reloadMixer=new PcAudioMixer(audio){Volume=1};var reloadPlayback=new PcBattleAudioPlayback(audio,reloadMixer);reloadPlayback.Synchronize(loaded);
                        var sound=new short[128];reloadMixer.Mix(sound);var start=frame*PcAudioBank.SampleRate/60*2;
                        Check(reloadPlayback.ActiveCue==cue&&sound.AsSpan().SequenceEqual(audio.Clip(cue).Samples.AsSpan(start,sound.Length)),"Saved giant sound resumes at its native frame");pcm++;
                        Step(game,g=>g.TickBattlePresentation());
                    }
                    else game.TickBattlePresentation();ticks++;
                }
                Check(battle.EventCursor==index+1&&battle.Presentation is null,"Giant movie advances its event exactly once");
                Check(mixer.EffectPosition(cue)==audioCursor,"Finite source voice retains its exact clock through the quiet release");
                playback.Synchronize(game);Check(mixer.EffectPosition(cue)==audioCursor,"Retiring the display owner does not terminate the finite source voice");
                var tail=new short[256];mixer.Mix(tail);Check(mixer.EffectPosition(cue)==audioCursor+tail.Length/2,"Quiet finite release keeps advancing after display retirement");var source=audio.Clip(cue).Samples;
                var expected=source.Skip(audioCursor*2).Take(tail.Length).Concat(Enumerable.Repeat((short)0,Math.Max(0,tail.Length-(source.Length-audioCursor*2)))).ToArray();
                Check(tail.SequenceEqual(expected),"Owner retirement preserves the finite source sound release without an invented stop");tails++;
            }
        }
        return new{Passed=true,Checks=checks,SourceContexts=rows.Length,DistinctClips=rows.Select(r=>r.GetProperty("Clip").GetInt32()).Distinct().Count(),NativeRasterSamples=rasters,ActualPublicRounds=rounds,PresentationTicks=ticks,SavedFutures=futures,SavedPcm=pcm,NaturalReleaseChecks=tails,AudibleReleaseAcrossOwnerClaim=audibleReleases!=0,ActualAudibleOwnerReleases=audibleReleases,Directions=directions,MalformedRefusals=refusals,
            BackdropMetadataProof=backdropPath,LegacySourceFramesPreserved=backdropProof is not null,OriginalCpuExecuted=false,GameWindowOpened=false,AudioDeviceOpened=false,PlayerFilesTouched=false,CampaignComplete=false,
            Scope="Source-qualified ordinary selected giant physical "+directions+"; all converted keys/distinct clips, actual public rounds with parent gameplay equivalence, complete native event rasters, saved clocks/PCM and natural release. Assisted component fixtures; other giant pairs/layouts and earned campaign remain open."};
    }
}
