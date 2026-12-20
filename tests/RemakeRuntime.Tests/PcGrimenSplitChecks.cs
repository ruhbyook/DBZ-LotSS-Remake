using System.Reflection;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
internal static class PcGrimenSplitChecks
{
    internal static object Run(PcContent c,byte[] rom,string baseline,string output)
    {
        var root=output+".files";Directory.CreateDirectory(root);var checks=0;var sourcePixels=0;var pictures=0;var futures=0;var cases=new List<object>();
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidDataException(why);}
        var source=new OriginalEffectData(rom);var graphics=new OriginalBattleGraphics(rom);
        var oldBytes=File.ReadAllBytes(Path.Combine(baseline,"frame80.vram"));var expectedTien=graphics.Load(11,5);
        Check(!oldBytes.AsSpan(0,expectedTien.UploadedBytes).SequenceEqual(expectedTien.Memory.Tiles.AsSpan(0,expectedTien.UploadedBytes)),"The retained pre-fix target bitmap reproduces the reported corruption");
        foreach(var (id,curve) in new[]{(0,0),(1,1),(9,2),(10,3),(11,4),(12,5),(13,6)})foreach(var air in new[]{false,true})
        {
            var g=PcSession.New(c,skipOpening:true);g.State.TestAssisted=true;g.State.Map=9;g.State.Flying=air;
            var member=PcFighter.Create(c.Data,id,curve,20);member.Hp=member.MaxHp=60000;member.Ki=member.MaxKi=1000;member.Bp=10000;g.State.Party=[member];
            var group=c.Data.Encounters.First(e=>e.Slots.Contains(8));g.BeginBattle(group.Id);var b=g.State.Battle!;
            foreach(var e in b.Enemies){e.Hp=0;e.Ki=0;}var enemy=b.Enemies.First(e=>e.Id==8);enemy.Hp=enemy.MaxHp=60000;enemy.Ki=enemy.MaxKi=200;enemy.Bp=10000;enemy.Attack=8;enemy.Defense=8;enemy.Style=5;enemy.ActionCursor=2;enemy.Status=0;enemy.BattleRage=255;
            g.State.Hand[0]=new(1,8,0);g.State.AttackRandom=1;g.CommitRound([new(0,0,0,b.Enemies.IndexOf(enemy))]);b=g.State.Battle!;
            var at=b.Events.FindIndex(e=>e.EnemyActor&&e.Action==16);Check(at>=0,"Public Grimen round selects Split Form");
            string Domain()=>JsonSerializer.Serialize(new{g.State.Party,b.Enemies,g.State.Hand,g.State.Inventory,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom,b.Events,b.Round});
            var domain=Domain();var guard=0;var sampled=new HashSet<int>();
            void Tick(PcSession game){if(++guard>24000)throw new Exception("Bounded split round");if(game.NativeSelectionGate is{Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation})game.ConfirmNativeSelection();game.TickBattleClock();game.TickMotionAudioRelease();game.TickBattlePresentation();}
            while(b.EventCursor<b.Events.Count)
            {
                var eventIndex=b.EventCursor;g.BeginBattlePresentation();
                while(g.BattlePresentationActive)
                {
                    if(eventIndex==at&&b.Presentation?.NativeSkill is{} playback&&b.Presentation.Frame is 80 or 96&&sampled.Add(b.Presentation.Frame))
                    {
                        var frame=b.Presentation.Frame;var saved=g.Save();var actual=PcBattleUiRenderer.Render(g,new(PcBattleUiMode.Commands,0,0,0,0,0,[]));
                        var movie=(PcNativeSelectedSkillMovie)typeof(PcSession).GetMethod("ActiveNativeSelectedSkill",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(g,null)!;_ = movie.RenderFull(frame);
                        var reader=typeof(PcNativeSelectedSkillMovie).GetField("reader",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(movie)!;
                        var r=PcBattleGraphicsResidency.Capture("",(EffectBattleGraphicsResidency)reader.GetType().GetMethod("CaptureResidency")!.Invoke(reader,null)!);var m=new EffectVmMemory(r.Memory);
                        Check(m.ReadByte(0x1420)==id&&(m.ReadByte(0x1421)&127)==5&&m.ReadWord(0x1426)==0x5F,"Target reappears in its source standing pose before the two-copy attack");
                        var pose=graphics.Load(id,5);Check(pose.UploadedBytes>0&&r.Vram.AsSpan(0,pose.UploadedBytes).SequenceEqual(pose.Memory.Tiles.AsSpan(0,pose.UploadedBytes)),"Reappearing target uses its original pose bitmap, not the shared split-effect scratch");
                        // Independently decode and draw only the original target. The
                        // reference shares the retained palette but no native upload helper.
                        m.WriteByte(0x1421,0x85);m.WriteWord(0x55,0);for(var n=0;n<512;n+=4)m.WriteByte(0x401+n,240);
                        new OriginalActorDisplay(source,graphics,m).ExecuteTick(0);
                        var oam=m.Bytes.Slice(0x400,544).ToArray();var vram=(byte[])r.Vram.Clone();pose.Memory.Tiles.AsSpan(0,pose.UploadedBytes).CopyTo(vram);
                        var reference=OriginalMode0Renderer.Render(new OriginalVideoMemory(vram,r.Cgram,oam),Enumerable.Repeat(new OriginalMode0Layer(0,0),4).ToArray(),16,0,opaqueBackdrop:false);
                        var counted=0;for(var pixel=0;pixel<256*167;pixel++){var offset=pixel*4;if(reference[offset+3]==0)continue;Check(reference.AsSpan(offset,4).SequenceEqual(actual.AsSpan(offset,4)),"Original target pixels survive the split transition");sourcePixels++;counted++;}Check(counted>50,"Original target pixel witness is nonempty");
                        Check(g.Save()==saved,"Drawing leaves gameplay and movie state untouched");var restored=PcSession.Restore(c,saved);Check(restored.Save()==saved,"Canonical split-frame restore");Check(PcBattleUiRenderer.Render(restored,new(PcBattleUiMode.Commands,0,0,0,0,0,[])).SequenceEqual(actual),"Saved split-frame picture remains exact");
                        var stem=$"actor{id}-{(air?"air":"ground")}-frame{frame}";File.WriteAllBytes(Path.Combine(root,stem+".rgba"),actual);File.WriteAllText(Path.Combine(root,stem+".pcsave.json"),saved);pictures++;
                        Tick(g);Tick(restored);Check(g.Save()==restored.Save(),"Saved split-frame future remains exact");futures++;
                    }
                    else Tick(g);
                }
                Check(Domain()==domain,"Split playback and following attacks do not reapply HP,Ki,cards or RNG");
            }
            Check(sampled.SetEquals(new[]{80,96}),"Both reported opening-pose frames are checked");cases.Add(new{Actor=id,Air=air,Frames=sampled.Order().ToArray(),FollowingEvents=b.Events.Count-at-1});
        }
        var report=new{Passed=true,Checks=checks,Cases=cases,SourceTargetPixels=sourcePixels,Pictures=pictures,ExactSavedFutures=futures,BaselineCorruptionReproduced=true,AssistedPublicRounds=true,NoGameWindow=true,NoAudioDevice=true,NoPlayerWrites=true,WholeFilmHardwareParityClaimed=false};File.WriteAllText(output,JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));return report;
    }

