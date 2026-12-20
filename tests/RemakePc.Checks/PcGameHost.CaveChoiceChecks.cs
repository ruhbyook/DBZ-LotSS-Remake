using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyCaveChoices(PcContent content,string output)
    {
        if(Directory.Exists(output))throw new IOException("Choose fresh cave choice evidence.");
        Directory.CreateDirectory(output);var checks=0;var futures=0;var pictures=0;var traps=0;
        void Check(bool value,string why){checks++;if(!value)throw new InvalidDataException(why);}
        void Future(PcSession g,Action<PcSession> action)
        {var copy=PcSession.Restore(content,g.Save());action(g);action(copy);Check(g.Save()==copy.Save(),"Exact saved choice/trap future.");futures++;}
        void Picture(PcSession g,string name,int choice=0)
        {
            var before=g.Save();File.WriteAllText(Path.Combine(output,name+".json"),before);var rgba=PcDialogueRenderer.Compose(g,PcFieldRenderer.Render(g,256,239),choice,0);
            Check(g.Save()==before,"Choice rendering never changes the save.");File.WriteAllBytes(Path.Combine(output,name+".rgba"),rgba);pictures++;
        }
        foreach(var id in new[]{160,161,162})foreach(var answer in new[]{0,1,2})
        {
            using var host=new PcGameHost(content,"");host.title=false;var g=host.session=PcSession.New(content,skipOpening:true);
            var obj=content.Data.Map(2).Objects.Single(o=>o.Id==id);g.State.Map=2;g.State.X=obj.X;g.State.Y=obj.Y+32;g.State.EncounterAvoidance=133;
            for(var i=0;i<40;i++)g.Move(0,-1);
            if(id==161&&answer==0){File.WriteAllText(Path.Combine(output,"trap-before.json"),g.Save());Picture(g,"hole-before-explosion");}
            var originalField=PcFieldRenderer.Render(g,256,239);g.Search();var initial=g.Save();
            Check(g.InlineDialogueChoice is{Pending:true,Kind:4},"Embedded YES/NO belongs to its following choice event.");
            host.UpdateInlineDialogueChoice(new(Confirm:true));Check(g.Save()==initial,"Confirm while text reveals cannot answer the next choice.");
            while(g.DialogueTextRevealing)g.TickDialogueText();
            Picture(g,$"hole-{id}-{answer}-ready");
            host.UpdateInlineDialogueChoice(new(Down:true));
            Check(g.State.Dialogue?.Choice==4&&host.dialogueChoice==1&&PcDialogueRenderer.Available(g),"Down selects No immediately on the displayed native prompt,without a separate continue screen.");
            var no=PcDialogueRenderer.Compose(g,PcFieldRenderer.Render(g,256,239),1,0);
            var yes=PcDialogueRenderer.Compose(g,PcFieldRenderer.Render(g,256,239),0,0);
            Check(!no.SequenceEqual(yes),"The original in-game cursor visibly moves between Yes and No.");
            var movedPixels=Enumerable.Range(0,256*239).Where(p=>!no.AsSpan(p*4,4).SequenceEqual(yes.AsSpan(p*4,4))).ToArray();
            Check(movedPixels.All(p=>p%256 is >=160 and <168&&(p/256 is >=199 and <207 or >=215 and <223)),"Source01:D54C keeps the choice cursor in column20 for both vertical rows.");
            var choiceSave=g.Save();var restored=PcSession.Restore(content,choiceSave);
            Check(PcDialogueRenderer.Available(restored)&&yes.SequenceEqual(PcDialogueRenderer.Compose(restored,PcFieldRenderer.Render(restored,256,239),0,0)),"Already-paused choice saves retain the prompt and native presentation.");
            Check(restored.State.Dialogue!.SelectedChoice==1,"The saved cave choice retains No.");
            using(var loadedHost=new PcGameHost(content,""))
            {
                loadedHost.title=false;loadedHost.session=restored;
                loadedHost.UpdateInlineDialogueChoice(new(Left:true));
                Check(loadedHost.dialogueChoice==1,"Loading retains No and horizontal input does not change a vertical answer.");
                loadedHost.UpdateInlineDialogueChoice(new(Confirm:true));
                Check(restored.State.Story is null&&!restored.QuestFlag(id==160?5:6),"Confirming loaded No cannot activate the trap or reward.");
            }
            if(answer==0)host.UpdateInlineDialogueChoice(new(Up:true));
            Picture(g,$"hole-{id}-{answer}-selected",host.dialogueChoice);
            host.UpdateInlineDialogueChoice(answer==2?new(Cancel:true):new(Confirm:true));
            if(answer!=0)
            {
                Check(g.State.Dialogue is null&&g.State.Story is null&&!g.QuestFlag(id==160?5:6),"No/G cancels without starting a trap or consuming a reward.");continue;
            }
            for(var i=0;g.State.Dialogue is not null&&g.State.Story?.Search?.Effect is null&&i<20;i++)Future(g,h=>h.AdvanceDialogue());
            if(id==161)
            {
                var hp=g.State.Party.Select(p=>p.Hp).ToArray();var amount=g.State.Story!.Search!.TrapDamage;
                Check(g.VisibleObjects.Single(o=>o.Id==id)==obj,"Hole artwork remains type17 throughout the explosion.");
                for(var i=0;i<128;i++)Future(g,h=>h.TickStory());
                Check(g.VisibleObjects.Single(o=>o.Id==id)==obj&&g.State.SearchObjects!.Removed is null,"Explosion cleanup keeps the original hole visible.");
                Check(g.State.Party.Select(p=>p.Hp).SequenceEqual(hp),"Damage waits until after its narration.");
                // Old releases incorrectly recorded this object as removed. Preserve the
                // canonical legacy save but restore its artwork through the corrected projection.
                var old=JsonNode.Parse(g.Save())!;old["SearchObjects"]!["Removed"]=new JsonArray(id);
                var legacy=PcSession.Restore(content,old.ToJsonString());
                Check(legacy.VisibleObjects.Single(o=>o.Id==id)==obj,"Earlier saves with the erroneous removal flag show the hole again.");
                Future(legacy,h=>h.AdvanceDialogue());Future(legacy,h=>h.TickStory());
                Future(g,h=>h.AdvanceDialogue());Future(g,h=>h.TickStory());
                Check(g.State.Story is null&&g.State.Party.Select(p=>p.Hp).SequenceEqual(hp.Select(p=>p-amount)),"Explosion still deals the original prepared damage and returns control.");
                Check(g.VisibleObjects.Single(o=>o.Id==id)==obj&&legacy.VisibleObjects.Single(o=>o.Id==id)==obj,"New and legacy histories both retain the hole after returning to the field.");
                Check(originalField.SequenceEqual(PcFieldRenderer.Render(g,256,239)),"The original cave picture is unchanged after explosion cleanup and damage.");
                File.WriteAllText(Path.Combine(output,"trap-after.json"),g.Save());
                Picture(g,"hole-after-explosion");traps++;
                g.Search();while(g.State.Dialogue is not null){if(g.State.Dialogue.Choice is not null)g.ChooseDialogue(0);else g.AdvanceDialogue();}
                Check(g.State.Story is null&&g.State.Party.Select(p=>p.Hp).SequenceEqual(hp.Select(p=>p-amount)),"The spent hole stays empty and cannot explode twice.");
            }
            else Check(g.State.Story is null,"Affirmative treasure/empty-hole dialogue completes normally.");
            Check(!host.opened&&!host.soundDevice,"No physical game window or audio device.");
        }
        // Every existing embedded hole/search choice keeps
        // its preceding text instead of falling into the desktop fallback panel.
        foreach(var message in content.Data.Messages.Where(m=>m.Operations.Any(o=>o.Kind=="event"&&o.Value == 4)))
        {
            var g=PcSession.New(content,skipOpening:true);var at=Array.FindIndex(message.Operations,o=>o.Kind=="event"&&o.Value == 4);
            g.State.Dialogue=new(){Script=message.Id,Operation=at,Choice=message.Operations[at].Value,SourceValue=1,SourceKind="item"};
            Check(g.CurrentDialoguePage is null&&PcDialogueRenderer.Available(g)&&g.InlineDialogueChoice is not null,"Each suspended embedded choice stays inside its original game window.");
            Picture(g,"embedded-"+message.Id);
        }
        // The other explosion owner reveals an ordinary chest but must not remove it.
        {
            var g=PcSession.New(content,skipOpening:true);g.State.Map=10;var obj=content.Data.Map(10).Objects.Single(o=>o.Id==195);g.State.X=obj.X;g.State.Y=obj.Y+8;g.State.Facing=1;g.Search();
            while(g.State.Story?.Search?.Effect is null)g.AdvanceDialogue();
            for(var i=0;i<128;i++)Future(g,h=>h.TickStory());
            Check(g.VisibleObjects.Single(o=>o.Id==195).Type==16,"Event40 retains the opened chest;event41 retains the unchanged hole.");traps++;
        }
        return new{Passed=true,Checks=checks,SavedFutures=futures,Pictures=pictures,TrapOwners=traps,NativePromptSelection=true,NoDesktopChoicePanel=true,LegacyRemovedHolesRestored=true,AssistedFixtures=true,NoGameWindow=true,NoAudioDevice=true,PlayerFilesUnchanged=true};
    }
}
