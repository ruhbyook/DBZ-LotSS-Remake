using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeRuntime;

internal static class PcStoryContactChecks
{
    internal static object Run(PcContent content,byte[] rom,string fixture,bool baseline=false)
    {
        var checks=0;var futures=0;var contacts=0;var sourceCases=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        var input=File.ReadAllText(fixture);var hash=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(fixture)));
        PcSession Field(int map,int npc,int facing=1,int reach=0)
        {
            var g=PcSession.Restore(content,input);g.State.TestAssisted=true;
            Check(g.State.Phase==PcPhase.Field&&g.State.Story is null&&g.State.Dialogue is null,"Retained late checkpoint starts in free field control");
            g.State.Map=map;g.State.RoomDoor=null;g.State.Flying=false;g.State.NamekField=null;g.State.CaveProgress=null;g.State.CaveBoulder=null;
            var n=content.Data.Map(map).Npcs.Single(n=>n.Id==npc);
            if(n.HiddenFlag is{} hide)g.State.StoryFlags.Remove($"quest:{hide}");
            if(map==10)g.State.StoryFlags.Add("quest:20"); // Boulder is already passed in this assisted approach.
            g.State.Facing=facing;
            g.State.X=n.X+(facing==2?4+reach:facing==3?-4-reach:0);
            g.State.Y=n.Y+(facing==0?-4-reach:facing==1?8+reach:0);
            return PcSession.Restore(content,g.Save());
        }
        void Step(PcSession g,Action<PcSession> action)
        {
            var before=g.Save();var copy=PcSession.Restore(content,before);Check(copy.Save()==before,"Contact canonical save");
            action(g);action(copy);Check(copy.Save()==g.Save(),"Contact next saved action is exact");
            var after=g.Save();Check(PcSession.Restore(content,after).Save()==after,"Contact result restores without a second request");futures++;
        }
        string Resources(PcSession g)=>JsonSerializer.Serialize(new{Party=g.State.Party.Select(p=>new{p.Id,p.Curve,p.Level,p.Experience,p.Hp,p.Ki,p.Bp,p.MaxHp,p.MaxKi,p.Unavailable}),g.State.StoredParty,g.State.Inventory,g.State.Zeni,g.State.StoredGravityWins});
        if(baseline)
        {
            var talk=Field(15,76);var walk=Field(15,76);talk.Talk();walk.Move(0,-1);
            return new{Passed=talk.State.Story?.Stage==PcStoryStage.NamekBobo,Baseline=true,TalkStory=talk.State.Story?.Stage,TalkMessage=talk.State.Dialogue?.Script,TalkText=talk.CurrentDialoguePage?.Text,WalkStory=walk.State.Story?.Stage,WalkEncounter=walk.State.Battle?.Encounter,AssistedApproach=true,InputSha256=hash};
        }
        // These are actual bundled NPCs and existing native story owners. The
        // retained Namek checkpoint supplies the party; only approach/flags are assisted.
        foreach(var row in new[]{(Map:15,Npc:76,Script:40,Stage:PcStoryStage.NamekBobo),(Map:11,Npc:75,Script:29,Stage:PcStoryStage.NamekCaveQuest),(Map:10,Npc:68,Script:24,Stage:PcStoryStage.NamekCaveBall),(Map:9,Npc:64,Script:22,Stage:PcStoryStage.NamekVillage)})
        foreach(var facing in new[]{0,1,2,3})
        {
            var g=Field(row.Map,row.Npc,facing);var resources=Resources(g);var ticks=g.State.Ticks;
            Check(PcGinyuDuoReference.Contact(rom,g.State)==row.Script,"Unchanged source contact probe selects the same story request");sourceCases++;
            Step(g,x=>x.Talk());Check(g.State.Story?.Stage==row.Stage&&g.State.PendingFieldScript is null,"Talk starts the actual native chapter owner");
            Check(g.State.Ticks==ticks&&Resources(g)==resources, $"Talk preserves resources/time at {row.Map}/{row.Npc}/{facing}: before={resources},after={Resources(g)},ticks={ticks}/{g.State.Ticks}");
            Check(g.State.Dialogue?.Script!=23,"Story contact does not open the unrelated farmer message");
            if(row.Map==15)Check(g.State.Battle?.Encounter==108,"Bobo Talk opens the real western guard battle");
            // Continue the existing text owner through its one-time receipt.
            if(row.Map is 10 or 11)
            {
                for(var i=0;g.State.Dialogue is not null&&i<12;i++)
                {
                    Check(g.State.Dialogue.UnportedEvent is null,"Story receipt has a native continuation");
                    if(g.State.Dialogue.PendingGift is not null)
                    {Check(g.State.Inventory.Count==24,"Full retained stock uses the existing discard choice");var discard=g.State.Inventory.FindIndex(PcSession.CanDiscard);Check(discard>=0,"Retained full stock has a discardable card");Step(g,x=>x.ReplaceForGift(discard));}
                    else {Check(g.CurrentDialoguePage is not null,"Story receipt text remains playable");Step(g,x=>x.AdvanceDialogue());}
                }
                Check(g.State.Story is null&&g.State.Dialogue is null,"Dragon Ball receipt returns to field control");
                var stock=JsonSerializer.Serialize(g.State.Inventory);Step(g,x=>x.Talk());
                Check(g.State.Story is null&&JsonSerializer.Serialize(g.State.Inventory)==stock,"Completed hidden contact cannot grant its Dragon Ball twice");
            }
            else if(g.StoryNeedsTicks)Step(g,x=>x.TickStory());
            contacts++;
        }
        // Counter terrain extends only Talk's original directional probe. Restore
        // this in-memory test cell immediately; the content bank is never written.
        foreach(var facing in new[]{0,1,2,3})
        {
            var g=Field(15,76,facing,16);var m=content.Data.Map(15);
            var x=g.State.X+(facing==2?-4:facing==3?4:0);var y=g.State.Y+(facing==0?4:facing==1?-8:0);
            var cell=(y/8)*(m.Width/8)+x/8;var old=m.Terrain[cell];
            try{m.Terrain[cell]=0x44;Step(g,z=>z.Talk());Check(g.State.Story?.Stage==PcStoryStage.NamekBobo,"Talk reaches story contact across original counter terrain");}
            finally{m.Terrain[cell]=old;}
        }
        // A completed/hidden NPC and an ordinary empty probe must remain quiet.
        var hidden=Field(15,76);hidden.State.StoryFlags.Add("quest:30");Step(hidden,x=>x.Talk());
        Check(hidden.State.Story is null&&hidden.State.Dialogue?.Script==49,"Completed Bobo contact stays hidden");
        var away=Field(15,76);away.State.X+=64;Step(away,x=>x.Talk());Check(away.State.Story is null&&away.State.Dialogue?.Script==49,"Empty Talk uses original nothing-there message");
        // Use the actual first-match placement but alter only its gate for focused
        // guard coverage, including the source FE never-trigger sentinel.
        var map=content.Data.Map(15);var savedNpcs=map.Npcs;
        try
        {
            foreach(var gate in new[]{31,254})foreach(var set in new[]{false,true})
            {
                map.Npcs=savedNpcs.Select(n=>n.Id==76?n with{TriggerCondition=gate}:n).ToArray();
                var g=Field(15,76);if(set)g.State.StoryFlags.Add($"quest:{gate}");else g.State.StoryFlags.Remove($"quest:{gate}");
                Step(g,x=>x.Talk());Check((g.State.Story?.Stage==PcStoryStage.NamekBobo)==(gate!=254&&!set),"Talk respects source quest gate and FE sentinel");
            }
        }
        finally{map.Npcs=savedNpcs;}
        // Ordinary indoor NPCs retain their rule trees and one-time item services.
        var normal=PcSession.New(content,skipOpening:true);normal.State.TestAssisted=true;normal.State.Map=5;normal.EnterRoom(30);
        var indoor=content.Data.Rooms.Single(r=>r.Door==30).Npcs.Single();normal.State.X=indoor.X;normal.State.Y=indoor.Y+8;normal.State.Facing=1;
        Step(normal,x=>x.Talk());Check(normal.State.Story is null&&normal.QuestFlag(15),"Yajirobe's ordinary indoor quest conversation is preserved");
        while(normal.State.Dialogue is not null){Check(normal.CurrentDialoguePage is not null,"Ordinary NPC text is playable");Step(normal,x=>x.AdvanceDialogue());}
        Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(fixture)))==hash,"Retained input checkpoint remains byte-identical");
        return new{Passed=true,Checks=checks,ActualStoryContacts=contacts,SourceContactComparisons=sourceCases,ExactSavedFutures=futures,InputSha256=hash,AssistedApproach=true,RuntimeRomAccessed=false,OriginalCpuExecuted=false,PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false,HumanKiSessionsUsed=0,FullCampaignComplete=false};
    }
}
