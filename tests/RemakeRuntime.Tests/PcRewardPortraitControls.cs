using System.Reflection;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Content.Effects;

internal static class PcRewardPortraitControls
{
    internal static object Run(PcContent c,string output)
    {
        if(Directory.Exists(output))throw new IOException("Preserve prior reward controls.");Directory.CreateDirectory(output);
        var checks=0;var pictures=0;var futures=0;var rounds=0;var cases=new List<object>();
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidDataException(why);}
        string Json(object o)=>JsonSerializer.Serialize(o);
        void Portrait(PcSession g,int identity,string name)
        {
            var saved=g.Save();var image=g.RenderVictoryPresentation()!;Check(g.Save()==saved,"Reward portrait rendering does not change the writer or gameplay.");var p=c.Data.BattleUi!.LeftPortraits[identity];
            for(var y=0;y<p.Height;y++)for(var x=0;x<p.Width;x++){var at=(y*p.Width+x)*4;if(p.Pixels[at+3]==0)continue;Check(image.AsSpan(((191+p.OriginY+y)*256+32+p.OriginX+x)*4,4).SequenceEqual(p.Pixels.AsSpan(at,4)),"The complete selected reward portrait is correct.");}
            File.WriteAllText(Path.Combine(output,name+".pcsave.json"),saved);File.WriteAllBytes(Path.Combine(output,name+".rgba"),image);pictures++;
            var copy=PcSession.Restore(c,saved);Check(copy.Save()==saved&&copy.RenderVictoryPresentation()!.SequenceEqual(image),"A saved reward control restores exact state and pixels.");futures++;
        }
        void Gate(PcSession g)
        {for(var tick=0;g.VictoryCaptionGate is not{Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation};tick++){Check(tick<1000,"Reward control reaches its native input gate.");g.TickVictoryPresentation();}}
        void Finish(PcSession g)
        {for(var tick=0;g.VictoryPresentationActive;tick++){Check(tick<5000,"Reward controls return to field control.");if(g.VictoryCaptionGate is{Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation})g.ConfirmVictoryPresentation();g.TickVictoryPresentation();}}
        foreach(var mode in new[]{"krillin-item","goku-present","retained-portrait"})
        {
            var present=mode=="goku-present";var g=PcSession.New(c,skipOpening:true);g.State.TestAssisted=true;g.State.Map=9;g.State.X=336;g.State.Y=896;g.State.WorldPlayerGroup=present?0:1;
            g.State.Party=present?[PcFighter.Create(c.Data,0,0,36),PcFighter.Create(c.Data,9,1,20)]:[PcFighter.Create(c.Data,9,1,20),PcFighter.Create(c.Data,10,3,20)];
            g.State.StoredParty=[PcFighter.Create(c.Data,57,0,36)];var bank=Json(g.State.StoredParty.Single());var before=g.State.Party.Select(p=>p.Experience).ToArray();
            g.State.Inventory=mode=="krillin-item"?[]:Enumerable.Range(0,24).Select(_=>new PcInventoryItem(28,0)).ToList();g.BeginBattle(36);
            foreach(var p in g.State.Party){p.Hp=p.MaxHp=60000;p.Bp=0x700000;}foreach(var e in g.State.Battle!.Enemies){e.Hp=1;e.Bp=1;e.Ki=0;e.Attack=e.Defense=1;e.Style=0;}g.State.Hand[0]=new(8,8,0);
            var actor=mode=="krillin-item"?1:0;g.CommitRound([new(actor,0,0,g.BattleOrderTargets(actor,0,0).First())]);rounds++;var b=g.State.Battle!;while(b.EventCursor<b.Events.Count)g.AdvanceEvent();Check(g.State.Phase==PcPhase.Victory,"Public control round defeats Cui.");
            if(mode=="retained-portrait")
            {
                var input=(EffectOrdinarySkillInput)typeof(PcSession).GetMethod("VictoryGraphicsInput",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(g,[b,false])!;var graphics=EffectBattleEntryInitializer.Initialize(c.NativeBattleGraphics!.Data,input);var m=graphics.CreateMemory();m.WriteByte(0xD01,10);
                b.NativeGraphicsResidency=PcBattleGraphicsResidency.Capture(c.Data.NativeBattleGraphics!.Sha256,new(m.Bytes.Span,graphics.CreateVideo(),graphics.CopyScreens(),graphics.CopyTiles()));
                b.NativeGraphicsResidencyUnavailable=null;
            }
            Check(g.BeginVictoryPresentation(),"Reward control opens native EXP.");Gate(g);Check(g.State.VictoryPresentation!.Experience==1500,"Cui's stock 1500 EXP reward is retained.");var expected=present?0:10;Portrait(g,expected,mode+"-experience");
            if(mode=="krillin-item")
            {
                for(var tick=0;g.State.VictoryPresentation!.Page!=PcVictoryPage.Item;tick++){Check(tick<1000,"EXP proceeds to its real item receipt.");if(g.VictoryCaptionGate is{Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation})g.ConfirmVictoryPresentation();g.TickVictoryPresentation();}
                Gate(g);Portrait(g,10,mode+"-item");Check(g.State.Party.Select(p=>p.Experience).SequenceEqual(before),"Item receipt has not awarded EXP prematurely.");
                var original=g.Save();var memory=g.State.VictoryPresentation!.Caption.Current.Memory.ToArray();var originalBytes=Convert.ToBase64String(memory);memory[0xD01]=0;
                // Preserve byte-array JSON spelling; a generic JSON string writer
                // otherwise escapes base64 plus signs and changes only its text.
                var token="\"Memory\":\""+originalBytes+"\"";Check(original.Contains(token),"Legacy item fixture retains native byte-array JSON.");
                var legacy=original.Replace(token,"\"Memory\":\""+Convert.ToBase64String(memory)+"\"");
                var loaded=PcSession.Restore(c,legacy);Check(loaded.Save()==legacy,"A legacy bootstrap portrait changes no saved receipt state.");Portrait(loaded,10,mode+"-legacy-item");Check(loaded.Save()==legacy,"Legacy item portrait remains display only.");var copy=PcSession.Restore(c,legacy);loaded.TickVictoryPresentation();copy.TickVictoryPresentation();Check(copy.Save()==loaded.Save(),"Legacy item future retains its original clock.");futures++;
                Finish(loaded);Check(loaded.State.Party.Select(p=>p.Experience).SequenceEqual(before.Select(x=>x+1500))&&Json(loaded.State.StoredParty.Single())==bank,"Legacy item receipt awards once to present allies and leaves stored Goku unchanged.");
            }
            Finish(g);Check(g.State.Party.Select(p=>p.Experience).SequenceEqual(before.Select(x=>x+1500)),"The full original reward goes once to living present players.");if(!present)Check(Json(g.State.StoredParty.Single())==bank,"Goku's stored record stays unchanged in another ordinary battle.");else Check(g.State.Party[0].Experience==before[0]+1500,"Goku receives ordinary EXP once he is actually present.");
            cases.Add(new{Mode=mode,Actor=actor,ExpectedPortrait=expected,Experience=1500,GokuPresent=present});
        }
        var result=new{Passed=true,Checks=checks,PublicRounds=rounds,Pictures=pictures,SavedFutures=futures,Cases=cases,AssistedComponentEvidence=true,NoGameWindow=true,NoAudioDevice=true,NoPlayerFilesChanged=true};File.WriteAllText(Path.Combine(output,"report.json"),JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return result;
    }
}
