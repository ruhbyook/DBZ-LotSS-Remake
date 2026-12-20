namespace DbzLotss.RemakeRuntime;
public static class PcGiantDiscContext
{
    public static int Giant(int context)=>context&127;
    public static int Hits(int context)=>(context>>7)&7;
    public static int Rank(int context)=>(context>>10)&3;
    public static int Favorite(int context)=>(context&4096)==0?0:6;
    public static int Create(int giant,int hits,int rank,int favorite)=>giant|(hits<<7)|(rank<<10)|(favorite==6?4096:0);
    public static bool Valid(int scene,int action,int result,int context)
        =>(scene is 10 or 11)&&action==50&&context is >=0 and <8192&&PcGiantForms.IsGiant(Giant(context))&&
            (scene==10&&result==0?Hits(context)==0:result is >=1 and <=4&&Hits(context)<=4&&result==1+Rank(context)&&(scene==11||Hits(context)>0));
}
