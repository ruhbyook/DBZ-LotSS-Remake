using DbzLotss.RemakeRuntime;
using System.Text.Json;
using Raylib_cs;
namespace DbzLotss.RemakePc;
internal sealed partial class PcGameHost
{
    private bool TryGuardEscapeDialogueInput(bool confirm,bool cancel)
    {
        if(!PcFinalFormPresentation.Active(session)&&!PcIslandCaptionPresentation.Active(session)&&!PcGuardEscapePresentation.Active(session)&&!PcRepeatEscapePresentation.Active(session))return false;
        if(confirm||cancel&&(session.FinalFormCancelCanConfirm||session.IslandCancelCanConfirm||session.GuardEscapeCancelCanConfirm||session.RepeatEscapeCancelCanConfirm))session.ConfirmDialogue();
        return true;
    }
}
