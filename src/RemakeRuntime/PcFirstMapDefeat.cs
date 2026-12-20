using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Power;

namespace DbzLotss.RemakeRuntime;

public static class PcFirstMapDefeatRules
{
    // 05:A15F[0,2] -> A1C7. Only encounter05 with its first physical
    // enemy no longer ready skips Goku's check, allowing the held sacrifice.
    public static bool Defeated(IReadOnlyList<BattleRecord> players,IReadOnlyList<BattleRecord> enemies,int encounter)
    {
        if(encounter!=5||enemies.Count==0||(enemies[0].SlotFlags&64)!=0)
            return PcOptionalTrainingRules.Defeated(0,players);
        var piccolo=players.FirstOrDefault(p=>p.SlotFlags>=128&&(CardBattlePower.GetOriginalCardAttribute(p.CardId)&127)==1);
        return piccolo is not null?(piccolo.SlotFlags&64)==0||piccolo.CurrentHp==0:
            players.All(p=>(p.SlotFlags&0xC0)!=0xC0||p.CurrentHp==0);
    }
}

public sealed partial class PcSession
{
    private bool FirstMapDefeated(BattleRecord[] players,BattleRecord[]? enemies)
    {
        // 06:F98D[0..8] aliases the first map's ordinary interiors to00.
        var firstMap=State.RoomDoor is{} door?door is >=0 and <=8:State.Map is 0 or 2;
        if(!firstMap||State.Battle is not{} battle)return false;
        return PcFirstMapDefeatRules.Defeated(players,enemies??battle.Enemies.Select(p=>p.ToRecord(Data)).ToArray(),battle.Encounter);
    }
}
