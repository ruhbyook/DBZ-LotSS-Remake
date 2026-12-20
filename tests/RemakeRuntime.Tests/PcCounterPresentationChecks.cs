using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
internal static class PcCounterPresentationChecks
{
    private static string Domain(PcSession g)
    {
        var node=JsonNode.Parse(g.Save())!;node["Battle"]?.AsObject().Remove("PhysicalVisuals");return node.ToJsonString();
    }
    private static (PcSession Game,PcOrder[] Orders) Fixture(PcContent content,string retained,int kind,int seed)
    {
        var g=PcSession.Restore(content,File.ReadAllText(retained));g.State.TestAssisted=true;
        var enemyCounter=(kind&1)==0;var multiplier=kind>=2?100:1;
        foreach(var p in g.State.Party){p.Hp=p.MaxHp=60000;p.Ki=p.MaxKi=1000;p.Bp=(enemyCounter?100:5000)*multiplier;p.BodyFlags=192;}
        var e=g.State.Battle!.Enemies.Single();e.Hp=e.MaxHp=60000;e.Ki=0;e.Bp=(enemyCounter?5000:100)*multiplier;e.Attack=(byte)(enemyCounter?1:8);e.Defense=(byte)(enemyCounter?8:1);e.Style=0;
        g.State.Hand[0]=new((byte)(enemyCounter?8:1),8,0);g.State.AttackRandom=(ushort)seed;
        var index=g.State.Party.FindIndex(p=>(p.RosterIdentity??p.Curve)==0);
        return(g,[new(index,0,0,0)]);
    }
    internal static void Baseline(PcContent content,string retained,string output)
    {
        var cases=new List<object>();
        for(var kind=0;kind<4;kind++)
        {
            var found=false;
            for(var seed=0;seed<512&&!found;seed++)
            {
                var(g,orders)=Fixture(content,retained,kind,seed);g.CommitRound(orders);
                if(!g.State.Battle!.Events.Any(e=>e.Kind==PcBattleEventKind.Counterattack&&e.EnemyActor==((kind&1)==0)))continue;
                cases.Add(new{Kind=kind,Seed=seed,After=Domain(g)});found=true;
            }
            if(!found)throw new Exception($"Missing directed final-battle counter{kind}");
        }
        File.WriteAllText(output,JsonSerializer.Serialize(new{Passed=true,Cases=cases,OriginalCpuExecuted=false,PlayerFilesTouched=false}));
        Console.WriteLine("Captured four actual final-battle counter rounds with unmodified native runtime.");
    }
    internal static void Run(PcContent content,byte[] rom,string retained,string baseline,string audioPath,string output)
    {
        var checks=0;var futures=0;var ticks=0;var counters=0;var pcm=0;var guards=0;var clips=new HashSet<int>();
        void Check(bool ok,string why){checks++;if(!ok)throw new Exception(why);}
        void Step(PcSession g,Action<PcSession> action)
        {
            var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Canonical saved counter");action(g);action(copy);Check(g.Save()==copy.Save(),"Counter exact saved future");futures++;
        }
        void Reject(PcSession g,Action<PcSave> edit)
        {
            var state=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(state);
            try{PcSession.Restore(content,JsonSerializer.Serialize(state));}catch(InvalidDataException){guards++;return;}
            throw new Exception("Malformed counter visual accepted");
        }
        var bank=content.Data.BattleArtwork!.Motion!;var soundBank=new PcAudioBank(audioPath);var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);
        var inputBytes=File.ReadAllBytes(retained);var expected=JsonDocument.Parse(File.ReadAllText(baseline)).RootElement.GetProperty("Cases");
        var directory=PcCapturePaths.Root(content,Path.GetDirectoryName(Path.GetFullPath(output))!);
        foreach(var row in expected.EnumerateArray())
        {
            var kind=row.GetProperty("Kind").GetInt32();var seed=row.GetProperty("Seed").GetInt32();var(g,orders)=Fixture(content,retained,kind,seed);
            Step(g,x=>x.CommitRound(orders));Check(Domain(g)==row.GetProperty("After").GetString(),"Counter animation preserves exact old native damage,Ki,RNG,HUD,turn and reward outcomes");
            var b=g.State.Battle!;var indexes=b.Events.Select((e,i)=>(e,i)).Where(x=>x.e.Kind==PcBattleEventKind.Counterattack).Select(x=>x.i).ToArray();
            Check(indexes.Length>0,"Actual later-game counter witness");
            foreach(var index in indexes)
            {
                var v=b.PhysicalVisuals![index];var e=b.Events[index];var track=bank.FindTrack(v.Effect,v.Air,e.EnemyActor,v.Flags,v.Strong,v.Result);
                Check(track is not null,"Actual counter selects qualified finite movement/effect track");
                var projected=PcPhysicalMotionReference.Build(source,v.Effect,v.Air,e.EnemyActor,v.Result,v.Flags,v.Strong,graphics,counterattack:true);
                Check(JsonSerializer.Serialize(projected)==JsonSerializer.Serialize(bank.Clips[track!.Clip]),"Counter phase2/mode2 startup reproduces retained motion and sound cues");clips.Add(track.Clip);
            }
            while(b.EventCursor<b.Events.Count)
            {
                var e=b.Events[b.EventCursor];
                if(e.Kind!=PcBattleEventKind.Counterattack){Step(g,x=>x.AdvanceEvent());continue;}
                var index=b.EventCursor;var before=JsonSerializer.Serialize(g.BattleHud);Step(g,x=>x.BeginBattlePresentation());
                var p=b.Presentation!;Check(p.MotionClip is not null&&!p.PoseTimeline&&p.EnemyAttacks==e.EnemyActor,"Counter plays native motion instead of generic pose fallback");counters++;
                var clip=bank.Clips[p.MotionClip!.Value];var key=PcBattleAudioPlayback.Key(clip);Check(clip.Cues.Length>0&&soundBank.Contains(key),"Counter reuses the matching finite PCM without conversion");
                Reject(g,s=>s.Battle!.Events[index]=s.Battle.Events[index] with {Kind=PcBattleEventKind.FollowUp});
                Reject(g,s=>s.Battle!.Presentation!.Frames++);
                for(var frame=0;frame<p.Frames;frame++)
                {
                    Check(JsonSerializer.Serialize(g.BattleHud)==before,"Counter holds event starting HP until its own contact boundary");
                    if(frame==0||frame==p.Frames/2||frame==p.Frames-1)
                    {
                        var save=g.Save();var restored=PcSession.Restore(content,save);Check(PcBattleRenderer.Render(g).SequenceEqual(PcBattleRenderer.Render(restored)),"Saved counter renders identical actor/effect/shadow/arena pixels");
                        var mixer=new PcAudioMixer(soundBank){Volume=1};var playback=new PcBattleAudioPlayback(soundBank,mixer);playback.Synchronize(restored);
                        var offset=frame*PcAudioBank.SampleRate/60;var actual=new short[512];mixer.Mix(actual);Check(playback.ActiveCue==key&&actual.SequenceEqual(soundBank.Clip(key).Samples.AsSpan(offset*2,512).ToArray()),"Saved counter resumes exact finite sound position");pcm++;
                        if(frame==p.Frames/2){File.WriteAllText(Path.Combine(directory,$"counter-{kind}-{counters}.pcsave.json"),save);File.WriteAllBytes(Path.Combine(directory,$"counter-{kind}-{counters}.rgba"),PcBattleRenderer.Render(g));}
                        Step(g,x=>x.TickBattlePresentation());
                    }
                    else g.TickBattlePresentation();ticks++;
                }
                Check(b.EventCursor==index+1&&b.Presentation is null,"Counter completes once then advances queued action");
            }
            Check(b.Hud is null&&b.Presentation is null&&b.EventCursor==b.Events.Count,"Consumed counter releases HUD and presentation; display records remain with the consumed event list until next round");
            // Old saved counters with no added display context retain their owner.
            var legacy=JsonSerializer.Deserialize<PcSave>(row.GetProperty("After").GetString()!)!;
            var old=PcSession.Restore(content,JsonSerializer.Serialize(legacy));var oldBattle=old.State.Battle!;
            while(oldBattle.EventCursor<oldBattle.Events.Count&&oldBattle.Events[oldBattle.EventCursor].Kind!=PcBattleEventKind.Counterattack)old.AdvanceEvent();
            old.BeginBattlePresentation();Check(oldBattle.Presentation!.MotionClip is null,"Old pending counter saves keep their fallback without invented history");
        }
        Check(File.ReadAllBytes(retained).SequenceEqual(inputBytes),"Retained input save unchanged");
        File.WriteAllText(output,JsonSerializer.Serialize(new{Passed=true,Checks=checks,ActualRounds=expected.GetArrayLength(),CounterEvents=counters,MotionClips=clips.Count,PresentationTicks=ticks,SavedFutures=futures,MalformedRefusals=guards,SavedPcm=pcm,CaptureDirectory=directory,ExistingContentChanged=false,ExistingAudioChanged=false,OriginalCpuExecuted=false,PlayerFilesTouched=false,FullCampaignComplete=false},new JsonSerializerOptions{WriteIndented=true}));
        Console.WriteLine($"Counter presentation: {checks} checks, {counters} actual counters, {ticks} ticks, {futures} saved futures, {pcm} PCM segments, {guards} refusals.");
    }
    internal static void Probe(PcContent content,byte[] rom,string output)
    {
        var bank=content.Data.BattleArtwork!.Motion!;var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);
        var matched=new List<object>();var different=new List<object>();
        // New counter startup contexts, compared against retained normal clips.
        // This does not replay the old normal raster/PCM catalogue.
        foreach(var t in bank.Tracks.Where(t=>t.Result>=2).GroupBy(t=>(t.Effect,t.Air,t.Enemy,t.Strong)).Select(g=>g.First()).Take(80))
        {
            var projected=PcPhysicalMotionReference.Build(source,t.Effect,t.Air,t.Enemy,t.Result,t.Flags,t.Strong,graphics,counterattack:true);
            var same=JsonSerializer.Serialize(projected)==JsonSerializer.Serialize(bank.Clips[t.Clip]);
            var row=new{t.Effect,t.Air,t.Enemy,t.Result,t.Flags,t.Strong,Frames=projected.Frames.Length};
            if(same)matched.Add(row);else different.Add(row);
        }
        File.WriteAllText(output,JsonSerializer.Serialize(new{Passed=different.Count==0,Matched=matched,Different=different,OriginalCpuExecuted=false,PlayerFilesTouched=false}));
        Console.WriteLine($"Counter startup projection: {matched.Count} retained clips exact; {different.Count} different.");
    }
}
