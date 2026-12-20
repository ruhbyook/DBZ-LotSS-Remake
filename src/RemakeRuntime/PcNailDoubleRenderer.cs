namespace DbzLotss.RemakeRuntime;

internal static class PcNailDoubleRenderer
{
    internal static byte[] ComposeClosing(PcSession session,byte[] field,int width,int height)
    {
        if(width!=256||session.Data.DialogueArtwork is null||
            session.State.Story?.NailDouble is not{Phase:PcNailDoublePhase.Closing,ExitFrame:{} frame})return field;
        var page=session.Data.Messages.Single(m=>m.Id==230).Operations.Where(o=>o.Pages is not null).SelectMany(o=>o.Pages!).Last();
        // Original last acknowledgement retains the page for one picture,
        // then clears text, portrait and window in separate transfers.
        var result=PcDialogueRenderer.ComposePage(session,field,
            frame==0?page:page with{Text="",Portrait=frame==10?null:page.Portrait,Family=2},
            continuation:frame==0);
        return result.Length==field.Length?result:result[..field.Length];
    }
}
