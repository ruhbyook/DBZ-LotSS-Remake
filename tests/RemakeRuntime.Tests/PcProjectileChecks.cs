using System.Text.Json;
using System.Text.Json.Nodes;
using System.Security.Cryptography;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
internal static class PcProjectileChecks
{
    private static string Domain(PcSession g)
    {
        var n=JsonNode.Parse(g.Save())!;n.AsObject().Remove("Content");
        if(n["Battle"]?["SkillVisuals"] is JsonObject records)
        {foreach(var key in records.Where(p=>p.Value?["Scene"]?.GetValue<int>()==8).Select(p=>p.Key).ToArray())records.Remove(key);if(records.Count==0)n["Battle"]!.AsObject().Remove("SkillVisuals");}
        return n.ToJsonString();
    }
    internal static (PcSession Game,PcOrder[] Orders) Fixture(PcContent c,JsonElement input,int kind,int seed)
    {
        var g=PcSession.Restore(c,File.ReadAllText(input.GetProperty("FinalBattle").GetString()!));g.State.TestAssisted=true;
        var p=PcFighter.Create(c.Data,12,0,20);p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=1000;p.Bp=kind==2?5000:100;p.BodyFlags=192;p.RosterIdentity=0;
        g.State.Party=[p];var e=g.State.Battle!.Enemies.Single();e.Hp=e.MaxHp=60000;e.Ki=kind<2?0:1000;e.Bp=kind==2?100:5000;e.Level=1;e.Attack=(byte)(kind==2?0:8);e.Defense=8;e.Style=5;e.Status=0;e.ActionCursor=8;e.BattleRage=0;
        var action=kind==0?23:24;var choice=(from card in Enumerable.Range(0,9) from slot in g.SupportedSkills(12) where c.Data.ResolveAction(12,slot,(byte)card).ActionId==action select (Card:card,Slot:slot)).First();
        g.State.Hand[0]=new((byte)(kind<2?choice.Card:kind==2?8:0),8,(byte)(kind<2?5:0));g.State.AttackRandom=(ushort)seed;
        return(g,[new(0,0,kind<2?choice.Slot:0,0)]);
    }
    internal static void Baseline(PcContent c,string inputPath,string output)
    {
        if(File.Exists(output))throw new IOException("Preserve projectile baseline.");var input=JsonDocument.Parse(File.ReadAllText(inputPath)).RootElement;var cases=new List<object>();
        if(typeof(PcSession).GetMethod("RecordProjectileVisual",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance) is not null)throw new Exception("Baseline must use the frozen pre-change native runtime.");
        for(var kind=0;kind<4;kind++)
        {
            var found=false;
            for(var seed=0;seed<256&&!found;seed++)
            {
                var(g,orders)=Fixture(c,input,kind,seed);g.CommitRound(orders);var b=g.State.Battle!;
                var index=b.Events.FindIndex(e=>e.Kind==PcBattleEventKind.FollowUp&&e.Action==(kind<2?kind==0?23:24:50)&&e.EnemyActor==(kind>=2));
                if(index<=0||kind>=2&&b.Events[index-1].Missed!=(kind==2))continue;
                cases.Add(new{Kind=kind,Seed=seed,After=Domain(g),Saved=g.Save()});found=true;
            }
            if(!found)throw new Exception($"Missing directed native projectile round {kind}.");Console.WriteLine($"Frozen projectile round {kind}.");
        }
        File.WriteAllText(output,JsonSerializer.Serialize(new{Passed=true,PreChangeRuntime=true,Cases=cases,PlayerFilesTouched=false}));
    }
    internal static (PcSession Game,PcOrder[] Orders) TailFixture(PcContent c,JsonElement input,int seed)
    {
        var(g,orders)=Fixture(c,input,3,seed);g.State.Story=null;g.State.Battle!.Encounter=74;
        var p=PcFighter.Create(c.Data,9,1,20);p.Id=77;p.BodyFlags=194;p.RosterIdentity=1;p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=1000;p.Bp=1000;
        g.State.Party=[p];g.State.Hand[0]=new(1,1,0);return(g,orders);
    }
    internal static void TailBaseline(PcContent c,string inputPath,string output)
    {
        if(File.Exists(output)||typeof(PcSession).GetMethod("RecordProjectileVisual",System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance) is not null)throw new Exception("Use the preserved old runtime and a fresh tail baseline.");
        var input=JsonDocument.Parse(File.ReadAllText(inputPath)).RootElement;
        for(var seed=0;seed<256;seed++)
        {
            var(g,orders)=TailFixture(c,input,seed);g.CommitRound(orders);var b=g.State.Battle!;
            var index=b.Events.FindIndex(e=>e.Kind==PcBattleEventKind.TailCut&&e.Action==50&&e.EnemyActor);
            if(index<0||index+1>=b.Events.Count||b.Events[index+1].Kind!=PcBattleEventKind.FollowUp)continue;
            File.WriteAllText(output,JsonSerializer.Serialize(new{Passed=true,Seed=seed,Index=index+1,After=Domain(g),Saved=g.Save(),PreChangeRuntime=true,PlayerFilesTouched=false}));
            Console.WriteLine($"Frozen old native giant-tail round seed{seed}.");return;
        }
        throw new Exception("Missing actual Frieza tail-cut continuation.");
    }
    internal static void TailRun(PcContent c,string inputPath,string baseline,string output)
    {
        if(File.Exists(output))throw new IOException("Preserve tail continuation evidence.");var input=JsonDocument.Parse(File.ReadAllText(inputPath)).RootElement;var row=JsonDocument.Parse(File.ReadAllText(baseline)).RootElement;
        var(g,orders)=TailFixture(c,input,row.GetProperty("Seed").GetInt32());var futures=0;
        void Step(Action<PcSession> action)
        {var save=g.Save();var copy=PcSession.Restore(c,save);if(copy.Save()!=save)throw new Exception("Tail canonical save");action(g);action(copy);if(g.Save()!=copy.Save())throw new Exception("Tail exact saved future");_ = PcSession.Restore(c,g.Save());futures++;}
        Step(x=>x.CommitRound(orders));if(Domain(g)!=row.GetProperty("After").GetString())throw new Exception("Tail old-native outcomes differ.");
        var b=g.State.Battle!;var index=row.GetProperty("Index").GetInt32();
        if(b.Events[index-1].Kind!=PcBattleEventKind.TailCut||b.Events[index].Kind!=PcBattleEventKind.FollowUp||b.SkillVisuals?.ContainsKey(index)==true||g.State.Party[0].Id!=66)throw new Exception("Tail return uses an invented ordinary prefix.");
        while(b.EventCursor<index)Step(x=>x.AdvanceEvent());Step(x=>x.BeginBattlePresentation());if(b.Presentation!.SkillClip is not null)throw new Exception("Tail branch requires its real large-form scene.");
        var frames=b.Presentation.Frames;for(var frame=0;frame<frames;frame++){if(frame==0||frame==frames/2||frame==frames-1)Step(x=>x.TickBattlePresentation());else g.TickBattlePresentation();}
        if(b.EventCursor!=index+1||b.Presentation is not null)throw new Exception("Tail return completes once.");
        File.WriteAllText(output,JsonSerializer.Serialize(new{Passed=true,ActualRounds=1,RestoredIdentity=66,UnchangedOldNativeOutcome=true,SavedFutures=futures,LegacyFrames=frames,OrdinaryPrefixRefused=true,LargeFormPresentationComplete=false,PlayerFilesTouched=false,FullCampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Tail-cut continuation: exact old outcome,{futures} saved futures; original giant scene remains open.");
    }
    private static PcSession Display(PcContent c,JsonElement row)
    {
        var g=PcSession.New(c,skipOpening:true);g.State.TestAssisted=true;g.BeginBattle(74);var b=g.State.Battle!;
        var player=row.GetProperty("Player").GetInt32();var enemy=row.GetProperty("Opponent").GetInt32();var side=row.GetProperty("Enemy").GetBoolean();var action=row.GetProperty("Action").GetInt32();var result=row.GetProperty("Result").GetInt32();
        g.State.Party=[PcFighter.Create(c.Data,player,0,20)];b.Enemies=[PcFighter.Create(c.Data,enemy,0,20)];b.Enemies[0].FormationSlot=0;g.State.EnemyCardIdentities[0]=enemy;
        b.Events=[new(0,side,0,action,0,row.GetProperty("Origin").GetInt32()==0,false,PcBattleEventKind.Damage),new(0,side,0,action,100,false,false,PcBattleEventKind.FollowUp)];b.EventCursor=1;
        b.SkillVisuals=new(){{1,new(action,result,row.GetProperty("Flags").GetInt32(),row.GetProperty("Air").GetBoolean(),player,enemy){Scene=8,Context=row.GetProperty("Context").GetInt32()}}};g.BeginBattlePresentation();return g;
    }
    internal static void Run(PcContent c,byte[] rom,string inputPath,string baseline,string audioPath,string output)
    {
        if(File.Exists(output))throw new IOException("Preserve projectile qualification.");
        var input=JsonDocument.Parse(File.ReadAllText(inputPath)).RootElement;var proof=JsonDocument.Parse(File.ReadAllText(input.GetProperty("ProjectileConversion").GetString()!)).RootElement;
        var checks=0;var rasters=0;var ticks=0;var events=0;var futures=0;var pcm=0;var guards=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new Exception(why);}
        void Step(PcSession g,Action<PcSession> action){var save=g.Save();var copy=PcSession.Restore(c,save);Check(copy.Save()==save,"Canonical projectile save");action(g);action(copy);Check(g.Save()==copy.Save(),"Exact saved projectile future");futures++;}
        void Reject(PcSession g,Action<PcSave> edit){var save=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(save);try{PcSession.Restore(c,JsonSerializer.Serialize(save));}catch(InvalidDataException){guards++;return;}throw new Exception("Malformed projectile display accepted.");}
        var bank=c.Data.BattleArtwork!.Skills!;var contexts=proof.GetProperty("Contexts").EnumerateArray().ToArray();
        foreach(var row in contexts)Check(bank.Find(row.GetProperty("Actor").GetInt32(),row.GetProperty("Action").GetInt32(),row.GetProperty("Enemy").GetBoolean(),row.GetProperty("Air").GetBoolean(),row.GetProperty("Flags").GetInt32(),row.GetProperty("Result").GetInt32(),row.GetProperty("Context").GetInt32(),8)==row.GetProperty("Clip").GetInt32(),"Every projectile source context selects its native clip");
        foreach(var row in contexts.GroupBy(x=>x.GetProperty("Clip").GetInt32()).Select(g=>g.First()))
        {
            var g=Display(c,row);var p=g.State.Battle!.Presentation!;var expected=proof.GetProperty("SourceFrameSamples").GetProperty(p.SkillClip!.Value.ToString());
            foreach(var frame in expected.EnumerateObject()){p.Frame=int.Parse(frame.Name);Check(Convert.ToHexString(SHA256.HashData(PcBattleRenderer.Render(g,includeTerrain:false)))==frame.Value.GetString(),$"Projectile source/native raster differs clip{p.SkillClip}/frame{p.Frame}");rasters++;}
        }
        var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);var images=c.Data.Images.ToDictionary(i=>i.Id);
        string Texture(byte[] rgba,int size,byte[]? depth)
        {
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);hash.AppendData(rgba);if(depth is not null)hash.AppendData(depth);var id="battle/projectiles/"+Convert.ToHexString(hash.GetHashAndReset());
            Check(images.ContainsKey(id)&&c.Pixels(id).AsSpan().SequenceEqual(rgba),"Actual projectile identity uses exact qualified textures");return id;
        }
        var audio=new PcAudioBank(audioPath);var cases=JsonDocument.Parse(File.ReadAllText(baseline)).RootElement.GetProperty("Cases");var captures=PcCapturePaths.Root(c,Path.GetDirectoryName(Path.GetFullPath(output))!);
        foreach(var row in cases.EnumerateArray())
        {
            var kind=row.GetProperty("Kind").GetInt32();var(g,orders)=Fixture(c,input,kind,row.GetProperty("Seed").GetInt32());Step(g,x=>x.CommitRound(orders));
            Check(Domain(g)==row.GetProperty("After").GetString(),"Exact pre-change damage,Ki,RNG,HUD,queue and rewards");var b=g.State.Battle!;var found=0;
            while(b.EventCursor<b.Events.Count)
            {
                var index=b.EventCursor;var e=b.Events[index];if(b.SkillVisuals?.TryGetValue(index,out var v)!=true||v!.Scene!=8){Step(g,x=>x.AdvanceEvent());continue;}
                found++;events++;Step(g,x=>x.BeginBattlePresentation());var p=b.Presentation!;var clip=bank.Clips[p.SkillClip!.Value];var expected=new List<string>();
                var direct=PcProjectileAnimationReference.Resolve(source,graphics,v.PlayerIdentity,v.EnemyIdentity,e.EnemyActor,v.Air,v.Flags,v.Result,v.Action,PcProjectileVisualContext.Count(v.Context),PcProjectileVisualContext.Origin(v.Context),PcProjectileVisualContext.Favorite(v.Context),Texture,(frame,rgba)=>expected.Add(Convert.ToHexString(SHA256.HashData(rgba))));
                Check(JsonSerializer.Serialize(direct)==JsonSerializer.Serialize(clip),"Actual caster/recipient matches the saved projectile template");
                Reject(g,s=>s.Battle!.SkillVisuals![index]=v with{Context=v.Context^1});Reject(g,s=>s.Battle!.Events[index-1]=b.Events[index-1] with{Missed=!b.Events[index-1].Missed});Reject(g,s=>s.Battle!.Presentation!.Frames++);
                var cue=PcBattleAudioPlayback.Key(clip.Motion);Check(audio.Contains(cue),"Matching finite projectile sound exists");var hud=JsonSerializer.Serialize(g.BattleHud);
                for(var frame=0;frame<p.Frames;frame++)
                {
                    Check(Convert.ToHexString(SHA256.HashData(PcBattleRenderer.Render(g,includeTerrain:false)))==expected[frame],$"Actual projectile pixel mismatch kind{kind}/frame{frame}");rasters++;
                    Check(JsonSerializer.Serialize(g.BattleHud)==hud,"Projectile holds its initial HUD until event completion");
                    if(frame==0||frame==p.Frames/2||frame==p.Frames-1)
                    {
                        var save=g.Save();var copy=PcSession.Restore(c,save);Check(PcBattleRenderer.Render(g).SequenceEqual(PcBattleRenderer.Render(copy)),"Exact loaded projectile pixels");
                        var mixer=new PcAudioMixer(audio){Volume=1};var playback=new PcBattleAudioPlayback(audio,mixer);playback.Synchronize(copy);var samples=new short[512];mixer.Mix(samples);var offset=frame*PcAudioBank.SampleRate/60;
                        Check(playback.ActiveCue==cue&&samples.SequenceEqual(audio.Clip(cue).Samples.AsSpan(offset*2,512).ToArray()),"Exact loaded projectile PCM seek");pcm++;
                        if(frame==p.Frames/2){File.WriteAllText(Path.Combine(captures,$"projectile-{kind}-{found}.pcsave.json"),save);File.WriteAllBytes(Path.Combine(captures,$"projectile-{kind}-{found}.rgba"),PcBattleRenderer.Render(g));}
                        Step(g,x=>x.TickBattlePresentation());
                    }
                    else g.TickBattlePresentation();ticks++;
                }
                Check(b.Presentation is null&&b.EventCursor==index+1,"Projectile completes exactly one event");
            }
            Check(found>0,"Actual native round records returning projectile");
            var old=PcSession.Restore(c,row.GetProperty("Saved").GetString()!);while(old.State.Battle!.EventCursor<old.State.Battle.Events.Count&&old.State.Battle.Events[old.State.Battle.EventCursor].Kind!=PcBattleEventKind.FollowUp)old.AdvanceEvent();old.BeginBattlePresentation();Check(old.State.Battle.Presentation!.SkillClip is null,"Old pending projectile retains fallback without invented origin");
        }
        File.WriteAllText(output,JsonSerializer.Serialize(new{Passed=true,Checks=checks,SourceContexts=contexts.Length,ExactSourceRasters=rasters,ActualRounds=cases.GetArrayLength(),ProjectileEvents=events,PresentationTicks=ticks,SavedFutures=futures,SavedPcm=pcm,MalformedRefusals=guards,CaptureDirectory=captures,OriginalCpuExecuted=false,PlayerFilesTouched=false,FullCampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Native projectiles: {checks} checks/{events} events/{ticks} ticks/{rasters} exact source rasters/{futures} saved futures/{pcm} PCM/{guards} refusals.");
    }
}
