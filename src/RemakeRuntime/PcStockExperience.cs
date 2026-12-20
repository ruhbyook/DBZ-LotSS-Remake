namespace DbzLotss.RemakeRuntime;

// Keep an older XP amount only after its result caption or item receipt has
// already captured it. Earned player XP and all HP/Ki remain untouched.
internal static class PcStockExperience
{
    private static readonly Dictionary<int,(int Edited,int Stock)> Changes = new()
    {
        [14] = (850, 750),
        [15] = (1300, 1200),
        [18] = (50, 40),
        [19] = (65, 60),
        [20] = (110, 80),
        [21] = (50, 45),
        [22] = (70, 67),
        [23] = (95, 90),
        [24] = (1600, 1500),
        [25] = (110, 100),
        [26] = (155, 150),
        [27] = (3100, 3000),
        [28] = (125, 120),
        [29] = (280, 275),
        [30] = (3600, 3500),
        [31] = (4100, 4000),
        [32] = (139, 135),
        [37] = (1100, 1000),
        [49] = (8000, 7000)
    };
    internal static int Sum(PcGameData data,PcSave state,PcBattleState battle,bool legacy=false)
        =>battle.Enemies.Where(e=>!e.Unavailable).Sum(e=>
        {
            var id=state.EnemyCardIdentities[e.FormationSlot];var xp=data.ZoneOpponent(e)?.Actor.Experience ?? data.Actor(id).Experience;
            return legacy&&Changes.TryGetValue(id,out var pair)&&xp==pair.Stock?pair.Edited:xp;
        });
    private static bool Shape(PcGameData data,PcSave s,PcBattleState b)=>s.EnemyCardIdentities is{Length:5}&&b.Enemies is{Count:>0}&&b.Enemies.All(e=>e is not null&&e.FormationSlot is>=0 and<5&&data.Actors.Any(a=>a.Id==s.EnemyCardIdentities[e.FormationSlot]));
    private static int? Captured(PcSave s,PcBattleState b)=>b.RewardReceipt?.Experience??
        (s.VictoryPresentation is{Training:null,GuardWave:null,Page:PcVictoryPage.Experience or PcVictoryPage.Item} p?p.Experience:null);
    internal static void RestorePending(PcGameData data,PcSave s)
    {
        if(!data.StockExperienceLegacyContentIdentities.Contains(s.Content)||s.Phase!=PcPhase.Victory||s.Battle is not{} b||b.LegacyRewardExperience is not null||!Shape(data,s,b))return;
        var previous=Sum(data,s,b,true);if(previous!=Sum(data,s,b)&&Captured(s,b)==previous)b.LegacyRewardExperience=previous;
    }
    internal static void ValidatePending(PcGameData data,PcSave s)
    {
        if(s.Battle is not{LegacyRewardExperience:{} xp} b)return;
        if(data.StockExperienceLegacyContentIdentities.Length==0||s.Phase!=PcPhase.Victory||b.RewardsGranted||!Shape(data,s,b)||xp!=Sum(data,s,b,true)||xp==Sum(data,s,b)||Captured(s,b)!=xp||s.VictoryPresentation is{} p&&p.Experience!=xp)
            throw new InvalidDataException("Invalid retained legacy EXP reward.");
    }
}
