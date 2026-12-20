using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Random;
namespace DbzLotss.RemakeRuntime;

public sealed record PcPreBattleDecision(ushort BeforeRandom,ushort AfterRandom,int PartyAverage,int EnemyAverage,int Threshold,int Roll,int Draws,bool Easy,bool Retreat);
public static class PcPreBattleRetreatRules
{
    // 03:804B/8084 sum active physical24-bit powers before01:C129 divides.
    // Enemy divisor is sourceEA0, not a compact count inferred after summing.
    public static (int Party,int Enemy) Averages(IReadOnlyList<BattleRecord> party,IReadOnlyList<BattleRecord> enemies,int enemyCount)
    {
        if(party.Count>9||enemies.Count>5||enemyCount is<0 or>5)throw new ArgumentException("Invalid physical encounter records.");
        var ready=party.Where(p=>(p.SlotFlags&0xC0)==0xC0).ToArray();
        static int Divide(IEnumerable<BattleRecord> rows,int count)=>count==0?0xFFFFFF:(int)((rows.Sum(p=>p.BaseBattlePower)&0xFFFFFF)/count);
        return(Divide(ready,ready.Length),Divide(enemies.Where(p=>(p.SlotFlags&64)!=0),enemyCount));
    }
    public static int Threshold(int party,int enemy)
    {
        if(party is<0 or>0xFFFFFF||enemy is<0 or>0xFFFFFF)throw new ArgumentOutOfRangeException(nameof(party));
        // F8A1/F911 subtract HIGH words first, then LOW with borrow. The
        // source LSR(high)/ROL(low) is also retained; it is not a BP ratio.
        static bool Carries(int value,int other)=>(value&65535)-(other&65535)-((value>>16)<(other>>16)?1:0)>=0;
        if(!Carries(party,enemy))return 10;
        var transformed=((party>>16)>>1)<<16|(((party&65535)<<1|(party>>16&1))&65535);
        if(Carries(transformed,enemy))return 20;
        return Carries(party/5,enemy)?30:40;
    }
    public static PcPreBattleDecision Select(IReadOnlyList<BattleRecord> party,IReadOnlyList<BattleRecord> enemies,int enemyCount,ushort before,bool scouterActive)
    {
        // 01:F871 returns before averages/roll for active01AE or rareEasy.
        var easy=!scouterActive&&(before&31)==31;
        if(scouterActive||easy)return new(before,before,0,0,0,-1,0,easy,false);
        var average=Averages(party,enemies,enemyCount);var threshold=Threshold(average.Party,average.Enemy);
        var random=new OriginalRandomState(before,0);
        for(var draws=1;draws<=128;draws++)
        {
            var roll=random.AdvanceAttack()&127;if(roll>=101)continue;
            return new(before,random.Attack,average.Party,average.Enemy,threshold,roll,draws,false,roll<threshold);
        }
        throw new InvalidDataException("Source retreat rejection sampling failed to terminate.");
    }
}
public sealed partial class PcSession
{
    private PcPreBattleDecision PreparePreBattleDecision(ushort before,bool scouter)
    {
        var party=State.Party.Select(p=>p.ToRecord(Data)).ToArray();
        // F692 sets40 for each generated physical lane before HP is read.
        // No enemy can have been knocked out before this entry decision.
        var enemies=State.Battle!.Enemies.Select(p=>{var r=p.ToRecord(Data);r.SlotFlags|=64;return r;}).ToArray();
        return PcPreBattleRetreatRules.Select(party,enemies,enemies.Length,before,scouter);
    }
    private void FinishPreBattleRetreat()
    {
        if(State.Battle?.Introduction is not{Decision.Retreat:true}||State.Story is not null)
            throw new InvalidOperationException("No ordinary pre-battle retreat is completing.");
        // Script0B event3 ->01:D4FF ->98BC, the same no-reward field return
        // as successful planning Run. Do not synthesize Victory or call RNG.
        FinishRun();
    }
}
