namespace DbzLotss.RemakeRuntime;

public static class PcSpiritBombVisualContext
{
    public static int Create(int effect,int favorite)
    {
        if(favorite is <0 or >7)throw new ArgumentOutOfRangeException(nameof(favorite));
        var kind=effect switch{0x59=>0,0x54=>1,0x55=>2,_=>throw new ArgumentOutOfRangeException(nameof(effect))};
        return kind|(favorite==6?4:0);
    }
    public static bool Gathering(int context)=>(context&3)==0;
    public static int Effect(int context)=>(context&3) switch{0=>0x59,1=>0x54,2=>0x55,_=>throw new ArgumentException("Invalid Spirit Bomb scene.")};
    public static bool Valid(int context,int action)=>context is 0 or 1 or 2 or 4 or 5 or 6&&action==((context&3)==2?54:53);
}
