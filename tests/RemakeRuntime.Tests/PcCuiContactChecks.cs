using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeDataCompiler;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcCuiContactChecks
{
    internal static object Run(PcContent content,byte[] rom,string fixture,bool baseline=false)
    {
        var checks=0;var futures=0;var rounds=0;var victories=0;var guards=0;
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidOperationException(why);}
        var original=File.ReadAllText(fixture);var hash=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(fixture)));
        PcSession Field(int facing=1,bool ball=false)
        {
            var g=PcSession.Restore(content,original);g.State.TestAssisted=true;
            Check(g.State.Phase==PcPhase.Field&&g.State.Story is null&&g.State.Dialogue is null,"Retained Namek field checkpoint");
            g.State.Map=9;g.State.RoomDoor=null;g.State.Flying=false;g.State.NamekField=null;g.State.CaveProgress=null;g.State.CaveBoulder=null;
            foreach(var f in new[]{0,29,30})g.State.StoryFlags.Remove($"quest:{f}");if(ball)g.State.StoryFlags.Add("quest:0");
            var npc=content.Data.Map(9).Npcs.Single(n=>n.Id==67);g.State.Facing=facing;
            g.State.X=npc.X+(facing==2?4:facing==3?-4:0);g.State.Y=npc.Y+(facing==0?-4:facing==1?8:0);
            return PcSession.Restore(content,g.Save());
        }
        if(baseline)
        {
            var talk=Field();var walk=Field();var request=PcGinyuDuoReference.Contact(rom,talk.State);talk.Talk();walk.Move(0,-1);
            return new{Passed=talk.State.Battle?.Encounter==36,Baseline=true,OriginalRequest=request,TalkPending=talk.State.PendingFieldScript,TalkStory=talk.State.Story?.Stage,TalkEncounter=talk.State.Battle?.Encounter,WalkPending=walk.State.PendingFieldScript,WalkEncounter=walk.State.Battle?.Encounter,AssistedApproach=true,InputSha256=hash};
        }
        void Step(PcSession g,Action<PcSession> action,bool render=false)
        {
            var save=g.Save();var copy=PcSession.Restore(content,save);Check(copy.Save()==save,"Cui contact canonical save");action(g);action(copy);
            Check(g.Save()==copy.Save(),"Cui contact exact saved future");var after=g.Save();Check(PcSession.Restore(content,after).Save()==after,"Cui contact result restores exactly once");
            if(render)Check(PcFieldRenderer.Render(g).AsSpan().SequenceEqual(PcFieldRenderer.Render(copy)),"Saved Cui field frame is exact");futures++;
        }
        void Reject(PcSession g,Action<PcSave> change)
        {var state=JsonSerializer.Deserialize<PcSave>(g.Save())!;change(state);try{PcSession.Restore(content,JsonSerializer.Serialize(state));}catch(InvalidDataException){guards++;return;}throw new InvalidOperationException("Malformed Cui contact accepted");}
        string Resources(PcSession g)=>JsonSerializer.Serialize(new{Party=g.State.Party.Select(p=>new{p.Id,p.Curve,p.Level,p.Hp,p.Ki,p.Bp,p.MaxHp,p.MaxKi,p.Experience}),g.State.StoredParty,g.State.Inventory,g.State.Zeni});
        var source=new OriginalEffectData(rom);var script=Convert.FromHexString("1B1213410C20112404FAD5010C1E0C1D1018248F1B1B2101");
        Check(source.ReadWord(0x06D109+23*2)==0xD5EE,"Actual script17hex contact entry");
        for(var i=0;i<script.Length;i++)Check(source.ReadByte(0x06D5EE+i)==script[i],"Entire original Cui contact script");
        Check(source.ReadWord(0x03B6A8+33*2)==0xBF58&&source.ReadByte(0x03BF58)==0x22&&source.ReadWord(0x03BF59)==0x9336,"Native21 reloads interaction objects after the original fade");
        var contacts=0;
        foreach(var facing in new[]{0,1,2,3})foreach(var ball in new[]{false,true})
        {
            var g=Field(facing,ball);Check(PcGinyuDuoReference.Contact(rom,g.State)==23,"Source contact exists before the usual Cui gate, with or without the ball");
            var resources=Resources(g);Step(g,x=>x.Talk());
            Check(g.State.Story?.Stage==PcStoryStage.NamekCui&&g.State.Battle?.Encounter==36&&g.State.Dialogue is null&&g.State.PendingFieldScript is null,"Contact starts Cui's real battle without the arrival scene");
            Check(!g.QuestFlag(29)&&!g.QuestFlag(30)&&g.QuestFlag(0)==ball&&resources==Resources(g),"Admission grants no quest flags,healing,XP or items");contacts++;
            Reject(g,s=>s.Story!.Cui!.Phase=PcNamekCuiPhase.Appearance);Reject(g,s=>s.StoryFlags.Add("quest:30"));Reject(g,s=>s.Story!.Cui!.OriginY++);
        }
        var retreats=0;
        foreach(var ball in new[]{false,true})foreach(var facing in new[]{0,1,2,3})
        {
            var retreat=Field(facing,ball);Step(retreat,x=>x.Talk());var seed=(retreat.State.AttackRandom,retreat.State.DefenseRandom);var hand=retreat.State.Hand.ToArray();
            var hp=retreat.State.Party.Select(p=>(p.Hp,p.Ki,p.Experience)).ToArray();var stock=retreat.State.Inventory.Select(i=>i.Id).ToArray();var position=(retreat.State.X,retreat.State.Y,retreat.State.Facing);
            Step(retreat,x=>Check(x.TryRun(),"Original C41=20 contact permits retreat"));
            Check(retreat.State.Phase==PcPhase.Field&&retreat.State.Story is null&&retreat.State.Battle is null&&!retreat.QuestFlag(29)&&!retreat.QuestFlag(30)&&retreat.QuestFlag(0)==ball,"Retreat does not mark Cui defeated or consume the optional contact");
            Check((retreat.State.AttackRandom,retreat.State.DefenseRandom)==seed&&retreat.State.Hand.SequenceEqual(hand)&&retreat.State.Party.Select(p=>(p.Hp,p.Ki,p.Experience)).SequenceEqual(hp)&&retreat.State.Inventory.Select(i=>i.Id).SequenceEqual(stock)&&position==(retreat.State.X,retreat.State.Y,retreat.State.Facing),"Forced retreat skips RNG and preserves hand,resources,XP,items and approach");
            Step(retreat,x=>x.Talk());Check(retreat.State.Battle?.Encounter==36,"Player can approach Cui again after retreat");retreats++;
        }
        var walking=Field();Step(walking,x=>x.Move(0,-1));Check(walking.State.Battle?.Encounter==36,"Walking uses the same independent contact owner");
        // Previous executables saved exactly this pending contact without a story.
        var pending=Field();pending.State.PendingFieldScript=23;var recovered=PcSession.Restore(content,pending.Save());
        Check(recovered.State.Battle?.Encounter==36&&recovered.State.PendingFieldScript is null,"Old stopped contact resumes without replay or stat edits");
        Check(PcSession.Restore(content,recovered.Save()).Save()==recovered.Save(),"Recovered battle does not initialize twice");
        var remote=Field();remote.State.X+=256;remote.State.PendingFieldScript=23;var remoteSave=remote.Save();
        Check(PcSession.Restore(content,remoteSave).State.Battle is null,"An unrelated pending save does not manufacture a remote contact");
        void Win(PcSession g,bool contact)
        {
            // Assisted combat only: retain the actual battle owner and let the
            // native round,damage,result,reward and field callbacks complete.
            g.State.Party[0].Bp=0xFFFFFF;g.State.Battle!.Enemies[0].Hp=1;var xp=g.State.Party[0].Experience;
            var attempts=0;while(g.State.Phase==PcPhase.Battle)
            {
                Check(++attempts<=12,"Assisted native Cui battle terminates");Step(g,x=>x.CommitRound([new(0,0,0,0)]));rounds++;
                while(g.State.Battle!.EventCursor<g.State.Battle.Events.Count)Step(g,x=>x.AdvanceEvent());
            }
            Check(g.State.Phase==PcPhase.Victory&&!g.QuestFlag(29)&&g.QuestFlag(30)==!contact,"Victory waits for the existing receipt before flags");
            Step(g,x=>PcBattleDropChecks.FinishVictory(x),true);Check(g.State.Party[0].Experience==xp+1600,"Actual original Cui1600XP is granted once");
            Check(g.QuestFlag(29)==contact&&g.QuestFlag(30),"Contact victory sets original flags29/30;normal gate retains its later flag timing");
            if(contact)
            {
                Reject(g,s=>s.Story!.Cui!.Timer=24);Reject(g,s=>s.StoryFlags.Remove("quest:29"));
                var frame=PcFieldRenderer.Render(g);Check(frame.Length==256*224*4,"Contact aftermath renders at the actual NPC location");
                for(var i=0;i<24;i++){Check(!g.Move(1,0)&&!g.ToggleFlight(),"Original post-contact pause owns field control");Step(g,x=>x.TickStory(),i==23);}
            }
            Check(g.State.Story?.Cui?.Phase==PcNamekCuiPhase.Vanishing,"Cui reaches the existing15-frame fade");
            for(var i=0;i<15;i++)Step(g,x=>x.TickStory(),i==0||i==14);
            Check(g.State.Story is null&&g.State.Phase==PcPhase.Field&&g.QuestFlag(29)&&g.QuestFlag(30)&&g.VisibleNpcs.All(n=>n.Id!=67),"Completed Cui disappears and releases ordinary field control");
            var finalXp=g.State.Party[0].Experience;Step(g,x=>x.Move(0,0));Step(g,x=>x.Talk());
            Check(g.State.Story is null&&g.State.Party[0].Experience==finalXp,"No duplicate Cui arrival or reward after return");victories++;
        }
        foreach(var ball in new[]{false,true}){var g=Field(ball:ball);Step(g,x=>x.Talk());Win(g,true);}
        // Preserve the existing automatic arrival path and its legacy JSON shape.
        var normal=Field(ball:true);normal.State.StoryFlags.Add("quest:30");Step(normal,x=>x.Move(0,0));
        Check(normal.State.Story?.Cui?.Phase==PcNamekCuiPhase.Appearance&&!normal.Save().Contains("\"Contact\":"),"Normal Cui gate keeps its existing save format");
        for(var i=0;i<39;i++)Step(normal,x=>x.TickStory());
        while(normal.State.Dialogue is not null)Step(normal,x=>x.AdvanceDialogue());
        var normalSeed=(normal.State.AttackRandom,normal.State.DefenseRandom);Step(normal,x=>Check(!x.TryRun(),"Usual Cui arrival retains original no-run40 control"));
        Check((normal.State.AttackRandom,normal.State.DefenseRandom)==normalSeed&&normal.State.Battle!.RunFailureLatched,"Usual Cui Run refusal draws no escape RNG");Win(normal,false);
        Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(fixture)))==hash,"Input checkpoint remains unchanged");
        return new{Passed=true,Checks=checks,ActualContacts=contacts,NativeRounds=rounds,NativeVictories=victories,ExactSavedFutures=futures,MalformedStatesRejected=guards,RecoveredStoppedContacts=1,SourceForcedRetreats=retreats,InputSha256=hash,AssistedFixtures=true,RuntimeRomAccessed=false,OriginalCpuExecuted=false,PlayerFilesTouched=false,GameWindowOpened=false,AudioDeviceOpened=false,HumanKiSessionsUsed=0,FullCampaignComplete=false};
    }
}
