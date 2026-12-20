using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcDragonBallPickupChecks
{
    internal static object Run(PcContent content,string returnedFieldFixture,string report)
    {
        var input=File.ReadAllBytes(returnedFieldFixture);var sourceHash=Convert.ToHexString(SHA256.HashData(input));
        var runtimePath=typeof(PcSession).Assembly.Location;var runtimeHash=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(runtimePath)));
        var seed=PcSession.Restore(content,File.ReadAllText(returnedFieldFixture));
        var checks=0;var futures=0;var walkingTicks=0;var pendingCases=0;var rasters=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        Check(seed.State.Phase==PcPhase.Field&&seed.State.Story is null&&seed.State.Dialogue is null&&seed.State.Battle is null&&seed.State.PendingFieldScript is null,"Pickup fixture begins at ordinary field control");
        Check(seed.State.Inventory.Count<24&&!seed.State.Inventory.Any(i=>i.Id==36),"Returned-field fixture predates this four-star reward");
        var npc=content.Data.Map(11).Npcs.Single(n=>n.Id==75);
        Check(npc is{Type:4,X:1164,Y:1908,HiddenFlag:6,TriggerScript:29},"Actual converted four-star contact and reload gate");
        var root=report+".checkpoints";Directory.CreateDirectory(root);var saves=new List<string>();
        string Unrelated(PcSession g)=>JsonSerializer.Serialize(new{g.State.Party,g.State.StoredParty,g.State.Hand,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom,g.State.TrainingAllowance});
        void Save(PcSession g,string name)
        {
            var path=Path.Combine(root,name+".pcsave.json");if(File.Exists(path))throw new IOException("Choose fresh pickup-check output.");
            File.WriteAllText(path,g.Save());saves.Add(path);
        }
        void Step(PcSession g,Action<PcSession> action)
        {
            var before=g.Save();var copy=PcSession.Restore(content,before);Check(copy.Save()==before,"Pickup boundary saves canonically");
            action(g);action(copy);Check(g.Save()==copy.Save(),"Pickup action has the same saved continuation");
            Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"Pickup result saves canonically");
            Check(PcFieldRenderer.Render(g).AsSpan().SequenceEqual(PcFieldRenderer.Render(copy)),"Saved pickup renders the same live field");futures++;rasters++;
        }
        foreach(var full in new[]{false,true})
        {
            // Declared assisted starting position and bag; all contact, dialogue,
            // replacement, stock and subsequent field actions use public APIs.
            var g=PcSession.Restore(content,seed.Save());g.State.TestAssisted=true;
            g.State.Map=11;g.State.RoomDoor=null;g.State.X=1164;g.State.Y=1932;g.State.Facing=1;g.State.Flying=false;
            g.State.NamekField=null;g.State.CaveProgress=new();g.State.EncounterDelay=59;g.State.StoryFlags.Remove("quest:6");
            if(full)while(g.State.Inventory.Count<24)g.State.Inventory.Add(new(0,content.Data.Items.Single(i=>i.Id==0).Attributes));
            g=PcSession.Restore(content,g.Save());var branch=full?"full-bag":"room-in-bag";
            var stock=g.State.Inventory.ToArray();var unchanged=Unrelated(g);
            Check(g.VisibleNpcs.Any(n=>n.Id==75),"Uncollected four-star ball is present before walking contact");Save(g,branch+"-before-contact");
            for(var i=0;i<24&&g.State.Story is null;i++)
            {Step(g,x=>x.Move(0,-1));walkingTicks++;}
            Check(g.State.Story is{Stage:PcStoryStage.NamekCaveQuest,CaveQuest.Script:29}&&g.State.Dialogue is{Script:217}&&g.QuestFlag(6),"Real walking contact sets the source flag before its receipt");
            Check(g.State.Inventory.SequenceEqual(stock)&&Unrelated(g)==unchanged,"Contact does not grant the item or change party, cards, money, RNG or allowance");
            if(!g.VisibleNpcs.Any(n=>n.Id==75))
            {
                Save(g,branch+"-missing-actor-contact");
                var negative=new{Passed=false,Stage="PickupActorRetention",Map=g.State.Map,Actor=75,ActorVisible=false,Quest6=g.QuestFlag(6),Script=g.State.Story!.CaveQuest!.Script,
                    Dialogue=g.State.Dialogue!.Script,StockUnchanged=g.State.Inventory.SequenceEqual(stock),UnrelatedResourcesUnchanged=Unrelated(g)==unchanged,
                    RuntimePath=runtimePath,RuntimeSha256=runtimeHash,SourceSha256=sourceHash,Checks=checks,SavedFutures=futures,WalkingTicks=walkingTicks,NativeRasterComparisons=rasters,Checkpoints=saves,
                    Failure="Loaded four-star ball disappeared before its receipt/replacement completed",AssistedFixture=true,OriginalCpuExecuted=false,RomRead=false,PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false,WholeCampaignAccepted=false};
                Check(File.ReadAllBytes(returnedFieldFixture).AsSpan().SequenceEqual(input),"Negative regression leaves its input fixture unchanged");
                File.WriteAllText(report,JsonSerializer.Serialize(negative,new JsonSerializerOptions{WriteIndented=true}));return negative;
            }
            var hidden=PcSession.Restore(content,g.Save());hidden.State.NamekField??=new();hidden.State.NamekField.RemovedNpcs.Add(75);
            Check(!PcFieldRenderer.Render(g).AsSpan().SequenceEqual(PcFieldRenderer.Render(hidden)),"Retained ball contributes its actual native field sprite during the receipt");
            var flags=g.State.StoryFlags.Order().ToArray();Save(g,branch+"-receipt");
            var pages=0;
            while(g.State.Dialogue is{PendingGift:null})
            {
                Check(g.VisibleNpcs.Any(n=>n.Id==75),"Ball remains visible for every receipt page");
                Check(g.State.Inventory.SequenceEqual(stock),"Receipt text does not deliver the reward early");
                Check(++pages<=8,"Pickup receipt terminates");Step(g,x=>x.AdvanceDialogue());
                if(g.State.Dialogue is null)break;
            }
            var expected=stock.ToList();
            if(full)
            {
                pendingCases++;Check(g.State.Dialogue is{PendingGift:36}&&g.State.Inventory.Count==24,"Full bag waits for actual reward replacement");
                Check(g.VisibleNpcs.Any(n=>n.Id==75)&&g.State.Inventory.SequenceEqual(stock),"Pending replacement retains both ball actor and untouched stock");
                Save(g,branch+"-pending-replacement");
                var pending=g.Save();Step(g,x=>Check(!x.Move(0,1),"Pending reward excludes walking"));Check(g.Save()==pending,"Blocked pending movement is a no-op");
                try{g.ReplaceForGift(-1);throw new InvalidOperationException("Invalid replacement accepted");}catch(ArgumentException){}
                Check(g.Save()==pending&&g.VisibleNpcs.Any(n=>n.Id==75),"Invalid replacement preserves pending actor and stock");
                var slot=expected.FindLastIndex(PcSession.CanDiscard);Check(slot>=0,"Full-bag fixture has an actual replaceable entry");
                expected.RemoveAt(slot);Step(g,x=>x.ReplaceForGift(slot));
            }
            expected.Add(new(36,content.Data.Items.Single(i=>i.Id==36).Attributes));
            Check(g.State.Story is null&&g.State.Dialogue is null&&g.State.Phase==PcPhase.Field&&g.State.PendingFieldScript is null,"Receipt returns ordinary field control");
            Check(g.State.Inventory.SequenceEqual(expected)&&g.State.Inventory.Count(i=>i.Id==36)==1,"Reward replaces only the selected stock entry or appends once, with original attributes");
            Check(g.QuestFlag(6)&&!g.VisibleNpcs.Any(n=>n.Id==75)&&g.State.NamekField!.RemovedNpcs.Contains(75),"Native1D removes the actor only after reward completion");
            Check(g.State.StoryFlags.Order().SequenceEqual(flags)&&Unrelated(g)==unchanged,"Receipt changes no unrelated quest, party, cards, money, RNG or allowance");
            Save(g,branch+"-after-receipt");
            // Native field reconstruction omits the actor using the persistent
            // flag, even after the temporary loaded-actor removal list is gone.
            var rebuilt=PcSession.Restore(content,g.Save());rebuilt.State.NamekField=null;rebuilt=PcSession.Restore(content,rebuilt.Save());
            Check(!rebuilt.VisibleNpcs.Any(n=>n.Id==75)&&rebuilt.State.Inventory.SequenceEqual(expected),"Reload gate keeps the collected ball absent without a new visibility save field");
            var finalStock=g.State.Inventory.ToArray();Step(g,x=>x.Talk());
            Check(g.State.Dialogue is{Script:49}&&g.State.Story is null&&g.State.Inventory.SequenceEqual(finalStock),"Talking again at collected ball cannot duplicate its reward");
            while(g.State.Dialogue is not null)Step(g,x=>x.AdvanceDialogue());
            Step(g,x=>x.Move(0,1));Check(g.State.Phase==PcPhase.Field&&g.State.Story is null&&g.State.Inventory.SequenceEqual(finalStock),"Completed pickup releases actual field movement without a second grant");
            Save(g,branch+"-field-return");
        }
        Check(File.ReadAllBytes(returnedFieldFixture).AsSpan().SequenceEqual(input),"Input fixture remains unchanged");
        var result=new{Passed=true,Checks=checks,SavedFutures=futures,WalkingTicks=walkingTicks,PendingFullBagCases=pendingCases,NativeRasterComparisons=rasters,SourceSha256=sourceHash,RuntimePath=runtimePath,RuntimeSha256=runtimeHash,Checkpoints=saves,
            SourceScript="86:D71F sets6, messageD9, native1D;83:BEA0 -> BC33 removes type4",AssistedFixture=true,OriginalCpuExecuted=false,RomRead=false,PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false,WholeCampaignAccepted=false};
        File.WriteAllText(report,JsonSerializer.Serialize(result,new JsonSerializerOptions{WriteIndented=true}));return result;
    }
}
