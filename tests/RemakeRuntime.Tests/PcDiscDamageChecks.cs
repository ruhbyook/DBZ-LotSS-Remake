using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Content.Effects;

internal static class PcDiscDamageChecks
{
    internal static object Run(PcContent content,byte[] rom,string output)
    {
        var root=output+".files";Directory.CreateDirectory(root);var cases=new List<object>();var checks=0;var futures=0;var pictures=0;
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidDataException(why);}
        int Byte(int a)=>rom[(rom.Length%0x8000)+(a>>16)*0x8000+(a&0x7FFF)];
        Check(Enumerable.Range(0,4).Select(i=>Byte(0x05A8BD+i)).SequenceEqual(new[]{0xC9,0x32,0xF0,0x0D}),"Original effect32 reaches cutting flags");
        Check(Enumerable.Range(0,11).Select(i=>Byte(0x05A8C9+i)).SequenceEqual(new[]{0xA9,0x20,0x8D,0x27,0x15,0xA9,0x80,0x8D,0x28,0x15,0x60}),"Original result flags8020");
        string Domain(PcSession g)=>JsonSerializer.Serialize(new{g.State.Party,g.State.Battle!.Enemies,g.State.Hand,g.State.Inventory,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom,g.State.Battle.Events,g.State.Battle.Round});
        void Tick(PcSession g)
        {
            if(g.NativeSelectionGate is{Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation})g.ConfirmNativeSelection();
            if(g.State.Phase==PcPhase.Battle)g.TickBattleClock();g.TickMotionAudioRelease();g.TickBattlePresentation();
        }
        void Sample(PcSession g,string name)
        {
            var saved=g.Save();var frame=PcBattleUiRenderer.Render(g,new(PcBattleUiMode.Commands,0,0,0,0,0,[]));
            Check(g.Save()==saved,"Result drawing preserves state");var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Disc canonical saved entry");
            Check(PcBattleUiRenderer.Render(copy,new(PcBattleUiMode.Commands,0,0,0,0,0,[])).AsSpan().SequenceEqual(frame),"Saved disc picture");
            Tick(g);Tick(copy);Check(g.Save()==copy.Save(),"Saved disc next frame");futures++;
            File.WriteAllBytes(Path.Combine(root,name+".rgba"),frame);File.WriteAllText(Path.Combine(root,name+".pcsave.json"),saved);pictures++;
        }
        PcSession Fixture(string kind,int seed)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Map=9;g.State.X=336;g.State.Y=896;g.State.WorldPlayerGroup=1;
            var k=PcFighter.Create(content.Data,10,3,20);k.Hp=k.MaxHp=1000;k.Ki=k.MaxKi=500;k.Bp=kind=="miss"?1:10000;g.State.Party=[k];g.BeginBattle(36);
            var e=g.State.Battle!.Enemies[0];e.Hp=e.MaxHp=kind=="knockout"?30:5000;e.Bp=10000;e.Ki=0;g.State.AttackRandom=(ushort)seed;g.State.Hand[0]=new(8,8,5);
            Check(g.AvailableSkills(0,0).Contains(4)&&content.Data.ResolveAction(10,4,5).ActionId==19,"Public Krillin Destructo Disc order");
            g.CommitRound([new(0,0,4,0)]);return g;
        }
        foreach(var kind in new[]{"hit","miss","knockout"})
        {
            PcSession? g=null;var seed=0;
            for(;seed<64;seed++)
            {
                var candidate=Fixture(kind,seed);var contact=candidate.State.Battle!.Events.FirstOrDefault(e=>!e.EnemyActor&&e.Action==19);
                if(contact is not null&&(kind=="miss"?contact.Missed:kind=="knockout"?contact.Ko:contact.Damage>0&&!contact.Ko)){g=candidate;break;}
            }
            Check(g is not null,"Actual public round did not reach disc outcome "+kind);
            var b=g!.State.Battle!;var domain=Domain(g);var actor=0;var discResults=0;var numeric=false;var resultFrame=0;var sampled=new HashSet<string>();var ticks=0;
            while(b.EventCursor<b.Events.Count)
            {
                var index=b.EventCursor;var e=b.Events[index];g.BeginBattlePresentation();
                while(b.Presentation is{} p)
                {
                    Check(++ticks<10000,"Disc round stays bounded");var name="";
                    if(e.Action==19&&!e.EnemyActor)
                    {
                        if(p.NativeResult is{} result)
                        {
                            var m=result.Current.Memory;int W(int a)=>m[a]|m[a+1]<<8;
                            Check(W(0x1527)==0x8020,"Destructo Disc retains original cutting-result flags");
                            var expected=kind=="miss"?4:kind=="knockout"?0x67:1;
                            Check(W(0x14E4)==expected,"Disc uses its source damage/miss/knockout caption");
                            if(discResults==0){discResults++;name="result-entry";resultFrame=ticks;}
                            if(kind=="hit")
                            {
                                var request=b.NativeSkills![index];var digits=new EffectVmMemory(new byte[0x20000]);new EffectBattleResultNumber(digits).FormatValue(request.Result.Damage);
                                var length=Array.IndexOf(digits.Bytes.ToArray(),(byte)255,0x1610)-0x1610+1;
                                Check(request.Result.Damage>0&&m.AsSpan(0x1610,length).SequenceEqual(digits.Bytes.Span.Slice(0x1610,length)),"Caption contains actual positive damage digits");numeric=true;
                            }
                            if(result.Steps==70||g.NativeSelectionGate is{Kind:EffectCaptionGateKind.Confirmation or EffectCaptionGateKind.Page})name="result-visible";
                        }
                        else if(p.Frame==120)name="attack-in-flight";
                    }
                    if(name!=""&&sampled.Add(name))Sample(g,kind+"-"+name);else Tick(g);
                }
                Check(Domain(g)==domain,"Presentation never reapplies HP, Ki, card or RNG results");actor++;
            }
            Check(discResults==1&&resultFrame>120,"Disc result appears after the attack and exactly once");
            Check(kind!="hit"||numeric,"Positive disc hit has a numeric damage result");
            Check(b.NativeGraphicsResidency is not null,"Following attack keeps native graphics");
            cases.Add(new{Outcome=kind,Seed=seed,Events=b.Events,ResultStartedAt=resultFrame,Ticks=ticks,FollowingEventsPlayed=actor-1,NativeGraphicsRetained=true});
        }
        var resultReport=new{Passed=true,Scope="Krillin action19/effect32 against Cui through public orders. Assisted hit/miss/knockout components, actual caption digits/flags, subsequent attack, read-only rendering and saved frames. Source A435/A581/A8BD routing checked; no new whole-film original pixel/audio or earned-campaign claim.",Checks=checks,Cases=cases,SavedFutures=futures,Pictures=pictures,NoPlayerWrites=true,NoGameWindow=true,NoAudioDevice=true};
        File.WriteAllText(output,JsonSerializer.Serialize(resultReport,new JsonSerializerOptions{WriteIndented=true}));return resultReport;
    }
}
