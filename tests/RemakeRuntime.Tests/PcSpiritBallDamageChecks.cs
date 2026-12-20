using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;

internal static class PcSpiritBallDamageChecks
{
    internal static object Run(PcContent content,byte[] rom,string output)
    {
        var root=output+".files";Directory.CreateDirectory(root);var cases=new List<object>();var checks=0;var futures=0;var pictures=0;
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidDataException(why);}
        int Byte(int a)=>rom[(rom.Length%0x8000)+(a>>16)*0x8000+(a&0x7FFF)];
        Check(Enumerable.Range(0,8).Select(i=>Byte(0x05A5DD+i)).SequenceEqual(new[]{0xC9,0x36,0xF0,0x0F,0xC9,0x37,0xF0,0x0B}),"Original Sokidan sizes reach the shared flag20 hook");
        Check(Enumerable.Range(0,7).Select(i=>Byte(0x05A5F0+i)).SequenceEqual(new[]{0xA2,0x20,0,0x8E,0x27,0x15,0x60}),"Original Sokidan hook returns normally after setting flag20");
        var source=new OriginalEffectData(rom);
        string Domain(PcSession g)=>JsonSerializer.Serialize(new{g.State.Party,g.State.Battle!.Enemies,g.State.Hand,g.State.Inventory,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom,g.State.Battle.Events,g.State.Battle.Round});
        void Tick(PcSession g)
        {
            if(g.NativeSelectionGate is{Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation})g.ConfirmNativeSelection();
            if(g.State.Phase==PcPhase.Battle)g.TickBattleClock();g.TickMotionAudioRelease();g.TickBattlePresentation();
        }
        void Sample(PcSession g,string name)
        {
            var saved=g.Save();var frame=PcBattleUiRenderer.Render(g,new(PcBattleUiMode.Commands,0,0,0,0,0,[]));
            Check(g.Save()==saved,"Result drawing preserves state");var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Spirit Ball canonical saved entry");
            Check(PcBattleUiRenderer.Render(copy,new(PcBattleUiMode.Commands,0,0,0,0,0,[])).AsSpan().SequenceEqual(frame),"Saved Spirit Ball picture");
            File.WriteAllBytes(Path.Combine(root,name+".rgba"),frame);File.WriteAllText(Path.Combine(root,name+".pcsave.json"),saved);pictures++;
            Tick(g);Tick(copy);Check(g.Save()==copy.Save(),"Saved Spirit Ball next frame");futures++;
        }
        PcSession Fixture(string kind,int seed,byte stars,bool air)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Map=9;g.State.X=336;g.State.Y=896;g.State.WorldPlayerGroup=1;g.State.Flying=air;
            var y=PcFighter.Create(content.Data,12,5,20);y.Hp=y.MaxHp=1000;y.Ki=y.MaxKi=500;y.Bp=kind=="miss"?3000:10000;g.State.Party=[y];g.BeginBattle(36);
            var e=g.State.Battle!.Enemies[0];e.Hp=e.MaxHp=kind=="knockout"?30:5000;e.Bp=10000;e.Ki=0;g.State.AttackRandom=(ushort)seed;g.State.Hand[0]=new(stars,8,5);
            Check(g.AvailableSkills(0,0).Contains(2)&&content.Data.ResolveAction(12,2,stars).ActionId==(stars==8?24:23),"Public Yamcha Spirit Ball order");
            g.CommitRound([new(0,0,2,0)]);return g;
        }
        foreach(var stars in new byte[]{2,8})foreach(var air in new[]{false,true})foreach(var kind in new[]{"hit","miss","knockout"})
        {
            if(air&&kind!="hit")continue;
            var action=stars==8?24:23;var prefix=$"action{action}-{(air?"air":"ground")}-{kind}";PcSession? g=null;var seed=0;
            for(;seed<64;seed++)
            {
                var candidate=Fixture(kind,seed,stars,air);var contact=candidate.State.Battle!.Events.FirstOrDefault(e=>!e.EnemyActor&&e.Action==action);
                if(contact is not null&&(kind=="miss"?contact.Missed:kind=="knockout"?contact.Ko:contact.Damage>0&&!contact.Ko)){g=candidate;break;}
            }
            Check(g is not null,"Public round did not reach Spirit Ball outcome "+prefix);
            var b=g!.State.Battle!;File.WriteAllText(Path.Combine(root,prefix+"-round.pcsave.json"),g.Save());var domain=Domain(g);var actor=0;var results=0;var numeric=false;var resultFrame=0;var lastMovieTick=0;var sampled=new HashSet<string>();var ticks=0;
            while(b.EventCursor<b.Events.Count)
            {
                var index=b.EventCursor;var e=b.Events[index];g.BeginBattlePresentation();
                while(b.Presentation is{} p)
                {
                    Check(++ticks<10000,"Spirit Ball round stays bounded");var name="";
                    if(e.Action==action&&!e.EnemyActor)
                    {
                        if(p.NativeResult is{} result)
                        {
                            var m=result.Current.Memory;int W(int a)=>m[a]|m[a+1]<<8;
                            Check(W(0x1527)==0x20,"Spirit Ball retains the original flag20 without the disc cutting flag");
                            var request=b.NativeSkills![index];
                            if(results==0)
                            {
                                var original=new EffectVmMemory(new byte[0x20000]);original.WriteByte(0xB7,request.Effect);original.WriteByte(0x1401,12);original.WriteByte(0x1420,12);original.WriteByte(0x1441,24);original.WriteByte(0x1460,24);
                                original.WriteByte(0x1440,0x40);original.WriteWord(0x1443,kind=="knockout"?30:5000);original.WriteByte(0x14CC,request.Result.Hits);original.WriteByte(0x14CD,request.Result.Rank);original.WriteWord(0x14CF,request.Result.Damage);original.WriteByte(0x14D1,request.Result.Damage>>16);
                                var expected=new OriginalBattleResultApplication(source,original).Apply();
                                Check(W(0x14E4)==expected&&W(0x1443)==original.ReadWord(0x1443)&&W(0x1527)==original.ReadWord(0x1527),"Caption, private HP and flags match original result application");
                                results++;name="result-entry";resultFrame=ticks;
                            }
                            var message=kind=="miss"?4:kind=="knockout"?0x67:1;Check(W(0x14E4)==message,"Spirit Ball uses its source damage/miss/defeat caption");
                            if(kind=="hit")
                            {
                                var digits=new EffectVmMemory(new byte[0x20000]);new EffectBattleResultNumber(digits).FormatValue(request.Result.Damage);
                                var length=Array.IndexOf(digits.Bytes.ToArray(),(byte)255,0x1610)-0x1610+1;
                                Check(request.Result.Damage>0&&m.AsSpan(0x1610,length).SequenceEqual(digits.Bytes.Span.Slice(0x1610,length)),"Caption contains actual positive Spirit Ball damage digits");numeric=true;
                            }
                            if(result.Steps==70||g.NativeSelectionGate is{Kind:EffectCaptionGateKind.Confirmation or EffectCaptionGateKind.Page})name="result-visible";
                        }
                        else if(p.NativeSkill is not null){lastMovieTick=ticks;if(p.Frame==120)name="attack-in-flight";}
                    }
                    if(name!=""&&sampled.Add(name))Sample(g,prefix+"-"+name);else Tick(g);
                }
                Check(Domain(g)==domain,"Presentation never reapplies HP, Ki, card or RNG results");actor++;
            }
            Check(results==1&&lastMovieTick>120&&resultFrame>lastMovieTick,"Spirit Ball result follows the completed movie exactly once");
            Check(kind!="hit"||numeric,"Positive Spirit Ball hit has a numeric damage result");Check(b.NativeGraphicsResidency is not null,"Following attack keeps native graphics");
            cases.Add(new{Action=action,Air=air,Outcome=kind,Seed=seed,Events=b.Events,ResultStartedAt=resultFrame,LastMovieTick=lastMovieTick,Ticks=ticks,FollowingEventsPlayed=actor-1,NativeGraphicsRetained=true});
        }
        var report=new{Passed=true,Scope="Yamcha actions23/24 effects36/37 against Cui through public orders. Assisted ground hit/miss/KO and air hit, actual damage digits/flags, original result application, subsequent attacks and saved frames. Source A435/A5DD fallthrough checked; no new whole-film original pixel/audio or earned-campaign claim.",Checks=checks,Cases=cases,SavedFutures=futures,Pictures=pictures,NoPlayerWrites=true,NoGameWindow=true,NoAudioDevice=true};
        File.WriteAllText(output,JsonSerializer.Serialize(report,new JsonSerializerOptions{WriteIndented=true}));return report;
    }
}
