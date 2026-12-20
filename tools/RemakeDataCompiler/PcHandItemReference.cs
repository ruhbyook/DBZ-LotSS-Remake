using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;
namespace DbzLotss.RemakeDataCompiler;

// Offline projection of the fixed source stores/refusal comparisons; no CPU.
public static class PcHandItemReference
{
    public static (bool Eligible,bool Field,PcCard Card) Upgrade(byte[] rom,int item,PcCard card)
    {
        var source=new OriginalEffectData(rom);
        if(item is 10 or 11 or 12)
        {
            var entry=item==10?0x01E0DA:item==11?0x01E105:0x01E130;
            var guard=item==10?0x01F1E7:item==11?0x01F1F0:0x01F1F9;
            byte[] tail=[0xAC,0x48,0x07,0xA9,0,0x99,(byte)(0x43+item-10),0x01,0x6B];
            for(var i=0;i<tail.Length;i++)if(i!=4&&source.ReadByte(entry+22+i)!=tail[i])throw new InvalidDataException("Unexpected selected-card store.");
            if(source.ReadByte(guard)!=0xBD||source.ReadByte(guard+1)!=tail[6]||source.ReadByte(guard+3)!=0xC9||source.ReadByte(guard+5)!=0xD0)throw new InvalidDataException("Unexpected maximum-card refusal.");
            var value=(byte)source.ReadByte(entry+26);if(value!=source.ReadByte(guard+4))throw new InvalidDataException("Source card value/guard mismatch.");
            var old=item==10?card.Attack:item==11?card.Defense:card.Style;
            var result=item==10?new PcCard(value,card.Defense,card.Style):item==11?new PcCard(card.Attack,value,card.Style):new PcCard(card.Attack,card.Defense,value);
            return(old!=value,(source.ReadByte(0x01C584+item)&64)!=0,result);
        }
        if(item!=28)throw new ArgumentException("Unsupported source card.");
        // ECF9 checks all three before the selected-card tail stores7/8/8.
        byte[] code=[0xAE,0x48,0x07,0xA9,8,0xDD,0x43,1,0xD0,15,0xDD,0x44,1,0xD0,10,0xBD,0x45,1,0xC9,7];
        for(var i=0;i<code.Length;i++)if(source.ReadByte(0x01ECF9+i)!=code[i])throw new InvalidDataException("Unexpected Goku/Joker refusal.");
        byte[] stores=[0xAC,0x48,7,0xA9,0,0x99,0x45,1,0xA9,0,0x99,0x43,1,0x99,0x44,1,0x6B];
        for(var i=0;i<stores.Length;i++)if(i is not(4 or 9)&&source.ReadByte(0x01ED1D+i)!=stores[i])throw new InvalidDataException("Unexpected Goku/Joker selected-card stores.");
        var attack=(byte)source.ReadByte(0x01ED26);var style=(byte)source.ReadByte(0x01ED21);
        if(attack!=source.ReadByte(0x01ECFD)||style!=source.ReadByte(0x01ED0C))throw new InvalidDataException("Goku/Joker guard/store mismatch.");
        return(card.Attack!=attack||card.Defense!=attack||card.Style!=style,(source.ReadByte(0x01C584+item)&64)!=0,new(attack,attack,style));
    }
}
