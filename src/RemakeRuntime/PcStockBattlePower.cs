namespace DbzLotss.RemakeRuntime;

// Exact development-reference edits only. Never recalculate earned player BP
// or rewrite a borrowed/copied body or a resolved action's historical record.
internal static class PcStockBattlePower
{
    private static readonly Dictionary<int,(long Edited,long Stock)> Changes = new()
    {
        [17] = (270000L, 180000L), // older transformed Vegeta from the edited 27000 base
        [7] = (3302L, 2302L),
        [8] = (4903L, 4603L),
        [14] = (6000L, 4000L),
        [15] = (27000L, 18000L),
        [18] = (1902L, 1602L),
        [19] = (2992L, 2902L),
        [20] = (6104L, 5104L),
        [21] = (2103L, 1503L),
        [22] = (3503L, 3203L),
        [23] = (7905L, 7405L),
        [24] = (19000L, 18000L),
        [25] = (14005L, 11005L),
        [26] = (16005L, 15005L),
        [27] = (25000L, 22000L),
        [28] = (14005L, 13005L),
        [29] = (32005L, 20005L),
        [30] = (26000L, 23000L),
        [31] = (35000L, 30000L),
        [32] = (14906L, 14006L),
        [33] = (22005L, 21005L),
        [35] = (3900L, 3200L),
        [36] = (4300L, 3300L),
        [38] = (12505L, 11505L),
        [39] = (19506L, 17506L),
        [41] = (73005L, 53005L),
        [44] = (49506L, 39506L),
        [45] = (80005L, 50005L),
        [47] = (97507L, 47507L),
        [48] = (85006L, 55006L),
        [53] = (590000L, 530000L),
        [54] = (1100000L, 1000000L),
        [55] = (1650000L, 1550000L),
        [56] = (4000000L, 3000000L),
        [74] = (32000L, 24000L),
        [75] = (6500000L, 6000000L),
        [99] = (98300L, 58300L),
        [100] = (1950000L, 1550000L),
        [104] = (1999000L, 1700000L)
    };
    internal static bool Deferred(PcSave s)=>s.BattleRecovery is not null||s.Battle is{} b&&(b.Presentation is not null||b.EventCursor<b.Events.Count);
    internal static void Repair(PcFighter p,PcGameData data)
    {
        if(!Changes.TryGetValue(p.Id,out var change)||(p.Id==17?data.Actor(15).Bp*10:data.Actor(p.Id).Bp)!=change.Stock||
            p.CopyOrigin is not null||p.BodyChangeOrigin is{} origin&&origin!=p.Id)return;
        var companion=p.Id is 35 or 36&&p.Curve==(p.Id==35?9:10);
        if(p.Curve is not null&&!companion)return;
        if(p.PowerCard is not null&&!companion)return;
        long Map(long value)
        {
            if(companion)
            {
                var old=p.PowerCard switch{null=>change.Edited,5=>change.Edited*5/4,6=>change.Edited*3/2,_=>-1};
                var next=p.PowerCard switch{null=>change.Stock,5=>change.Stock*5/4,6=>change.Stock*3/2,_=>value};
                return value==old?next:value;
            }
            if(value==change.Edited)return change.Stock;
            foreach(var latch in new byte[]{0,1})
                if(value==DbzLotss.RemakeCore.Battle.Power.EnemyBattlePowerSetup.Adjust((int)change.Edited,latch,data.EnemyBpOffsets))
                    return DbzLotss.RemakeCore.Battle.Power.EnemyBattlePowerSetup.Adjust((int)change.Stock,latch,data.EnemyBpOffsets);
            return value;
        }
        p.Bp=Map(p.Bp);
        if(p.BattlePowerBackup is{} backup)
        {
            if(companion&&backup==change.Edited)p.BattlePowerBackup=change.Stock;
            else if(!companion)p.BattlePowerBackup=Map(backup);
        }
    }
 }

public sealed partial class PcSave
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool PendingStockPowerRepair {get;set;}
}
public sealed partial class PcSession
{
    private void RepairPendingStockPower()
    {
        if(State.PendingStockPowerRepair&&!PcStockBattlePower.Deferred(State))State=ReadSaveWithNailPower(Content,Save());
    }
}
