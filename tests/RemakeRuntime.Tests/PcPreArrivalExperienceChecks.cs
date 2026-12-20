using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeCore.Content.Effects;

internal static class PcPreArrivalExperienceChecks
{
    internal static object Run(PcContent c,string output,bool baseline)
    {
        if(Directory.Exists(output))throw new IOException("Preserve prior EXP portrait evidence.");Directory.CreateDirectory(output);
        var checks=0;var pictures=0;var futures=0;var rounds=0;var levelPages=0;var cases=new List<object>();
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidDataException(why);}
        string Json(object o)=>JsonSerializer.Serialize(o);
        void CheckPortrait(byte[] image,int id)
        {
            var p=c.Data.BattleUi!.LeftPortraits[id];var count=0;
            for(var y=0;y<p.Height;y++)for(var x=0;x<p.Width;x++)
            {var at=(y*p.Width+x)*4;if(p.Pixels[at+3]==0)continue;var dx=32+p.OriginX+x;var dy=191+p.OriginY+y;Check(image.AsSpan((dy*256+dx)*4,4).SequenceEqual(p.Pixels.AsSpan(at,4)),"EXP page displays the active participant's complete portrait.");count++;}
            Check(count>256,"A complete portrait was checked.");
        }
        foreach(var killed in new[]{0,1})
        {
            var g=PcSession.Restore(c,File.ReadAllText("generated/qa-pre-arrival-exp-20261206/seed.pcsave.json"));g.State.TestAssisted=true;g.State.Party[0].Id=9;
            Check(g.State.Party.All(p=>p.Curve!=0)&&!g.QuestFlag(33),"Goku has not arrived for the Jeice/Burter encounter.");var bank=Json(g.State.StoredParty.Single(p=>p.Curve==0));
            g.State.Inventory=Enumerable.Range(0,24).Select(_=>new PcInventoryItem(28,0)).ToList();var before=g.State.Party.Select(p=>p.Experience).ToArray();
            foreach(var p in g.State.Party){p.Hp=p.MaxHp=60000;p.Bp=0x700000;}foreach(var e in g.State.Battle!.Enemies){e.Attack=1;e.Defense=1;e.Style=0;}g.State.Hand[0]=new(8,8,0);
            g.CommitRound([new(0,0,0,killed)]);rounds++;var b=g.State.Battle!;while(b.EventCursor<b.Events.Count)g.AdvanceEvent();
            Check(g.State.Phase==PcPhase.Victory&&b.Enemies[1-killed].Unavailable,"Public orders defeat one opponent and retain the scripted withdrawal.");
            Check(b.NativeGraphicsResidency is null,"Retained finite battle has no completed native graphics entry.");Check(g.BeginVictoryPresentation(),"Native ordinary EXP page begins.");
            for(var tick=0;g.VictoryCaptionGate is not{Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation};tick++){Check(tick<512,"EXP notice reaches its actual input gate.");g.TickVictoryPresentation();}
            var o=g.State.VictoryPresentation!;Check(o.Experience==6000,"Only the defeated Jeice/Burter grants the original 6000 EXP.");var saved=g.Save();var image=g.RenderVictoryPresentation()!;
            var portrait=o.Caption.Current.Memory[0xD01];if(!baseline)CheckPortrait(image,9);
            var name=$"duo-killed-{killed}-experience";File.WriteAllText(Path.Combine(output,name+".pcsave.json"),saved);File.WriteAllBytes(Path.Combine(output,name+".rgba"),image);pictures++;
            Check(bank==Json(g.State.StoredParty.Single(p=>p.Curve==0)),"Goku's complete stored record is unchanged before awarding EXP.");Check(g.State.Party.Select(p=>p.Experience).SequenceEqual(before),"The EXP announcement has not awarded its amount early.");
            if(!baseline)
            {
                var old=File.ReadAllText($"generated/qa-pre-arrival-exp-20261206/baseline-v1/{name}.pcsave.json");var loaded=PcSession.Restore(c,old);Check(loaded.Save()==old,"Old paused EXP notice retains its exact saved writer and gameplay state.");var corrected=loaded.RenderVictoryPresentation()!;CheckPortrait(corrected,9);Check(loaded.Save()==old,"Legacy portrait rendering is read only.");File.WriteAllBytes(Path.Combine(output,name+"-legacy.rgba"),corrected);pictures++;var twin=PcSession.Restore(c,old);loaded.TickVictoryPresentation();twin.TickVictoryPresentation();Check(loaded.Save()==twin.Save(),"Old EXP notice continues at its saved clock.");futures++;
                var copy=PcSession.Restore(c,saved);Check(copy.Save()==saved&&copy.RenderVictoryPresentation()!.SequenceEqual(image),"New saved reward resumes exact pixels and state.");futures++;
                var prior=File.ReadAllBytes($"generated/qa-pre-arrival-exp-20261206/baseline-v1/{name}.rgba");for(var y=0;y<239;y++)for(var x=0;x<256;x++)if(!(x>=16&&x<48&&y>=175&&y<207))Check(prior.AsSpan((y*256+x)*4,4).SequenceEqual(image.AsSpan((y*256+x)*4,4)),"Only the incorrect left portrait pixels change.");
            }
            var pages=new HashSet<int>();
            for(var tick=0;g.VictoryPresentationActive;tick++)
            {
                Check(tick<5000,"Native EXP and level notices complete.");var page=g.State.VictoryPresentation!;
                if(page.Page==PcVictoryPage.Level){var actor=g.State.Party[page.LevelPlayers[page.LevelCursor]];Check(actor.Curve!=0,"No absent Goku level-up notice is generated.");if(pages.Add(page.LevelCursor))levelPages++;}
                if(g.VictoryCaptionGate is{Kind:EffectCaptionGateKind.Page or EffectCaptionGateKind.Confirmation})g.ConfirmVictoryPresentation();g.TickVictoryPresentation();
                Check(bank==Json(g.State.StoredParty.Single(p=>p.Curve==0)),"Goku receives no battle EXP or levels while still stored.");
            }
            Check(g.State.Party.Select(p=>p.Experience).SequenceEqual(before.Select(x=>x+6000)),"Living present party members receive the exact reward once.");Check(g.State.Party.All(p=>p.Curve!=0)&&!g.QuestFlag(33),"EXP presentation does not bring Goku into the party.");
            Check(PcSession.Restore(c,g.Save()).Save()==g.Save(),"Completed Ginyu reward remains canonical.");futures++;
            cases.Add(new{Killed=killed,Defeated=b.Enemies[killed].Id,OriginalExperience=6000,DisplayedPortrait=portrait,ExpectedPortrait=9,StoredGokuUnchanged=true,PartyExperienceBefore=before,PartyExperienceAfter=g.State.Party.Select(p=>p.Experience).ToArray(),LevelNotices=pages.Count});
        }
        var result=new{Passed=true,Checks=checks,PublicRounds=rounds,Pictures=pictures,SavedFutures=futures,LevelNotices=levelPages,Cases=cases,Baseline=baseline,AssistedComponentEvidence=true,NoGameWindow=true,NoAudioDevice=true,NoPlayerFilesChanged=true};File.WriteAllText(Path.Combine(output,"report.json"),JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return result;
    }
}
