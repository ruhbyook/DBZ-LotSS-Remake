namespace DbzLotss.RemakeRuntime;

// Native scene variant: source prepass outcome and the two affinity switches.
// These are display keys, not a source engine or gameplay state transition.
public static class PcBodySwitchVisualContext
{
    public static int Create(int state,int playerFavorite,int enemyFavorite)
    {
        if(state is not(0 or 1 or 128)||playerFavorite is <0 or >7||enemyFavorite is <0 or >7)
            throw new ArgumentException("Invalid Body Switch display variant.");
        return state|(playerFavorite==6?256:0)|(enemyFavorite==6?512:0);
    }
    public static int State(int context)=>context&255;
    public static bool Valid(int context,int result)=>(context&~0x381)==0&&result is >=0 and <=4&&
        (State(context) switch {0=>result<=2,1=>result>=3,128=>result==0,_=>false});
}
