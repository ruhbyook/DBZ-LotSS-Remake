namespace DbzLotss.RemakeGame;

// 05:B131,including the BCC/BEQ rejection atB160/B162. Pure developer
// reference used by the offline compiler; the PC runtime uses resolved IDs.
internal static class OriginalBattleDropSelection
{
    internal static int[] Select(OriginalEffectData data,int encounter,int latch)
    {
        var result=new[]{255,255,255};var output=0;var value=latch&15;var pointer=0x1D934E+encounter*4;
        for(var i=0;i<4;i+=2)
        {
            var threshold=data.ReadByte(pointer+i);
            if(threshold>value){value=15;result[output++]=data.ReadByte(pointer+i+1);}
            else value-=threshold;
        }
        if(encounter==54&&result[0]==255)result[0]=2;
        else if(encounter==104)result[2]=11;
        return result;
    }
}
