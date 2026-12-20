namespace DbzLotss.RemakeRuntime;
// Resolved character profiles for native hit placement. No cartridge lookup or
// animation instructions are read by the PC player.
public static class PcContinuationVisualContext
{
    private static ReadOnlySpan<byte> MarkerFamilies=>[7,7,7,3,3,3,7,7,3,2,4,4,7,4,7,7,7,7,5,0,0,4,2,5,5,1,1,6,0,0,0,0,0];
    public static int Family(PcBattleArtwork art,int target)=>MarkerFamilies[art.Poses!.Families[target]];
    public static int Kind(int context)=>context&255;
    public static int MarkerFamily(int context)=>(context>>8)^7;
    // Keep high zero bits for the earlier canonical marker family7.
    public static int Create(PcBattleArtwork art,int target,int continuation)
    {
        if(continuation is not(1 or 240))throw new ArgumentOutOfRangeException(nameof(continuation));
        return continuation|((Family(art,target)^7)<<8);
    }
    public static bool Valid(int context)=>context>=0&&context<2048&&Kind(context) is 1 or 240;
}
