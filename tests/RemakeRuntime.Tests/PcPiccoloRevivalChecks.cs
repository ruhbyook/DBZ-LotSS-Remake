using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

internal static class PcPiccoloRevivalChecks
{
    internal static string[] Run(PcContent content,string inputsPath,string output)
    {
        using var inputs=JsonDocument.Parse(File.ReadAllText(inputsPath));var entryPath=inputs.RootElement.GetProperty("EarnedEntry").GetString()!;var brokenPath=inputs.RootElement.GetProperty("BrokenNativeSave").GetString()!;
        var entryText=File.ReadAllText(entryPath);var brokenText=File.ReadAllText(brokenPath);var checks=0;var futures=0;var cases=0;var root=PcCapturePaths.Root(content,output);
        void Check(bool yes,string why){if(!yes)throw new InvalidOperationException(why);checks++;}
        void Step(PcSession g,Action<PcSession> action)
        {var before=g.Save();var copy=PcSession.Restore(content,before);Check(copy.Save()==before,"Revival save is canonical");action(g);action(copy);Check(copy.Save()==g.Save(),"Revival input has exact saved future");_=PcSession.Restore(content,g.Save());futures++;}
        void Enter(PcSession g)
        {for(var n=0;g.State.Story is not null&&n<90;n++)Step(g,s=>s.TickStory());Check(g.State is{Map:1,Story:null}&&g.State.PiccoloField is not null,"Earned interlude releases Piccolo field");}
        var actual=PcSession.LoadSave(content,entryText);var stored=actual.State.StoredParty.Single(p=>p.Curve==2);
        Check(stored is{Hp:0,BodyFlags:0x80,Unavailable:true}&&!actual.State.TestAssisted,"Actual earned input retains the dead Piccolo byte that exposed the blocker");
        var allies=JsonSerializer.Serialize(actual.State.StoredParty.Where(p=>p.Curve is not(0 or 2)));var resources=JsonSerializer.Serialize(new{actual.State.Inventory,actual.State.Hand,actual.State.Zeni,actual.State.AttackRandom,actual.State.DefenseRandom});
        Enter(actual);Check(actual.State.Party[0] is{Id:1,Curve:2,Hp:>0,Unavailable:false,BattlePresent:true,BodyFlags:0xC0},"Fresh source transition revives eligibility as well as HP");
        Check(actual.State.StoredParty.Where(p=>p.Curve is 0 or 2).All(p=>!p.Unavailable&&p.BodyFlags==0xC0&&p.PowerCard is null),"Original C0 writes reset both stored physical records");
        Check(allies==JsonSerializer.Serialize(actual.State.StoredParty.Where(p=>p.Curve is not(0 or 2)))&&resources==JsonSerializer.Serialize(new{actual.State.Inventory,actual.State.Hand,actual.State.Zeni,actual.State.AttackRandom,actual.State.DefenseRandom}),"Revival preserves other actors,stock,hand,money and RNG");
        File.WriteAllText(Path.Combine(root,"earned-piccolo-revived.pcsave.json"),actual.Save());
        var repaired=PcSession.LoadSave(content,brokenText);var expected=JsonSerializer.Deserialize<PcSave>(brokenText)!;
        void Reset(PcFighter p){p.Unavailable=false;p.PowerCard=null;if(p.BodyFlags is not null)p.BodyFlags=0xC0;}
        Reset(expected.Party[0]);foreach(var p in expected.StoredParty.Where(p=>p.Curve is 0 or 2))Reset(p);
        Check(repaired.Save()==JsonSerializer.Serialize(expected),"Already stopped native save changes only chapter-defined presence fields");
        Check(PcSession.Restore(content,repaired.Save()).Save()==repaired.Save(),"Repaired native save is stable on another load");
        foreach(var kind in new[]{0,1})
        {
            var negative=JsonSerializer.Deserialize<PcSave>(brokenText)!;negative.TestAssisted=true;
            if(kind==0){negative.Party[0].Hp=0;negative.Party[0].Unavailable=true;}
            else{negative.PiccoloField=null;negative.Map=0;negative.WorldPlayerGroup=null;negative.Story=null;}
            var copy=PcSession.Restore(content,JsonSerializer.Serialize(negative));Check(copy.State.Party[0].BodyFlags==0x80,"Save repair excludes real KO or unrelated field context");cases++;
        }
        foreach(byte flags in new byte[]{0x80,0xC0,0xD0,0xE4})
        {
            var variant=JsonSerializer.Deserialize<PcSave>(entryText)!;variant.TestAssisted=true;var p=variant.StoredParty.Single(p=>p.Curve==2);p.BodyFlags=flags;p.PowerCard=(flags&32)!=0?(byte)6:null;variant.Party[0].BodyFlags=flags;variant.Party[0].PowerCard=p.PowerCard;if(p.PowerCard is not null){p.BattlePowerBackup=p.Bp;variant.Party[0].BattlePowerBackup=variant.Party[0].Bp;}
            var copy=PcSession.Restore(content,JsonSerializer.Serialize(variant));Enter(copy);Check(copy.State.Party[0].BodyFlags==0xC0&&copy.State.Party[0].PowerCard is null&&copy.State.StoredParty.Single(p=>p.Curve==0).BodyFlags==0xC0,"Source initializer overwrites KO/group/power flags rather than merely ORing present");cases++;
        }
        // Continue the actual earned route with normal walking and menu/card
        // inputs. The fixture variants above are separate assisted components.
        for(var i=0;i<40;i++)Step(actual,s=>s.Move(0,-1));for(var i=0;i<16;i++)Step(actual,s=>s.Move(1,0));for(var i=0;i<10;i++)Step(actual,s=>s.Move(0,-1));Step(actual,s=>s.Move(1,0));
        Step(actual,s=>s.Talk());Check(actual.State.Dialogue?.Script==335,"Revived actual Piccolo reaches King Kai introduction");
        while(actual.State.Dialogue is not null)Step(actual,s=>s.AdvanceDialogue());for(var i=0;i<66;i++)Step(actual,s=>s.TickStory());while(actual.State.Dialogue is not null)Step(actual,s=>s.AdvanceDialogue());
        Check(actual.InPiccoloTraining&&actual.PlanningPlayers.SequenceEqual(new[]{0}),"Actual revived Piccolo can receive training orders");
        Step(actual,s=>s.ChoosePiccoloTrainingCommand(0));var card=Enumerable.Range(0,5).OrderByDescending(i=>actual.State.Hand[i].Attack).First();Step(actual,s=>s.CommitPiccoloTrainingCard(card));
        Check(actual.State.Battle!.Events.Any(e=>!e.EnemyActor)&&!actual.State.TestAssisted,"First actual Piccolo training card executes without edits or assisted flag");
        while(actual.State.Battle.EventCursor<actual.State.Battle.Events.Count)Step(actual,s=>s.AdvanceEvent());
        File.WriteAllText(Path.Combine(root,"earned-piccolo-first-card.pcsave.json"),actual.Save());File.WriteAllText(Path.Combine(root,"repaired-piccolo-field.pcsave.json"),repaired.Save());
        Check(File.ReadAllText(entryPath)==entryText&&File.ReadAllText(brokenPath)==brokenText,"Earlier earned and stopped checkpoints remain unchanged");
        return [$"Piccolo revival:{checks} checks/{futures} exact saved futures/{cases} isolated flag/repair boundary cases. Actual five-day route revives dead stored Piccolo,walks to Kai andexecutes a native training card;already stopped native save repairs only presence fields. No ROM/core,player writes,stat edits on actual route,window or audio device. Captures:{root}","Four explicit flag variants andtwo negative repair cases are assisted components;the actual earned route remains unassisted after its legacy import. Full uninterrupted native campaign acceptance remains open."];
    }
}
