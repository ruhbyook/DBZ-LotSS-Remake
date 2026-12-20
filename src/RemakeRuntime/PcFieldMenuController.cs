namespace DbzLotss.RemakeRuntime;

public readonly record struct PcFieldMenuInput(bool Up = false, bool Down = false,
    bool Left = false, bool Right = false, bool Confirm = false, bool Cancel = false);
public enum PcFieldMenuAction { None, Closed, Save }

// The source selector is an unsaved draft. Only confirmed public session APIs
// change party order, text speed, cards, inventory or flight state.
public sealed partial class PcFieldMenuController
{
    private readonly PcSession game;
    private bool active = true;
    private PcInventoryDropChoice? drop;
    private int selectedItem;
    private int[] itemTargets = [];
    private int? refusalTemplate;
    private bool flightBlocked;
    private long cardsStarted;
    private bool CardRevealAvailable => game.Data.BattleUi?.Resources.ContainsKey(0xFF29) == true;
    private long CardRevealTicks => Math.Max(0, game.State.Ticks - cardsStarted);
    private int CardsRevealed => CardRevealAvailable ? (int)Math.Min(5, CardRevealTicks / 17) : 5;
    private bool CardsReady => !CardRevealAvailable || CardRevealTicks >= 102;
    public PcFieldMenuPage Page { get; private set; } = PcFieldMenuPage.Commands;
    public int Cursor { get; private set; }
    public int RootCursor { get; private set; }
    public int GeneralCursor { get; private set; }
    public bool Active => active;
    public PcFieldMenuView View => PartyView(new(Page, Cursor)
    {
        RootCursor = RootCursor, GeneralCursor = GeneralCursor, FlightBlocked = flightBlocked,
        Item = selectedItem, Targets = itemTargets.ToArray(), Battle = battlePartyMenu, RefusalTemplate = refusalTemplate, CardsRevealed = CardsRevealed, CardsReady = CardsReady
    });

    public PcFieldMenuController(PcSession game, bool items = false)
    {
        this.game = game;
        if (!game.FieldCommandMenuActive) game.OpenFieldCommands();
        if (items)
        {
            var itemRow = game.FieldCommands.ToList().IndexOf(PcFieldCommand.Items);
            while (game.FieldCommandCursor != itemRow) game.MoveFieldCommandCursor(1);
            RootCursor = game.FieldCommandCursor;
            OpenItems();
        }
    }

    public PcFieldMenuAction Update(PcFieldMenuInput input)
    {
        var previous = Page;
        var result = UpdateCore(input);
        // Source01:A3DB starts each new nested command with low51 set to1.
        if (active && Page != previous)
        {
            if (battlePartyMenu) game.BeginBattleMenuClock();
            else if (game.CanOpenFieldItems) game.BeginFieldMenuClock();
        }
        return result;
    }

    private PcFieldMenuAction UpdateCore(PcFieldMenuInput input)
    {
        if (!active) return PcFieldMenuAction.Closed;
        if (refusalTemplate is not null)
        {
            if (input.Confirm || input.Cancel) refusalTemplate = null;
            return PcFieldMenuAction.None;
        }
        if (UpdatePartyPages(input, out var partyAction)) return partyAction;
        if (Page is PcFieldMenuPage.Items or PcFieldMenuPage.ItemDetail or
            PcFieldMenuPage.ItemTarget or PcFieldMenuPage.ItemDrop)
            return UpdateItems(input);
        // 01:903F/907C accepts neither A nor B until all five17-tick
        // flips and the final17-tick wait finish. Existing old packs have no
        // back resource and keep their fully revealed, immediately ready view.
        if (Page == PcFieldMenuPage.Cards && !CardsReady) return PcFieldMenuAction.None;
        if (input.Cancel)
        {
            if (Page == PcFieldMenuPage.Commands) return Close();
            Page = Page == PcFieldMenuPage.Cards ? PcFieldMenuPage.General : PcFieldMenuPage.Commands;
            Cursor = Page == PcFieldMenuPage.General ? GeneralCursor : RootCursor;
            return PcFieldMenuAction.None;
        }
        if (Page == PcFieldMenuPage.Cards)
        {
            if (input.Confirm) return Close();
            return PcFieldMenuAction.None;
        }
        if (Page == PcFieldMenuPage.Commands)
        {
            if (input.Up || input.Down) flightBlocked = false;
            if (input.Up || input.Down) game.MoveFieldCommandCursor(input.Down ? 1 : -1);
            RootCursor = Cursor = game.FieldCommandCursor;
            if (!input.Confirm) return PcFieldMenuAction.None;
            var command = game.FieldCommands[Cursor];
            if (command == PcFieldCommand.Menu)
            { Page = PcFieldMenuPage.General; Cursor = GeneralCursor; return PcFieldMenuAction.None; }
            if (command == PcFieldCommand.Items)
            { if (game.State.Inventory.Count > 0) OpenItems(); return PcFieldMenuAction.None; }
            var confirmed = game.ConfirmFieldCommand();
            if (confirmed == PcFieldCommand.None)
            {
                flightBlocked = command is PcFieldCommand.Fly or PcFieldCommand.Land;
                return PcFieldMenuAction.None;
            }
            active = false;
            if (confirmed == PcFieldCommand.Talk) game.Talk();
            if (confirmed == PcFieldCommand.Search) game.Search();
            return PcFieldMenuAction.Closed;
        }
        if (input.Up || input.Down) Cursor = (Cursor + (input.Down ? 1 : 4)) % 5;
        GeneralCursor = Cursor;
        if (!input.Confirm) return PcFieldMenuAction.None;
        switch (Cursor)
        {
            case 0: cardsStarted = game.State.Ticks; Page = PcFieldMenuPage.Cards; Cursor = 0; break;
            case 1: OpenPartyPage(PcFieldMenuPage.StatusList); break;
            case 2: OpenPartyPage(PcFieldMenuPage.OrderList); break;
            case 3: OpenPartyPage(PcFieldMenuPage.Text); break;
            case 4: return PcFieldMenuAction.Save;
        }
        return PcFieldMenuAction.None;
    }

