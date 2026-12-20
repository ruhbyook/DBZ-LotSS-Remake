namespace DbzLotss.RemakeRuntime;

public enum PcDendeRecoveryPage { Prompt, Targets, Rest, Recovering }

// Presentation only. The caster, recipient and once-per-turn owner remain in
// PcSession; opening or drawing a panel never commits a healing action.
public static class PcDendeRecoveryUiRenderer
{
    public static bool Available(PcSession game) => PcFieldMenuRenderer.RecoveryAvailable(game) &&
        game.Data.BattleUi!.MessageTiles.ContainsKey(9) && game.Data.BattleUi.MessageTiles.ContainsKey(10) &&
        game.Data.FieldMenuArtwork!.Windows.ContainsKey(0x16) && game.Data.FieldMenuArtwork.Windows.ContainsKey(0x36);

    public static byte[] Render(PcSession game, PcBattleUiSelection parent, int caster, int target,
        PcDendeRecoveryPage page, long? displayFrame = null)
    {
        if (!Available(game)) throw new InvalidOperationException("Original Dende menu artwork is unavailable.");
        var frame = PcBattleUiRenderer.Render(game, parent with
            { Mode = PcBattleUiMode.Fighters, Player = caster, PartyMenu = null, EnemyInfo = false });
        // 01:99A8 opens the selected-caster details then message09/0A.
        if (page is PcDendeRecoveryPage.Prompt or PcDendeRecoveryPage.Rest)
        {
            var result = PcBattleUiRenderer.ComposeSourceMessage(game, frame, page == PcDendeRecoveryPage.Rest ? 10 : 9);
            if (page == PcDendeRecoveryPage.Prompt)
            {
                // 01:D1DC writes2929/292A at the completed text cursor0728.
                // Retained original message09 ends at0668; message0A finishes
                // without a continuation marker. Use elapsed clock4F.
                PcBattleUiRenderer.RasterizeContinuation(game, result, 0x668, displayFrame);
            }
            return result;
        }
        return PcFieldMenuRenderer.ComposeDendeRecovery(game, frame, caster, target,
            page == PcDendeRecoveryPage.Targets);
    }
}
