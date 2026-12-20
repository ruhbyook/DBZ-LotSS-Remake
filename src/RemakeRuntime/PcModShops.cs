namespace DbzLotss.RemakeRuntime;

public sealed record PcModShopRow(int Item,int Buy,int Sell)
{
    public const int Limit = 24;
    public static PcModShopRow[] Original(PcGameData data,int door) =>
        PcShopCatalog.Stock(door).Select(id =>
        {
            var item = data.Items.Single(i => i.Id == id);
            int price = item.Priceless ? 255 : item.Price;
            return new PcModShopRow(id,price,price);
        }).ToArray();

    internal static void Validate(PcGameData data,PcModShopRow[]? rows)
    {
        if (rows is not {Length: >= 1 and <= Limit} ||
            rows.Any(r => r == null || !PcModDropRule.CanDrop(r.Item) || !data.Items.Any(i => i.Id == r.Item) ||
                r.Buy is < 0 or > 999 || r.Sell is < 0 or > 999) ||
            rows.DistinctBy(r => r.Item).Count() != rows.Length)
            throw new InvalidDataException("Choose 1 to 24 different shop cards with prices from 0 to 999.");
    }
}

public sealed partial class PcModStoryBook
{
    internal Dictionary<int,PcModShopRow[]> Shops { get; } = [];

    private void IndexShops(PcGameData data,PcModStory story)
    {
        if (story.Shops == null) return;
        foreach (var (door,rows) in story.Shops)
        {
            if (PcShopCatalog.Stock(door).Count == 0 || !data.Rooms.Any(r => r.Door==door)) throw new InvalidDataException($"No campaign shop at door {door}.");
            PcModShopRow.Validate(data,rows);
            Shops.Add(door,rows);
        }
    }
}

public sealed partial class PcSession
{
    private void OpenProjectShop(PcModFieldEvent merchant)
    {
        State.Dialogue = new()
        {
            Script = 27, Operation = 2,
            Shop = new() { Door = State.RoomDoor ?? -1, Merchant = merchant.Id, Rows = merchant.Shop }
        };
    }

    private static int ValidateMerchant(PcContent content,PcSave state,PcShopState shop)
    {
        var dialogue = state.Dialogue!;
        if (shop.Rows != null)
        {
            if (content.ModStory == null) throw new InvalidDataException("Shop requires its project.");
            PcModShopRow.Validate(content.Data,shop.Rows);
        }
        if (shop.Merchant is {} id)
        {
            if (shop.Rows == null || dialogue.Npc != null || state.ModEvent != null ||
                content.ModStory?.Field.GetValueOrDefault(id) is not { Shop: not null } merchant ||
                merchant.Location != state.ModLocation?.Id || merchant.Door != state.RoomDoor ||
                shop.Door != (state.RoomDoor ?? -1) || merchant.Location == null && state.Map != merchant.Map)
                throw new InvalidDataException("This save needs the original merchant on this map.");
            return shop.Rows.Length;
        }
        var room = content.Data.Rooms.SingleOrDefault(r => r.Door == shop.Door);
        var original = PcShopCatalog.Stock(shop.Door);
        if (state.RoomDoor != shop.Door || room == null || room.Map != state.Map || original.Count == 0 ||
            dialogue.Npc is {} npc && !room.Npcs.Any(n => n.Id == npc))
            throw new InvalidDataException("Invalid campaign shop location.");
        return shop.Rows?.Length ?? original.Count;
    }
}
