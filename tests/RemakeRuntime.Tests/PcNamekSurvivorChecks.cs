using DbzLotss.RemakeGame;
using System.Text.Json;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeRuntime;
using DbzLotss.RemakeDataCompiler;

internal static class PcNamekSurvivorChecks
{
    internal static string[] Run(PcContent content,byte[] rom)
    {
        var data=content.Data;var source=new OriginalEffectData(rom);var futures=0;var cases=0;
        void Check(bool value,string why){if(!value)throw new InvalidOperationException(why);}
        void Step(PcSession game,Action<PcSession> action)
        {var saved=game.Save();var copy=PcSession.Restore(content,saved);Check(copy.Save()==saved,"Survivor canonical save");action(game);action(copy);Check(copy.Save()==game.Save(),"Survivor saved future");_ = PcSession.Restore(content,game.Save());futures++;}
        void Reject(PcSession g,Action<PcSave> change)
        {var state=JsonSerializer.Deserialize<PcSave>(g.Save())!;change(state);try{PcSession.Restore(content,JsonSerializer.Serialize(state));}catch(InvalidDataException){return;}throw new InvalidOperationException("Bad survivor state accepted");}
        Check(source.ReadWord(0x06D109+21*2)==0xD553&&source.ReadWord(0x03B6A8+21*2)==0xBB87&&source.ReadWord(0x03B6A8+25*2)==0xBC75,"Source script/native entry selectors");
        var script=Convert.FromHexString("0C1B134016221341165013101682131116FF0B1C73D505D0000C1C1B171B19010C1E05C2000B208CD51B1510201B16102005C4001B191291D505C3000C171B170D200C0601");
        for(var i=0;i<script.Length;i++)Check(source.ReadByte(0x06D553+i)==script[i],"Actual complete script15 bytes");
        PcSession Fixture(int partyCount,bool guard=false)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.Map=9;g.State.WorldPlayerGroup=1;g.State.X=2432;g.State.Y=guard?604:588;g.State.Facing=1;
            g.State.Party=[];for(var i=0;i<partyCount;i++){int[] ids=[9,10,11,12,13,1,57,64,84];var f=i<7?PcFighter.Create(data,ids[i],i,9):PcFighter.Create(data,35+i-7);if(i>=7){f.Curve=9+i-7;f.Level=15;}f.Hp=Math.Min(f.MaxHp,5+i);f.Ki=Math.Min(f.MaxKi,2);f.Experience+=7;f.Status=2;f.ActionCursor=4;f.StatusGate=3;g.State.Party.Add(f);}
            g.State.StoryFlags.Add("quest:197");if(guard)g.State.StoryFlags.Add("quest:5");else g.State.StoryFlags.Add("quest:28");
            return g;
        }
        void Ask(PcSession g)
        {
            Step(g,x=>x.Talk());
            while(g.State.Story is null&&g.State.Dialogue is not null)Step(g,x=>x.AdvanceDialogue());
            Check(g.State.Story?.Stage==PcStoryStage.NamekSurvivors,"NPC message event connects script15");
            Step(g,x=>x.AdvanceDialogue());Check(g.State.Dialogue?.Choice==25,"Source yes/no offer");
        }
        void Complete(PcSession g)
        {
            for(var i=0;g.State.Story is not null&&i<150;i++)
            {
                if(g.State.Dialogue?.PendingGift is not null)Step(g,x=>x.ReplaceForGift(1));
                else if(g.State.Dialogue is not null)
                {if(g.CurrentDialoguePage?.Text.Contains("star Dragon Ball.")==true)Check(g.CurrentDialoguePage.Text.Contains("2"),"Original two-star number context");Step(g,x=>x.AdvanceDialogue());}
                else if(g.StoryNeedsTicks)Step(g,x=>x.TickStory());
                else throw new InvalidOperationException("Survivor interaction lost its owner");
            }
            Check(g.State.Story is null,"Survivor field return");
        }
        foreach(var item in data.Items)
        {
            var g=Fixture(2);g.State.Inventory=[new(item.Id,item.Attributes)];var party=JsonSerializer.Serialize(g.State.Party);var economy=(g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni);
            Ask(g);Step(g,x=>x.ChooseDialogue(0));
            var expected=item.Id<5||item.Id==8||item.Id==14||item.Id==15;
            Check(g.NeedsNamekHealingCard==expected,"Source recovery-card whitelist");
            if(expected)
            {
                var invalid=Fixture(2);invalid.State.Inventory=[new(23,80),new(item.Id,item.Attributes)];Ask(invalid);Step(invalid,x=>x.ChooseDialogue(0));
                var before=invalid.Save();try{invalid.GiveNamekHealingCard(0);throw new InvalidOperationException("Accepted non-recovery card");}catch(ArgumentException){}
                Check(invalid.Save()==before,"Invalid offered card is atomic");
                Step(g,x=>x.GiveNamekHealingCard(0));Check(g.State.Inventory.Count==0,"One recovery card consumed");
                Reject(g,s=>s.Story!.Survivors!.Ticks=32);Reject(g,s=>s.Story!.Stage=PcStoryStage.NamekJourney);
                for(var t=0;t<31;t++)Step(g,x=>x.TickStory());Check(g.VisibleNpcs.Any(n=>n.Type==40),"First source32 wait preserves survivor pose");
                Step(g,x=>x.TickStory());Check(g.VisibleNpcs.Any(n=>n.Id==62&&n.Type==39),"Native16 converts visible type28 records");
                Complete(g);Check(g.State.Inventory.SequenceEqual(new[]{new PcInventoryItem(34,source.ReadByte(0x01C584+34))})&&g.State.Party.Count==4,"Ball and two recruits after card offer");
                foreach(var p in g.State.Party.Where(p=>p.Curve is 9 or 10))
                {
                    var record=0x02B214+p.Id*14;
                    Check(p.Level==source.ReadByte(record+1)&&p.Hp==source.ReadWord(record+2)&&p.MaxHp==p.Hp&&p.Bp==((long)(ushort)source.ReadWord(record+4)|(long)source.ReadByte(record+6)<<16)&&p.Ki==source.ReadWord(record+7)&&p.Experience==0,"NativeBCF2 original recruit base records");
                }
                Check(!g.VisibleNpcs.Any(n=>n.Id is 62 or 63),"Native17 removes converted records until reload");
                Check(g.State.Party.Take(2).All(p=>p.Hp<15&&p.Ki<=2&&p.Status==0&&p.ActionCursor==0&&p.StatusGate==3),"Existing wounded stats retained and exact native clears");
                var future=g.Save();try{g.GiveNamekHealingCard(0);throw new InvalidOperationException("Repeat handover accepted");}catch(ArgumentException){}Check(g.Save()==future,"Duplicate reward guard");
                if(item.Id==0)
                {
                    var room=data.Rooms.First(r=>r.ExteriorMap==9);Step(g,x=>x.EnterRoom(room.Door));Check(g.State.NamekField is null,"Interior rebuild releases removed field records");
                    Step(g,x=>x.ExitRoom());Check(!g.VisibleNpcs.Any(n=>n.Id is 62 or 63),"Healed recruits stay absent on outdoor return");
                    g.State.X=2432;g.State.Y=588;g.State.Facing=1;Step(g,x=>x.Talk());Check(g.State.Dialogue?.Script==0x31&&g.State.Story is null&&g.State.Party.Count==4,"The healed location cannot grant recruits again");
                }
            }
            else
            {Complete(g);Check(JsonSerializer.Serialize(g.State.Party)==party&&g.State.Inventory.Single().Id==item.Id&&g.VisibleNpcs.Any(n=>n.Id==62),"No-card refusal consumes nothing and leaves type28 records");}
            Check(g.QuestFlag(23)&&!g.QuestFlag(32)&&!g.QuestFlag(6)&&g.QuestFlag(197)&&(g.State.AttackRandom,g.State.DefenseRandom,g.State.Zeni)==economy,"Original completion flags and unchanged RNG/Zeni");cases++;
        }
        var refused=Fixture(2);refused.State.Inventory=[new(1,64)];Ask(refused);Step(refused,x=>x.ChooseDialogue(1));Complete(refused);
        Check(refused.State.Inventory.Count==1&&refused.State.Party.Count==2,"Explicit No leaves healing card and party intact");
        // Exercise the actual friendly guard conversation as an alternative entry.
        var friendly=Fixture(2,true);friendly.State.StoryFlags.Add("quest:6");friendly.State.Inventory=[new(1,64)];
        Step(friendly,x=>x.Talk());while(friendly.State.Story is null&&friendly.State.Dialogue is not null)Step(friendly,x=>x.AdvanceDialogue());
        Check(friendly.State.Story?.Survivors?.Phase==PcNamekSurvivorPhase.FriendlyReward&&friendly.State.Dialogue?.Script==0xD0&&!friendly.NeedsNamekHealingCard,"Dende's friendly route bypasses the recovery offer");
        Complete(friendly);Check(friendly.State.Inventory.Any(i=>i.Id==1)&&friendly.State.Inventory.Any(i=>i.Id==34)&&friendly.QuestFlag(6)&&!friendly.QuestFlag(23),"Friendly recruitment preserves recovery cards and unrelated flags");
        Check(friendly.State.Party.Count==4&&!friendly.VisibleNpcs.Any(n=>n.Id is 60 or 61),"Friendly guard entry and removal");
        // Full bag replacement is still owned by the ordinary gift controller.
        var full=Fixture(7);full.State.Inventory=Enumerable.Range(0,24).Select(i=>new PcInventoryItem(i==0?1:23,80)).ToList();
        Ask(full);Step(full,x=>x.ChooseDialogue(0));Step(full,x=>x.GiveNamekHealingCard(0));
        full.State.Inventory.Add(new(0,64)); // Explicit fixture mutation after card debit: force a full reward bag.
        while(full.State.Dialogue?.PendingGift is null){if(full.State.Dialogue is not null)Step(full,x=>x.AdvanceDialogue());else Step(full,x=>x.TickStory());}
        Check(full.CurrentDialoguePage is null&&full.State.Dialogue.PendingGift==34,"Pending Dragon Ball in full bag");
        var savedFull=full.Save();try{full.ReplaceForGift(0);throw new InvalidOperationException("Protected discard accepted");}catch(ArgumentException){}
        Check(full.Save()==savedFull,"Protected replacement is atomic");Step(full,x=>x.ReplaceForGift(23));
        Check(full.State.Party.Count==9&&full.State.Inventory.Count==24&&full.State.Inventory.Last().Id==34,"Full bag and nine physical party records");
        foreach(var count in new[]{1,3,6,9})
        {
            var g=Fixture(count);g.State.Inventory=[new(1,64)];Ask(g);Step(g,x=>x.ChooseDialogue(0));Step(g,x=>x.GiveNamekHealingCard(0));Complete(g);
            Check(g.State.Party.Count==(count==9?9:count+2),"Native19 capacity and full-party skip");cases++;
        }
        // Native19 preserves rescued child0C's record after the inserted Namekians.
        var child=Fixture(3);var dende=new PcFighter{Id=84,Curve=12,Level=1,Hp=3,MaxHp=5,Bp=1};child.State.Party[2]=dende;
        var childBefore=JsonSerializer.Serialize(dende);child.State.Inventory=[new(1,64)];Ask(child);Step(child,x=>x.ChooseDialogue(0));Step(child,x=>x.GiveNamekHealingCard(0));Complete(child);
        Check(child.State.Party.Select(p=>p.Curve).SequenceEqual(new int?[]{0,1,9,10,12})&&JsonSerializer.Serialize(child.State.Party.Last())==childBefore,"Retained rescued child0C moves after both recruits");
        // The new named owner rejects forged gift/phase state on load.
        var bad=Fixture(2);bad.State.Inventory=[new(1,64)];Ask(bad);Reject(bad,s=>s.Dialogue!.Choice=4);Reject(bad,s=>s.Story!.Survivors=null);
        return [$"Independent Namek survivors pass {cases} recovery-card/party cases and {futures} canonical saved futures through NPC talk,yes/no,card debit,two waits,Dragon Ball and recruitment.",
            "Source script15/native selectors and original recruit records match; full inventory/protected discard,ordered rescued child0C retention,full party skip,temporary NPC conversion/removal and unchanged existing resources pass without CPU/player files.",
            "Guard challenge,Namek cave/Cui/later story,complete NPC text/presentation/audio and full independent campaign remain unfinished; roster/stat/flag fixtures are component evidence."];
    }
}
