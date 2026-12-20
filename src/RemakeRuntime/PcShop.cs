namespace DbzLotss.RemakeRuntime;

public enum PcShopMode { Menu,Buy,Sell }
public enum PcShopPrompt { None, Price, ThankYou, Again, NoMoney, Full, Protected, Empty }
public sealed class PcShopState
{
    public int Door { get; set; }
    // Freeze the open catalog through the farewell. Reloading a receipt
    // after a Studio edit cannot switch its item, price or cursor.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcModShopRow[]? Rows { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public string? Merchant { get; init; }
    public PcShopMode Mode { get; set; }
    public int Cursor { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public PcShopPrompt Prompt { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int Choice { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int Price { get; set; }
}
public sealed record PcShopEntry(int Slot,int Item,int Price,byte Attributes,bool CanSell);
public sealed partial class PcSession
{
    public bool ShopOpen=>State.Dialogue?.Shop is not null;
    public bool ShopPresentationActive=>ShopOpen||State.Dialogue?.RetainedShop is not null;
    internal PcShopState? ShopPresentation=>State.Dialogue?.Shop??State.Dialogue?.RetainedShop;
    public IReadOnlyList<PcShopEntry> ShopStock=>ShopPresentation is{} shop
        ? (shop.Rows ?? PcModShopRow.Original(Data,shop.Door)).Select((row,i) =>
        {
            var d = Data.Items.Single(x => x.Id == row.Item);
            return new PcShopEntry(i,d.Id,row.Buy,d.Attributes,(d.Attributes&4)==0);
        }).ToArray() : [];
    public IReadOnlyList<PcShopEntry> ShopInventory=>!ShopPresentationActive?[]:State.Inventory.Select((item,i)=>new PcShopEntry(i,item.Id,ShopPrice(item.Id),item.Attributes,(item.Attributes&4)==0)).ToArray();
    private int ShopPrice(int id)
    {
        if (ShopPresentation?.Rows?.FirstOrDefault(row => row.Item == id) is {} match) return match.Sell;
        var item = Data.Items.Single(i => i.Id == id);
        return item.Priceless ? 255 : item.Price;
    }
    public void SelectShopRow(int row)
    {
        var shop=State.Dialogue?.Shop??throw new InvalidOperationException("No merchant menu is open.");
        var count=shop.Mode==PcShopMode.Menu?2:shop.Mode==PcShopMode.Buy?ShopStock.Count:Math.Max(1,State.Inventory.Count);
        if((uint)row>=count)throw new ArgumentOutOfRangeException(nameof(row));shop.Cursor=row;
    }
    public void ChooseShopMode(PcShopMode mode)
    {
        var shop=State.Dialogue?.Shop??throw new InvalidOperationException("No merchant menu is open.");
        if(shop.Mode!=PcShopMode.Menu||mode is not(PcShopMode.Buy or PcShopMode.Sell))throw new InvalidOperationException("Choose Buy or Sell from the merchant menu.");
        shop.Mode=mode;shop.Cursor=0;shop.Prompt=PcShopPrompt.None;shop.Choice=0;shop.Price=0;
    }
    public void BackToShopMenu()
    {
        var shop=State.Dialogue?.Shop??throw new InvalidOperationException("No merchant menu is open.");
        shop.Mode=PcShopMode.Menu;shop.Cursor=0;shop.Prompt=PcShopPrompt.None;shop.Choice=0;shop.Price=0;
    }
    public bool CanBuyShopItem(int row)=>State.Dialogue?.Shop is{Mode:PcShopMode.Buy,Prompt:PcShopPrompt.None}&&(uint)row<ShopStock.Count&&State.Inventory.Count<24&&State.Zeni>=ShopStock[row].Price;
    public bool CanSellShopItem(int slot)=>State.Dialogue?.Shop is{Mode:PcShopMode.Sell,Prompt:PcShopPrompt.None}&&(uint)slot<State.Inventory.Count&&(State.Inventory[slot].Attributes&4)==0;
    public PcShopEntry TradeShop(int slot,bool sell)
    {
        var shop=State.Dialogue?.Shop??throw new InvalidOperationException("No merchant menu is open.");
        if(sell)
        {
            if(!CanSellShopItem(slot))throw new ArgumentException("Choose a card that can be sold.");
            var entry=ShopInventory[slot];State.Zeni=Math.Min((State.Zeni+entry.Price)&65535,999);State.Inventory.RemoveAt(slot);
            shop.Cursor=Math.Min(slot,Math.Max(0,State.Inventory.Count-1));return entry;
        }
        if(!CanBuyShopItem(slot))throw new ArgumentException("Choose an affordable card with room in the bag.");
        var bought=ShopStock[slot];State.Zeni-=bought.Price;State.Inventory.Add(new(bought.Item,bought.Attributes));shop.Cursor=slot;return bought;
    }
    public void LeaveShop()
    {
        var dialogue=State.Dialogue??throw new InvalidOperationException("No merchant menu is open.");
        if(dialogue.Shop is null)throw new InvalidOperationException("No merchant menu is open.");
        // Keep the list and balance as presentation through the farewell;
        // only Shop owns transactions, so this snapshot cannot trade again.
        var shop=dialogue.Shop;
        dialogue.RetainedShop=new(){Door=shop.Door,Mode=shop.Mode,Cursor=shop.Cursor,Rows=shop.Rows,Merchant=shop.Merchant};
        dialogue.Shop=null;dialogue.Operation++;PumpDialogue();
    }
    private bool BeginShop()
    {
        if(State.Phase!=PcPhase.Field||State.Story is not null||State.Battle is not null||State.RoomDoor is not{} door||PcShopCatalog.Stock(door).Count==0)return false;
        State.Dialogue!.Shop=new(){Door=door,Rows=Content.ModStory?.Shops.GetValueOrDefault(door)};return true;
    }
    private void ResumeSupportedService()
    {
        if(State.Dialogue is not{UnportedEvent:{} pending} d||State.Phase!=PcPhase.Field||State.Story is not null)return;
        var script=Data.Messages.Single(s=>s.Id==d.Script);
        if((uint)d.Operation>=script.Operations.Length)return;
        var op=script.Operations[d.Operation];
        if(op.Kind!="event"||pending!=$"message event {op.Value}"||op.Value is not(8 or 9 or 21 or 22))return;
        if(op.Value==9&&(State.RoomDoor is not{} door||PcShopCatalog.Stock(door).Count==0))return;
        // Recover only the actual stopped Oolong/Yajirobe exchange cursors.
        // A receipt or pending gift has already consumed its cost and must not
        // be replayed, including when another copy remains in stock.
        if(op.Value is 21 or 22&&(State.Battle is not null||State.Map!=56||d.Operation!=1||d.Page!=0||d.PendingGift is not null||d.Choice is not null||d.WaitTicks!=0||
            (op.Value==21?(State.RoomDoor!=15||d.Npc!=21||d.Script!=39||d.SourceKind!="item"||d.SourceValue!=32):
                             (State.RoomDoor!=30||d.Npc!=40||d.Script!=180||d.SourceKind!="item"||d.SourceValue!=18))))return;
        d.UnportedEvent=null;PumpDialogue();
    }
    private static void ValidateShop(PcContent content,PcSave state)
    {
        var d=state.Dialogue;if(d is null)return;
        if(d.RetainedShop is{} retained)
        {
            int retainedCount=ValidateMerchant(content,state,retained);
            var script=content.Data.Messages.SingleOrDefault(m=>m.Id==d.Script);
            if(d.Shop is not null||state.Phase!=PcPhase.Field||state.Battle is not null||state.Story is not null||
                !Enum.IsDefined(retained.Mode)||retained.Prompt!=PcShopPrompt.None||
                retained.Choice!=0||retained.Price!=0||d.Script!=27||d.Operation!=3||script is null||
                d.Operation>=script.Operations.Length||script.Operations[d.Operation].Kind!="text"||
                d.WaitTicks!=0||d.PendingGift is not null||d.Choice is not null||d.UnportedEvent is not null||
                retained.Cursor<0||
                retained.Cursor>=(retained.Mode==PcShopMode.Menu?2:retained.Mode==PcShopMode.Buy?retainedCount:Math.Max(1,state.Inventory.Count)))
                throw new InvalidDataException("Invalid retained merchant farewell.");
        }
        if(d.Shop is not{} shop)return;
        int stockCount=ValidateMerchant(content,state,shop);
        // Original stock has byte prices. A custom card can also be sold to
        // an unchanged merchant for its own three-digit base price.
        int maxPrice=shop.Rows!=null || shop.Mode==PcShopMode.Sell && content.Data.ProjectCards.Count>0 ? 999 : 255;
        if(state.Phase!=PcPhase.Field||state.Battle is not null||state.Story is not null||!Enum.IsDefined(shop.Mode)||!Enum.IsDefined(shop.Prompt)||shop.Choice is <0 or >1||shop.Price < 0 || shop.Price > maxPrice||
            shop.Mode==PcShopMode.Menu&&(shop.Prompt!=PcShopPrompt.None||shop.Price!=0)||
            shop.Prompt is PcShopPrompt.NoMoney or PcShopPrompt.Full&&shop.Mode!=PcShopMode.Buy||
            shop.Prompt is PcShopPrompt.Protected or PcShopPrompt.Empty&&shop.Mode!=PcShopMode.Sell||
            shop.Prompt==PcShopPrompt.Empty&&state.Inventory.Count!=0||
            shop.Prompt is PcShopPrompt.Price or PcShopPrompt.ThankYou&&shop.Mode!=PcShopMode.Buy||
            d.Script!=27||d.Operation!=2||d.Page!=0||d.WaitTicks!=0||d.PendingGift is not null||d.Choice is not null||d.UnportedEvent is not null||
            shop.Cursor<0||shop.Cursor>=(shop.Mode==PcShopMode.Menu?2:shop.Mode==PcShopMode.Buy?stockCount:Math.Max(1,state.Inventory.Count)))throw new InvalidDataException("Invalid saved merchant owner.");
    }
}
