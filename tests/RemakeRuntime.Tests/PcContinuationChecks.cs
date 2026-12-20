using System.Text.Json;
using System.Text.Json.Nodes;
using System.Security.Cryptography;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
internal static class PcContinuationChecks
{
    private static string Domain(PcSession g)
    {
        var node=JsonNode.Parse(g.Save())!;node.AsObject().Remove("Content");
        if(node["Battle"]?["SkillVisuals"] is JsonObject records)
        {
            foreach(var key in records.Where(p=>p.Value?["Scene"]?.GetValue<int>()==7).Select(p=>p.Key).ToArray())records.Remove(key);
            if(records.Count==0)node["Battle"]!.AsObject().Remove("SkillVisuals");
        }
        return node.ToJsonString();
    }
    private static (PcSession Game,PcOrder[] Orders) Fixture(PcContent content,JsonElement input,int kind,int seed)
    {
        PcSession g;
        if(kind<3)
        {
            g=PcSession.Restore(content,File.ReadAllText(input.GetProperty("FinalBattle").GetString()!));g.State.TestAssisted=true;
            foreach(var p in g.State.Party){p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=1000;p.Bp=kind==2?5000:100;p.BodyFlags=192;}
            var e=g.State.Battle!.Enemies.Single();e.Hp=e.MaxHp=60000;e.Ki=0;e.Bp=kind==2?100:5000;e.Level=kind==2?60:1;e.Attack=(byte)(kind==2?8:1);e.Defense=8;e.Style=0;
            g.State.Hand[0]=new((byte)(kind==2?1:8),8,(byte)(kind==1?5:0));
        }
        else
        {
            // Reconstruct only the retained later field boundary, without
            // replaying a campaign prefix or editing the original save.
            var state=JsonSerializer.Deserialize<PcSave>(File.ReadAllText(input.GetProperty("Introduction").GetString()!))!;state.Story=null;state.TestAssisted=true;
            g=PcSession.Restore(content,JsonSerializer.Serialize(state));g.State.Flying=kind==4;
            var p=g.State.Party.Single();p.Hp=p.MaxHp=60000;p.Bp=1;p.Ki=p.MaxKi=50;g.State.Hand[0]=new(1,1,0);
            g.BeginBattle(23);var foe=g.State.Battle!.Enemies.Single();foe.Hp=foe.MaxHp=60000;foe.Bp=24000;foe.Ki=0;foe.Attack=foe.Defense=8;foe.Style=0;foe.Status=0;
            g.State.Inventory.Add(new(19,128));g.UseBattleItem(g.State.Inventory.Count-1,-1);
            while(g.State.Battle.EventCursor<g.State.Battle.Events.Count)g.AdvanceEvent();
            g.State.Battle.RetainedAttackModifier=(byte)(kind==3?0:4);g.State.Battle.RepeatedCount=(byte)(kind==3?0:3);
        }
        g.State.AttackRandom=(ushort)seed;var index=g.State.Party.FindIndex(p=>(p.RosterIdentity??p.Curve)==0);
        var skill=kind==1?g.AvailableSkills(index,0).First(v=>v>0&&g.Data.ResolveAction(g.State.Party[index].Id,v,8).ActionId is not(30 or 32 or 33 or 53 or 54)):0;
        return(g,[new(index,0,skill,0)]);
    }
    internal static void Baseline(PcContent content,string inputPath,string output)
    {
        var input=JsonDocument.Parse(File.ReadAllText(inputPath)).RootElement;var cases=new List<object>();
        for(var kind=0;kind<5;kind++)
        {
            var found=false;
            for(var seed=0;seed<256&&!found;seed++)
            {
                var(g,orders)=Fixture(content,input,kind,seed);g.CommitRound(orders);var events=g.State.Battle!.Events;
                var ready=kind>=3?events.Any(e=>e.Kind==PcBattleEventKind.Pursuit):events.Any(e=>e.Kind==PcBattleEventKind.FollowUp&&e.Action==0&&e.EnemyActor==(kind==2));
                if(!ready||kind==1&&!events.Any(e=>!e.EnemyActor&&e.Action!=0))continue;
                cases.Add(new{Kind=kind,Seed=seed,After=Domain(g),Saved=g.Save()});found=true;
            }
            if(!found)throw new Exception($"Missing directed continuation{kind}");
        }
        File.WriteAllText(output,JsonSerializer.Serialize(new{Passed=true,PreChangeRuntime=true,Cases=cases,PlayerFilesTouched=false}));
        Console.WriteLine("Frozen five pre-change native rounds: physical/paid-skill/enemy follow-ups and two Vegeta pursuits.");
    }
    private static PcSession Display(PcContent content,JsonElement context)
    {
        var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.BeginBattle(74);
        var player=context.TryGetProperty("Player",out var pid)?pid.GetInt32():0;var opponent=context.TryGetProperty("Opponent",out var eid)?eid.GetInt32():21;
        g.State.Party=[PcFighter.Create(content.Data,player,0,20)];var foe=PcFighter.Create(content.Data,opponent,0,20);foe.FormationSlot=0;g.State.Battle!.Enemies=[foe];g.State.EnemyCardIdentities[0]=opponent;
        var enemy=context.GetProperty("Enemy").GetBoolean();var continuation=context.GetProperty("Continuation").GetInt32();var result=context.GetProperty("Result").GetInt32();
        g.State.Battle.Events=[new(0,enemy,0,0,result==2?0:100,false,false,continuation==240?PcBattleEventKind.Pursuit:PcBattleEventKind.FollowUp)];
        var key=context.TryGetProperty("Context",out var contextValue)?contextValue.GetInt32():continuation;
        g.State.Battle.SkillVisuals=new(){{0,new(0,result,context.GetProperty("Flags").GetInt32(),context.GetProperty("Air").GetBoolean(),player,opponent){Scene=7,Context=key}}};
        g.BeginBattlePresentation();return g;
    }
    internal static void CrossIdentity(PcContent content,byte[] rom,string nativeReport,string output)
    {
        var input=JsonDocument.Parse(File.ReadAllText(nativeReport)).RootElement;var folder=input.GetProperty("CaptureDirectory").GetString()!;
        var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);var rasters=0;var clips=0;var cases=new List<object>();
        var images=content.Data.Images.ToDictionary(i=>i.Id);var activeContext="";
        string Texture(byte[] rgba,int size,byte[]? depth)
        {
            using var hash=IncrementalHash.CreateHash(HashAlgorithmName.SHA256);hash.AppendData(rgba);if(depth is not null)hash.AppendData(depth);
            var id="battle/continuations/"+Convert.ToHexString(hash.GetHashAndReset());
            if(!images.ContainsKey(id)||!content.Pixels(id).AsSpan().SequenceEqual(rgba)){File.WriteAllText(output+".missing-context.json",activeContext);File.WriteAllText(output+".missing-image.json",JsonSerializer.Serialize(new{Id=id,Size=size,Height=depth is null?size:128,HasDepth=depth is not null}));File.WriteAllBytes(output+".missing.rgba",rgba);if(depth is not null)File.WriteAllBytes(output+".missing.depth",depth);throw new Exception("Shared continuation requires another fighter-specific effect texture.");}return id;
        }
        foreach(var path in Directory.EnumerateFiles(folder,"continuation-*.pcsave.json").Order())
        {
            var g=PcSession.Restore(content,File.ReadAllText(path));var b=g.State.Battle!;var p=b.Presentation!;var v=b.SkillVisuals![p.Event];var ev=b.Events[p.Event];
            var expected=new List<string>();
            activeContext=JsonSerializer.Serialize(new{Visual=v,Event=ev,Presentation=p});
            var clip=PcContinuationConverter.Resolve(source,graphics,v.PlayerIdentity,v.EnemyIdentity,ev.EnemyActor,v.Air,v.Flags,v.Result,PcContinuationVisualContext.Kind(v.Context),Texture,(frame,pixels)=>expected.Add(Convert.ToHexString(SHA256.HashData(pixels))));
            var basis=content.Data.BattleArtwork!.Skills!.Clips[p.SkillClip!.Value];
            var native=new PcSkillClip{Motion=basis.Motion,Effects=basis.Effects,Visuals=new(){Frames=basis.Visuals.Frames.Select((f,i)=>
            {
                var colors=content.Data.BattleArtwork.Skills.ContinuationPalettes?.Frame(p.SkillClip.Value,ev.EnemyActor?v.EnemyIdentity:v.PlayerIdentity,i);
                return colors is null?f:f with{Overlays=[colors.Image],Fills=[colors.Fill]};
            }).ToArray()}};
            if(JsonSerializer.Serialize(clip)!=JsonSerializer.Serialize(native)){File.WriteAllText(output+".source.json",JsonSerializer.Serialize(clip));File.WriteAllText(output+".shared.json",JsonSerializer.Serialize(native));File.WriteAllText(output+".context.json",JsonSerializer.Serialize(new{Visual=v,Event=ev,Presentation=p}));throw new Exception("Shared continuation records differ for actual fighter identities.");}
            p.Frame=0;
            for(var frame=0;frame<p.Frames;frame++)
            {
                if(Convert.ToHexString(SHA256.HashData(PcBattleRenderer.Render(g,includeTerrain:false)))!=expected[frame])throw new Exception($"Actual continuation raster differs player{v.PlayerIdentity}/enemy{v.EnemyIdentity}/frame{frame}");
                if(frame==110)File.WriteAllBytes(Path.Combine(folder,"contact-"+Path.GetFileNameWithoutExtension(path)+".rgba"),PcBattleRenderer.Render(g));
                rasters++;g.TickBattlePresentation();
            }
            cases.Add(new{v.PlayerIdentity,v.EnemyIdentity,ev.EnemyActor,v.Context,v.Air,Frames=p.Frames});clips++;
        }
        File.WriteAllText(output,JsonSerializer.Serialize(new{Passed=true,ActualSavedScenes=clips,ExactOriginalRasters=rasters,CaptureDirectory=folder,Cases=cases,OriginalCpuExecuted=false,PlayerFilesTouched=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Actual continuation identities: {clips} full scenes/{rasters} exact original raster frames.");
    }
    internal static void Run(PcContent content,byte[] rom,string inputPath,string baseline,string output)
    {
        var input=JsonDocument.Parse(File.ReadAllText(inputPath)).RootElement;var proof=JsonDocument.Parse(File.ReadAllText(input.GetProperty("Conversion").GetString()!)).RootElement;
        var checks=0;var rasters=0;var ticks=0;var events=0;var futures=0;var pcm=0;var guards=0;var legacy=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new Exception(why);}
        void Step(PcSession g,Action<PcSession> action)
        {
            var saved=g.Save();var restored=PcSession.Restore(content,saved);Check(restored.Save()==saved,"Canonical continuation save");action(g);action(restored);Check(g.Save()==restored.Save(),"Exact saved continuation future");futures++;
        }
        void Reject(PcSession g,Action<PcSave> edit)
        {
            var state=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(state);try{PcSession.Restore(content,JsonSerializer.Serialize(state));}catch(InvalidDataException){guards++;return;}
            throw new Exception("Malformed continuation display accepted");
        }
        var bank=content.Data.BattleArtwork!.Skills!;var sourceFrames=proof.GetProperty("SourceFrames");
        for(var id=0;id<106;id++)Check(PcContinuationVisualContext.Family(content.Data.BattleArtwork,id)==DbzLotss.RemakeCore.Content.Effects.EffectVmImpactCommandExecutor.MarkerProfileFamiliesByTargetState34[content.Data.BattleArtwork.Poses!.Families[id]],"Every resolved character profile matches the original marker-family table");
        foreach(var context in proof.GetProperty("Contexts").EnumerateArray())
        {
            var key=context.TryGetProperty("Context",out var encoded)?encoded.GetInt32():context.GetProperty("Continuation").GetInt32();
            Check(bank.Find(58,0,context.GetProperty("Enemy").GetBoolean(),context.GetProperty("Air").GetBoolean(),context.GetProperty("Flags").GetInt32(),context.GetProperty("Result").GetInt32(),key,7)==context.GetProperty("Clip").GetInt32(),"Every native continuation/marker context selects its converted source clip");
        }
        foreach(var context in proof.GetProperty("Contexts").EnumerateArray().GroupBy(x=>x.GetProperty("Clip").GetInt32()).Select(g=>g.First()))
        {
            var index=context.GetProperty("Clip").GetInt32();var expected=sourceFrames.GetProperty(index.ToString());var display=Display(content,context);var p=display.State.Battle!.Presentation!;
            Check(p.SkillClip==index&&expected.GetArrayLength()==p.Frames,"Shared native continuation resolves source-owned clock");
            for(var frame=0;frame<p.Frames;frame++)
            {
                var pixels=PcBattleRenderer.Render(display,includeTerrain:false);var hash=Convert.ToHexString(SHA256.HashData(pixels));
                Check(hash==expected[frame].GetString(),$"Continuation source raster mismatch clip{index}/frame{frame}");rasters++;
                display.TickBattlePresentation();
            }
        }
        var soundBank=new PcAudioBank(input.GetProperty("Audio").GetString()!);var cases=JsonDocument.Parse(File.ReadAllText(baseline)).RootElement.GetProperty("Cases");
        var captures=PcCapturePaths.Root(content,Path.GetDirectoryName(Path.GetFullPath(output))!);
        foreach(var row in cases.EnumerateArray())
        {
            var kind=row.GetProperty("Kind").GetInt32();var(g,orders)=Fixture(content,input,kind,row.GetProperty("Seed").GetInt32());Step(g,x=>x.CommitRound(orders));
            if(Domain(g)!=row.GetProperty("After").GetString()){File.WriteAllText(output+".expected.json",row.GetProperty("After").GetString());File.WriteAllText(output+".actual.json",Domain(g));}
            Check(Domain(g)==row.GetProperty("After").GetString(),"New display context preserves exact old damage,Ki,RNG,HUD,queued actions and rewards");
            var b=g.State.Battle!;var found=0;
            while(b.EventCursor<b.Events.Count)
            {
                var index=b.EventCursor;var ev=b.Events[index];
                if(b.SkillVisuals is not{} records||!records.TryGetValue(index,out var visual)||visual.Scene!=7){Step(g,x=>x.AdvanceEvent());continue;}
                var hud=JsonSerializer.Serialize(g.BattleHud);Step(g,x=>x.BeginBattlePresentation());var p=b.Presentation!;var clip=bank.Clips[p.SkillClip!.Value];events++;found++;
                Check(!p.PoseTimeline&&p.MotionClip is null&&p.EnemyAttacks==ev.EnemyActor,"Continuation plays finite native scene instead of generic lunge");
                Check(PcContinuationVisualContext.Kind(visual.Context)==(ev.Kind==PcBattleEventKind.Pursuit?240:1),"Pursuit and follow-up keep their distinct domain contexts");
                Reject(g,s=>s.Battle!.SkillVisuals![index]=visual with{Context=2});Reject(g,s=>s.Battle!.SkillVisuals![index]=visual with{Context=visual.Context^256});Reject(g,s=>s.Battle!.Presentation!.Frames++);
                var cue=PcBattleAudioPlayback.Key(clip.Motion);Check(soundBank.Contains(cue),"Matching finite continuation PCM exists");
                for(var frame=0;frame<p.Frames;frame++)
                {
                    Check(JsonSerializer.Serialize(g.BattleHud)==hud,"Continuation retains its starting HUD until event completion");
                    if(frame==0||frame==p.Frames/2||frame==p.Frames-1)
                    {
                        var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(PcBattleRenderer.Render(g).SequenceEqual(PcBattleRenderer.Render(copy)),"Loaded continuation renders exact pixels");
                        var mixer=new PcAudioMixer(soundBank){Volume=1};var playback=new PcBattleAudioPlayback(soundBank,mixer);playback.Synchronize(copy);var offset=frame*PcAudioBank.SampleRate/60;
                        var samples=new short[512];mixer.Mix(samples);Check(playback.ActiveCue==cue&&samples.SequenceEqual(soundBank.Clip(cue).Samples.AsSpan(offset*2,512).ToArray()),"Loaded continuation seeks exact finite sound samples");pcm++;
                        if(frame==p.Frames/2){File.WriteAllText(Path.Combine(captures,$"continuation-{kind}-{found}.pcsave.json"),saved);File.WriteAllBytes(Path.Combine(captures,$"continuation-{kind}-{found}.rgba"),PcBattleRenderer.Render(g));}
                        Step(g,x=>x.TickBattlePresentation());
                    }
                    else g.TickBattlePresentation();ticks++;
                }
                Check(b.EventCursor==index+1&&b.Presentation is null,"Continuation advances its event once");
            }
            Check(found>0,"Actual round exposes its new continuation display");
            var old=PcSession.Restore(content,row.GetProperty("Saved").GetString()!);var oldBattle=old.State.Battle!;
            while(oldBattle.EventCursor<oldBattle.Events.Count&&oldBattle.Events[oldBattle.EventCursor].Kind is not(PcBattleEventKind.FollowUp or PcBattleEventKind.Pursuit))old.AdvanceEvent();
            old.BeginBattlePresentation();Check(oldBattle.Presentation!.SkillClip is null,"Old pending continuation keeps legacy fallback without invented history");legacy++;
        }
        foreach(var name in new[]{"FinalBattle","Introduction"})Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(input.GetProperty(name).GetString()!)))==input.GetProperty(name+"Sha256").GetString(),"Retained input unchanged");
        File.WriteAllText(output,JsonSerializer.Serialize(new{Passed=true,Checks=checks,SourceContexts=proof.GetProperty("SourceContexts").GetInt32(),ExactSourceRasters=rasters,ActualRounds=cases.GetArrayLength(),ContinuationEvents=events,PresentationTicks=ticks,SavedFutures=futures,SavedPcm=pcm,MalformedRefusals=guards,LegacyContinuations=legacy,CaptureDirectory=captures,OriginalCpuExecuted=false,PlayerFilesTouched=false,FullCampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Native continuations: {checks} checks,{rasters} source rasters,{events} events,{ticks} ticks,{futures} save futures,{pcm} PCM segments,{guards} refusals.");
    }
}
