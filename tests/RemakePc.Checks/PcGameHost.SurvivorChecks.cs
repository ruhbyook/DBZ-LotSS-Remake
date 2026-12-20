using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifySurvivors(PcContent content,string input,string output)
    {
        Directory.CreateDirectory(output);var checks=0;var futures=0;var pictures=0;var legacy=0;
        void Check(bool ok,string why){checks++;if(!ok)throw new InvalidDataException(why);}
        var digest=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(input)));var loaded=PcSession.LoadSave(content,File.ReadAllText(input));
        using var host=new PcGameHost(content,"",saveDirectory:Path.Combine(output,"isolated profile"));host.title=false;
        PcSession Fixture()
        {
            var g=PcSession.New(content,skipOpening:true);g.State.Map=9;g.State.WorldPlayerGroup=1;g.State.X=2432;g.State.Y=588;g.State.Facing=1;
            g.State.Party=JsonSerializer.Deserialize<List<PcFighter>>(JsonSerializer.Serialize(loaded.State.Party.Where(p=>(p.RosterIdentity??p.Curve) is not(9 or 10)).Take(6)))!;
            g.State.Inventory=[new(1,64)];g.State.StoryFlags.UnionWith(["quest:197","quest:28"]);host.session=g;return g;
        }
        void Step(PcSession g,Action<PcSession> action)
        {
            var before=g.Save();var copy=PcSession.Restore(content,before);Check(copy.Save()==before,"Survivor canonical save.");action(g);action(copy);Check(g.Save()==copy.Save(),"Survivor saved future.");futures++;
        }
        void Ask(PcSession g)
        {
            Step(g,s=>s.Talk());while(g.State.Story is null&&g.State.Dialogue is not null)Step(g,s=>s.AdvanceDialogue());
            Check(g.State.Story?.Stage==PcStoryStage.NamekSurvivors&&g.InlineDialogueChoice is{Kind:25,Pending:true},"Correct original island reaches native recovery-card prompt.");
            while(g.DialogueTextRevealing)g.TickDialogueText();
            Check(PcDialogueRenderer.Available(g),"The offer uses the original game dialogue bubble.");
            Check(g.InlineDialogueChoice!.Page.Text=="..","The patched ROM dots-only prompt is preserved without invented dialogue.");
        }
        void Picture(PcSession g,string name,int choice=0)
        {
            var before=g.Save();var pixels=PcDialogueRenderer.Compose(g,PcFieldRenderer.Render(g,256,239),choice,0);Check(before==g.Save(),"Survivor prompt rendering is read-only.");
            Check(pixels.SequenceEqual(PcDialogueRenderer.Compose(PcSession.Restore(content,before),PcFieldRenderer.Render(PcSession.Restore(content,before),256,239),choice,0)),"Saved native prompt raster.");
            File.WriteAllBytes(Path.Combine(output,name+".rgba"),pixels);File.WriteAllText(Path.Combine(output,name+".pcsave.json"),before);pictures++;
        }
        void Complete(PcSession g)
        {
            var guard=0;while(g.State.Story is not null){Check(++guard<400,"Survivor story completes.");if(g.State.Dialogue is not null)Step(g,s=>s.AdvanceDialogue());else Step(g,s=>s.TickStory());}
        }
        var yes=Fixture();Ask(yes);Picture(yes,"offer-yes");
        host.UpdateInlineDialogueChoice(new(Down:true));Check(yes.State.Dialogue is{Choice:25,SelectedChoice:1},"Native Down selects No.");Picture(yes,"offer-no",1);
        var a=PcDialogueRenderer.Compose(yes,PcFieldRenderer.Render(yes,256,239),0,0);var b=PcDialogueRenderer.Compose(yes,PcFieldRenderer.Render(yes,256,239),1,0);
        var different=Enumerable.Range(0,256*239).Where(i=>!a.AsSpan(i*4,4).SequenceEqual(b.AsSpan(i*4,4))).ToArray();
        Check(different.Length>0&&different.All(i=>i%256 is >=160 and <168&&(i/256 is >=199 and <207 or >=215 and <223)),"YES/NO cursor stays in the native source positions.");
        host.UpdateInlineDialogueChoice(new(Up:true));host.UpdateInlineDialogueChoice(new(Confirm:true));
        Check(yes.NeedsNamekHealingCard&&PcFieldMenuRenderer.NamekHealingCardAvailable(yes),"Yes opens the original healing-card selector.");
        File.WriteAllBytes(Path.Combine(output,"healing-selector.rgba"),PcFieldMenuRenderer.ComposeNamekHealingCard(yes,PcFieldRenderer.RenderMenu(yes)));pictures++;
        var originalCount=yes.State.Party.Count;
        Step(yes,g=>g.TickNamekHealingCard());
        var heldPixels=PcFieldMenuRenderer.ComposeNamekHealingCard(yes,PcFieldRenderer.RenderMenu(yes));
        Step(yes,g=>g.UpdateNamekHealingCard(new(Confirm:true)));
        Check(!yes.NeedsNamekHealingCard&&yes.NamekHealingCardPresentationActive&&yes.State.Inventory.Count==0,"Donation consumes the card while retaining its source picture.");
        for(var tick=0;tick<64;tick++)
        {
            Check(PcFieldMenuRenderer.NamekHealingCardAvailable(yes),"Both conversion delays retain the original card selector.");
            var field=PcFieldRenderer.RenderMenu(yes);var picture=PcFieldMenuRenderer.ComposeNamekHealingCard(yes,field);
            var copy=PcSession.Restore(content,yes.Save());
            Check(picture.SequenceEqual(PcFieldMenuRenderer.ComposeNamekHealingCard(copy,PcFieldRenderer.RenderMenu(copy))),"Saved conversion pause retains its exact card picture.");
            // Conversion changes the world actors, not either retained window.
            Check(picture.AsSpan(0,256*4*96).SequenceEqual(heldPixels.AsSpan(0,256*4*96))&&
                picture.AsSpan(167*256*4).SequenceEqual(heldPixels.AsSpan(167*256*4)),"Healing pause preserves upper card list and lower window.");
            if(tick is 0 or 32 or 63){File.WriteAllBytes(Path.Combine(output,$"conversion-{tick}.rgba"),picture);File.WriteAllText(Path.Combine(output,$"conversion-{tick}.pcsave.json"),yes.Save());pictures++;}
            Step(yes,g=>g.TickStory());
        }
        Check(!yes.NamekHealingCardPresentationActive&&yes.State.Story!.Survivors!.HeldMenu is null,"Reward dialogue releases the retained selector.");
        Complete(yes);
        Check(yes.State.Party.Count==originalCount+2&&yes.State.Party.Count(p=>(p.RosterIdentity??p.Curve) is 9 or 10)==2,"Original recruit pair joins once.");
        Check(yes.State.Inventory.Single().Id==34&&!yes.VisibleNpcs.Any(n=>n.Id is 62 or 63),"Two-star reward and removed healed pair.");
        File.WriteAllText(Path.Combine(output,"recruited.pcsave.json"),yes.Save());
        var room=content.Data.Rooms.First(r=>r.ExteriorMap==9);Step(yes,g=>g.EnterRoom(room.Door));File.WriteAllText(Path.Combine(output,"in-house.pcsave.json"),yes.Save());Step(yes,g=>g.ExitRoom());
        Check(yes.State.NamekField is null&&!yes.VisibleNpcs.Any(n=>n.Id is 62 or 63),"Healed NPC copies stay absent after actual house entry and exit.");
        Check(new[]{69,72,73}.All(id=>yes.VisibleNpcs.Any(n=>n.Id==id)),"Unrelated village casualties are preserved.");
        yes.State.X=2432;yes.State.Y=588;yes.State.Facing=1;Picture(yes,"after-house");
        Step(yes,g=>g.Talk());Check(yes.State.Dialogue?.Script==0x31&&yes.State.Story is null&&yes.State.Party.Count==originalCount+2,"Former survivor location cannot recruit or reward again.");while(yes.State.Dialogue is not null)Step(yes,g=>g.AdvanceDialogue());
        var old=JsonSerializer.Deserialize<PcSave>(yes.Save())!;old.StoryFlags.Remove("namek:survivors-healed");var repaired=PcSession.Restore(content,JsonSerializer.Serialize(old));
        Check(repaired.State.StoryFlags.Contains("namek:survivors-healed")&&!repaired.VisibleNpcs.Any(n=>n.Id is 62 or 63)&&repaired.State.Party.Count==originalCount+2,"Old recruited save repairs its duplicate field sprites.");legacy++;
        var no=Fixture();Ask(no);host.UpdateInlineDialogueChoice(new(Cancel:true));Complete(no);
        Check(no.State.Party.Count==originalCount&&no.State.Inventory.Single().Id==1&&no.VisibleNpcs.Any(n=>n.Id==62)&&!no.State.StoryFlags.Contains("namek:survivors-healed"),"Declining preserves the wounded NPCs, card and original party.");
        var friendly=Fixture();friendly.State.StoryFlags.Remove("quest:28");friendly.State.StoryFlags.UnionWith(["quest:5","quest:6"]);friendly.State.Y=604;var stock=friendly.State.Inventory.ToArray();
        Step(friendly,g=>g.Talk());while(friendly.State.Story is null&&friendly.State.Dialogue is not null)Step(friendly,g=>g.AdvanceDialogue());
        Check(friendly.State.Story?.Survivors?.Phase==PcNamekSurvivorPhase.FriendlyReward&&friendly.State.Dialogue?.Script==0xD0&&!friendly.NeedsNamekHealingCard,"Friendly Dende route never asks for a healing card.");
        while(friendly.DialogueTextRevealing)friendly.TickDialogueText();Picture(friendly,"friendly-reward");Complete(friendly);
        Check(stock.All(friendly.State.Inventory.Contains)&&friendly.State.Inventory.Any(i=>i.Id==34)&&friendly.State.Party.Count==originalCount+2&&friendly.QuestFlag(28)&&friendly.QuestFlag(6)&&!friendly.QuestFlag(23),"Friendly route grants ball and both recruits without card debit or wounded-route flags.");
        Check(Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(input)))==digest,"Player save changed.");
        return new{Passed=true,Checks=checks,CanonicalSavedFutures=futures,Pictures=pictures,LegacyRepairs=legacy,RecruitmentMap=9,Recruits=new[]{35,36},NativeQuestion=true,NativeCardSelector=true,HouseReloadPassed=true,RefusalPassed=true,SourceSaveReadOnly=true,InputSha256=digest,NoPlayerFilesChanged=true,AssistedFixture=true,NoGameWindow=true,NoAudioDevice=true};
    }
}
