using DbzLotss.RemakeRuntime;
using Raylib_cs;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    private PcDialogueState? inlineChoiceOwner;
    private int inlineChoiceOperation=-1;
    private bool UpdateInlineDialogueChoice(PcFieldMenuInput? injected=null)
    {
        if(session.InlineDialogueChoice is not{} view)return false;
        if(session.DialogueTextRevealing)return true;
        var state=session.State.Dialogue!;
        if(!ReferenceEquals(inlineChoiceOwner,state)||inlineChoiceOperation!=view.Operation)
        {inlineChoiceOwner=state;inlineChoiceOperation=view.Operation;}
        if(view.Pending)session.AdvanceDialogue();
        if(view.Kind==25&&injected is null)
        {
            debt=Math.Min(debt+Math.Min(Raylib.GetFrameTime(),.1),.15);
            for(var i=0;debt>=1.0/60&&i<9;i++){debt-=1.0/60;session.TickNamekOfferCursor();}
        }
        var input=injected??InlineChoiceInput(Key);
        if(view.Kind==45)
        {
            // Source01:DA96 gives confirmation priority over direction input.
            if(input.Confirm)session.ConfirmGravity();
            else
            {
                var decrease=input.Up||input.Left;var increase=input.Down||input.Right;
                if(decrease!=increase)session.AdjustGravity(decrease?-1:1);
            }
            return true;
        }
        if(input.Up||input.Down)dialogueChoice^=1;
        if(input.Confirm||input.Cancel)ConfirmTrainerDialogue(input.Cancel?1:dialogueChoice);
        return true;
    }
    private static PcFieldMenuInput InlineChoiceInput(Func<KeyboardKey,bool> pressed)=>new(
            Up:pressed(KeyboardKey.Up)||pressed(KeyboardKey.W),Down:pressed(KeyboardKey.Down)||pressed(KeyboardKey.S),
            Left:pressed(KeyboardKey.Left)||pressed(KeyboardKey.A),Right:pressed(KeyboardKey.Right)||pressed(KeyboardKey.D),
            Confirm:pressed(KeyboardKey.H)||pressed(KeyboardKey.Enter),Cancel:pressed(KeyboardKey.G));
}
