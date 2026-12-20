using System.Text.Json;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
internal static class PcPopoFadeChecks
{
    internal static PcSession Fixture(PcContent content)
    {var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.EnterRoom(4);return g;}
    internal static object Baseline(PcContent content,byte[] rom)
    {
        var source=new OriginalEffectData(rom);var bytes=Convert.FromHexString("051800160C031B121010248F071010170E13BC0110110800CCD10D03011D00501A05190001");
        if(!bytes.Select((b,i)=>source.ReadByte(0x06D1AF+i)==b).All(b=>b))throw new InvalidDataException("Original Popo script changed.");
        var g=Fixture(content);var pages=0;while(g.State.Dialogue is not null&&pages++<12)g.AdvanceDialogue();
        if(g.State.Story?.Stage!=PcStoryStage.PopoBeforeFadeWait)throw new InvalidOperationException("Popo introduction did not reach the existing dissolve wait");
        var visible=g.VisibleNpcs.Count(n=>n.HiddenFlag==3);var wait=g.State.Story.RemainingTicks;
        for(var i=0;g.State.Battle is null&&i<100;i++)g.TickStory();
        var frame=PcBattleRenderer.Render(g);var sourceBg=content.Pixels(content.Data.BattleArtwork!.Backgrounds[0]);var background=frame.AsSpan(128*4,4).SequenceEqual(sourceBg.AsSpan((PcBattleRenderer.FirstRow*256+128)*4,4));
        return new{Passed=visible==4&&background,Baseline=true,VisibleDuringWait=visible,ExpectedVisible=4,ExistingWait=wait,Encounter=g.State.Battle?.Encounter,SourceBackground=0,BackgroundMatchesSource=background,AssistedFixture=true,OriginalCpuExecuted=false,PlayerFilesTouched=false};
    }
    internal static object Run(PcContent content,byte[] rom,string report)
    {
        var checks=0;var futures=0;var rasters=0;var guards=0;var victories=0;var rounds=0;var frames=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        var original=JsonSerializer.Serialize(Baseline(content,rom));Check(original.Contains("\"Passed\":true"),"Popo visibility/background baseline now passes");
        Check(content.Data.PopoFadeArt is{Images.Length:15} a&&a.Images.All(row=>row.Length==2),"Fifteen bundled fade frames with both original poses");
        void Step(PcSession g,Action<PcSession> action,bool draw=false)
        {
            var save=g.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Popo canonical boundary");action(g);action(copy);Check(g.Save()==copy.Save(),"Popo exact saved future");Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"Popo canonical result");futures++;
            if(draw){Check((g.State.Battle is null?PcFieldRenderer.Render(g):PcBattleRenderer.Render(g)).AsSpan().SequenceEqual(g.State.Battle is null?PcFieldRenderer.Render(copy):PcBattleRenderer.Render(copy)),"Popo exact saved raster");rasters++;}
        }
        void Reject(PcSession g,Action<PcSave> edit)
        {var save=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(save);try{PcSession.Restore(content,JsonSerializer.Serialize(save));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed Popo scene accepted");}
        void Drain(PcSession g)
        {for(var i=0;g.State.Battle is{} b&&b.EventCursor<b.Events.Count;i++){Check(i<20000,"Popo playback bound");if(g.BattlePresentationActive)g.TickBattlePresentation();else g.AdvanceEvent();}}
        foreach(var full in new[]{false,true})
        {
            var g=Fixture(content);if(full)g.State.Inventory=Enumerable.Range(0,24).Select(_=>new PcInventoryItem(1,128)).ToList();var initial=JsonSerializer.Serialize(new{g.State.Party,g.State.Inventory,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom});
            Check(g.VisibleNpcs.Count(n=>n.HiddenFlag==3)==4&&!g.QuestFlag(3),"All four real type06 figures precede the introduction");
            while(g.State.Dialogue is not null)Step(g,x=>x.AdvanceDialogue());
            Check(g.State.Story?.Stage==PcStoryStage.PopoBeforeFadeWait&&g.QuestFlag(3)&&g.VisibleNpcs.Count(n=>n.HiddenFlag==3)==4,"Setting reload flag3 does not remove live figures during wait16");
            Reject(g,x=>x.StoryFlags.Remove("quest:3"));Reject(g,x=>x.Story!.RemainingTicks=0);Reject(g,x=>x.Story!.CaveGuard=new());
            var wait=0;while(g.State.Story?.Stage==PcStoryStage.PopoBeforeFadeWait){Step(g,x=>x.TickStory());wait++;}
            Check(wait==16&&g.State.Story?.Stage==PcStoryStage.PopoFade,"Original pre-dissolve wait retained");
            Reject(g,x=>x.Story!.RemainingTicks=16);Reject(g,x=>x.Story!.RemainingTicks=-1);Reject(g,x=>x.StoryFlags.Remove("quest:3"));
            var first=PcFieldRenderer.Render(g);var before=PcSession.Restore(content,g.Save());before.State.Story!.Stage=PcStoryStage.PopoBeforeFadeWait;before.State.Story.RemainingTicks=16;
            Check(first.AsSpan().SequenceEqual(PcFieldRenderer.Render(before)),"First source bit-plane mask retains the complete original figures");
            for(var frame=0;frame<15;frame++)
            {
                Check(g.State.Story is{Stage:PcStoryStage.PopoFade}&&g.State.Story.RemainingTicks==15-frame&&g.VisibleNpcs.Count(n=>n.HiddenFlag==3)==4,"All four live figures remain owned through every source fade frame");
                if(frame is 0 or 7 or 14)File.WriteAllText(Path.Combine(Path.GetDirectoryName(report)!,"popo13557-"+full+"-fade"+frame+".pcsave.json"),g.Save());
                if(frame==14)
                {
                    var faded=PcFieldRenderer.Render(g);var removed=PcSession.Restore(content,g.Save());removed.State.Story!.Stage=PcStoryStage.PopoAfterFadeWait;removed.State.Story.RemainingTicks=16;
                    Check(faded.AsSpan().SequenceEqual(PcFieldRenderer.Render(removed)),"Last source mask is transparent and agrees with actor removal");
                }
                Step(g,x=>x.TickStory(),true);frames++;
            }
            Check(g.VisibleNpcs.All(n=>n.HiddenFlag!=3)&&g.State.Story?.Stage==PcStoryStage.PopoAfterFadeWait,"Figures are hidden after their graphics dissolve");
            Check(initial==JsonSerializer.Serialize(new{g.State.Party,g.State.Inventory,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom}),"Dissolve changes no party resources, stock or RNG");
            var afterWait=0;while(g.State.Story?.Stage==PcStoryStage.PopoAfterFadeWait){Step(g,x=>x.TickStory());afterWait++;}Check(afterWait==16,"Original post-dissolve wait retained");
            var y=g.State.Y;var step=0;while(g.State.Battle is null){Check(step++<17,"Original step-back bound");Step(g,x=>x.TickStory());}
            Check(step==16&&g.State.Y==y+15&&g.State.Facing==0&&g.State.Battle!.Encounter==8&&g.ScriptedBattleBackground==0,"Original15-pixel retreat enters encounter08/background00");
            var battle=PcBattleRenderer.Render(g);var bg=content.Pixels(content.Data.BattleArtwork!.Backgrounds[0]);Check(battle.AsSpan(128*4,4).SequenceEqual(bg.AsSpan((PcBattleRenderer.FirstRow*256+128)*4,4)),"Rendered Popo battle uses source backdrop00");
            foreach(var p in g.State.Party){p.Bp=0xFFFFFF;p.Hp=p.MaxHp=60000;}foreach(var e in g.State.Battle!.Enemies)e.Hp=1;
            for(var count=0;g.State.Phase==PcPhase.Battle;count++)
            {Check(count<12,"Assisted ambush combat bound");g.State.Hand[0]=new(8,8,1);var target=g.State.Battle!.Enemies.FindIndex(e=>e.Hp>0&&!e.Unavailable);Step(g,x=>x.CommitRound([new(0,0,0,target)]));rounds++;Drain(g);}
            Check(g.State.Phase==PcPhase.Victory,"Actual native card damage wins the ambush");var countBefore=g.State.Inventory.Count(i=>i.Id==26);Step(g,x=>x.CompleteVictory());Drain(g);
            Check(g.State.Story?.Stage==PcStoryStage.PopoReward&&g.QuestFlag(3),"Victory preserves the completed ambush flag before reward dialogue");
            for(var count=0;g.State.Story is not null;count++)
            {Check(count<16,"Gohan receipt bound");if(g.State.Dialogue?.PendingGift is not null)Step(g,x=>x.ReplaceForGift(g.State.Inventory.FindIndex(PcSession.CanDiscard)));else if(g.State.Dialogue is not null)Step(g,x=>x.AdvanceDialogue());else throw new InvalidOperationException("Popo reward lost its owner");}
            Check(g.State.Phase==PcPhase.Field&&g.State.Inventory.Count(i=>i.Id==26)==countBefore+1&&g.VisibleNpcs.All(n=>n.HiddenFlag!=3),"Exactly one original Gohan card, completed ambush flag and restored room control");victories++;
        }
        // The shared background override retains both earlier scripted cases.
        var cave=PcCaveGuardChecks.Fixture(content);cave.Talk();while(cave.State.Dialogue is not null)cave.AdvanceDialogue();Check(cave.ScriptedBattleBackground==3,"Fake Raditz background03 retained");
        var warrior=PcSession.New(content,skipOpening:true);warrior.State.TestAssisted=true;warrior.State.Map=9;warrior.State.StoryFlags.Add("quest:4");var npc=content.Data.Map(9).Npcs.Single(n=>n.Id==60);warrior.State.X=npc.X;warrior.State.Y=npc.Y+8;warrior.State.Facing=1;warrior.Talk();while(warrior.State.Dialogue is not null)warrior.AdvanceDialogue();Check(warrior.ScriptedBattleBackground==4,"Namek warrior background04 retained");
        return new{Passed=true,Checks=checks,SourceFadeFrames=frames,NativeVictories=victories,ActualRounds=rounds,ExactSavedFutures=futures,MalformedStatesRejected=guards,SavedRasters=rasters,EarlierBackgroundsRetained=2,AssistedFixtures=true,OriginalCpuExecuted=false,RuntimeRomAccessed=false,PlayerFilesTouched=false,AudioDeviceOpened=false,GameWindowOpened=false,HumanKiSessionsUsed=0,FullCampaignComplete=false};
    }

}
