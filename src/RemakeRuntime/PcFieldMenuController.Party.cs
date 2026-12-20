namespace DbzLotss.RemakeRuntime;

public sealed partial class PcFieldMenuController
{
    private int partyActor;
    private readonly List<int> partyOrder = [];
    // Native BG words retain proposed names when selection is undone.
    // Keep that display independent of the still-unconfirmed permutation.
    private readonly List<int> displayedPartyOrder = [];
    private readonly HashSet<int> erasedOrderInitials = [];

    private void OpenPartyPage(PcFieldMenuPage page)
    {
        if (page is not (PcFieldMenuPage.StatusList or PcFieldMenuPage.OrderList or PcFieldMenuPage.Text))
            throw new ArgumentOutOfRangeException(nameof(page));
        Page = page;
        Cursor = page == PcFieldMenuPage.Text ? game.TextSpeed : 0;
        partyActor = 0;
        partyOrder.Clear();
        displayedPartyOrder.Clear();
        erasedOrderInitials.Clear();
    }

    private PcFieldMenuView PartyView(PcFieldMenuView view) =>
        view with { Actor = partyActor, Order = partyOrder.ToArray(), DisplayOrder = displayedPartyOrder.ToArray(), ErasedOrderInitials = erasedOrderInitials.Order().ToArray() };

    private bool UpdatePartyPages(PcFieldMenuInput input, out PcFieldMenuAction action)
    {
        action = PcFieldMenuAction.None;
        if (Page is not (PcFieldMenuPage.StatusList or PcFieldMenuPage.StatusDetail or
            PcFieldMenuPage.OrderList or PcFieldMenuPage.OrderConfirm or PcFieldMenuPage.Text)) return false;
        if (input.Cancel)
        {
            if (Page == PcFieldMenuPage.StatusDetail)
            {
                Page = PcFieldMenuPage.StatusList;
                Cursor = partyActor;
            }
            else if (Page == PcFieldMenuPage.OrderConfirm)
            {
                // 01:9487 undoes the implicit final choice and the preceding
                // explicit choice, except for the single-member roster.
                Cursor = partyOrder[^1];
                UndoPartyOrderChoice();
                if (game.State.Party.Count > 1) UndoPartyOrderChoice();
                Page = PcFieldMenuPage.OrderList;
            }
            else if (Page == PcFieldMenuPage.OrderList && partyOrder.Count > 0)
            {
                Cursor = partyOrder[^1];
                UndoPartyOrderChoice();
            }
            else ReturnFromPartyPage();
            return true;
        }
        if (Page == PcFieldMenuPage.StatusDetail)
        {
            if (input.Confirm)
            {
                CloseMenu();
                action = PcFieldMenuAction.Closed;
            }
            else if (input.Up || input.Down)
            {
                var skills = game.StatusSkills(partyActor).Count;
                if (skills > 0) Cursor = (Cursor + (input.Down ? 1 : skills - 1)) % skills;
            }
            return true;
        }
        if (Page == PcFieldMenuPage.StatusList)
        {
            var row = Cursor / 3;
            var column = Cursor % 3;
            // Custom campaigns can change team size at every story beat.
            // Their status page draws only occupied cells in this same grid.
            int slots = game.CustomParty ? game.State.Party.Count : 9;
            if (input.Right || input.Left)
            {
                int width = Math.Clamp(slots - row * 3, 1, 3);
                column = (column + (input.Right ? 1 : width - 1)) % width;
            }
            else if (input.Down || input.Up)
            {
                int height = Math.Clamp((slots - column + 2) / 3, 1, 3);
                row = (row + (input.Down ? 1 : height - 1)) % height;
            }
            Cursor = row * 3 + column;
            if (input.Confirm && Cursor < game.State.Party.Count && game.State.Party[Cursor].ToRecord(game.Data).SlotFlags >= 128)
            {
                partyActor = Cursor;
                Page = PcFieldMenuPage.StatusDetail;
                Cursor = 0;
            }
            return true;
        }
        var count = Page == PcFieldMenuPage.Text ? 5 : Page == PcFieldMenuPage.OrderConfirm ? 2 : game.State.Party.Count;
        var forward = Page == PcFieldMenuPage.Text ? input.Right : input.Down;
        var backward = Page == PcFieldMenuPage.Text ? input.Left : input.Up;
        if (count > 0 && (forward || backward))
        {
            do Cursor = (Cursor + (forward ? 1 : count - 1)) % count;
            while (Page == PcFieldMenuPage.OrderList && !CanChoosePartyRow(Cursor));
        }
        if (!input.Confirm || count == 0) return true;
        switch (Page)
        {
            case PcFieldMenuPage.OrderList:
                if (!CanChoosePartyRow(Cursor)) break;
                SelectPartyOrderRow(Cursor);
                if (partyOrder.Count < game.State.Party.Count)
                {
                    do Cursor = (Cursor + 1) % game.State.Party.Count;
                    while (!CanChoosePartyRow(Cursor));
                    // 01:93E8 selects the sole remaining record automatically.
                    if (partyOrder.Count == game.State.Party.Count - 1) SelectPartyOrderRow(Cursor);
                }
                if (partyOrder.Count == game.State.Party.Count)
                {
                    Page = PcFieldMenuPage.OrderConfirm;
                    Cursor = 0;
                }
                break;
            case PcFieldMenuPage.OrderConfirm:
                if (Cursor == 0)
                {
                    game.ReorderParty(partyOrder);
                    OrderCommitted = true;
                    CloseMenu();
                    action = PcFieldMenuAction.Closed;
                }
                else
                {
                    partyOrder.Clear();
                    displayedPartyOrder.Clear();
                    erasedOrderInitials.Clear();
                    Page = PcFieldMenuPage.OrderList;
                    Cursor = 0;
                }
                break;
            case PcFieldMenuPage.Text:
                game.SetTextSpeed(Cursor);
                CloseMenu();
                action = PcFieldMenuAction.Closed;
                break;
        }
        return true;
    }

    private void SelectPartyOrderRow(int index)
    {
        var row = partyOrder.Count;
        erasedOrderInitials.Remove(row);
        partyOrder.Add(index);
        if (row < displayedPartyOrder.Count) displayedPartyOrder[row] = index;
        else displayedPartyOrder.Add(index);
    }

    private void UndoPartyOrderChoice()
    {
        var row = partyOrder.Count - 1;
        partyOrder.RemoveAt(row);
        // 01:95F8 clears only the first glyph and the tile above it,
        // leaving the remaining proposed-name words in native BG memory.
        erasedOrderInitials.Add(row);
    }

    private bool CanChoosePartyRow(int index) => !partyOrder.Contains(index) &&
        (index == partyOrder.Count || game.CanSwapPartyOrderRows(partyOrder.Count, index));

    private void ReturnFromPartyPage()
    {
        partyOrder.Clear();
        displayedPartyOrder.Clear();
        erasedOrderInitials.Clear();
        Page = PcFieldMenuPage.General;
        Cursor = GeneralCursor;
    }
}
