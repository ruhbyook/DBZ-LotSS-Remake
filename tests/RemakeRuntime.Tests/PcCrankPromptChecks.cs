using System.Text.Json;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeGame;
internal static class PcCrankPromptChecks
{
    internal static PcSession Field(PcContent c,string fixture,int room=35,bool finished=false)
    {
        var g=PcSession.Restore(c,File.ReadAllText(fixture));g.State.TestAssisted=true;g.State.Map=room;g.State.RoomDoor=null;g.State.Flying=false;g.State.NamekField=null;g.State.CaveBoulder=null;g.State.CaveProgress=new();g.State.SearchObjects=null;
        foreach(var flag in Enumerable.Range(35,7).Append(0).Append(158))g.State.StoryFlags.Remove($"quest:{flag}");if(finished)g.State.StoryFlags.Add("quest:0");
        var obj=c.Data.Map(room).Objects.Single(o=>o.Id==175);g.State.X=obj.X;g.State.Y=obj.Y+8;g.State.Facing=1;
        return PcSession.Restore(c,g.Save());
    }
    internal static object Baseline(PcContent c,byte[] rom,string fixture)
    {
        var g=Field(c,fixture);g.Search();var source=new OriginalEffectData(rom);var p=0x030000|source.ReadWord(0x03A24B+15*2);
        if(source.ReadByte(p)!=128||source.ReadWord(p+4)!=227)throw new InvalidDataException("Original crank prompt rule changed.");
        return new{Passed=g.State.Dialogue?.Script==227,Baseline=true,ExpectedFirstMessage=227,OriginalFlag=0,NativeMessage=g.State.Dialogue?.Script,NativeQuestScript=g.State.Story?.CaveQuest?.Script,NativeChoice=g.State.Dialogue?.Choice,AssistedApproach=true,OriginalCpuExecuted=false,PlayerFilesTouched=false};
    }
    internal static object Run(PcContent c,byte[] rom,string fixture,string report)
    {
        var checks=0;var futures=0;var cases=0;var activations=0;var guards=0;var declines=0;var finishedCases=0;var rendered=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidOperationException(why);}
        var original=File.ReadAllText(fixture);var source=new OriginalEffectData(rom);
        void Pin(int address,string hex){var bytes=Convert.FromHexString(hex);for(var i=0;i<bytes.Length;i++)Check(source.ReadByte(address+i)==bytes[i],"Original crank conversation/choice script");}
        Pin(0x03A2FC,"8002A320E30020E400");Pin(0x01D8E8,"224CD501AD4700101CAD3407D00EA9808D4816ADA00138E9028DD8019C1B079C2E079C34076B");Pin(0x01D90E,"224CD501AD47001007222BB7014C6BD56B");
        var roots=new[]{0xD796,0xD7A1,0xD7AC,0xD7B7,0xD7C2,0xD7CB,0xD7D6};for(var i=0;i<7;i++){Check(source.ReadWord(0x06D109+(33+i)*2)==roots[i],"All seven source crank scripts");Check(source.ReadByte(0x060000|roots[i])!=11,"Crank script has no already-used refusal branch");}
        void Step(PcSession g,Action<PcSession> action,bool raster=false)
        {var text=g.Save();var copy=PcSession.Restore(c,text);Check(copy.Save()==text,"Crank canonical save");action(g);action(copy);Check(g.Save()==copy.Save(),"Crank exact saved action");Check(PcSession.Restore(c,g.Save()).Save()==g.Save(),"Crank canonical action result");futures++;if(raster){Check(PcFieldRenderer.Render(g).AsSpan().SequenceEqual(PcFieldRenderer.Render(copy)),"Crank saved field raster");rendered++;}}
        void Reject(PcSession g,Action<PcSave> edit)
        {var state=JsonSerializer.Deserialize<PcSave>(g.Save())!;edit(state);try{PcSession.Restore(c,JsonSerializer.Serialize(state));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed crank prompt accepted");}
        string Resources(PcSession g)=>JsonSerializer.Serialize(new{g.State.Party,g.State.StoredParty,g.State.Inventory,g.State.Hand,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom});
        DbzLotss.RemakeCore.Content.Effects.EffectVmMemory Expected(PcSession g)
        {
            var m=new DbzLotss.RemakeCore.Content.Effects.EffectVmMemory(new byte[0x20000]);var h=g.State.CaveProgress!;m.WriteByte(0x1A0,g.State.Map);m.WriteByte(0x1E8,h.Recent);m.WriteByte(0x1E9,h.Previous);m.WriteByte(0x1EA,h.Oldest);
            for(var flag=0;flag<256;flag++)if(g.QuestFlag(flag))m.WriteByte(0x170+(flag>>3),m.ReadByte(0x170+(flag>>3))|(1<<(flag&7)));
            DbzLotss.RemakeDataCompiler.PcNamekCrankReference.Execute(m);var room=g.State.Map;m.WriteByte(0x170+(room>>3),m.ReadByte(0x170+(room>>3))|(1<<(room&7)));return m;
        }
        void Finish(PcSession g){var pages=0;while(g.State.Dialogue is not null){Check(++pages<12,"Crank result text finishes");Step(g,x=>x.AdvanceDialogue());}Check(g.State.Story is null,"Crank releases field control");}
        void Activate(PcSession g)
        {Step(g,x=>x.Search());Check(g.State.Dialogue?.Script==227&&g.State.Story?.Search is{CrankPrompt:true},"Unfinished puzzle asks before every activation");Step(g,x=>x.AdvanceDialogue());Check(g.State.Dialogue?.Choice==28,"Fresh crank uses original choice1C");Step(g,x=>x.ChooseDialogue(0));Check(g.State.Story?.CaveQuest?.Script==g.State.Map-2,"Yes requests matching original crank script");Finish(g);activations++;}
        foreach(var room in Enumerable.Range(35,7))foreach(var used in new[]{false,true})foreach(var done in new[]{false,true})foreach(var answer in new[]{0,1})
        {
            var g=Field(c,fixture,room,done);g.State.CaveProgress=new(){Recent=35,Previous=38,Oldest=0};if(used)g.State.StoryFlags.Add($"quest:{room}");var before=g.Save();var resources=Resources(g);var expected=Expected(g);
            Step(g,x=>x.Search(),true);Check(g.State.Story?.Search is{CrankPrompt:true}&&g.State.Story.CaveQuest is null&&g.State.Dialogue?.Script==(done?228:227),"Search opens source quest0-dependent prompt,not a crank result");
            Check(resources==Resources(g),"Opening prompt has no resource effect");Reject(g,s=>s.Story!.Search!.Map=11);Reject(g,s=>s.Story!.Search!.Object=174);Reject(g,s=>s.Story!.Search!.TrapRank=1);Reject(g,s=>s.Dialogue!.Choice=4);
            Step(g,x=>x.AdvanceDialogue());Check(g.State.Dialogue?.Choice==(done?29:28),"Original first/empty choice handler selected");Reject(g,s=>s.Dialogue!.Operation=2);Reject(g,s=>s.Story!.Search!.CrankPrompt=false);
            Step(g,x=>x.ChooseDialogue(answer));
            if(done)
            {Check(g.State.Story?.Search is{CrankPrompt:true}&&g.State.Dialogue is{Script:228,Operation:2}&&g.CurrentDialoguePage!.Text.Contains("Nothing there"),"Both empty-puzzle answers keep original Nothing-there continuation");Finish(g);Check(g.Save()==before,"Finished puzzle leaves all state unchanged");finishedCases++;}
            else if(answer==1){Check(g.Save()==before,"Decline changes no flags,history,resources,time or position");declines++;}
            else
            {
                Check(g.State.Story?.CaveQuest?.Script==room-2,"Confirm reaches the existing native crank controller even when room was used");Finish(g);var h=g.State.CaveProgress!;
                Check((h.Recent,h.Previous,h.Oldest)==(expected.ReadByte(0x1E8),expected.ReadByte(0x1E9),expected.ReadByte(0x1EA)),"Repeat/new activation matches unchanged original history producer");
                for(var flag=0;flag<256;flag++)Check(g.QuestFlag(flag)==((expected.ReadByte(0x170+(flag>>3))&(1<<(flag&7)))!=0),"Every crank quest flag matches source");Check(resources==Resources(g),"Activation preserves party,stock,money and RNG");activations++;
            }
            cases++;
        }
        var solve=Field(c,fixture,36);var money=Resources(solve);
        foreach(var room in new[]{36,38,41}){solve.State.Map=room;var obj=c.Data.Map(room).Objects.Single(o=>o.Id==175);solve.State.X=obj.X;solve.State.Y=obj.Y+8;Activate(solve);}
        Check(solve.QuestFlag(0)&&solve.QuestFlag(158)&&Resources(solve)==money,"Confirmed correct triple opens original cave route without a resource grant");
        Step(solve,x=>x.Search());Check(solve.State.Dialogue?.Script==228,"Solved puzzle switches to empty prompt");Step(solve,x=>x.AdvanceDialogue());File.WriteAllText(Path.Combine(Path.GetDirectoryName(report)!,"crank13531-empty-choice.pcsave.json"),solve.Save());Step(solve,x=>x.ChooseDialogue(0));Finish(solve);
        // The solved outer cave has alternate room destinations. Retaining
        // the valid three-crank history must not prevent saving inside them.
        foreach(var room in new[]{32,33,42,43,44,45,46})foreach(var answer in new[]{0,1})
        {
            var revisit=PcSession.Restore(c,solve.Save());revisit.State.Map=27;
            var entrance=c.Data.Map(27).Warps.Single(w=>w.DestinationMap==room);
            revisit.State.X=entrance.X;revisit.State.Y=entrance.Y+9;revisit.State.Facing=1;
            Step(revisit,x=>{x.State.EncounterDelay=59;x.Move(0,-1);});
            Check(revisit.State.Map==room,"Solved cave entrance reaches its alternate room");
            var approach=0;
            while(revisit.State.Y>67){Check(++approach<300,"Revisit mechanism can be approached");Step(revisit,x=>{x.State.EncounterDelay=59;x.Move(0,-1);});}
            var before=revisit.Save();
            Step(revisit,x=>x.Search());
            Check(revisit.State.Story?.Search is{CrankPrompt:true}&&revisit.State.Dialogue?.Script==228,"Solved alternate mechanism owns the original empty prompt");
            Step(revisit,x=>x.AdvanceDialogue());
            Check(revisit.State.Dialogue?.Choice==29&&revisit.State.Dialogue.UnportedEvent is null,"Alternate mechanism has a working confirmation");
            Step(revisit,x=>x.ChooseDialogue(answer));
            Check(revisit.CurrentDialoguePage!.Text.Contains("Nothing there"),"Both solved-alternate answers show original empty response");
            Finish(revisit);Check(revisit.Save()==before,"Revisit preserves solved history,flags and resources");finishedCases++;cases++;
        }
        Check(File.ReadAllText(fixture)==original,"Read-only later checkpoint preserved");
        return new{Passed=true,Checks=checks,PromptCases=cases,DeclinedFresh=declines,FinishedPuzzleResponses=finishedCases,ConfirmedActivations=activations,ExactSavedFutures=futures,MalformedStatesRejected=guards,SavedRasters=rendered,CorrectTripleUnlocked=true,AssistedFixtures=true,OriginalCpuExecuted=false,RuntimeRomAccessed=false,PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false,HumanKiSessionsUsed=0,FullCampaignComplete=false};
    }

}
