using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcQuestExchangeChecks
{
    internal static object Run(PcContent content)
    {
        var checks=0;var futures=0;var exchanges=0;var migrated=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        string Other(PcSession g)=>JsonSerializer.Serialize(new{g.State.Party,g.State.StoredParty,g.State.Hand,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom,g.State.Ticks,g.State.FieldTravel,g.State.Map,g.State.RoomDoor,g.State.X,g.State.Y});
        void Step(PcSession g,Action<PcSession> action)
        {
            var save=g.Save();var restored=PcSession.Restore(content,save);Check(save==restored.Save(),"Quest canonical save before action");
            action(g);action(restored);Check(g.Save()==restored.Save(),"Quest next saved action is exact");_=PcSession.Restore(content,g.Save());futures++;
        }
        PcSession Open(int door)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Map=5;g.State.Zeni=173;
            g.State.Inventory=[];g.EnterRoom(door);var npc=content.Data.Rooms.Single(r=>r.Door==door).Npcs.Single();
            g.State.X=npc.X;g.State.Y=npc.Y+8;g.State.Facing=1;return g;
        }
        PcInventoryItem Item(int id)=>new(id,content.Data.Items.Single(i=>i.Id==id).Attributes);
        void Drain(PcSession g,bool pending=false)
        {
            for(var i=0;g.State.Dialogue is not null&&i<24;i++)
            {
                Check(g.State.Dialogue.UnportedEvent is null,"Native gift exchange must not stop at "+g.State.Dialogue.UnportedEvent);
                if(pending&&g.State.Dialogue.PendingGift is not null)return;
                Check(g.CurrentDialoguePage is not null,"Gift dialogue has its expected next text");Step(g,x=>x.AdvanceDialogue());
            }
            Check(g.State.Dialogue is null,"Quest dialogue returns to walking field control");
        }
        // Source01:D812/D81B remove the FIRST matching food09/N.Frog20.
        // D824 also continues when none is present; it never removes a substitute.
        foreach(var pair in new[]{(Door:15,Npc:21,Script:39,Event:21,Cost:9,Reward:32,Flag:14),(Door:30,Npc:40,Script:180,Event:22,Cost:32,Reward:18,Flag:20)})
        foreach(var count in new[]{0,1,23,24})
        foreach(var duplicates in new[]{0,1,2}.Where(n=>n<=count))
        {
            var g=Open(pair.Door);g.State.StoryFlags.UnionWith(pair.Door==15?new[]{"quest:15","quest:12","quest:13"}:new[]{"quest:15","quest:14"});
            // Put the two matching entries apart, with different attributes, so
            // removing the last match or the whole set is observable.
            g.State.Inventory=Enumerable.Repeat(Item(0),count).ToList();
            if(duplicates>0)g.State.Inventory[0]=new(pair.Cost,0x41);
            if(duplicates>1)g.State.Inventory[^1]=new(pair.Cost,0x42);
            var expected=g.State.Inventory.ToList();if(duplicates>0)expected.RemoveAt(0);
            var other=Other(g);Step(g,x=>x.Talk());Check(g.State.Dialogue?.Script==pair.Script,"Original first reward branch");Check(g.QuestFlag(pair.Flag),"Reward one-time flag belongs to Talk");
            var original=g.Save();
            Drain(g,pending:true);
            if(expected.Count==24)
            {
                Check(g.State.Dialogue?.PendingGift==pair.Reward&&g.State.Inventory.SequenceEqual(expected),"Absent cost at full stock retains the exact pending reward");
                Step(g,x=>x.ReplaceForGift(0));expected.RemoveAt(0);expected.Add(Item(pair.Reward));Drain(g);
            }
            else {expected.Add(Item(pair.Reward));Check(g.State.Dialogue is null,"Consuming the cost frees an inventory slot without discard");}
            Check(g.State.Inventory.SequenceEqual(expected),"Original ordered single-cost removal and exact reward");Check(Other(g)==other,"Quest exchange preserves party,stored roster,hand,money,RNG,time and field owner");
            var inventory=JsonSerializer.Serialize(g.State.Inventory);Step(g,x=>x.Talk());Drain(g);Check(inventory==JsonSerializer.Serialize(g.State.Inventory),"Repeat reward Talk neither consumes nor duplicates an item");exchanges++;
            // Reproduce a save written by the previous executable at its missing
            // event, not a completed receipt or a new grant invented on load.
            var stuck=JsonSerializer.Deserialize<PcSave>(original)!;stuck.Dialogue!.Operation=1;stuck.Dialogue.Page=0;stuck.Dialogue.Reveal=null;stuck.Dialogue.UnportedEvent=$"message event {pair.Event}";
            var resumed=PcSession.Restore(content,JsonSerializer.Serialize(stuck));Check(resumed.State.Dialogue is{Operation:2,UnportedEvent:null},"Old stopped quest save resumes at the source receipt");
            Check(resumed.State.Inventory.Count==count-(duplicates>0?1:0),"Stopped save consumes exactly its original cost once");var resumedSave=resumed.Save();Check(PcSession.Restore(content,resumedSave).Save()==resumedSave,"Loading the recovered receipt does not consume a second matching card");migrated++;
        }
        // Follow both real NPC rule trees in order. The food and approach are
        // assisted fixtures; flags/rewards below are earned through Talk only.
        var quest=Open(30);Step(quest,x=>x.Talk());Drain(quest);Check(quest.QuestFlag(15)&&!quest.QuestFlag(20),"Yajirobe starts the optional food quest without granting its reward");
        quest.ExitRoom();quest.EnterRoom(15);var oolong=content.Data.Rooms.Single(r=>r.Door==15).Npcs.Single();quest.State.X=oolong.X;quest.State.Y=oolong.Y+8;quest.State.Facing=1;
        Step(quest,x=>x.Talk());Drain(quest);Check(quest.QuestFlag(12)&&!quest.QuestFlag(14),"First Oolong instructions remain a separate original interaction");
        quest.State.Inventory.Add(Item(9));Step(quest,x=>x.Talk());Drain(quest);Check(quest.QuestFlag(14)&&quest.State.Inventory.Select(i=>i.Id).SequenceEqual(new[]{32}),"Oolong exchanges the food for N.Frog");
        quest.ExitRoom();quest.EnterRoom(30);var yajirobe=content.Data.Rooms.Single(r=>r.Door==30).Npcs.Single();quest.State.X=yajirobe.X;quest.State.Y=yajirobe.Y+8;quest.State.Facing=1;
        Step(quest,x=>x.Talk());Drain(quest);Check(quest.QuestFlag(20)&&quest.State.Inventory.Select(i=>i.Id).SequenceEqual(new[]{18}),"Yajirobe exchanges N.Frog for his original support card");
        Step(quest,x=>x.Talk());Drain(quest);Check(quest.State.Inventory.Count==1,"Completed full quest remains one-time");
        return new{Passed=true,Checks=checks,Exchanges=exchanges,ExactSavedFutures=futures,RecoveredStoppedSaves=migrated,RuntimeRomAccessed=false,OriginalCpuExecuted=false,PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false,HumanKiSessionsUsed=0,AssistedFixtures=true,FullCampaignComplete=false};
    }
}
