using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;
public static class PcShopReference
{
    private static (OriginalShop Shop,EffectVmMemory Memory) Open(byte[] rom,int door,int zeni,IReadOnlyList<PcInventoryItem> inventory)
    {
        var d=new OriginalEffectData(rom);var m=new EffectVmMemory(new byte[0x20000]);m.WriteByte(0x1BD,door);m.WriteWord(0x1B4,zeni);m.WriteByte(0x1B2,inventory.Count);
        for(var i=0;i<inventory.Count;i++){m.WriteByte(0x100+i*2,inventory[i].Id);m.WriteByte(0x101+i*2,inventory[i].Attributes);}
        return(new OriginalShop(d,m),m);
    }
    public static OriginalCampaignShop View(byte[] rom,int door,int zeni,IReadOnlyList<PcInventoryItem> inventory)=> Open(rom,door,zeni,inventory).Shop.View();
    public static (int Zeni,PcInventoryItem[] Inventory) Trade(byte[] rom,int door,int zeni,IReadOnlyList<PcInventoryItem> inventory,int slot,bool sell)
    {
        var(shop,m)=Open(rom,door,zeni,inventory);if(sell)shop.Sell(slot);else shop.Buy(slot);
        return(m.ReadWord(0x1B4),Enumerable.Range(0,m.ReadByte(0x1B2)).Select(i=>new PcInventoryItem(m.ReadByte(0x100+i*2),(byte)m.ReadByte(0x101+i*2))).ToArray());
    }
    public static void Check(byte[] rom)
    {
        var d=new OriginalEffectData(rom);
        void Pin(int at,byte[] bytes){for(var i=0;i<bytes.Length;i++)if(d.ReadByte(at+i)!=bytes[i])throw new InvalidDataException($"Unexpected merchant source at {at+i:X6}.");}
        if(d.ReadWord(0x01D43B+8*2)!=0xD5D1||d.ReadWord(0x01D43B+9*2)!=0xD607)throw new InvalidDataException("Unexpected merchant message handlers.");
        Pin(0x0397C5,[0xA9,3,0x85,2,0xA2,0,0,0xBF,0x2F,0x98,3,0xCD,0xBD,1]);
        Pin(0x03A961,[0xAD,0xB2,7,0x85,0x10,0x64,0x11,0xC2,0x20,0xAD,0xB4,1,0x38,0xE5,0x10,0xA8,0xE2,0x20,0x90,0x34,0x8C,0xB4,1]);
        Pin(0x03A760,[0xBF,0x21,0x22,0x7E,0x29,4,0xF0,0x28]);
        Pin(0x03A790,[0xA9,0,0xEB,0xAD,0x7C,0x0D,0xAA,0xBF,0x8B,0xCB,1,0x8D,0xB2,7,0xC2,0x20,0x18,0x6D,0xB4,1,0xC9,0xE8,3,0x90,3,0xA9,0xE7,3,0x8D,0xB4,1]);
        for(var i=0;i<34;i++)if(PcShopCatalog.Doors[i]!=d.ReadByte(0x03982F+i))throw new InvalidDataException("Merchant selectors differ.");
    }
    public static int Exterior(byte[] rom,int door)=>new OriginalEffectData(rom).ReadByte(0x06F98D+door);
}