    private void OpenItems()
    {
        Page = PcFieldMenuPage.Items;
        Cursor = selectedItem = 0;
        itemTargets = [];
    }

    private PcFieldMenuAction UpdateItems(PcFieldMenuInput input)
    {
        if (input.Cancel)
        {
            if (Page == PcFieldMenuPage.Items)
            { Page = PcFieldMenuPage.Commands; Cursor = RootCursor; }
            else
            {
                if (drop is not null) game.ConfirmInventoryDrop(drop, false);
                drop = null;
                Page = Page == PcFieldMenuPage.ItemDrop ? PcFieldMenuPage.ItemDetail : PcFieldMenuPage.Items;
                Cursor = Page == PcFieldMenuPage.ItemDetail ? 1 : selectedItem;
            }
            return PcFieldMenuAction.None;
        }
        var count = Page switch
        {
            PcFieldMenuPage.Items => game.State.Inventory.Count,
            PcFieldMenuPage.ItemTarget => itemTargets.Length,
            _ => 2
        };
        if (count == 0) return PcFieldMenuAction.None;
        if (input.Up || input.Down || Page == PcFieldMenuPage.ItemTarget && (input.Left || input.Right))
            Cursor = (Cursor + (input.Down || input.Right ? 1 : count - 1)) % count;
        if (Page == PcFieldMenuPage.Items) selectedItem = Cursor;
        if (!input.Confirm) return PcFieldMenuAction.None;
        switch (Page)
        {
            case PcFieldMenuPage.Items:
                Page = PcFieldMenuPage.ItemDetail;
                Cursor = 0;
                break;
            case PcFieldMenuPage.ItemDetail:
                if (Cursor == 1)
                {
                    if (!game.CanDropInventoryItem(selectedItem)) { RefuseItem(0x33); break; }
                    drop = game.PrepareInventoryDrop(selectedItem);
                    Page = PcFieldMenuPage.ItemDrop;
                    Cursor = 0; // Original Drop confirmation starts on Yes.
                    break;
                }
                if (game.CanUseFieldUtility(selectedItem))
                { if(game.CanPresentHandChange(selectedItem))game.BeginHandChange(selectedItem);
                  else if(game.CanPresentItemActivation(selectedItem))game.BeginItemActivation(selectedItem);
                  else game.UseFieldUtility(selectedItem); return Close(); }
                itemTargets = (game.ItemTargetsHand(selectedItem)
                    ? game.HandItemSelectionTargets(selectedItem) : game.FieldItemSelectionTargets(selectedItem)).ToArray();
                if (itemTargets.Length == 0) { RefuseItem(0x32); break; }
                if (itemTargets.Length == 1 && itemTargets[0] == PcSession.WholeFieldParty)
                {
                    game.BeginFieldRecovery(selectedItem, PcSession.WholeFieldParty);
                    return Close();
                }
                Page = PcFieldMenuPage.ItemTarget;
                Cursor = 0;
                break;
            case PcFieldMenuPage.ItemTarget:
                if (game.ItemTargetsHand(selectedItem))
                {
                    if (!game.HandItemTargets(selectedItem).Contains(itemTargets[Cursor]))
                    {
                        if (game.State.Inventory[selectedItem].Id is >= 10 and <= 12) RefuseItem(0x34);
                        break;
                    }
                    if(game.CanPresentHandChange(selectedItem,itemTargets[Cursor]))game.BeginHandChange(selectedItem,itemTargets[Cursor]);
                    else game.UseHandItem(selectedItem, itemTargets[Cursor]);
                }
                else
                {
                    if (!game.FieldItemTargets(selectedItem).Contains(itemTargets[Cursor]))
                    { RefuseItem(0x34); break; }
                    game.BeginFieldRecovery(selectedItem, itemTargets[Cursor]);
                }
                return Close();
            case PcFieldMenuPage.ItemDrop:
                var dropped = game.ConfirmInventoryDrop(drop!, Cursor == 0);
                drop = null;
                if (!dropped) { Page = PcFieldMenuPage.ItemDetail; Cursor = 1; break; }
                if (game.State.Inventory.Count == 0) return Close();
                Page = PcFieldMenuPage.Items;
                Cursor = selectedItem = Math.Clamp(selectedItem, 0, game.State.Inventory.Count - 1);
                break;
        }
        return PcFieldMenuAction.None;
    }

    private void RefuseItem(int template)
    {
        if (PcFieldMenuRenderer.RefusalAvailable(game, template)) refusalTemplate = template;
    }

    private void CloseMenu()
    {
        active = false;
        if (!battlePartyMenu) game.CloseFieldCommands();
    }

    private PcFieldMenuAction Close()
    {
        CloseMenu();
        return PcFieldMenuAction.Closed;
    }
}
