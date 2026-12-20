namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    // Source01:D607,03:AA92: two columns, three rows; vertical movement
    // scrolls in complete six-card pages and preserves the chosen column.
    public void MoveShopCursor(int dx, int dy)
    {
        var shop = State.Dialogue?.Shop ?? throw new InvalidOperationException("No merchant menu is open.");
        if (shop.Prompt == PcShopPrompt.Again)
        { if (dx != 0 || dy != 0) shop.Choice ^= 1; return; }
        if (shop.Prompt != PcShopPrompt.None) return;
        if (shop.Mode == PcShopMode.Menu)
        { if (dx != 0 || dy != 0) shop.Cursor ^= 1; return; }
        var count = shop.Mode == PcShopMode.Buy ? ShopStock.Count : State.Inventory.Count;
        if (count == 0) return;
        var page = shop.Cursor / 6;
        var row = shop.Cursor % 6;
        if (dx != 0)
        {
            var candidate = page * 6 + (row ^ 1);
            if (candidate < count) shop.Cursor = candidate;
        }
        else if (dy < 0)
        {
            if (row >= 2 || page > 0) shop.Cursor -= 2;
        }
        else if (dy > 0)
        {
            var candidate = shop.Cursor + 2;
            if (candidate < count) shop.Cursor = candidate;
            else if (row < 4 && (candidate & ~1) < count) shop.Cursor = candidate & ~1;
        }
    }

    public void ConfirmShop()
    {
        var shop = State.Dialogue?.Shop ?? throw new InvalidOperationException("No merchant menu is open.");
        switch (shop.Prompt)
        {
            case PcShopPrompt.Price: shop.Prompt = PcShopPrompt.ThankYou; return;
            case PcShopPrompt.ThankYou: shop.Prompt = PcShopPrompt.Again; return;
            case PcShopPrompt.Again:
                if (shop.Choice != 0) { LeaveShop(); return; }
                shop.Prompt = PcShopPrompt.None; return;
            case PcShopPrompt.Empty: State.Dialogue = null; return;
            case PcShopPrompt.NoMoney or PcShopPrompt.Full: BackToShopMenu(); return;
            case not PcShopPrompt.None: shop.Prompt = PcShopPrompt.None; return;
        }
        if (shop.Mode == PcShopMode.Menu)
        {
            if (shop.Cursor == 1 && State.Zeni >= 999) return;
            ChooseShopMode(shop.Cursor == 0 ? PcShopMode.Buy : PcShopMode.Sell);
            if (shop.Mode == PcShopMode.Sell && State.Inventory.Count == 0) shop.Prompt = PcShopPrompt.Empty;
            return;
        }
        if (shop.Mode == PcShopMode.Buy)
        {
            if (State.Inventory.Count >= 24) { shop.Prompt = PcShopPrompt.Full; return; }
            if (!CanBuyShopItem(shop.Cursor)) { shop.Prompt = PcShopPrompt.NoMoney; return; }
            shop.Price = TradeShop(shop.Cursor, false).Price;
            shop.Prompt = PcShopPrompt.Price;
        }
        else
        {
            if (State.Inventory.Count == 0) { shop.Prompt = PcShopPrompt.Empty; return; }
            if (!CanSellShopItem(shop.Cursor)) { shop.Prompt = PcShopPrompt.Protected; return; }
            shop.Price = TradeShop(shop.Cursor, true).Price;
            shop.Prompt = PcShopPrompt.Again;
        }
        shop.Choice = 0;
    }

    public void CancelShop()
    {
        var shop = State.Dialogue?.Shop ?? throw new InvalidOperationException("No merchant menu is open.");
        if (shop.Prompt == PcShopPrompt.Again) { LeaveShop(); return; }
        if (shop.Prompt == PcShopPrompt.Empty) { State.Dialogue = null; return; }
        if (shop.Prompt is PcShopPrompt.NoMoney or PcShopPrompt.Full) { BackToShopMenu(); return; }
        // A receipt acknowledges an already completed transaction. Cancelling
        // never executes another trade or rolls it back.
        if (shop.Prompt != PcShopPrompt.None) { shop.Prompt = PcShopPrompt.None; return; }
        if (shop.Mode == PcShopMode.Menu) LeaveShop(); else BackToShopMenu();
    }

    public PcDialoguePage ShopDialoguePage
    {
        get
        {
            var shop = State.Dialogue?.Shop ?? throw new InvalidOperationException("No merchant menu is open.");
            var script = shop.Prompt switch
            {
                PcShopPrompt.Price or PcShopPrompt.ThankYou => 81,
                PcShopPrompt.Again => 70, PcShopPrompt.NoMoney => 82,
                PcShopPrompt.Full => 83, PcShopPrompt.Protected => 85,
                PcShopPrompt.Empty => 366,
                _ => shop.Mode == PcShopMode.Menu ? 27 : shop.Mode == PcShopMode.Buy ? 80 : 69
            };
            var texts = Data.Messages.Single(m => m.Id == script).Operations.Where(o => o.Kind == "text").ToArray();
            var page = texts[shop.Prompt == PcShopPrompt.ThankYou ? 1 : 0].Pages![0];
            var text = page.Text.Replace("{number1}", shop.Price.ToString("D3", System.Globalization.CultureInfo.InvariantCulture));
            return page with { Text = RestoreShopQuotes(text) };
        }
    }

    private static string RestoreShopQuotes(string text)
    {
        // Older packages retained undecodable opening/closing quotations.
        // Replacement preserves reveal/save character offsets exactly.
        var quote = text.IndexOf('\uFFFD');
        if (quote >= 0) text = text[..quote] + "\u201c" + text[(quote + 1)..];
        return text.Replace('\uFFFD', '\u201d');
    }
}
