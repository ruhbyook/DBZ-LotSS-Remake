namespace DbzLotss.RemakeRuntime;
public sealed class PcSecondEndingState
{
    public PcSecondEndingFrame? Native { get; set; }
    public byte[] StarX { get; set; }=[];
    public byte[] StarY { get; set; }=[];
    public int Counter { get; set; }=128;
    public int ShipPose { get; set; }
    public int ShipY { get; set; }=96;
    public int ScrollX { get; set; }
    public int ScrollY { get; set; }=109;
}
public static class PcSecondEndingRules
{
    public const int End=0xB6F;
    //00:B340/B4D2/B554. Scene changes retain the first-ending survivor mask.
    public static void Advance(PcSecondEndingState s)
    {
        var t=++s.Counter;
        if(t==0x3F0){s.ShipY=96;s.ScrollY=-12;s.ScrollX=0;}
        if(t==0x6F0){s.ShipY=13;s.ScrollX=s.Native is null?0:4;s.ScrollY=0;}
        if(t==0x770){s.ShipY=-4;s.ScrollX=0;s.ScrollY=-3;}
        if(t is >=0x6F0 and <0x770){if((t&3)==0)s.ShipY++;}
        else if(t>=512&&(t&31)==0)
        {
            if(t<0x2D0){if(s.ShipPose!=4)s.ShipPose+=2;}
            else if(t<0x7B0){if(s.ShipPose!=8)s.ShipPose+=2;}
            else if(t<0x970){if(s.ShipPose!=4)s.ShipPose-=2;}
            else if(s.ShipPose!=0)s.ShipPose-=2;
        }
        if(t>=0x290)
        {
            if(t<0x3F0)
            {
                if(s.ScrollY!=-28){if(t<0x2C0&&(t&1)==0)s.ScrollY+=2;s.ScrollY--;}
                else if(s.ShipY!=-4)s.ShipY-=2;
            }
            else if(t<0x6F0)s.ScrollX-=2;
            else if(t is >=0x770 and <0x850)
            {if(s.ShipY!=98)s.ShipY++;else if(s.ScrollY!=109)s.ScrollY++;else s.ShipY=96;}
        }
    }
    //00:B4F8 clears the counter high byte before00:A898. Its sixteen star
    //sprites use the slow four speed groups, with random Y only on X carry.
    public static void AdvanceStars(PcSecondEndingState s,Func<byte> random)
    {
        if(s.Counter==0x3F0){s.StarX=new byte[16];s.StarY=new byte[16];for(var i=15;i>=0;i--){s.StarY[i]=random();s.StarX[i]=random();}if(s.Native is null)return;}
        if(s.Counter is <0x3F0 or >=0x6F0)return;
        for(var i=15;i>=0;i--){var next=s.StarX[i]+(((i*2&7)+2)+(s.Counter&3))/4;s.StarX[i]=unchecked((byte)next);if(next>255)s.StarY[i]=random();}
    }
    public static int Brightness(int t)
    {
        if(t<0x90)return t-0x80;
        foreach(var boundary in new[]{0x3F0,0x6F0,0x770})
        {if(t>=boundary-16&&t<boundary)return boundary-1-t;if(t>=boundary&&t<boundary+16)return t-boundary;}
        return t>=0xB60?Math.Max(0,0xB6E-t):15;
    }
}
public sealed partial class PcSession
{
    private void TickSecondEnding(PcEndingState e)
    {
        if(e.Second is null){e.Second=new(){Native=Data.Ending.Second.Native is null?null:new()};e.Phase=PcEndingPhase.SecondCredits;return;}
        e.Second.Native?.Remember(e.Second);
        PcSecondEndingRules.Advance(e.Second);var random=Random();PcSecondEndingRules.AdvanceStars(e.Second,random.AdvanceAttack);Keep(random);
        if(e.Second.Counter==PcSecondEndingRules.End)
        {e.Phase=PcEndingPhase.EndReveal;e.Counter=0;State.StoryFlags.Add("campaign:second-ending");}
    }
}
