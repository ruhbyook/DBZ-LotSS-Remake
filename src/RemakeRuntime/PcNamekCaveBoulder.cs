namespace DbzLotss.RemakeRuntime;

public sealed class PcNamekCaveBoulderState
{
    public bool Active { get; set; } = true;
    public bool Passed { get; set; }
    public bool RockVisible { get; set; } = true;
    public int Phase { get; set; }
    public int RockX { get; set; } = 1408;
    public int RockY { get; set; } = 1024;
    public int RockPose { get; set; }
    public byte Fraction { get; set; }
    public byte Wait { get; set; }
    public bool Frozen { get; set; }
    public bool ImpactVisible { get; set; }
    public int ImpactX { get; set; }
    public int ImpactY { get; set; }
}

// PC ownership of the source cave controller,over named game fields. No source
// address space,processor,video register or instruction dispatcher is required.
public static class PcNamekCaveBoulder
{
    public static void Step(PcNamekCaveBoulderState b,int x,int y,long clock,IReadOnlyList<PcFighter> party)
    {
        if(!b.Active||b.Phase is <0 or >3)throw new InvalidOperationException("No falling boulder is active.");
        void Fall()
        {b.RockPose=128+(int)((clock>>2)&3);var amount=b.Fraction+384;b.Fraction=(byte)amount;b.RockY=(b.RockY+(amount>>8))&65535;}
        void Complete()
        {b.Frozen=false;b.Active=false;b.RockVisible=false;b.ImpactVisible=false;b.Passed=true;}
        switch(b.Phase)
        {
            case 0:b.Phase=1;break;
            case 1:
                if(unchecked((ushort)(b.RockX-x+28))<56&&unchecked((ushort)(b.RockY-y+28))<56)
                {
                    b.Frozen=true;b.ImpactVisible=true;b.ImpactX=x;b.ImpactY=y;b.Phase=2;
                    foreach(var p in party)
                    {
                        if((p.RosterIdentity??p.Curve??0)==12)continue;
                        // Source writes HP without changing the occupied/present
                        // flags. Preserve a KO record's nonparticipating marker.
                        if(p.Hp==0)p.Unavailable=true;
                        var hp=(p.Hp-(p.Hp>>2))&65535;p.Hp=hp>=32768||hp<6?6:hp;
                    }
                }
                Fall();
                if(b.Frozen)break;
                if(y<1160)b.Passed=true;
                if(((y+160)&65535)<b.RockY)
                {if(b.Passed)Complete();else{b.Active=false;b.Phase=0;}}
                break;
            case 2:
                var previous=b.RockY;Fall();
                if(((y+160)&65535)<b.RockY)
                {b.RockY=previous;b.Phase=3;b.Wait=1;b.Frozen=false;b.ImpactVisible=false;}
                break;
            case 3:
                b.Wait=unchecked((byte)(b.Wait-1));if(b.Wait<128)break;
                b.Wait=0;b.Phase=0;
                if(y<1160)Complete();
                else if(y>=1280)b.Active=false;
                else if(y>=1152){b.RockX=1408;b.RockY=1024;}
                break;
        }
    }
}
