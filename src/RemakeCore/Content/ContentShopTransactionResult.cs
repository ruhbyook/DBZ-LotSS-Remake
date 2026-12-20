namespace DbzLotss.RemakeCore.Content;

public sealed record ContentShopTransactionResult(
    bool Succeeded,
    string ShopId,
    string ItemRef,
    int Quantity,
    long CurrencyDelta,
    string Reason);
