using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;

internal static class PcTienQuadrupleChecks
{
    internal static object Run(PcContent content,byte[] rom,string output)
    {
        var root=output+".files";Directory.CreateDirectory(root);var checks=0;var pictures=0;var futures=0;var sourcePixels=0;var cases=new List<object>();
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidDataException(why);}
        int Byte(int a)=>rom[(rom.Length%0x8000)+(a>>16)*0x8000+(a&0x7FFF)];
        Check(Enumerable.Range(0,6).Select(i=>Byte(0x05B0D0+i)).SequenceEqual(new[]{0xA2,2,0,0x8E,0x22,0x14}),"Source restores the whole primary display word");
        Check(Enumerable.Range(0,6).Select(i=>Byte(0x05B0FF+i)).SequenceEqual(new[]{0xA2,0x45,1,0x8E,0x62,0x14}),"Source restores the enemy OBJ bank with 16-bit STX");
        var sourceData=new OriginalEffectData(rom);var sourceGraphics=new OriginalBattleGraphics(rom);
        string Domain(PcSession g)=>JsonSerializer.Serialize(new{g.State.Party,g.State.Battle!.Enemies,g.State.Hand,g.State.Inventory,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom,g.State.Battle.Events,g.State.Battle.Round});
        void Tick(PcSession g)
        {
            if(g.NativeSelectionGate is{Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation})g.ConfirmNativeSelection();
            if(g.State.Phase==PcPhase.Battle)g.TickBattleClock();g.TickMotionAudioRelease();g.TickBattlePresentation();
        }
        void Sample(PcSession g,string name)
        {
            var saved=g.Save();var frame=PcBattleUiRenderer.Render(g,new(PcBattleUiMode.Commands,0,0,0,0,0,[]));
            Check(g.Save()==saved,"Drawing preserves gameplay and playback state");var restored=PcSession.Restore(content,saved);Check(restored.Save()==saved,"Canonical split-attack save");
            Check(PcBattleUiRenderer.Render(restored,new(PcBattleUiMode.Commands,0,0,0,0,0,[])).AsSpan().SequenceEqual(frame),"Saved split-attack picture");
            File.WriteAllBytes(Path.Combine(root,name+".rgba"),frame);File.WriteAllText(Path.Combine(root,name+".pcsave.json"),saved);pictures++;
            Tick(g);Tick(restored);Check(g.Save()==restored.Save(),"Saved split-attack future");futures++;
        }
        void CheckEnemyPixels(PcSession g,PcBattleGraphicsResidency current)
        {
            var m=new EffectVmMemory(current.Memory);Check(m.ReadByte(0x1463)==1,"Split attack lost the enemy OBJ bank");
            var pose=m.ReadByte(0x1461)&127;var original=sourceGraphics.Load(m.ReadByte(0x1460),pose);
            Check(current.Vram.AsSpan(0x2000,original.UploadedBytes).SequenceEqual(original.Memory.Tiles.AsSpan(0,original.UploadedBytes)),"Enemy pose bitmap matches the original converted tiles");
            // Apply the observed source STX, then independently draw just the
            // original enemy. Compare every opaque enemy pixel with the game.
            m.WriteWord(0x1462,0x145);m.WriteByte(0x1461,pose|128);m.WriteWord(0x55,0);
            for(var i=0;i<512;i+=4)m.WriteByte(0x401+i,240);
            new OriginalActorDisplay(sourceData,sourceGraphics,m).ExecuteTick(2);
            var objects=m.Bytes.Slice(0x400,512).ToArray().Concat(m.Bytes.Slice(0x600,32).ToArray()).ToArray();
            var vram=(byte[])current.Vram.Clone();original.Memory.Tiles.AsSpan(0,original.UploadedBytes).CopyTo(vram.AsSpan(0x2000));
            var reference=OriginalMode0Renderer.Render(new OriginalVideoMemory(vram,current.Cgram,objects),Enumerable.Repeat(new OriginalMode0Layer(0,0),4).ToArray(),16);
            var actual=PcBattleUiRenderer.Render(g,new(PcBattleUiMode.Commands,0,0,0,0,0,[]));var matched=0;
            for(var y=0;y<167;y++)for(var x=0;x<256;x++)
            {
                var i=(y*256+x)*4;if(reference[i+3]==0)continue;
                Check(actual.AsSpan(i,4).SequenceEqual(reference.AsSpan(i,4)),$"Original enemy pixel differs at {x},{y}");matched++;
            }
            Check(matched>40,"Source comparison contains an enemy body");sourcePixels+=matched;
        }
        var caseIndex=0;
        foreach(var stars in new byte[]{2,8})foreach(var air in new[]{false,true})foreach(var knockout in new[]{false,true})
        {
            var identity=new[]{4,6,7,8}[caseIndex++%4];var action=stars==8?22:21;var name=$"action{action}-{(air?"air":"ground")}-{(knockout?"ko":"hit")}";
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Map=9;g.State.X=336;g.State.Y=896;g.State.WorldPlayerGroup=1;g.State.Flying=air;
            var t=PcFighter.Create(content.Data,11,4,20);t.Hp=t.MaxHp=1000;t.Ki=t.MaxKi=500;t.Bp=20000;g.State.Party=[t];
            var encounter=content.Data.Encounters.First(e=>e.Slots.Contains(identity));g.BeginBattle(encounter.Id);var b=g.State.Battle!;
            var target=b.Enemies.FindIndex(e=>e.Id==identity);foreach(var e in b.Enemies){e.Hp=0;e.Ki=0;}var enemy=b.Enemies[target];enemy.Hp=enemy.MaxHp=knockout?10:5000;enemy.Bp=5000;
            g.State.AttackRandom=0;g.State.Hand[0]=new(stars,8,5);Check(g.AvailableSkills(0,0).Contains(5)&&content.Data.ResolveAction(11,5,stars).ActionId==action,"Public Tien Split Kikoho order");
            g.CommitRound([new(0,0,5,target)]);b=g.State.Battle!;var attack=b.Events.First(e=>!e.EnemyActor&&e.Action==action);Check(!attack.Missed&&attack.Ko==knockout,"Public split order reaches intended outcome");
            File.WriteAllText(Path.Combine(root,name+"-round.pcsave.json"),g.Save());var domain=Domain(g);var samples=new HashSet<string>();var ticks=0;var checkedBody=false;var resultStarted=0;
            while(b.EventCursor<b.Events.Count)
            {
                var e=b.Events[b.EventCursor];g.BeginBattlePresentation();
                while(b.Presentation is{} p)
                {
                    Check(++ticks<10000,"Split round remains bounded");var sample="";
                    if(!e.EnemyActor&&e.Action==action)
                    {
                        if(p.NativeResult is{} r)
                        {
                            if(!checkedBody){CheckEnemyPixels(g,r.Current);checkedBody=true;resultStarted=ticks;sample="result-entry";}
                            if(r.Steps==18)sample="fade-or-damage";
                            if(g.NativeSelectionGate is{Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation})sample="result-visible";
                        }
                        else if(p.NativeSkill is not null&&p.Frame==300)sample="four-copies";
                    }
                    if(sample!=""&&samples.Add(sample))Sample(g,name+"-"+sample);else Tick(g);
                }
                Check(Domain(g)==domain,"Presentation never reapplies HP, Ki, cards or RNG");
            }
            Check(checkedBody&&resultStarted>300,"Enemy picture is checked after the actual split attack");Check(b.NativeGraphicsResidency is not null,"Following attacks retain native graphics");
            cases.Add(new{Action=action,Air=air,Knockout=knockout,Target=identity,Damage=attack.Damage,Ticks=ticks,ResultStarted=resultStarted,FollowingEvents=b.Events.Count-1});
        }
        var report=new{Passed=true,Scope="Eight assisted public Split Kikoho orders: both variants, ground/air, hit/KO, Saibai/Saibaman/Baimen/Grimen, subsequent events and saved pictures/futures. Source STX widths from IDA/ROM; opaque enemy pixels independently reconstructed from original pose/display. Not a whole-film/audio SNES parity or earned campaign claim.",Checks=checks,Cases=cases,Pictures=pictures,SavedFutures=futures,SourceEnemyPixels=sourcePixels,NoPlayerWrites=true,NoGameWindow=true,NoAudioDevice=true};
        File.WriteAllText(output,JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));return report;
    }
}
