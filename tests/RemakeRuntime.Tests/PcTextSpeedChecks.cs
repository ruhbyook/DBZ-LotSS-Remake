using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

internal static class PcTextSpeedChecks
{
    internal static string[] Run(PcContent content,string output)
    {
        var count=0;var futures=0;var refusals=0;var receipts=0;
        void Check(bool ok,string why){if(!ok)throw new InvalidOperationException(why);count++;}
        void Step(PcSession g,Action<PcSession> command)
        {
            var saved=g.Save();var copy=PcSession.Restore(content,saved);Check(saved==copy.Save(),"Text canonical save");
            command(g);command(copy);Check(g.Save()==copy.Save(),"Text saved future");Check(PcSession.Restore(content,g.Save()).Save()==g.Save(),"Text resulting state reload");futures++;
        }
        void BadSave(PcSession g,Action<JsonNode> alter)
        {
            var j=JsonNode.Parse(g.Save())!;alter(j);try{PcSession.Restore(content,j.ToJsonString());}
            catch(Exception ex)when(ex is InvalidDataException or ArgumentException or InvalidOperationException or JsonException){refusals++;return;}
            throw new InvalidOperationException("Invalid text save accepted");
        }
        var plain=PcSession.New(content,skipOpening:true);var original=plain.Save();
        Check(plain.TextSpeed==2&&!original.Contains("TextSpeed"),"Default normal speed preserves old field-save shape");
        for(var i=0;i<5;i++)
        {
            Step(plain,g=>g.SetTextSpeed(i));var n=JsonNode.Parse(plain.Save())!;n.AsObject().Remove("TextSpeed");
            Check(n.ToJsonString()==JsonNode.Parse(original)!.ToJsonString()&&!plain.State.TestAssisted,"Text setting must not advance a scene or edit stats/economy/RNG");
        }
        foreach(var speed in new[]{-1,5,255})
        {var before=plain.Save();try{plain.SetTextSpeed(speed);}catch(ArgumentOutOfRangeException){Check(plain.Save()==before,"Rejected speed is atomic");refusals++;continue;}throw new InvalidOperationException("Bad speed accepted");}
        BadSave(plain,j=>j["TextSpeed"]=5);
        var script=content.Data.Messages.First(m=>m.Id!=47&&m.Operations.Length>0&&m.Operations.All(o=>o.Kind=="text"&&o.Pages is{Length:>0}&&o.Pages.All(p=>!p.Text.Contains('{')))&&m.Operations[0].Pages![0].Text.Length>=12);
        PcSession Fixture(int speed)
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.SetTextSpeed(speed);
            g.State.Dialogue=new(){Script=script.Id,Reveal=new()};return PcSession.Restore(content,g.Save());
        }
        var durations=new int[5];
        for(var speed=0;speed<5;speed++)
        {
            var g=Fixture(speed);var page=g.CurrentDialoguePage!;var parts=StringInfo.ParseCombiningCharacters(page.Text).Where(at=>page.Text[at]!=' ').ToArray();var economy=JsonSerializer.Serialize(new{g.State.Party,g.State.StoredParty,g.State.Inventory,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom,g.State.StoryFlags});
            Check(g.VisibleDialoguePage!.Text.Length==0&&g.DialogueTextRevealing,"A new typed page starts blank");
            var expected=(parts.Length+PcTextPacing.Writes(speed)-1)/PcTextPacing.Writes(speed)*PcTextPacing.Interval(speed)+6;
            var ticks=0;var previous=0;
            while(g.DialogueTextRevealing)
            {
                Step(g,x=>x.TickDialogueText());ticks++;if(ticks==1)File.WriteAllText(PcCapturePaths.State(content,output,"text-speed-"+speed+"-partial"),g.Save());var visible=g.VisibleDialoguePage!.Text;
                Check(visible.Length>=previous&&page.Text.StartsWith(visible,StringComparison.Ordinal),"Reveal must be a stable prefix without reflowing the full page");previous=visible.Length;
                Check(ticks<=expected,"Text must finish at its chosen cadence");
            }
            Check(ticks==expected&&g.VisibleDialoguePage!.Text==page.Text,"Five choices affect actual glyph pacing");durations[speed]=ticks;
            Check(economy==JsonSerializer.Serialize(new{g.State.Party,g.State.StoredParty,g.State.Inventory,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom,g.State.StoryFlags}),"Typing grants no resources or random draws");
            File.WriteAllText(PcCapturePaths.State(content,output,"text-speed-"+speed),g.Save());
            Step(g,x=>x.ConfirmDialogue());Check(g.State.Dialogue is null||g.State.Dialogue.Reveal is{Cursor:0},"Confirm advances one completed page and starts the next blank");
        }
        Check(durations.Zip(durations.Skip(1)).All(p=>p.First<p.Second),"The five user choices have ordered, distinct durations");
        var fast=Fixture(4);Step(fast,g=>g.TickDialogueText());Check(fast.State.Dialogue!.Reveal!.Pace==1,"Slow cadence saves its fractional interval");
        Step(fast,g=>g.ConfirmDialogue());Check(fast.State.Dialogue!.Reveal is{Fast:true,Cursor:0,Pace:0},"Early confirm accelerates without consuming the page");
        Step(fast,g=>g.TickDialogueText());Check(StringInfo.ParseCombiningCharacters(fast.VisibleDialoguePage!.Text).Count(at=>fast.VisibleDialoguePage.Text[at]!=' ')==3,"Acceleration uses three glyph/control writes, with spacing handled without a glyph delay");
        Step(fast,g=>g.SetTextSpeed(3));Check(fast.State.Dialogue!.Reveal is{Fast:false,Pace:0},"Changing speed resets its old interval and acceleration");
        BadSave(fast,j=>j["Dialogue"]!["Reveal"]!["Cursor"]=-1);BadSave(fast,j=>j["Dialogue"]!["Reveal"]!["Cursor"]=99999);BadSave(fast,j=>j["Dialogue"]!["Reveal"]!["Pace"]=2);BadSave(fast,j=>j["Dialogue"]!["Reveal"]!["TailTicks"]=7);BadSave(fast,j=>j["Dialogue"]!["Reveal"]!["TailTicks"]=1);
        var waiting=Fixture(2);waiting.State.Dialogue!.WaitTicks=2;waiting=PcSession.Restore(content,waiting.Save());
        var waitingState=waiting.Save();Step(waiting,g=>g.TickDialogueText());Check(waiting.Save()==waitingState&&!waiting.DialogueTextRevealing,"A service wait retains text without revealing/skipping its timer");
        try{waiting.ConfirmDialogue();throw new Exception("Wait accepted text confirmation");}catch(InvalidOperationException){Check(waiting.Save()==waitingState,"Service confirmation refusal is atomic");refusals++;}
        Step(waiting,g=>g.TickDialogue());Step(waiting,g=>g.TickDialogue());Check(waiting.DialogueTextRevealing&&waiting.State.Dialogue!.Reveal!.Cursor==0,"After the wait, the same text resumes from its saved cursor");
        var legacy=JsonNode.Parse(Fixture(2).Save())!;legacy["Dialogue"]!.AsObject().Remove("Reveal");
        var loaded=PcSession.Restore(content,legacy.ToJsonString());Check(!loaded.DialogueTextRevealing&&loaded.VisibleDialoguePage!.Text==loaded.CurrentDialoguePage!.Text,"Old saves keep their already displayed page");
        Step(loaded,g=>g.ConfirmDialogue());
        // A real native message reward path: read source card receipt then
        // confirm only after its text is revealed. Its event must execute once.
        var award=content.Data.Messages.First(m=>m.Operations.Length>=2&&m.Operations[0].Kind=="text"&&m.Operations[0].Pages is{Length:>0}&&m.Operations[1] is{Kind:"event",Value:12}&&m.Operations.Count(o=>o.Kind=="event"&&o.Value==12)==1);
        var reward=PcSession.New(content,skipOpening:true);reward.State.TestAssisted=true;reward.State.Dialogue=new(){Script=award.Id,SourceValue=0,SourceKind="item",Reveal=new()};reward=PcSession.Restore(content,reward.Save());
        var stock=reward.State.Inventory.Count;var steps=0;
        while(reward.State.Dialogue is{} d&&d.Operation==0)
        {
            Check(++steps<3000,"Receipt page must finish");
            if(reward.DialogueTextRevealing)
            {Step(reward,g=>g.ConfirmDialogue());Step(reward,g=>g.TickDialogueText());Check(reward.State.Inventory.Count==stock,"Acceleration cannot award an item");}
            else Step(reward,g=>g.ConfirmDialogue());
        }
        Check(reward.State.Inventory.Count==stock+1,"Read receipt executes its item event once");receipts++;
        var after=reward.Save();var copyReward=PcSession.Restore(content,after);Check(copyReward.State.Inventory.Count==stock+1,"Reload cannot replay the reward");
        File.WriteAllText(PcCapturePaths.State(content,output,"text-speed-receipt"),after);
        return [$"Native text speed: {count} assertions,{futures} exact saved futures,{refusals} malformed/input refusals,{receipts} real native receipt; five user cadences, early-press acceleration, setting isolation, legacy full-page compatibility and one-time item progression pass. Plain converted dialogue uses Unicode text elements; original inserted-fragment/global timing and physical UI remain unqualified. No campaign acceptance claim."];
    }
}
