namespace DbzLotss.RemakeRuntime;
// Finite native choices for the three returning-projectile animations.
public static class PcProjectileVisualContext
{
    public static int Marker(int context)=>context&7;
    public static int Favorite(int context)=>(context&8)!=0?6:0;
    public static int Origin(int context)=>(context>>4)&7;
    public static int Count(int context)=>1+(context>>7);
    public static int Create(PcBattleArtwork art,int target,int favorite,int origin,int count)
        =>PcContinuationVisualContext.Family(art,target)|(favorite==6?8:0)|(origin<<4)|((count-1)<<7);
    public static bool Valid(int action,int result,int context)
        =>context>=0&&context<256&&(action is 23 or 24?Origin(context)==0&&result is >=2 and <=4:action==50&&Count(context)==1&&(Origin(context)==0?result is >=1 and <=4:Origin(context) is >=2 and <=4&&result==Origin(context)));
}
