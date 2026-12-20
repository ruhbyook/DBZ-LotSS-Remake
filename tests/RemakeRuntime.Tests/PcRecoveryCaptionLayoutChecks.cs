using System.Reflection;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;

internal static class PcRecoveryCaptionLayoutChecks
{
    public static object Run(PcContent content,string output,bool baseline)
    {
        if(Directory.Exists(output))throw new IOException("Preserve previous recovery caption evidence.");
        Directory.CreateDirectory(output);var checks=0;var pictures=0;var futures=0;var overflows=0;var cases=new List<object>();
        var display=typeof(PcSession).GetMethod("RecoveryCaptionDisplayGraphics",BindingFlags.Instance|BindingFlags.NonPublic);var retainedPixels=0;var preservedGlyphs=0;var changedPictures=0;
        var glyphs=content.Data.BattleUi!.Glyphs.GroupBy(p=>p.Value).ToDictionary(g=>g.Key,g=>g.First().Key);
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidDataException(why);}
        var identities=new[]{(0,0),(9,1),(15,7)};
        foreach(var speed in Enumerable.Range(0,5))foreach(var (actor,curve) in identities)
        {
            var g=Fixture(actor,curve,speed,false);Run(g,$"actor-{actor}-speed-{speed}");
        }
        Run(Fixture(15,7,2,true),"queued-saiyans");
        var report=new{Passed=true,Checks=checks,RetainedPixels=retainedPixels,PreservedGlyphs=preservedGlyphs,ChangedPictures=changedPictures,Pictures=pictures,SavedFutures=futures,OverflowCases=overflows,Cases=cases,Baseline=baseline,TestAssisted=true,EarnedCampaignEvidence=false,NoGameWindow=true,NoAudioDevice=true,PlayerFilesTouched=false};
        File.WriteAllText(Path.Combine(output,"report.json"),JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));return report;

        PcSession Fixture(int actor,int curve,int speed,bool group)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Map=9;g.State.WorldPlayerGroup=1;
            g.State.Party=group?identities.Select(a=>PcFighter.Create(content.Data,a.Item1,a.Item2,20)).ToList():[PcFighter.Create(content.Data,actor,curve,20)];
            foreach(var p in g.State.Party){p.Hp=5;p.Ki=3;}
            var item=group?14:8;g.State.Inventory=[new(item,content.Data.Items.Single(i=>i.Id==item).Attributes)];g.SetTextSpeed(speed);g.BeginBattle(36);
            g.BeginBattleRecovery(0,group?-1:0);return g;
        }
        void Run(PcSession g,string label)
        {
            var previous=new Dictionary<(PcBattleRecoveryPhase,int),int[]>();
            var pages=0;var samples=0;var gates=new HashSet<(PcBattleRecoveryPhase,int,int)>();
            for(var tick=0;g.BattleRecoveryActive;tick++)
            {
                Check(tick<3000,"Critical recovery captions and following level notice finish.");
                var n=g.State.BattleRecovery!;
                if(n.Native is{} native)
                {
                    var m=new EffectVmMemory(native.Memory.ToArray());var gate=g.BattleRecoveryGate is not null;var complete=(m.ReadByte(0x71B)&15) is 2 or 3 or 6;
                    if((tick%24==0&&samples<5)||complete)
                    {
                        if(complete&&!gates.Add((n.Phase,n.GrowthCursor,m.ReadWord(0x14E4)))){g.TickBattleRecovery(confirm:gate);continue;}
                        var shown=baseline?m:((EffectBattleGraphicsResidency)display!.Invoke(g,[n])!).CreateMemory();
                        var text=new List<string>();var bad=0;var first=m.ReadWord(0x721)/2;var rows=new List<int[]>();
                        for(var y=first/32;y<30;y+=2)
                        {
                            var cells=Enumerable.Range(y*32,32).Where(i=>Letter(shown.ReadWord(0x3000+i*2))).ToArray();if(cells.Length==0)continue;rows.Add(cells);
                            text.Add(string.Concat(Enumerable.Range(cells[0],cells[^1]-cells[0]+1).Select(i=>glyphs.GetValueOrDefault(shown.ReadWord(0x3000+i*2)&1023," "))));bad+=cells.Count(i=>i%32>=25||i%32<first%32);
                        }
                        if(complete){pages++;cases.Add(new{Label=label,Phase=n.Phase.ToString(),n.GrowthCursor,Window=m.ReadByte(0xD66),Script=m.ReadWord(0x14E4),First=first,Lines=text,OverflowGlyphs=bad});if(bad>0)overflows++;}
                        var saved=g.Save();var image=g.RenderBattleRecoveryGraphics()!;Check(saved==g.Save(),"Drawing recovery text is read only.");
                        var name=label+"-"+samples++;File.WriteAllBytes(Path.Combine(output,name+".rgba"),image);File.WriteAllText(Path.Combine(output,name+".pcsave.json"),saved);pictures++;
                        if(!baseline)
                        {
                            Check(bad==0,"Recovery text stays inside its native caption border.");
                            for(var row=23;row<=28;row++)for(var column=25;column<32;column++)
                            {
                                var i=row*32+column;if(Letter(m.ReadWord(0x3000+i*2)))Check(shown.ReadWord(0x3000+i*2)==(column==25?0x2836:0x3D40),"Old overflow is replaced with the original border or lower-panel background tile.");
                            }
                            for(var y=175;y<232;y++)for(var x=208;x<224;x++)Check(image.AsSpan((y*256+x)*4,4).SequenceEqual(image.AsSpan((y*256+240)*4,4)),"No coloured tile or stale letter remains outside the caption.");
                            var actual=Enumerable.Range(24*32,5*32).Where(i=>(i/32&1)==0&&Letter(shown.ReadWord(0x3000+i*2))).ToArray();
                            if(n.Phase==PcBattleRecoveryPhase.Power&&(m.ReadByte(0x71B)&15)!=0)
                            {
                                var expected=Enumerable.Range(24*32,5*32).Where(i=>(i/32&1)==0&&Letter(m.ReadWord(0x3000+i*2))).Select(i=>m.ReadWord(0x3000+i*2)).ToArray();
                                Check(actual.Select(i=>shown.ReadWord(0x3000+i*2)).SequenceEqual(expected),"Wrapping retains all original revealed glyphs in order.");preservedGlyphs+=expected.Length;
                                var key=(n.Phase,n.GrowthCursor);if(previous.TryGetValue(key,out var prior))Check(actual.Take(prior.Length).SequenceEqual(prior),"Revealed power-up letters keep their position.");previous[key]=actual;
                            }
                            var old=Path.Combine("generated/qa-recovery-caption-20261206/baseline-v2",name+".rgba");var oldSave=Path.ChangeExtension(old,"pcsave.json");
                            Check(File.ReadAllText(oldSave)==saved,"Presentation fix preserves the exact baseline save and native text clocks.");
                            var priorImage=File.ReadAllBytes(old);if(!image.SequenceEqual(priorImage))changedPictures++;
                            for(var y=0;y<239;y++)for(var x=0;x<256;x++)
                                if(y<167||x<48||x>=224||y>=232){Check(image.AsSpan((y*256+x)*4,4).SequenceEqual(priorImage.AsSpan((y*256+x)*4,4)),"Caption wrapping preserves the actor, aura, portrait and arena pixels.");retainedPixels++;}

                            var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Saved recovery caption is canonical.");Check(copy.RenderBattleRecoveryGraphics()!.SequenceEqual(image),"A partly revealed recovery caption reloads exact pixels.");copy.TickBattleRecovery(confirm:gate);var sibling=PcSession.Restore(content,saved);sibling.TickBattleRecovery(confirm:gate);Check(copy.Save()==sibling.Save(),"Caption acknowledgement and lettering have exact saved futures.");futures++;
                        }
                    }
                }
                g.TickBattleRecovery(confirm:g.BattleRecoveryGate is not null);
            }
            Check(pages>=2,"Power-up and neighbouring level notices were exercised.");Check(g.State.Inventory.Count==0,"Healing card is consumed once.");
            var final=g.Save();if(!baseline)Check(File.ReadAllText(Path.Combine("generated/qa-recovery-caption-20261206/baseline-v2",label+"-completed.pcsave.json"))==final,"Completed healing, BP, level, inventory, RNG and clocks exactly match the baseline.");
            File.WriteAllText(Path.Combine(output,label+"-completed.pcsave.json"),final);
        }
        static bool Letter(int word)=>(word&0xFC00)==0x2400&&(word&1023)!=0;
    }
}
