namespace DbzLotss.RemakeRuntime;

// Presentation follows the saved interaction owner, not the transient command
// cursor. Talk/Look can close that cursor without returning field control.
public static class PcFieldPresentation
{
    public static bool Conversation(PcSession game)
    {
        if(game.State.Phase!=PcPhase.Field||game.OpeningActive||game.OpeningHoldingPage||game.TransformationActive||
            game.FriezaCombatDialogueActive||game.State.Story?.Scene is not null)return false;
        // The Search owner survives its temporary text-less trap/reward phases.
        // Npc and empty-interaction origins also reconstruct older saves.
        return game.State.Story?.Search is not null||game.State.Dialogue is{} d&&
            (d.FieldMenuContext||d.Npc is not null||d.Script is 6 or 0x31);
    }
    public static bool Escape(PcSession game)=>game.State.Phase==PcPhase.Field&&
        game.State.Story?.Escape is{Phase:<PcFieldEscapePhase.FadeIn};
    // The retained Piccolo/Nail conversation proves its party portrait, but
    // does not prove menu subtraction for the separately owned cinematic.
    public static bool Portraits(PcSession game)=>game.NamekFusionPortraits??(Conversation(game)||game.RadarActive||Escape(game)||
        game.State.Phase==PcPhase.Field&&game.State.Story?.Frieza?.Phase==PcFirstFriezaPhase.FusionDialogue||game.NailFusionFilmField);
    public static bool DimBackground(PcSession game)=>game.NamekFusionDim??(game.NailFusionDimBackground||PcFieldMenuRenderer.Available(game)&&(Conversation(game)||Escape(game)));
}
public sealed partial class PcSession
{
    private void RetainFieldDialogueContext()
    {
        if(State.Phase==PcPhase.Field&&State.Dialogue is{} d&&!OpeningActive&&!OpeningHoldingPage)d.FieldMenuContext=true;
    }
    public int? ResolveFieldDialoguePortrait(int? portrait)
    {
        // Native F4 at01:D293 retains the exterior1E7 flags inside map30.
        // The same shared message tokens draw Baba on Earth and a Namekian
        // merchant on Namek; this is a source condition, not an NPC whitelist.
        if(portrait==14&&State.Story?.Stage==PcStoryStage.NamekDodoria&&State.Dialogue?.Script is 0xD2 or 0x130)return 27;
        return portrait==0x74&&State.Map==0x30&&(BattleVisualFlags&1)!=0?0x93:portrait;
    }
}
