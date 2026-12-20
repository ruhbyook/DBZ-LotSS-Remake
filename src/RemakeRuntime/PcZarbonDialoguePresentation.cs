namespace DbzLotss.RemakeRuntime;

// Zarbon's mode1 captions can own either an active planning battle or the
// field-phase pauses between his two forms. Neither phase may use desktop text.
public static class PcZarbonDialoguePresentation
{
    public static bool Active(PcSession game)=>game.CurrentDialoguePage?.Family==1&&game.State.Dialogue is{} d&&
        game.State.Story?.Zarbon is{} z&&((z.Phase==PcZarbonPhase.FirstIntroduction&&d.Script==236&&
        game.State.Phase==PcPhase.Battle&&game.State.Battle?.Encounter==56)||
        game.State.Phase==PcPhase.Field&&(z.Phase==PcZarbonPhase.TransformDialogue&&d.Script==65850||
        z.Phase==PcZarbonPhase.TransformAnnouncement&&d.Script==65597));
    internal static PcDialogueWindow CaptionWindow(PcSession game)=>PcFinalFriezaDialogueRenderer.CaptionWindow(game);
}
