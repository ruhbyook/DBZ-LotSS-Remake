using System.Text.Json;
using DbzLotss.RemakeRuntime;
using Raylib_cs;
namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    internal static object VerifyGravitySelector(PcContent content,string output)
    {
        if(Directory.Exists(output))throw new IOException("Choose fresh gravity selector evidence.");
        Directory.CreateDirectory(output);var checks=0;var pictures=0;var futures=0;var modes=new[]{"WASD","arrows","rebound","controller"};
        void Check(bool yes,string why){checks++;if(!yes)throw new InvalidDataException(why);}
        PcSession Fixture()
        {
            var g=PcSession.New(content,skipOpening:true);g.State.TestAssisted=true;g.State.Map=61;g.State.RoomDoor=158;g.State.X=128;g.State.Y=139;g.State.Facing=1;g.State.WorldPlayerGroup=0;
            g.State.Party=[PcFighter.Create(content.Data,57,0,17)];g.State.Party[0].Hp=5;g.State.Party[0].Ki=1;
            g.State.StoredParty=[PcFighter.Create(content.Data,9,1,20)];g.State.GokuShipField=new(){NamekOrder=[1]};g.State.PendingFieldScript=69;
            Check(g.ContinuePendingStory(),"Machine request reaches the native gravity owner");
            g.AdvanceDialogue();g.AdvanceDialogue();g.AdvanceDialogue();for(var i=0;i<97;i++)g.TickDialogue();return g;
        }
        string Resources(PcSession g)=>JsonSerializer.Serialize(new{g.State.Party,g.State.StoredParty,g.State.Inventory,g.State.Hand,g.State.Zeni,g.State.AttackRandom,g.State.DefenseRandom,g.State.GokuShipField,g.State.StoryFlags,g.State.Ticks});
        void Picture(PcSession g,string name)
        {
            var before=g.Save();var field=PcFieldRenderer.Render(g,256,239);var view=g.InlineDialogueChoice!;
            Check(view.Kind==45&&PcDialogueRenderer.Available(g),"Gravity uses the native dialogue presentation");
            var image=PcDialogueRenderer.Compose(g,field,displayFrame:0);
            var expected=PcDialogueRenderer.ComposePage(g,field,view.Page,displayFrame:0,continuation:false);
            Check(image.AsSpan().SequenceEqual(expected),"Only the original prompt/value appear, without a YES/NO or continue cursor");
            var copy=PcSession.Restore(content,before);Check(copy.Save()==before,"Gravity selector save is canonical");
            Check(PcDialogueRenderer.Compose(copy,PcFieldRenderer.Render(copy,256,239),displayFrame:0).AsSpan().SequenceEqual(image),"Loaded selector retains the exact native picture");
            Check(before==g.Save(),"Drawing the selector cannot change the game");
            copy.AdjustGravity(1);var future=PcSession.Restore(content,before);future.AdjustGravity(1);Check(copy.Save()==future.Save(),"Loaded numeric selection has the same future");futures++;
            File.WriteAllText(Path.Combine(output,name+".pcsave.json"),before);File.WriteAllBytes(Path.Combine(output,name+".rgba"),image);pictures++;
        }
        foreach(var mode in modes)
        {
            var g=Fixture();using var host=new PcGameHost(content,"");host.title=false;host.session=g;host.keyboardBindings=PcKeyboardBindings.Defaults();
            if(mode=="rebound")
            {
                foreach(var binding in new[]{(PcKeyboardButton.Up,KeyboardKey.U),(PcKeyboardButton.Down,KeyboardKey.N),(PcKeyboardButton.Left,KeyboardKey.V),(PcKeyboardButton.Right,KeyboardKey.L),(PcKeyboardButton.A,KeyboardKey.F)})
                {Check(host.keyboardBindings.TryAssign(binding.Item1,binding.Item2,out var next,out _),"Custom binding is accepted");host.keyboardBindings=next;}
            }
            void Press(KeyboardKey key,PcControllerButton pad=PcControllerButton.None)
            {
                if(mode=="controller")
                {host.controllerInput.Sample(true,PcControllerButton.None,0,0,1f/60,true);host.controllerInput.Sample(true,pad,0,0,1f/60,true);}
                var input=InlineChoiceInput(logical=>mode=="controller"?host.ControllerPressed(logical):host.keyboardBindings.Pressed(logical,physical=>physical==key));
                Check(host.UpdateInlineDialogueChoice(input),"The displayed prompt handles its own input");
            }
            void Up()=>Press(mode=="WASD"?KeyboardKey.W:mode=="rebound"?KeyboardKey.U:KeyboardKey.Up,PcControllerButton.Up);
            void Down()=>Press(mode=="WASD"?KeyboardKey.S:mode=="rebound"?KeyboardKey.N:KeyboardKey.Down,PcControllerButton.Down);
            void Left()=>Press(mode=="WASD"?KeyboardKey.A:mode=="rebound"?KeyboardKey.V:KeyboardKey.Left,PcControllerButton.Left);
            void Right()=>Press(mode=="WASD"?KeyboardKey.D:mode=="rebound"?KeyboardKey.L:KeyboardKey.Right,PcControllerButton.Right);
            var beforeReveal=g.Save();Press(KeyboardKey.H,PcControllerButton.South);Check(g.Save()==beforeReveal&&!g.GravitySceneRequested,"A reveal-frame press cannot start training");
            while(g.DialogueTextRevealing)g.TickDialogueText();
            Check(g.InlineDialogueChoice is{Kind:45,Pending:true}&&g.SelectedGravity==10,"The first displayed10x prompt is already an inline selector");
            var resources=Resources(g);
            // First direction press must act on this page, rather than asking
            // for a separate confirmation or opening a second panel.
            Up();Check(g.State.Dialogue is{Choice:45,Operation:5}&&g.SelectedGravity==100,"W/Up immediately wraps10x to100x in the original prompt");Picture(g,mode+"-100");
            Down();Check(g.SelectedGravity==10,"S/Down wraps100x to10x");
            Left();Check(g.SelectedGravity==100,"A/Left is the previous-level alias");Right();Check(g.SelectedGravity==10,"D/Right is the next-level alias");
            for(var level=1;level<=10;level++)
            {Down();Check(g.SelectedGravity==(level%10+1)*10&&g.InlineDialogueChoice!.Page.Text.Contains(g.SelectedGravity+"x Gravity",StringComparison.Ordinal),"Every level immediately redraws its number in the native page");}
            Check(Resources(g)==resources,"Selecting levels preserves all player resources, RNG, days and ticks");Picture(g,mode+"-10");
            var old=g.Save();Press(KeyboardKey.G,PcControllerButton.East);Check(g.Save()==old,"The source selector has no invented cancel/YES-NO action");
            host.UpdateInlineDialogueChoice(new(Up:true,Down:true));Check(g.Save()==old,"Opposite PC directions do not change the setting");
            for(var i=0;i<4;i++)Right();Check(g.SelectedGravity==50,"Chosen50x is retained");Picture(g,mode+"-50");
            var ready=g.Save();var loaded=PcSession.Restore(content,ready);host.session=loaded;
            Press(mode=="rebound"?KeyboardKey.F:KeyboardKey.H,PcControllerButton.South);
            Check(loaded.State.Dialogue is null&&loaded.State.Story?.Gravity is{Phase:PcGravityPhase.Entry,Setting:4,SceneRequested:true},"Confirming a loaded choice starts its actual selected level");
            for(var i=0;i<66;i++)loaded.TickStory();
            Check(loaded.State.Story?.Gravity?.Phase==PcGravityPhase.Training&&loaded.State.Battle is{Encounter:95}&&loaded.State.Battle.Enemies.Single().Id==90,"50x enters the original encounter/actor after its actual entry sequence");
            File.WriteAllText(Path.Combine(output,mode+"-training.pcsave.json"),loaded.Save());
        }
        // H/Enter must confirm the currently displayed level if a direction
        // is pressed simultaneously, matching01:DA96's confirm-first branch.
        var confirm=Fixture();while(confirm.DialogueTextRevealing)confirm.TickDialogueText();
        using(var host=new PcGameHost(content,""))
        {host.title=false;host.session=confirm;host.UpdateInlineDialogueChoice(new(Right:true,Confirm:true));Check(confirm.GravityEncounter==91&&confirm.GravitySceneRequested,"Confirmation wins over a simultaneous direction");}
        var enter=Fixture();while(enter.DialogueTextRevealing)enter.TickDialogueText();
        using(var host=new PcGameHost(content,""))
        {host.title=false;host.session=enter;host.UpdateInlineDialogueChoice(InlineChoiceInput(k=>k==KeyboardKey.Enter));Check(enter.GravitySceneRequested&&enter.SelectedGravity==10,"Enter confirms directly on the displayed prompt");}
        return new{Passed=true,Checks=checks,Pictures=pictures,SavedFutures=futures,InputModes=modes,Settings=10,NativeDialogueOnly=true,ActualTrainingEntries=4,AssistedComponentFixtures=true,FullEarnedCampaign=false,NoGameWindow=true,NoAudioDevice=true,NoPlayerSaveWrites=true};
    }
}
