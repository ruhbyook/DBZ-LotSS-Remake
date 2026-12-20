using System.Text.Json;
using DbzLotss.RemakeRuntime;
using Raylib_cs;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    internal static object VerifyCrankChoices(PcContent c,string output,bool baseline=false)
    {
        if(Directory.Exists(output))throw new IOException("Preserve prior crank UI evidence.");Directory.CreateDirectory(output);
        var checks=0;var cases=0;var futures=0;var pictures=0;var cursorPixels=0;
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidDataException(why);}
        PcSession Field(int room,bool completed)
        {
            var g=PcSession.New(c,skipOpening:true);g.State.TestAssisted=true;g.State.Map=room;g.State.RoomDoor=null;g.State.Flying=false;g.State.CaveProgress=new();
            if(completed)g.State.StoryFlags.Add("quest:0");else g.State.StoryFlags.Remove("quest:0");
            var obj=c.Data.Map(room).Objects.Single(o=>o.Id==175);g.State.X=obj.X;g.State.Y=obj.Y+8;g.State.Facing=1;
            return PcSession.Restore(c,g.Save());
        }
        string Resources(PcSession g)=>JsonSerializer.Serialize(new{g.State.Party,g.State.StoredParty,g.State.Inventory,g.State.Hand,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom});
        string Puzzle(PcSession g)=>JsonSerializer.Serialize(new{Flags=g.State.StoryFlags.Order().ToArray(),g.State.CaveProgress,g.State.Map,g.State.X,g.State.Y,g.State.Facing});
        void Picture(PcSession g,string name,int choice=0)
        {
            var saved=g.Save();File.WriteAllText(Path.Combine(output,name+".pcsave.json"),saved);
            File.WriteAllBytes(Path.Combine(output,name+".rgba"),PcDialogueRenderer.Compose(g,PcFieldRenderer.Render(g,256,239),choice,0));
            Check(g.Save()==saved,"Crank drawing is read-only.");pictures++;
        }
        if(baseline)
        {
            var g=Field(35,false);g.Search();g.AdvanceDialogue();Picture(g,"old-paused-choice");
            Check(g.State.Dialogue?.Choice==28&&g.State.Story?.Search is{CrankPrompt:true},"The actual crank confirmation owns the saved choice.");
            Check(g.InlineDialogueChoice is null&&!PcDialogueRenderer.Available(g),"The old crank choice drops its native window and enters the host fallback.");
            return new{Passed=true,Baseline=true,Checks=checks,FallbackPanelReproduced=true,Pictures=pictures,NoGameWindow=true,NoAudioDevice=true,PlayerFilesChanged=false};
        }
        var art=c.Data.DialogueArtwork!;var window=art.Windows.Single(w=>w.Family==3);
        var contexts=Enumerable.Range(35,7).SelectMany(room=>new[]{false,true}.Select(done=>(room,done)))
            .Concat(new[]{32,33,42,43,44,45,46}.Select(room=>(room,true)));
        foreach(var (room,done) in contexts)foreach(var answer in new[]{0,1,2})
        {
            using var host=new PcGameHost(c,"");host.title=false;host.session=Field(room,done);var g=host.session;
            var resources=Resources(g);var puzzle=Puzzle(g);g.Search();var entered=g.Save();
            Check(g.InlineDialogueChoice is{Pending:true}&&PcDialogueRenderer.Available(g),"Original crank question and options stay in the game window.");
            Check(host.UpdateInlineDialogueChoice(new(Confirm:true))&&g.Save()==entered,"A text-reveal press cannot also operate the crank.");
            while(g.DialogueTextRevealing)g.TickDialogueText();
            Check(host.UpdateInlineDialogueChoice(new())&&g.State.Dialogue?.Choice==(done?29:28),"Ready text enters its actual Yes/No choice without another continue page.");
            var ready=g.Save();Check(PcSession.Restore(c,ready).Save()==ready,"The ready crank choice saves canonically.");
            var field=PcFieldRenderer.Render(g,256,239);
            foreach(var clock in new[]{0,8})foreach(var choice in new[]{0,1})
            {
                var frame=PcDialogueRenderer.Compose(g,field,choice,clock);var tile=0x127+(clock>>3);
                for(var y=0;y<8;y++)for(var x=0;x<8;x++)
                {
                    var at=((tile/16*8+y)*128+tile%16*8+x)*4;if(art.Symbols[at+3]==0)continue;
                    Check(frame.AsSpan(((199+choice*16+y)*256+160+x)*4,4).SequenceEqual(art.Symbols.AsSpan(at,4)),"Source D54C cursor pixels occupy the original Yes/No rows.");cursorPixels++;
                }
                for(var y=0;y<239;y++)for(var x=0;x<256;x++)
                {
                    var at=(y*256+x)*4;if(window.Pixels[at+3]==0||x is >=32 and <232&&y is >=183 and <231)continue;
                    Check(frame.AsSpan(at,4).SequenceEqual(window.Pixels.AsSpan(at,4)),"Original crank window border and background remain intact.");
                }
            }
            host.UpdateInlineDialogueChoice(InlineChoiceInput(key=>key==KeyboardKey.S));Check(host.dialogueChoice==1,"S selects No through the actual WASD mapping.");
            host.UpdateInlineDialogueChoice(InlineChoiceInput(key=>key==KeyboardKey.W));Check(host.dialogueChoice==0,"W selects Yes through the actual WASD mapping.");
            host.UpdateInlineDialogueChoice(new(Down:true));Check(host.dialogueChoice==1,"Arrow Down selects No.");
            Picture(g,$"room{room}-{done}-{answer}-ready",1);
            using var loaded=new PcGameHost(c,"");loaded.title=false;loaded.session=PcSession.Restore(c,g.Save());var h=loaded.session;
            Check(loaded.dialogueChoice==1&&h.InlineDialogueChoice is{Pending:false}&&PcDialogueRenderer.Available(h),"Older paused choices retain native text,window and selected No after loading.");
            Check(PcDialogueRenderer.Compose(h,PcFieldRenderer.Render(h,256,239),1,0).SequenceEqual(PcDialogueRenderer.Compose(g,field,1,0)),"The saved full crank picture is exact.");
            if(answer==0){host.UpdateInlineDialogueChoice(new(Up:true));loaded.UpdateInlineDialogueChoice(new(Up:true));}
            var input=answer==2?new PcFieldMenuInput(Cancel:true):new PcFieldMenuInput(Confirm:true);
            Check(host.UpdateInlineDialogueChoice(input)&&loaded.UpdateInlineDialogueChoice(input)&&g.Save()==h.Save(),"Saved Yes,No and G/cancel commit the same future.");futures++;
            if(!done&&answer==0)Check(g.State.Story?.CaveQuest?.Script==room-2,"Confirm starts the existing crank controller once.");
            else if(!done)Check(g.State.Dialogue is null&&g.State.Story is null&&Puzzle(g)==puzzle,"No/cancel leaves crank flags and history untouched.");
            else Check(g.CurrentDialoguePage!.Text.Contains("Nothing there"),"A completed mechanism keeps the original response for either answer.");
            var budget=0;while(g.State.Dialogue is not null){Check(++budget<16,"Crank response terminates.");g.AdvanceDialogue();h.AdvanceDialogue();Check(g.Save()==h.Save(),"Saved crank result pages retain the same future.");futures++;}
            Check(Resources(g)==resources&&g.State.Story is null,"Crank choices preserve stock,HP/Ki/BP/XP,RNG and restore field control.");
            if(done)Check(Puzzle(g)==puzzle,"A solved mechanism preserves every flag and its history.");
            Check(!host.opened&&!host.soundDevice&&!loaded.opened&&!loaded.soundDevice,"No game window or audio device was opened.");cases++;
        }
        return new{Passed=true,Checks=checks,Cases=cases,SavedFutures=futures,Pictures=pictures,OriginalCursorPixels=cursorPixels,OriginalWindow=true,NoDesktopOverlay=true,WasdAndArrowControls=true,SourceChoiceKinds=new[]{28,29},NoGameWindow=true,NoAudioDevice=true,NoEmulatorCore=true,PlayerFilesChanged=false,AssistedFixtures=true};
    }
}
