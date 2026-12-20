namespace DbzLotss.RemakeRuntime;
public static class PcProjectileEntryContext
{
    public static int Marker(int context)=>context&7;
    public static int Favorite(int context)=>(context&8)!=0?6:0;
    public static int Hits(int context)=>(context>>4)&7;
    public static int Rank(int context)=>(context>>7)&3;
    public static bool TargetPose(PcBattleArtwork art,int target)=>(PcSkillAnimationData.ContextFor(art,target,0)&2)!=0;
    public static bool TargetPose(int context)=>(context&512)!=0;
    public static int Profile(PcBattleArtwork art,int target)=>PcContinuationVisualContext.Family(art,target)|(TargetPose(art,target)?512:0);
    public static int Create(PcBattleArtwork art,int target,int favorite,int hits,int rank)
        =>Profile(art,target)|(favorite==6?8:0)|(hits<<4)|(rank<<7);
    public static bool Valid(int action,int result,int context)
        =>(action is 23 or 24 or 50)&&context>=0&&context<1024&&result is >=0 and <=4&&(result==0?Hits(context)==0:Hits(context) is >=1 and <=4&&result==1+Rank(context));
}
