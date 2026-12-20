using System.Numerics;
namespace DbzLotss.RemakeRuntime;

public sealed record PcPorungaStock(int Charge,byte UsedWishes)
{
    public static readonly PcPorungaStock Fresh=new(150,0);
    internal static byte Mask(PcPorungaWish wish)=>(byte)(0x80>>(int)wish);
    internal static void Validate(PcInventoryItem item)
    {
        if(item.Porunga is not{} stock)return;
        if(item.Id!=15||(stock.UsedWishes&0x1F)!=0||stock.Charge is <50 or >150||
            stock.Charge!=150-50*BitOperations.PopCount(stock.UsedWishes))
            throw new InvalidDataException("Invalid retained Porunga wishes.");
    }
}

public sealed partial class PcSession
{
    public IReadOnlyList<PcPorungaWish> AvailablePorungaWishes(int slot)=>!CanUsePorunga(slot)?[]:
        Enum.GetValues<PcPorungaWish>().Where(w=>CanUsePorungaWish(slot,w)).ToArray();
    public bool CanUsePorungaWish(int slot,PcPorungaWish wish)=>CanUsePorunga(slot)&&Enum.IsDefined(wish)&&
        (((State.Inventory[slot].Porunga??PcPorungaStock.Fresh).UsedWishes&PcPorungaStock.Mask(wish))==0);
    private void SpendPorungaWish(int slot,PcPorungaWish wish)
    {
        // 01:E30E subtracts50 and marks80/40/20. Battle E324 keeps the
        // selected physical card until zero; F2C7 skips used wish types.
        var item=State.Inventory[slot];var stock=item.Porunga??PcPorungaStock.Fresh;
        var charge=stock.Charge-50;
        if(charge==0)State.Inventory.RemoveAt(slot);
        else State.Inventory[slot]=item with{Porunga=new(charge,(byte)(stock.UsedWishes|PcPorungaStock.Mask(wish)))};
    }
}
