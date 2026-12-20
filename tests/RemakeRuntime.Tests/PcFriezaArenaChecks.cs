using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcFriezaArenaChecks
{
    internal static object Run(PcContent content,string legacyPath,string thirdEntry)
    {
        var checks=0;var futures=0;var moves=0;var rasters=0;var rounds=0;var ticks=0;var pages=0;
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidOperationException(why);}
        string Json(object? value)=>JsonSerializer.Serialize(value);
        string Hash(string path)=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path)));
        void Step(PcSession g,Action<PcSession> action)
        {
            var save=g.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Canonical source-arena save");
            action(g);action(copy);Check(g.Save()==copy.Save(),"Exact saved source-arena continuation");
            Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"Source-arena successor remains canonical");futures++;
        }
        void TerrainMismatch(int map,int x,int y)
        {
            var terrain=content.Data.Map(map).TerrainAt(x,y);var art=content.Data.BattleArtwork!;
            Check(terrain==0&&art.MapFlags[map]==1&&art.BackgroundIndex(map,terrain)==0,"Actual retained919/1598 coordinates select terrain arena0, while source164B explicitly retains4");
        }
        void Arena(PcSession g)
        {
            Check(g.ScriptedBattleBackground==4,"Qualified original Frieza owner retains explicit source arena4");
            var save=g.Save();var pixels=PcBattleRenderer.Render(g);var backdrop=content.Pixels(content.Data.BattleArtwork!.Backgrounds[4]).ToArray();
            Check(Enumerable.Range(0,PcBattleRenderer.Height).All(y=>pixels.AsSpan(y*256*4,8*4).SequenceEqual(backdrop.AsSpan((y+PcBattleRenderer.FirstRow)*256*4,8*4))),"Actor-free arena edge exactly uses qualified source background4");
            Check(g.Save()==save&&PcBattleRenderer.Render(PcSession.Restore(content,save)).SequenceEqual(pixels),"Actual battle viewport is read-only and survives save/load exactly");rasters++;
        }
        TerrainMismatch(22,890,561);TerrainMismatch(24,2176,2686);
        var legacyHash=Hash(legacyPath);var thirdHash=Hash(thirdEntry);
        var first=PcSession.LoadSave(content,File.ReadAllText(legacyPath));
        Check(first.State.Map==22&&first.State.Story is null&&first.State.Flying,"Qualified6473 import begins at its real neutral map22 field");
        Step(first,x=>Check(x.Move(1,0),"Actual imported flight faces the open cliff side"));moves++;
        Step(first,x=>Check(x.ToggleFlight(),"Actual imported approach lands on its legal probe"));
        for(var i=0;first.State.Story is null;i++)
        {Check(i<3,"Actual imported walking reaches first Frieza");Step(first,x=>x.Move(0,-1));moves++;}
        Check(first.State.Battle is{Encounter:83,Round:1}&&first.State.Story?.Frieza?.Phase==PcFirstFriezaPhase.Battle,"Actual imported contact requests source script36/group53");Arena(first);
        var baseline=first.Save();PcSession? early=null;
        for(var seed=0;seed<64&&early is null;seed++)
        {
            var candidate=PcSession.Restore(content,baseline);candidate.State.TestAssisted=true;candidate.State.AttackRandom=(ushort)seed;
            foreach(var p in candidate.State.Party){p.Hp=p.MaxHp=60000;p.Bp=0x700000;p.BattlePowerBackup=p.Bp;p.Status=0;p.BodyFlags=192;}
            var e=candidate.State.Battle!.Enemies[0];e.Hp=1;e.Bp=1;e.Status=255;e.Attack=e.Defense=1;e.Style=0;e.BodyFlags=64;
            candidate.State.Hand[0]=new(8,8,0);Step(candidate,x=>x.CommitRound([new(x.PlanningPlayers.First(),0,0,0)]));rounds++;
            if(candidate.State.Phase!=PcPhase.Victory)continue;
            while(candidate.State.Battle is{} b&&b.EventCursor<b.Events.Count)Step(candidate,x=>x.AdvanceEvent());
            early=candidate;
        }
        Check(early is not null,"Declared one-HP/strong-party component earns a real first-contact KO");
        var g=early!;Step(g,x=>x.CompleteVictory());
        Check(g.State.Story?.Frieza?.Phase==PcFirstFriezaPhase.EarlyVictoryRequest&&g.ScriptedBattleBackground==4,"Actual early-victory boundary retains the unchanged source header4");
        var sawPlayback=false;
        for(var i=0;g.State.Story!.Frieza!.Phase!=PcFirstFriezaPhase.CaptionFadeOut;i++)
        {
            Check(i<2000,"Actual early transformation completes its normal continuation");
            Check(g.ScriptedBattleBackground==4,"Original pre-menu XP/dialogue/transformation continuation keeps arena4");
            if(g.TransformationActive)sawPlayback=true;
            if(g.State.Dialogue is not null){Step(g,x=>x.AdvanceDialogue());pages++;}else{Step(g,x=>x.TickStory());ticks++;}
        }
        Check(sawPlayback&&g.State.FirstFriezaField is{EarlyFormVictory:true,Opponent.Id:54},"Existing early transformation still reaches its actual second-form/Piccolo handoff");
        var third=PcSession.Restore(content,File.ReadAllText(thirdEntry));
        Check(third.ThirdFriezaIntroductionActive&&third.State.Dialogue?.Script==280&&third.ScriptedBattleBackground==4,"Retained native following85 request enters source-qualified third-form introduction");
        var retained=Json(third.State.Story!.ThirdFrieza!.SuspendedBattle);var before=third.Save();var intro=PcEarlyStoryRenderer.Render(third);
        Check(third.Save()==before&&PcEarlyStoryRenderer.Render(PcSession.Restore(content,before)).SequenceEqual(intro),"Retained third-form intro renders source arena4 without changing its suspended battle");rasters++;
        for(var i=0;third.State.Dialogue is not null;i++)
        {Check(i<1000,"Original third-form introduction acknowledges normally");Step(third,x=>x.AdvanceDialogue());pages++;}
        Check(third.State.Story?.ThirdFrieza?.Phase==PcThirdFriezaPhase.ThirdBattle&&third.State.Battle is{Encounter:85,Round:1}&&Json(third.State.Battle)==retained,"Actual third-form acknowledgement restores the exact suspended85 fight");Arena(third);
        var expected=new byte[256*224*4];for(var i=3;i<expected.Length;i+=4)expected[i]=255;PcBattleRenderer.Render(third).CopyTo(expected,256*PcBattleRenderer.FirstRow*4);
        Check(intro.SequenceEqual(expected),"Native third introduction and its resumed85 fight display the same source arena4 and current actors");
        foreach(var encounter in new[]{83,85})
        {
            var ordinary=PcSession.New(content,skipOpening:true);ordinary.State.Map=encounter==83?22:24;ordinary.State.X=890;ordinary.State.Y=561;
            ordinary.BeginBattle(encounter);Check(ordinary.ScriptedBattleBackground is null,"An encounter identity alone cannot impose this story-specific arena override");
        }
        Check(Hash(legacyPath)==legacyHash&&Hash(thirdEntry)==thirdHash,"Actual imported and native entry fixtures stay byte-for-byte unchanged");
        return new{Passed=true,Checks=checks,ExactSavedFutures=futures,ActualApproachMoves=moves,ViewportRasters=rasters,AssistedEarlyKoRounds=rounds,TransformationTicks=ticks,DialogueAcknowledgements=pages,
            FirstContact83Arena=4,ThirdIntroduction85Arena=4,EarlyContinuationHeaderPreserved=true,Source919And1598Coordinates=true,UnrelatedEncounterContextsUnchanged=true,
            AssistedEarlyKoComponent=true,OriginalCpuExecuted=false,PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false,KiSessionsUsed=0,EarnedCampaignClaim=false,FullCampaignComplete=false};
    }
}
