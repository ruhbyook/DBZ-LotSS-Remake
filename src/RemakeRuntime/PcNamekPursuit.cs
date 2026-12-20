using DbzLotss.RemakeCore.Random;
namespace DbzLotss.RemakeRuntime;

public sealed class PcNamekPursuitData
{
    public byte[] Patterns { get; set; }=[];
    public byte[] Bob { get; set; }=[];
    public ushort[] RescueMasks { get; set; }=[];
    public string Near { get; set; }="story/namek/pursuit-near";
    public string Far { get; set; }="story/namek/pursuit-far";
    public string Ui { get; set; }="story/namek/pursuit-ui";
    public string Player { get; set; }="story/namek/pursuit-gohan";
    public string Enemy { get; set; }="story/namek/pursuit-dodoria";
    public string EnemyAttack { get; set; }="story/namek/pursuit-dodoria-attack";
    public string[] Shots { get; set; }=Enumerable.Range(0,3).Select(i=>$"story/namek/pursuit-shot/{i}").ToArray();
    public string[] Digits { get; set; }=Enumerable.Range(0,10).Select(i=>$"story/namek/pursuit-digit/{i}").ToArray();
    public string[] Bar { get; set; }=["story/namek/pursuit-bar/0","story/namek/pursuit-bar/1"];
    public byte[] Backdrop { get; set; }=[];
    public int RewardAttributes { get; set; }
}
public sealed class PcNamekPursuitState
{
    public int Frames { get; set; }
    public int Counter { get; set; }
    public int PlayerX { get; set; }=288;
    public int PlayerY { get; set; }=64;
    public int EnemyX { get; set; }=288;
    public int EnemyY { get; set; }=64;
    public byte Shot { get; set; }
    public byte Age { get; set; }
    public byte ShotX { get; set; }
    public byte ShotY { get; set; }
    public byte Hits { get; set; }
    public bool Completed=>Frames==3543;
}

// Named PC movement/projectile rules from00:C150/C1C0/C26D. No original
// processor state,instructions,register execution or hardware polling.
public static class PcNamekPursuit
{
    public static void Step(PcNamekPursuitData data,PcNamekPursuitState s,ushort held,ref ushort attack)
    {
        if(s.Completed)throw new InvalidOperationException("Pursuit has ended.");
        s.Frames++;s.Counter++;if(s.Counter==3528)s.Counter=8192;
        if(s.Counter>=256)
        {
            if(s.Counter<448){if(s.EnemyX!=216)s.EnemyX--;}
            else if(s.Counter>=3400){if(s.EnemyX!=288)s.EnemyX++;}
            else
            {
                if(s.Shot==0)
                {
                    var random=new OriginalRandomState(attack,0);var roll=random.AdvanceAttack()&3;attack=random.Attack;
                    s.Shot=data.Patterns[(((s.Counter>>8)-1)*2&252)+roll];
                    if(s.Shot!=0){s.Age=0;s.ShotX=174;if(s.PlayerY>=s.EnemyY)s.Shot|=128;}
                }
                if((s.Counter&3)==0&&s.PlayerY!=s.EnemyY)s.EnemyY+=s.PlayerY<s.EnemyY?-1:1;
            }
        }
        if(s.Shot!=0)
        {
            s.Age++;
            if(s.Age<32)s.ShotY=unchecked((byte)(s.EnemyY-8));
            else
            {
                var kind=s.Shot&7;var slope=kind==1?0:kind==2?s.Age<40?3:s.Age<48?1:s.Age<52?0:s.Age<56?-1:-2:s.Age<52?0:s.Age<56?-1:-2;
                if((s.Shot&128)!=0)slope=-slope;s.ShotY=unchecked((byte)(s.ShotY+slope));
                s.ShotX=unchecked((byte)(s.ShotX-3));
                if(s.ShotX>=240)s.Shot=0;
                else
                {
                    static int Distance(int value){var n=unchecked((byte)value);return (n&128)!=0?unchecked((byte)-n):n;}
                    if(Distance(s.PlayerX-16-s.ShotX)<16&&Distance(s.PlayerY-s.ShotY)<10){s.Hits++;s.Shot=0;}
                }
            }
            if(s.ShotY>=240)s.Shot=0;
        }
        if(s.Counter>=64)
        {
            if(s.Counter<384){if(s.PlayerX!=64)s.PlayerX--;}
            else
            {
                if((held&0x100)!=0&&s.PlayerX<96)s.PlayerX++;
                if((held&0x200)!=0&&s.PlayerX>=32)s.PlayerX--;
                if((held&0x400)!=0&&s.PlayerY<152)s.PlayerY++;
                if((held&0x800)!=0&&s.PlayerY>=24)s.PlayerY--;
            }
        }
    }
    public static void Validate(PcNamekPursuitState s)
    {
        if(s.Frames is <0 or >3543||s.Counter!=(s.Frames<3528?s.Frames:8192+s.Frames-3528)||
            s.PlayerX is <31 or >288||s.EnemyX is <216 or >288||s.PlayerY is <23 or >152||s.EnemyY is <23 or >152)
            throw new InvalidDataException("Invalid pursuit state.");
        if(s.Frames<64&&(s.PlayerX!=288||s.PlayerY!=64)||s.Counter is >=64 and <384&&(s.PlayerX!=288-Math.Min(s.Counter-63,224)||s.PlayerY!=64)||
            s.Counter<256&&(s.EnemyX!=288||s.EnemyY!=64)||s.Counter is >=256 and <448&&(s.EnemyX!=288-Math.Min(s.Counter-255,72)||s.EnemyY!=64)||
            s.Counter is >=448 and <3400&&s.EnemyX!=216||s.Counter>=3400&&s.EnemyX!=Math.Min(216+s.Counter-3399,288)||s.Counter<448&&(s.Shot!=0||s.Hits!=0)||s.Hits>99||s.Shot!=0&&(s.Age is 0 or >89))
            throw new InvalidDataException("Pursuit approach/exit state disagrees with the source phase.");
    }
}