    internal static object Probe(PcContent c,string output)
    {
        var folder=output+".files";Directory.CreateDirectory(folder);
        var g=PcSession.New(c,skipOpening:true);g.State.TestAssisted=true;g.State.Map=9;
        var member=PcFighter.Create(c.Data,11,4,20);member.Hp=member.MaxHp=60000;member.Ki=member.MaxKi=1000;member.Bp=10000;g.State.Party=[member];
        var group=c.Data.Encounters.First(e=>e.Slots.Contains(8));g.BeginBattle(group.Id);var b=g.State.Battle!;
        foreach(var e in b.Enemies){e.Hp=0;e.Ki=0;}var enemy=b.Enemies.First(e=>e.Id==8);enemy.Hp=enemy.MaxHp=60000;enemy.Ki=enemy.MaxKi=200;enemy.Bp=10000;enemy.Attack=8;enemy.Defense=8;enemy.Style=5;enemy.ActionCursor=2;enemy.Status=0;enemy.BattleRage=255;
        g.State.Hand[0]=new(1,8,0);g.State.AttackRandom=1;g.CommitRound([new(0,0,0,b.Enemies.IndexOf(enemy))]);b=g.State.Battle!;
        File.WriteAllText(Path.Combine(folder,"round.pcsave.json"),g.Save());
        var at=b.Events.FindIndex(e=>e.EnemyActor&&e.Action==16);if(at<0)throw new Exception("No Grimen split event: "+JsonSerializer.Serialize(b.Events));
        var guard=0;void Tick(){if(++guard>12000)throw new Exception("Bounded split probe");if(g.NativeSelectionGate is{Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation})g.ConfirmNativeSelection();g.TickBattleClock();g.TickMotionAudioRelease();g.TickBattlePresentation();}
        while(b.EventCursor<at){g.BeginBattlePresentation();while(g.BattlePresentationActive)Tick();}
        g.BeginBattlePresentation();while(g.BattlePresentationActive&&b.Presentation?.NativeSkill is null)Tick();File.WriteAllText(Path.Combine(folder,"entry.pcsave.json"),g.Save());if(b.Presentation?.NativeSkill is null)throw new Exception("Split is not native: "+g.NativeGraphicsUnavailableReason);
        var movie=(PcNativeSelectedSkillMovie)typeof(PcSession).GetMethod("ActiveNativeSelectedSkill",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(g,null)!;
        var rows=new List<object>();
        for(var frame=0;frame<Math.Min(movie.Frames,120);frame++)
        {
            var pixels=movie.RenderFull(frame).Pixels;
            var reader=typeof(PcNativeSelectedSkillMovie).GetField("reader",BindingFlags.Instance|BindingFlags.NonPublic)!.GetValue(movie)!;
            var r=PcBattleGraphicsResidency.Capture("",(EffectBattleGraphicsResidency)reader.GetType().GetMethod("CaptureResidency")!.Invoke(reader,null)!);var m=new EffectVmMemory(r.Memory);
            rows.Add(new{Frame=frame,Effect=m.ReadByte(0xB7),Phase=m.ReadByte(0xB0),Primary=Convert.ToHexString(r.Memory.AsSpan(0x1420,10)),Enemy=Convert.ToHexString(r.Memory.AsSpan(0x1460,10)),Copies=Convert.ToHexString(r.Memory.AsSpan(0x1480,10)),Cursor=m.ReadWord(0x140F),OtherCursor=m.ReadWord(0x144F),Main=m.ReadByte(0xB3),Objects=m.ReadByte(0xAE)});
            if(frame<64||frame%16==0)File.WriteAllBytes(Path.Combine(folder,$"frame{frame}.rgba"),pixels);
            if(frame is 0 or 1 or 2 or 3 or 8 or 16 or 24 or 32 or 48 or 64 or 76 or 77 or 78 or 79 or 80 or 96 or 106 or 107 or 108){File.WriteAllBytes(Path.Combine(folder,$"frame{frame}.memory"),r.Memory);File.WriteAllBytes(Path.Combine(folder,$"frame{frame}.vram"),r.Vram);File.WriteAllBytes(Path.Combine(folder,$"frame{frame}.oam"),r.Oam);}
        }
        var result=new{Passed=true,AssistedFixture=true,Frames=movie.Frames,Request=b.NativeSkills![at],Rows=rows,NoPlayerWrites=true,NoGameWindow=true,NoAudioDevice=true};File.WriteAllText(output,JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return new{Passed=true,Frames=movie.Frames,ProbeFrames=rows.Count,Request=b.NativeSkills![at]};
    }
}
