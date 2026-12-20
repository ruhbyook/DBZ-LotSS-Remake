using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcPorungaRewardChecks
{
    internal static object Run(PcContent content,string input,string oldPack,string report)
    {
        var inputBytes=File.ReadAllBytes(input);var inputHash=Convert.ToHexString(SHA256.HashData(inputBytes));
        var checks=0;var futures=0;var guards=0;var routes=0;var fullBags=0;var rasterChecks=0;var moonRounds=0;
        var captures=Path.Combine(Path.GetDirectoryName(Path.GetFullPath(report))!,"porunga-reward-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(captures);
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        string Json(object x)=>JsonSerializer.Serialize(x);
        void Step(PcSession g,Action<PcSession> action)
        {
            var saved=g.Save();var restored=PcSession.Restore(g.Content,saved);Check(restored.Save()==saved,"Canonical reward save");
            action(g);action(restored);Check(g.Save()==restored.Save(),"Reward saved future");_=PcSession.Restore(g.Content,g.Save());futures++;
        }
        void Reject(PcSession g,Action<PcSave> edit)
        {
            var state=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(state);
            try{_=PcSession.Restore(g.Content,Json(state));}catch(InvalidDataException){guards++;return;}
            throw new InvalidOperationException("Malformed reward save accepted.");
        }
        void Refuse(PcSession g,Action action)
        {
            var before=g.Save();try{action();}catch(InvalidOperationException){Check(g.Save()==before,"Refused selection is atomic");guards++;return;}
            throw new InvalidOperationException("Unavailable reward selection accepted.");
        }
        PcSession Seed(PcContent bank,bool bonus,bool vegeta,bool full)
        {
            var g=PcSession.Restore(bank,System.Text.Encoding.UTF8.GetString(inputBytes));g.State.TestAssisted=true;
            var nail=g.State.Story!.Nail!;
            if(bonus)g.State.StoryFlags.Add("quest:0");else g.State.StoryFlags.Remove("quest:0");
            if(vegeta)g.State.StoryFlags.Add("quest:7");else g.State.StoryFlags.Remove("quest:7");
            g.State.Map=16;g.State.X=1284;g.State.Y=252;g.State.Facing=1;g.State.Flying=false;
            g.State.Story=new(){Stage=PcStoryStage.NamekDende,Scene=new(){Kind=PcEarlySceneKind.NamekDende},Dende=new(){Phase=PcDendePhase.Playback,Frame=698,Variant=(bonus?1:0)|(vegeta?2:0),OriginalFlags=new(g.State.StoryFlags),Nail=nail}};
            if(full)while(g.State.Inventory.Count<24)g.State.Inventory.Add(new(0,64));
            return PcSession.Restore(bank,g.Save());
        }
        void Finish(PcSession g,int reward,bool full,string name,List<int>? prior=null)
        {
            var before=prior??g.State.Inventory.Select(i=>i.Id).ToList();var zeni=g.State.Zeni;var random=(g.State.AttackRandom,g.State.DefenseRandom);var hand=Json(g.State.Hand);
            var storedGoku=Json(g.State.StoredParty.Single(p=>p.Curve==0));var discarded=false;var iterations=0;
            while(g.State.Story is not null)
            {
                Check(iterations++<1600,"Reward returns Namek control");
                var n=g.State.Story.Dende!;
                if(g.State.Dialogue?.PendingGift is{} gift)
                {
                    Check(full&&!discarded&&gift==reward&&n.Phase==PcDendePhase.Gift&&!n.CardGranted,"Selected full-bag reward is held once");
                    Reject(g,s=>s.Dialogue!.PendingGift=reward==20?15:20);
                    var slot=g.State.Inventory.FindIndex(PcSession.CanDiscard);Check(slot>=0,"Disposable test stock");before.RemoveAt(slot);
                    Step(g,x=>x.ReplaceForGift(slot));discarded=true;fullBags++;
                }
                else if(g.State.Dialogue is not null)Step(g,x=>x.AdvanceDialogue());
                else if(g.NamekStoryConfirmation)Step(g,x=>x.ContinueNamekStoryPage());
                else if(n.Frame%64==0||n.Phase!=PcDendePhase.Playback)Step(g,x=>x.TickStory());
                else g.TickStory();
            }
            Check(g.State.Map==22&&g.State.X==1136&&g.State.Y==2480&&g.State.Phase==PcPhase.Field&&!g.State.Flying,"Original field destination");
            Check(g.State.Inventory.Select(i=>i.Id).SequenceEqual(reward==0?before:before.Append(reward)),"Only the selected earned card is granted");
            Check(g.State.Zeni==zeni&&(g.State.AttackRandom,g.State.DefenseRandom)==random&&Json(g.State.Hand)==hand&&Json(g.State.StoredParty.Single(p=>p.Curve==0))==storedGoku,"Reward preserves money,hand,RNG and stored Goku");
            File.WriteAllText(Path.Combine(captures,name+"-field.pcsave.json"),g.Save());routes++;
        }
        foreach(var vegeta in new[]{false,true})foreach(var full in new[]{false,true})foreach(var item in new[]{15,20})
        {
            var g=Seed(content,true,vegeta,full);Check(g.PorungaRewardChoosing&&g.NamekStoryConfirmation&&!g.StoryNeedsTicks,"Bonus opens a player-controlled choice");
            var original=g.Save();var inventory=Json(g.State.Inventory);var random=(g.State.AttackRandom,g.State.DefenseRandom);
            Step(g,x=>x.SelectPorungaReward(20));Check(g.PorungaRewardChoosing&&g.PorungaRewardItem==20&&g.State.Story!.Dende!.Frame==699,"Moon selection reaches original selected raster");
            var moonRaster=PcDendeRenderer.Render(g);var moonClip=content.Data.Dende.Rewards!.MoonVariants[vegeta?1:0];
            var oldMoon=content.Pixels(moonClip.Frames[699]);
            for(var p=0;p<256*224;p++)if(!(p%256>=136&&p/256 is>=27 and<=207))
                Check(moonRaster.AsSpan(p*4,4).SequenceEqual(oldMoon.AsSpan(p*4,4)),"Moon image retains source pixels outside wrapped panel");
            Check(moonRaster.AsSpan((143*256+152)*4,4).SequenceEqual(oldMoon.AsSpan((143*256+152)*4,4)),"Moon choice cursor retains its source position");rasterChecks++;
            Step(g,x=>x.SelectPorungaReward(15));Check(g.Save()==original,"Toggling back restores exact original state");
            Refuse(g,()=>g.SelectPorungaReward(16));Reject(g,s=>s.Story!.Dende!.RewardItem=16);Reject(g,s=>{s.Story!.Dende!.RewardItem=20;s.Story.Dende.Frame=697;});
            Step(g,x=>x.SelectPorungaReward(item));Check(Json(g.State.Inventory)==inventory&&(g.State.AttackRandom,g.State.DefenseRandom)==random,"Selection consumes no stock or RNG");
            File.WriteAllText(Path.Combine(captures,$"choice-{vegeta}-{full}-{item}.pcsave.json"),g.Save());
            File.WriteAllBytes(Path.Combine(captures,$"choice-{item}.rgba"),PcDendeRenderer.Render(g));
            Step(g,x=>x.ContinueNamekStoryPage());Check(!g.PorungaRewardChoosing,"Confirm leaves choice exactly once");Refuse(g,()=>g.SelectPorungaReward(20));
            Finish(g,item,full,$"reward-{vegeta}-{full}-{item}",JsonSerializer.Deserialize<List<PcInventoryItem>>(inventory)!.Select(i=>i.Id).ToList());
            if(item==20&&!vegeta&&!full)
            {
                var giantIdentity=g.State.Party.Single(p=>p.Curve==1).Id==66?77:16;foreach(var p in g.State.Party){p.Hp=p.MaxHp=40000;p.Ki=p.MaxKi=100;p.Bp=100;p.Status=255;}
                g.BeginBattle(83);foreach(var foe in g.State.Battle!.Enemies){foe.Status=255;foe.Bp=1;}
                Check(g.State.Battle.Enemies.Any(p=>p.Id==53),"Actual first-form Frieza enemy");
                var slot=g.State.Inventory.FindIndex(i=>i.Id==20);Step(g,x=>x.UseBattleItem(slot,-1));var hp=g.State.Party.Single(p=>p.Curve==1).Hp;
                var actor=g.State.Party.FindIndex(p=>p.Curve==1);Step(g,x=>x.CommitRound([new(actor,0,0,0)]));
                File.WriteAllText(Path.Combine(captures,"moon-frieza-round.pcsave.json"),g.Save());
                Check(g.State.Party.Single(p=>p.Curve==1) is{} transformed&&transformed.Id==giantIdentity&&transformed.Bp==1000&&transformed.Hp==hp&&g.State.Battle!.Events.Any(e=>e.Kind==PcBattleEventKind.Transformation),"Earned reward card triggers native Great Ape against Frieza with x10 BP and no healing");moonRounds++;
            }
        }
        foreach(var vegeta in new[]{false,true}){var g=Seed(content,false,vegeta,false);Check(!g.PorungaRewardChoosing,"No Nail bonus has no reward choice");Refuse(g,()=>g.SelectPorungaReward(20));Reject(g,s=>s.Story!.Dende!.RewardItem=20);Finish(g,0,false,"no-bonus-"+vegeta);}
        using(var old=new PcContent(oldPack))
        {
            var g=Seed(old,true,false,false);Check(!g.PorungaRewardChoosing,"Old asset packs keep their supported default path");Refuse(g,()=>g.SelectPorungaReward(20));
            var saved=g.Save();var current=PcSession.Restore(content,saved);Check(current.PorungaRewardChoosing,"Old save at unresolved choice can choose after upgrade");
            g.ContinueNamekStoryPage();var past=PcSession.Restore(content,g.Save());Check(!past.PorungaRewardChoosing&&past.PorungaRewardItem==15,"Already confirmed old rewards do not reopen");
            Finish(past,0,false,"old-confirmed-receipt");
        }
        // Exercise actual caption/flight entry once from the retained Nail checkpoint.
        var entry=PcSession.Restore(content,System.Text.Encoding.UTF8.GetString(inputBytes));
        for(var i=0;!entry.PorungaRewardChoosing;i++)
        {
            Check(i<3500,"Actual saved Nail continuation reaches choice");
            if(entry.State.Dialogue is not null)entry.AdvanceDialogue();else if(entry.NamekStoryConfirmation)entry.ContinueNamekStoryPage();else entry.TickStory();
        }
        Check(entry.QuestFlag(0)&&entry.State.Story!.Dende!.Frame==698,"Bonus choice connected to existing chapter entry");
        Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(input)))==inputHash,"Retained input is read-only");
        return new{Passed=true,Checks=checks,SavedFutures=futures,MalformedAndUnavailableGuards=guards,FieldReturns=routes,FullInventoryRewards=fullBags,SelectedSourceRasters=rasterChecks,NativeFriezaMoonRounds=moonRounds,CaptureDirectory=captures,InputSha256=inputHash,RuntimeRomRequired=false,RuntimeEmulatorCoreRequired=false,GameWindowOpened=false,AudioDeviceOpened=false,PlayerFilesTouched=false,CampaignComplete=false};
    }
}
