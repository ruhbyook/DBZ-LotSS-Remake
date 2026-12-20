using System.Reflection;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Content.Effects;

internal static class PcPurpleCometCaptionChecks
{
    internal static object Run(PcContent c,string output,bool baseline)
    {
        if(Directory.Exists(output))throw new IOException("Preserve prior comet evidence.");Directory.CreateDirectory(output);
        var checks=0;var pictures=0;var futures=0;var fitted=0;var glyphsPreserved=0;var retainedPixels=0;var planningRepairs=0;var pacingSteps=0;var observations=new List<object>();
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidDataException(why);}
        var glyphs=c.Data.BattleUi!.Glyphs.GroupBy(p=>p.Value).ToDictionary(g=>g.Key,g=>g.First().Key);
        EffectVmMemory Project(EffectVmMemory memory)
        {
            var t=typeof(PcSession).Assembly.GetType("DbzLotss.RemakeRuntime.PcPurpleCometCaptionLayout")!;
            var layout=Activator.CreateInstance(t,[c.NativeBattleGraphics!.Data])!;
            return (EffectVmMemory)t.GetMethod("DisplayMemory",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(layout,[memory])!;
        }
        if(!baseline)
        {
            var seed=JsonSerializer.Deserialize<PcSave>(File.ReadAllText("generated/qa-purple-comet-caption-20261206/baseline-v1/actor-43-tick-24.pcsave.json"))!;
            foreach(var speed in Enumerable.Range(0,5))
            {
                var m=new EffectVmMemory(seed.Battle!.Presentation!.NativeHeader!.Current.Memory.ToArray());m.WriteByte(0x1D0,speed);m.WriteByte(0x1D1,speed);var previous=Array.Empty<int>();
                var runner=new EffectBattleMessages(c.NativeBattleGraphics!.Data,m,sound:_=>{});
                for(var tick=0;;tick++)
                {
                    Check(tick<512,"All five text speeds reach the full attack title.");var raw=m.Bytes.ToArray();var shown=Project(m);Check(m.Bytes.Span.SequenceEqual(raw),"Caption projection cannot change writer state.");
                    var cells=Enumerable.Range(24*32,5*32).Where(i=>(i/32&1)==0).ToArray();var expected=cells.Where(i=>Letter(m.ReadWord(0x3000+i*2))).Select(i=>m.ReadWord(0x3000+i*2));var actual=cells.Where(i=>Letter(shown.ReadWord(0x3000+i*2))).ToArray();
                    Check(expected.SequenceEqual(actual.Select(i=>shown.ReadWord(0x3000+i*2))),"Every revealed glyph remains in its source order.");Check(actual.All(i=>i%32>=8&&i%32<25),"Every paced glyph stays inside the frame.");Check(actual.Take(previous.Length).SequenceEqual(previous),"Revealed letters never jump when Flash is still being typed.");previous=actual;pacingSteps++;
                    if((m.ReadByte(0x71B)&15) is 3 or 6)break;runner.SetInput(0,0);runner.ExecuteTick();m.WriteWord(0x4F,m.ReadWord(0x4F)+1);m.WriteWord(0x51,m.ReadWord(0x51)+1);
                }
            }
        }
        foreach(var id in new[]{43,46})
        {
            var g=Fixture(id);var b=g.State.Battle!;Check(b.Events[0].EnemyActor&&b.Events[0].Action==41,"Public round reaches Purple Comet.");
            File.WriteAllText(Path.Combine(output,$"actor-{id}-before.pcsave.json"),g.Save());var eventIndex=b.EventCursor;var sample=0;
            while(b.EventCursor==eventIndex)
            {
                if(!g.BattlePresentationActive)g.BeginBattlePresentation();
                var p=b.Presentation!;
                if(sample%24==0)
                {
                    var saved=g.Save();var image=PcBattleUiRenderer.Render(g,new(PcBattleUiMode.Playback,0,0,0,0,0,[]));Check(g.Save()==saved,"Comet drawing is read only.");
                    var rawMemory=Memory(g);var m=!baseline&&rawMemory is not null?Project(rawMemory):rawMemory;var lines=new List<string>();var bad=0;
                    if(m is not null)
                    {
                        for(var row=24;row<=28;row+=2)
                        {
                            var cells=Enumerable.Range(row*32,32).Where(i=>Letter(m.ReadWord(0x3000+i*2))).ToArray();if(cells.Length==0)continue;
                            lines.Add(string.Concat(Enumerable.Range(cells[0],cells[^1]-cells[0]+1).Select(i=>glyphs.GetValueOrDefault(m.ReadWord(0x3000+i*2)&1023," "))));bad+=cells.Count(i=>i%32>=25);
                        }
                    }
                    observations.Add(new{Actor=id,Tick=sample,Owner=p.NativeHeader is not null?"header":p.NativeSkill is not null?"movie":p.NativeResult is not null?"result":"other",Script=m?.ReadWord(0x14E4),Start=m?.ReadWord(0x721),Lines=lines,OverflowGlyphs=bad,Header=b.NativeSkills?.GetValueOrDefault(eventIndex)?.Header?.VisualId});
                    var name=$"actor-{id}-tick-{sample}";File.WriteAllBytes(Path.Combine(output,name+".rgba"),image);File.WriteAllText(Path.Combine(output,name+".pcsave.json"),saved);pictures++;
                    if(!baseline)
                    {
                        Check(bad==0,"Header,movie and damage caption stay inside their frame.");fitted++;
                        var old=Path.Combine("generated/qa-purple-comet-caption-20261206/baseline-v1",name+".pcsave.json");Check(saved==File.ReadAllText(old),"Rendering preserves the exact baseline save,writer and animation clocks.");
                        var before=File.ReadAllBytes(Path.Combine("generated/qa-purple-comet-caption-20261206/baseline-v1",name+".rgba"));
                        for(var y=0;y<239;y++)for(var x=0;x<256;x++)
                            if(!(x>=48&&x<208&&y>=167&&y<232)&&!(x>=208&&x<232&&y>=191&&y<207)){Check(before.AsSpan((y*256+x)*4,4).SequenceEqual(image.AsSpan((y*256+x)*4,4)),"Wrapping preserves the arena,actors and all portrait pixels outside the original overwritten glyphs.");retainedPixels++;}
                        if(rawMemory?.ReadWord(0x14E4)==0x36)
                        {
                            var cells=Enumerable.Range(24*32,5*32).Where(i=>(i/32&1)==0).ToArray();var expected=cells.Where(i=>Letter(rawMemory.ReadWord(0x3000+i*2))).Select(i=>rawMemory.ReadWord(0x3000+i*2)).ToArray();var actual=cells.Where(i=>Letter(m!.ReadWord(0x3000+i*2))).Select(i=>m!.ReadWord(0x3000+i*2));Check(actual.SequenceEqual(expected),"All current caption glyphs survive wrapping.");glyphsPreserved+=expected.Length;
                        }
                        var copy=PcSession.Restore(c,saved);Check(PcBattleUiRenderer.Render(copy,new(PcBattleUiMode.Playback,0,0,0,0,0,[])).SequenceEqual(image),"Saved comet caption reloads exact pixels.");copy.TickBattlePresentation();var sibling=PcSession.Restore(c,saved);sibling.TickBattlePresentation();Check(copy.Save()==sibling.Save(),"Saved comet caption future is exact.");futures++;}
                }
                Check(++sample<2000,"Comet animation and result finish.");
                if(g.NativeSelectionGate is{Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation})g.ConfirmNativeSelection();g.TickBattlePresentation();
            }
            if(!baseline)
            {
                var final=g.Save();var round=JsonSerializer.Deserialize<PcSave>(final)!;var native=round.Battle!.NativeGraphicsResidency!;
                var old=JsonSerializer.Deserialize<PcSave>(File.ReadAllText($"generated/qa-purple-comet-caption-20261206/baseline-v1/actor-{id}-tick-1032.pcsave.json"))!.Battle!.Presentation!.NativeResult!.Current;
                for(var row=23;row<=28;row++)for(var col=25;col<32;col++)
                {
                    var at=0x3000+(row*32+col)*2;native.Memory[at]=old.Memory[at];native.Memory[at+1]=old.Memory[at+1];var dest=((native.Screens[0]&0x7C)<<9)+(row*32+col)*2;var source=((old.Screens[0]&0x7C)<<9)+(row*32+col)*2;native.Vram[dest]=old.Vram[source];native.Vram[dest+1]=old.Vram[source+1];
                }
                var dirty=JsonSerializer.Serialize(round);var clean=PcSession.Restore(c,dirty);Check(clean.Save()==final,"An older completed Comet restores only the known caption residue.");planningRepairs++;File.WriteAllText(Path.Combine(output,$"actor-{id}-legacy-between-actions.pcsave.json"),dirty);
                Check(PcSession.Restore(c,final).Save()==final,"Caption completion remains canonical.");
                g.BeginBattlePresentation();var next=PcBattleUiRenderer.Render(g,new(PcBattleUiMode.Playback,0,0,0,0,0,[]));File.WriteAllBytes(Path.Combine(output,$"actor-{id}-next-action.rgba"),next);File.WriteAllText(Path.Combine(output,$"actor-{id}-next-action.pcsave.json"),g.Save());
            }
        }
        var report=new{Passed=true,Checks=checks,Pictures=pictures,FittedPictures=fitted,PacingSteps=pacingSteps,PreservedGlyphs=glyphsPreserved,RetainedPixels=retainedPixels,LegacyBetweenActionRepairs=planningRepairs,SavedFutures=futures,Cases=observations,Baseline=baseline,AssistedComponentEvidence=true,NoGameWindow=true,NoAudioDevice=true,PlayerFilesChanged=false};
        File.WriteAllText(Path.Combine(output,"report.json"),JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));return report;
        PcSession Fixture(int id)
        {
            var g=PcSession.New(c,skipOpening:true);g.State.TestAssisted=true;g.State.Map=16;g.State.X=896;g.State.Y=2048;g.State.WorldPlayerGroup=1;g.State.Party=[PcFighter.Create(c.Data,66,1,25)];
            var p=g.State.Party[0];p.Hp=p.MaxHp=60000;p.Bp=50000;g.BeginBattle(78);var index=id==46?0:1;
            foreach(var e in g.State.Battle!.Enemies){e.Hp=e.MaxHp=60000;e.Bp=50000;e.Attack=e.Defense=1;e.Style=0;}
            var actor=g.State.Battle.Enemies[index];actor.Attack=5;actor.Defense=8;actor.Style=5;
            actor.ActionCursor=(byte)Enumerable.Range(0,6).First(cursor=>{var a=actor.ToRecord(c.Data);a.ActionCursor=(byte)cursor;return PcEnemyActions.Resolve(c.Data,a,1).ActionId==41;});
            g.State.AttackRandom=1;g.State.Hand[0]=new(1,8,0);g.CommitRound([new(0,0,0,g.BattleOrderTargets(0,0,0).First())]);return g;
        }
        EffectVmMemory? Memory(PcSession g)
        {
            var p=g.State.Battle!.Presentation!;
            if(p.NativeHeader is{} header)return new(header.Current.Memory.ToArray());
            if(p.NativeResult is{} result)return new(result.Current.Memory.ToArray());
            if(p.NativeSkill is null)return null;
            var movie=(PcNativeSelectedSkillMovie?)typeof(PcSession).GetMethod("ActiveNativeSelectedSkill",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(g,null);if(movie is null)return null;
            _=movie.RenderFull(p.Frame);var reader=typeof(PcNativeSelectedSkillMovie).GetField("reader",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(movie)!;
            var player=(EffectBattleFramePlayer)reader.GetType().GetFields(BindingFlags.Instance|BindingFlags.NonPublic).Single(f=>f.FieldType==typeof(EffectBattleFramePlayer)).GetValue(reader)!;return new(player.Memory.Bytes.ToArray());
        }
        static bool Letter(int word)=>(word&0xFC00)==0x2400&&(word&1023)!=0;
    }
}
