namespace DbzLotss.RemakeRuntime;

public sealed class PcNamekJourneyData
{
    public int FollowingCaption { get; set; }
    public string DepartureImage { get; set; }="story/namek/departure";
    public string ArrivalImage { get; set; }="story/namek/arrival";
    public string ShipImage { get; set; }="story/namek/ship";
    public string? SpaceNearImage { get; set; }
    public string? SpaceFarImage { get; set; }
    public string? ShadowImage { get; set; }
    public string CapsuleImage { get; set; }="story/namek/capsule";
}
public sealed class PcNamekJourneyState
{
    public int[] PartyOrder { get; set; }=[];
    public PcShipMotionState? Motion { get; set; }
    public PcDialogueState? HiddenDialogue { get; set; }
}
public sealed class PcShipMotionState
{
    public int Stage { get; set; }
    public int NearX { get; set; }
    public int NearY { get; set; }
    public int FarX { get; set; }
    public int FarY { get; set; }=108;
    public int Window { get; set; }=48;
    public bool Landed { get; set; }
    public void Scroll(){NearX=(NearX-4)&65535;FarX=(FarX-2)&65535;}
    private void SlowScroll(){NearX=(NearX-2)&65535;FarX=(FarX-1)&65535;}
    private void Shake(int clock){FarX=(FarX+((clock&1)==0?4:-4))&65535;}
    public void Lower(){for(var i=0;i<2;i++)if(unchecked((short)FarY)<108)FarY=(FarY+1)&65535;}
    public bool Advance(bool arrival,int clock)
    {
        // 04:D60B and04:C957 update a named ship-motion stage every32 clocks.
        // PC gameplay owns these values; no cartridge script/CPU is retained.
        if((clock&31)==0)Stage++;
        if(arrival)
        {
            switch(Stage)
            {
                case 0 or 1 or 2:Scroll();break;
                case 3:SlowScroll();break;
                case >=5 and <=10:
                    var delta=(FarY>>7)+1;FarY=(FarY+delta)&65535;
                    NearY=(NearY+Math.Max((NearY>>6)+1,delta))&65535;
                    break;
                case 11:FarY=65512;FarX=0;Landed=true;break;
                case 14:Lower();return true;
            }
        }
        else
        {
            switch(Stage)
            {
                case 0:Shake(clock);break;
                case 1 or 2 or 3:
                    if(Window>0)Window--;Shake(clock);if(unchecked((short)FarY)>=0)FarY=(FarY-(((108-FarY)&65535)>>6)-1)&65535;break;
                case 4:FarY=768;NearY=384;Stage++;break;
                case >=5 and <=10:
                    if(FarY!=0){FarY=(FarY-(FarY>>5)-1)&65535;if(NearY!=0)NearY=(NearY-(NearY>>6)-1)&65535;}break;
                case 12 or 13:SlowScroll();break;
                case 14:Scroll();break;
                case 15:Scroll();return true;
            }
        }
        return false;
    }
}
