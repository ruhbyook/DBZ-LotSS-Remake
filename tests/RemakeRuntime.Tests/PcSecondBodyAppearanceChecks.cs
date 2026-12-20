using System.Reflection;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Content.Effects;

// Real public-order branches. Pixel checkpoints include the whole239-row
// display, including portraits; no CPU, native window or audio device runs.
internal static class PcSecondBodyAppearanceChecks
{
    internal static object Run(PcContent content,string seedPath,string output,bool baseline=false)
    {
        Directory.CreateDirectory(output);
        var seedSave=File.ReadAllText(seedPath);var checks=0;var pictures=0;var futures=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidDataException(why);checks++;}
        PcSession Fixture(int random,string kind)
        {
            var g=PcSession.Restore(content,seedSave);g.State.TestAssisted=true;
            g.State.Inventory.RemoveAll(i=>i.Id==24);g.State.Ticks=(g.State.Ticks&~7L)|4;
            foreach(var p in g.State.Party){p.Hp=p.MaxHp=60000;p.Bp=50000;p.BattlePowerBackup=p.Bp;}
            g.State.Party[1].Bp=200000;g.State.Party[1].BattlePowerBackup=200000;
            g.State.Hand[0]=new(1,1,0);g.State.Hand[1]=new(1,1,0);
            var b=g.State.Battle!;b.Enemies[0].Hp=198;b.Enemies[0].Bp=149999;
            b.Enemies[0].Style=5;b.Enemies[0].Attack=b.Enemies[0].Defense=8;
            b.Enemies[1].Style=0;b.Enemies[1].Attack=b.Enemies[1].Defense=1;
            b.Enemies[1].Bp=149999;b.Enemies[1].Status=0x81;
            if(kind=="miss")
            {
                g.State.Hand[0]=new(1,8,0);g.State.Hand[1]=new(1,8,0);
                b.Enemies[0].Bp=1;b.Enemies[0].Attack=1;
            }
            if(kind=="original")b.Enemies[0].Id=49;
            if(kind=="frog")g.State.Inventory.Add(new(24,0x84));
            g.State.AttackRandom=(ushort)random;return g;
        }
        string Resources(PcSession g)=>JsonSerializer.Serialize(new{g.State.Party,g.State.StoredParty,g.State.Inventory,
            g.State.AttackRandom,g.State.DefenseRandom,g.State.Story,g.State.Battle!.Enemies});
        var rows=new List<object>();var outcomes=new List<object>();
        void Play(PcSession g,string kind,int outcome)
        {
            var b=g.State.Battle!;var index=b.Events.FindIndex(e=>e.Kind is PcBattleEventKind.BodySwitch or PcBattleEventKind.Frog);
            Check(index>=0,"Public turn lost Body Change.");var request=b.NativeSkills![index];
            Check(request.BodySwitch!.Outcome==outcome,"Wrong source outcome.");
            while(b.EventCursor<index)g.AdvanceEvent();var before=Resources(g);
            g.BeginBattlePresentation();var seenFace=false;var seenStance=false;var badFaces=0;
            for(var tick=0;g.BattlePresentationActive;tick++)
            {
                Check(tick<1600,"Body Change did not complete.");
                if(tick%48==0||tick==192||tick==624)
                {
                    var pixels=PcBattleUiRenderer.Render(g,new(PcBattleUiMode.Playback,0,0,0,0,0,[]));pictures++;
                    var p=b.Presentation!;var mem=Memory(g);var stage=mem?.ReadByte(0x15F1)??-1;
                    var display=mem?.ReadByte(0x1460)??-1;var portrait=mem?.ReadByte(0xD05)??-1;var pose=mem?.ReadByte(0x1461)&127;
                    if(request.EnemyAttacks&&request.BodySwitch.WorkingEnemy.CardId==98&&stage!=2)
                    {
                        if(display==49||portrait==49)badFaces++;
                        if(!baseline){Check(mem is not null,"Body Change used uncorrected finite graphics.");Check(display!=49&&portrait!=49,"Purple Ginyu appeared before exchange.");
                            Check(pose is not(28 or 29),"Goku incorrectly raised his Spirit Bomb arms.");}
                        seenFace|=display==98&&pose==37;seenStance|=display==98&&pose==23;
                    }
                    rows.Add(new{kind,Tick=tick,p.Frame,p.Frames,Stage=stage,Display=display,Portrait=portrait,Pose=pose});
                    if(tick is 192 or 624)
                    {
                        var name=kind+"-"+tick;var saved=g.Save();File.WriteAllText(Path.Combine(output,name+".pcsave.json"),saved);
                        File.WriteAllBytes(Path.Combine(output,name+".rgba"),pixels);
                        var restored=PcSession.Restore(content,saved);Check(restored.Save()==saved,"Saved clock changed on restore.");
                        Check(PcBattleUiRenderer.Render(restored,new(PcBattleUiMode.Playback,0,0,0,0,0,[])).SequenceEqual(pixels),"Saved complete picture changed.");
                        var peer=PcSession.Restore(content,saved);
                        for(var step=0;step<12&&peer.BattlePresentationActive;step++)
                        { Advance(peer);Advance(restored);Check(peer.Save()==restored.Save(),"Saved visual/gameplay futures differ."); }
                        futures++;
                    }
                }
                Advance(g);
            }
            Check(Resources(g)==before,"Playback changed gameplay bodies,stats,items or random state.");
            if(!baseline&&outcome==1&&request.EnemyAttacks&&request.BodySwitch.WorkingEnemy.CardId==98)
                Check(seenFace&&seenStance,"Goku stance and close-up were not shown.");
            outcomes.Add(new{kind,Outcome=outcome,BadFaces=badFaces,SeenFace=seenFace,SeenStance=seenStance});
            while(b.EventCursor<b.Events.Count)g.AdvanceEvent();
            File.WriteAllText(Path.Combine(output,kind+"-after.pcsave.json"),g.Save());
            File.WriteAllBytes(Path.Combine(output,kind+"-planning.rgba"),PcBattleUiRenderer.Render(g,new(PcBattleUiMode.Status,0,1,0,0,0,[])));pictures++;
        }
        foreach(var kind in new[]{"success","miss","frog","original"})
        {
            var expected=kind=="frog"?128:kind=="miss"?0:1;PcSession? chosen=null;
            for(var random=0;random<32;random++)
            {
                var g=Fixture(random,kind);g.CommitRound([new(0,0,0,1),new(1,1,0,1)]);
                var b=g.State.Battle!;var i=b.Events.FindIndex(e=>e.Kind is PcBattleEventKind.BodySwitch or PcBattleEventKind.Frog);
                if(i>=0&&b.NativeSkills![i].BodySwitch!.Outcome==expected){chosen=g;break;}
            }
            Check(chosen is not null,"No public-order branch seed: "+kind);Play(chosen!,kind,expected);
            if(kind=="success")
            {
                var g=chosen!;var b=g.State.Battle!;
                Check(g.State.Party[1].Id==49&&g.State.Party[1].Hp==10&&b.Enemies[0].Id==80&&b.Enemies[0].Bp==200000,
                    "SNES ten-HP recipient or full-power Vegeta body rule changed.");
                g.State.Hand[1]=new(8,8,5);foreach(var e in b.Enemies){e.Style=0;e.Attack=e.Defense=1;e.Status=0x81;}
                g.CommitRound([new(1,1,4,1)]);Play(g,"repeat",1);
            }
            Console.WriteLine("Checked Body Change branch: "+kind);
        }
        var result=new{Passed=true,Baseline=baseline,Checks=checks,Pictures=pictures,SavedFutures=futures,Outcomes=outcomes};
        File.WriteAllText(Path.Combine(output,"trace.json"),JsonSerializer.Serialize(rows,new JsonSerializerOptions{WriteIndented=true}));
        File.WriteAllText(Path.Combine(output,"checks.json"),JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return result;
    }
    private static void Advance(PcSession g)
    {if(g.NativeSelectionGate is{Kind:EffectCaptionGateKind.Confirmation or EffectCaptionGateKind.Page})g.ConfirmNativeSelection();g.TickBattlePresentation();}
    private static EffectVmMemory? Memory(PcSession g)
    {
        var p=g.State.Battle!.Presentation!;if(p.NativeHeader is{} header)return new EffectVmMemory(header.Current.Memory);
        const BindingFlags binding=BindingFlags.Instance|BindingFlags.NonPublic|BindingFlags.Public;
        object? movie=p.NativeSkill is not null?typeof(PcSession).GetMethod("ActiveNativeSelectedSkill",binding)!.Invoke(g,null)
            :typeof(PcSession).GetField("fullRasterMovie",binding)!.GetValue(g) ?? typeof(PcSession).GetField("finiteBodyAppearanceMovie",binding)!.GetValue(g);
        if(movie?.GetType().GetField("reader",binding)!.GetValue(movie) is not{} reader)return null;
        return ((EffectBattleGraphicsResidency)reader.GetType().GetMethod("CaptureResidency",binding)!.Invoke(reader,null)!).CreateMemory();
    }
}
