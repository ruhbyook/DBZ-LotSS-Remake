using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
internal static class PcGiantDiscChecks
{
    private static (PcSession Game,PcOrder[] Orders) Fixture(PcContent c,JsonElement input,int seed,bool missed)
    {
        var(g,orders)=PcProjectileChecks.TailFixture(c,input,seed);
        if(missed){g.State.Party[0].Bp=5000;var e=g.State.Battle!.Enemies[0];e.Bp=100;e.Attack=0;e.BattleRage=255;}
        return(g,orders);
    }
    private static string Domain(PcSession g)
    {
        var n=JsonNode.Parse(g.Save())!;n.AsObject().Remove("Content");
        if(n["Battle"]?["SkillVisuals"] is JsonObject records)
        {foreach(var key in records.Where(p=>p.Value?["Scene"]?.GetValue<int>() is >=8 and <=11).Select(p=>p.Key).ToArray())records.Remove(key);if(records.Count==0)n["Battle"]!.AsObject().Remove("SkillVisuals");}
        return n.ToJsonString();
    }
    internal static void Baseline(PcContent c,string inputPath,string oldTail,string output)
    {
        if(File.Exists(output)||typeof(PcSession).GetMethod("RecordGiantDiscEntry",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance) is not null)
            throw new Exception("Use the preserved pre-giant runtime and a fresh baseline.");
        var input=JsonDocument.Parse(File.ReadAllText(inputPath)).RootElement;var first=JsonDocument.Parse(File.ReadAllText(oldTail)).RootElement;var cases=new List<object>
        {new{Kind=0,Seed=first.GetProperty("Seed").GetInt32(),Index=first.GetProperty("Index").GetInt32(),After=first.GetProperty("After").GetString(),Saved=first.GetProperty("Saved").GetString()}};
        var found=false;
        for(var seed=0;seed<256&&!found;seed++)
        {
            var(g,orders)=Fixture(c,input,seed,true);g.CommitRound(orders);var b=g.State.Battle!;
            var at=b.Events.FindIndex(e=>e.Kind==PcBattleEventKind.Damage&&e.EnemyActor&&e.Action==50&&e.Missed);
            if(at<0||at+1>=b.Events.Count||b.Events[at+1].Kind!=PcBattleEventKind.FollowUp||b.Events[at+1].Action!=50||g.State.Party[0].Id!=77)continue;
            cases.Add(new{Kind=1,Seed=seed,Index=at+1,After=Domain(g),Saved=g.Save()});found=true;
        }
        if(!found)throw new Exception("Missing old native missed-first giant disc round.");
        File.WriteAllText(output,JsonSerializer.Serialize(new{Passed=true,PreChangeRuntime=true,Cases=cases,PlayerFilesTouched=false}));
        Console.WriteLine("Retained old first-hit result and froze actual missed-first giant control; no player files.");
    }
    private static PcSession Display(PcContent c,JsonElement row)
    {
        var g=PcSession.New(c,skipOpening:true);g.State.TestAssisted=true;g.BeginBattle(74);var b=g.State.Battle!;
        var giant=row.GetProperty("Giant").GetInt32();var side=row.GetProperty("Enemy").GetBoolean();var scene=row.GetProperty("Scene").GetInt32();var hits=row.GetProperty("OriginHits").GetInt32();
        var result=row.GetProperty("Result").GetInt32();var context=row.GetProperty("Context").GetInt32();var flags=row.GetProperty("Flags").GetInt32();var air=row.GetProperty("Air").GetBoolean();var player=side?giant:56;var enemy=side?56:giant;
        g.State.Party=[PcFighter.Create(c.Data,player,0,20)];b.Enemies=[PcFighter.Create(c.Data,enemy,0,20)];b.Enemies[0].FormationSlot=0;g.State.EnemyCardIdentities[0]=enemy;
        var first=new PcBattleEvent(0,side,0,50,0,hits==0,false,hits==0?PcBattleEventKind.Damage:PcBattleEventKind.TailCut);
        b.Events=scene==10?[first]:[first,new(0,side,0,50,hits==0?0:100,false,false,hits==0?PcBattleEventKind.TailCut:PcBattleEventKind.FollowUp)];b.EventCursor=scene==10?0:1;
        b.SkillVisuals=new(){{0,new(50,hits==0?0:1+row.GetProperty("OriginRank").GetInt32(),flags,air,player,enemy){Scene=10,Context=context}}};
        if(scene==11)b.SkillVisuals.Add(1,new(50,result,flags,air,player,enemy){Scene=11,Context=context});
        g.BeginBattlePresentation();return g;
    }
    internal static void Run(PcContent c,byte[] rom,string inputPath,string baseline,string audioPath,string output)
    {
        if(File.Exists(output))throw new IOException("Preserve giant native qualification.");
        var input=JsonDocument.Parse(File.ReadAllText(inputPath)).RootElement;var proof=JsonDocument.Parse(File.ReadAllText(input.GetProperty("GiantConversion").GetString()!)).RootElement;
        var contexts=proof.GetProperty("Contexts").EnumerateArray().ToArray();var bank=c.Data.BattleArtwork!.Skills!;var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);
        var checks=0;var rasters=0;var events=0;var ticks=0;var futures=0;var pcm=0;var guards=0;var fixes=0;var unchanged=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new Exception(why);}
        void Step(PcSession g,Action<PcSession> action){var save=g.Save();var copy=PcSession.Restore(c,save);Check(copy.Save()==save,"Canonical giant save");action(g);action(copy);Check(g.Save()==copy.Save(),"Exact saved giant future");futures++;}
        void Reject(PcSession g,Action<PcSave> edit){var save=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(save);try{PcSession.Restore(c,JsonSerializer.Serialize(save));}catch(InvalidDataException){guards++;return;}throw new Exception("Invalid giant owner accepted.");}
        foreach(var row in contexts)Check(bank.Find(56,50,row.GetProperty("Enemy").GetBoolean(),row.GetProperty("Air").GetBoolean(),row.GetProperty("Flags").GetInt32(),row.GetProperty("Result").GetInt32(),row.GetProperty("Context").GetInt32(),row.GetProperty("Scene").GetInt32())==row.GetProperty("Clip").GetInt32(),"Every giant source context selects its native clip");
        foreach(var row in contexts.GroupBy(r=>r.GetProperty("Clip").GetInt32()).Select(g=>g.First()))
        {
            var g=Display(c,row);var p=g.State.Battle!.Presentation!;var samples=proof.GetProperty("SourceFrameSamples").GetProperty(p.SkillClip!.Value.ToString());
            foreach(var f in samples.EnumerateObject()){p.Frame=int.Parse(f.Name);Check(Convert.ToHexString(SHA256.HashData(PcBattleRenderer.Render(g,includeTerrain:false)))==f.Value.GetString(),"Native giant raster differs from its explicit corrected producer");rasters++;}
        }
        var images=c.Data.Images.ToDictionary(i=>i.Id);
        string Texture(byte[] rgba,int size,byte[]? depth)
        {
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);hash.AppendData(rgba);if(depth is not null)hash.AppendData(depth);var id="battle/projectiles/"+Convert.ToHexString(hash.GetHashAndReset());
            Check(images.ContainsKey(id)&&c.Pixels(id).AsSpan().SequenceEqual(rgba),"Actual giant texture matches qualified pixels");return id;
        }
        var audio=new PcAudioBank(audioPath);var rows=JsonDocument.Parse(File.ReadAllText(baseline)).RootElement.GetProperty("Cases");var capture=PcCapturePaths.Root(c,Path.GetDirectoryName(Path.GetFullPath(output))!);
        foreach(var row in rows.EnumerateArray())
        {
            var kind=row.GetProperty("Kind").GetInt32();var(g,orders)=Fixture(c,input,row.GetProperty("Seed").GetInt32(),kind==1);Step(g,x=>x.CommitRound(orders));var b=g.State.Battle!;var index=row.GetProperty("Index").GetInt32();
            if(kind==0){Check(Domain(g)==row.GetProperty("After").GetString(),"First-hit giant outcome exactly matches frozen old native damage/Ki/RNG/HUD/queues/rewards");unchanged++;}
            else
            {
                Check(b.Events[index-1] is{Kind:PcBattleEventKind.Damage,Missed:true,Action:50}&&b.Events[index] is{Kind:PcBattleEventKind.TailCut,Damage:0,Ko:false,Action:50},"Missed first disc restores on the actual returning disc");
                var before=b.Hud!.Frames[index].Party[0];var after=b.Hud.Frames[index+1].Party[0];
                Check(before.Id==77&&after.Id==66&&after.Hp==before.Hp&&after.Bp==before.Bp/10,"Returning restoration precedes HP damage and divides real BP by10");
                var old=JsonDocument.Parse(row.GetProperty("Saved").GetString()!).RootElement;
                Check(g.State.Battle!.Enemies[0].Ki==old.GetProperty("Battle").GetProperty("Enemies")[0].GetProperty("Ki").GetInt32(),"Missed-first return charges one unchanged skill fee");fixes++;
            }
            var found=0;
            while(b.EventCursor<b.Events.Count)
            {
                var at=b.EventCursor;if(b.SkillVisuals?.TryGetValue(at,out var v)!=true||v!.Scene is not(10 or 11)){Step(g,x=>x.AdvanceEvent());continue;}
                found++;events++;Step(g,x=>x.BeginBattlePresentation());var p=b.Presentation!;var clip=bank.Clips[p.SkillClip!.Value];var expected=new List<string>();
                var direct=PcRaditzSceneReference.BuildGiantDisc(source,graphics,PcGiantDiscContext.Giant(v.Context),b.Events[at].EnemyActor,v.Air,v.Flags,PcGiantDiscContext.Hits(v.Context),PcGiantDiscContext.Rank(v.Context),v.Scene==11,Texture,
                    (frame,m,video,layers)=>expected.Add(Convert.ToHexString(SHA256.HashData(layers.Reference(m,video,actors:true,fill:layers.Flashed||layers.TerrainMask(m)==0)))),repairZeroRankWait:true,favorite:PcGiantDiscContext.Favorite(v.Context)).Clip;
                Check(JsonSerializer.Serialize(direct)==JsonSerializer.Serialize(clip),"Actual giant scene matches its full explicit corrected projection");
                Reject(g,s=>s.Battle!.SkillVisuals![at]=v with{Context=(v.Context&~127)|15});Reject(g,s=>s.Battle!.SkillVisuals![at]=v with{Context=(v.Context&~896)|(7<<7)});Reject(g,s=>s.Battle!.Presentation!.Frames++);
                var cue=PcBattleAudioPlayback.Key(clip.Motion);var sounding=clip.Motion.Cues.Length!=0;Check(!sounding||audio.Contains(cue),"Nonempty giant sound timeline is present");var hud=JsonSerializer.Serialize(g.BattleHud);
                for(var frame=0;frame<p.Frames;frame++)
                {
                    Check(Convert.ToHexString(SHA256.HashData(PcBattleRenderer.Render(g,includeTerrain:false)))==expected[frame],"Actual native giant raster differs from the corrected source movie");rasters++;
                    Check(JsonSerializer.Serialize(g.BattleHud)==hud,"Giant movie holds its event HUD");
                    if(frame==0||frame==p.Frames/2||frame==p.Frames-1)
                    {
                        var save=g.Save();var copy=PcSession.Restore(c,save);Check(PcBattleRenderer.Render(g).SequenceEqual(PcBattleRenderer.Render(copy)),"Loaded giant pixels match");
                        var mixer=new PcAudioMixer(audio){Volume=1};var playback=new PcBattleAudioPlayback(audio,mixer);playback.Synchronize(copy);var samples=new short[512];mixer.Mix(samples);
                        Check(sounding?playback.ActiveCue==cue&&samples.SequenceEqual(audio.Clip(cue).Samples.AsSpan(frame*PcAudioBank.SampleRate/60*2,512).ToArray()):playback.ActiveCue is null&&samples.All(s=>s==0),"Loaded giant PCM/silence and clock match");pcm++;
                        if(frame==p.Frames/2){File.WriteAllText(Path.Combine(capture,$"giant-{kind}-{v.Scene}.pcsave.json"),save);File.WriteAllBytes(Path.Combine(capture,$"giant-{kind}-{v.Scene}.rgba"),PcBattleRenderer.Render(g));}
                        Step(g,x=>x.TickBattlePresentation());
                    }
                    else g.TickBattlePresentation();ticks++;
                }
                Check(b.EventCursor==at+1&&b.Presentation is null,"Each giant stage completes once");
            }
            Check(found==2,"Actual round owns both giant stages");
            var legacy=PcSession.Restore(c,row.GetProperty("Saved").GetString()!);while(legacy.State.Battle!.EventCursor<index)legacy.AdvanceEvent();legacy.BeginBattlePresentation();Check(legacy.State.Battle.Presentation!.SkillClip is null,"Legacy pending giant return keeps fallback without invented origin");
        }
        File.WriteAllText(output,JsonSerializer.Serialize(new{Passed=true,Checks=checks,SourceContexts=contexts.Length,ExactCorrectedProducerRasters=rasters,ActualRounds=rows.GetArrayLength(),NativeEvents=events,PresentationTicks=ticks,SavedFutures=futures,SavedPcm=pcm,MalformedRefusals=guards,
            UnchangedFirstHitRounds=unchanged,MissedOriginGameplayCorrections=fixes,CorrectionIsNotOriginalRasterEquivalence=true,CaptureDirectory=capture,OriginalCpuExecuted=false,PlayerFilesTouched=false,FullCampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Native giant discs: {checks} checks/{events} events/{ticks} ticks/{rasters} corrected-producer rasters/{futures} futures/{pcm} PCM/{guards} refusals.");
    }
}
