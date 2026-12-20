namespace DbzLotss.RemakeCore.Content;

public static class ContentShopService
{
    public static IReadOnlyList<ShopEntryDefinition> GetAvailableEntries(
        ContentPack pack,
        string shopId,
        ContentProgressionState? progression = null)
    {
        var shop = FindShop(pack, shopId);
        return shop.Entries
            .Where(entry => string.IsNullOrWhiteSpace(entry.RequirementFlag) ||
                progression?.HasFlag(entry.RequirementFlag) == true)
            .ToArray();
    }

    public static ContentShopTransactionResult Buy(
        ContentPack pack,
        string shopId,
        string itemRef,
        ContentInventoryState inventory,
        ContentProgressionState? progression = null,
        int quantity = 1)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        if (quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be positive.");
        }

        EnsurePackMatch(pack.Metadata.PackId, inventory.PackId, "inventory");
        var item = FindItem(pack, itemRef);
        var entry = GetAvailableEntries(pack, shopId, progression)
            .FirstOrDefault(candidate => string.Equals(candidate.ItemRef, itemRef, StringComparison.OrdinalIgnoreCase));

        if (entry is null)
        {
            return new ContentShopTransactionResult(false, shopId, itemRef, quantity, 0, "item-unavailable");
        }

        if (entry.Stock > 0 && quantity > entry.Stock)
        {
            return new ContentShopTransactionResult(false, shopId, itemRef, quantity, 0, "stock-exceeded");
        }

        var price = entry.Price > 0 ? entry.Price : item.Price;
        var totalPrice = checked((long)price * quantity);
        if (inventory.Currency < totalPrice)
        {
            return new ContentShopTransactionResult(false, shopId, itemRef, quantity, 0, "insufficient-currency");
        }

        if (inventory.GetItemQuantity(itemRef) + quantity > item.MaxStack)
        {
            return new ContentShopTransactionResult(false, shopId, itemRef, quantity, 0, "max-stack-exceeded");
        }

        inventory.TrySpendCurrency(totalPrice);
        inventory.AddItem(itemRef, quantity, item.MaxStack);
        return new ContentShopTransactionResult(true, shopId, itemRef, quantity, -totalPrice, "bought");
    }

    public static ContentShopTransactionResult Sell(
        ContentPack pack,
        string shopId,
        string itemRef,
        ContentInventoryState inventory,
        int quantity = 1)
    {
        ArgumentNullException.ThrowIfNull(inventory);
        if (quantity <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(quantity), "Quantity must be positive.");
        }

        EnsurePackMatch(pack.Metadata.PackId, inventory.PackId, "inventory");
        _ = FindShop(pack, shopId);
        var item = FindItem(pack, itemRef);
        if (!inventory.TryRemoveItem(itemRef, quantity))
        {
            return new ContentShopTransactionResult(false, shopId, itemRef, quantity, 0, "missing-item");
        }

        var sellPrice = item.SellPrice > 0 ? item.SellPrice : item.Price / 2;
        var gained = checked((long)sellPrice * quantity);
        inventory.AddCurrency(gained);
        return new ContentShopTransactionResult(true, shopId, itemRef, quantity, gained, "sold");
    }

    private static ShopDefinition FindShop(ContentPack pack, string shopId)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentException.ThrowIfNullOrWhiteSpace(shopId);
        ContentPackLoader.Validate(pack);
        return pack.Shops.FirstOrDefault(shop => string.Equals(shop.Id, shopId, StringComparison.OrdinalIgnoreCase))
            ?? throw new KeyNotFoundException($"Unknown shop id '{shopId}'.");
    }

    private static ItemDefinition FindItem(ContentPack pack, string itemRef)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentException.ThrowIfNullOrWhiteSpace(itemRef);
        return pack.Items.FirstOrDefault(item => string.Equals(item.Id, itemRef, StringComparison.OrdinalIgnoreCase))
            ?? throw new KeyNotFoundException($"Unknown item id '{itemRef}'.");
    }

    private static void EnsurePackMatch(string expectedPackId, string actualPackId, string label)
    {
        if (string.IsNullOrWhiteSpace(actualPackId) ||
            string.Equals(expectedPackId, actualPackId, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        throw new InvalidOperationException($"{label} is for pack '{actualPackId}', not '{expectedPackId}'.");
    }
}
