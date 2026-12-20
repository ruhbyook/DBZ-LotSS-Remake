namespace DbzLotss.RemakeRuntime;

public sealed partial class PcFieldMenuController
{
    private readonly bool battlePartyMenu;

    public bool OrderCommitted { get; private set; }

    public static PcFieldMenuController ForBattle(PcSession game, PcFieldMenuPage page) => new(game, page);

    private PcFieldMenuController(PcSession game, PcFieldMenuPage page)
    {
        ArgumentNullException.ThrowIfNull(game);
        if (game.State.Phase != PcPhase.Battle || !game.CanOpenPartyStatus)
            throw new InvalidOperationException("Open the battle party menu while choosing orders.");
        this.game = game;
        battlePartyMenu = true;
        OpenPartyPage(page);
        game.BeginBattleMenuClock();
    }
}

public static partial class PcFieldMenuRenderer
{
    public static byte[] ComposeBattleParty(PcSession game, byte[] frame, PcFieldMenuView view, long displayFrame)
    {
        if (!Available(game)) return frame;
        if (frame.Length != 256 * 239 * 4)
            throw new ArgumentException("Original battle menus use the239-row game viewport.", nameof(frame));
        if (!TryComposeParty(game, frame, view with { Battle = true }, displayFrame, out var output))
            throw new ArgumentException("Choose a battle Status, Order or Text page.", nameof(view));
        return output;
    }
}
