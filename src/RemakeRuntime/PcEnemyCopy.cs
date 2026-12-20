using System.Text.Json.Serialization;
using DbzLotss.RemakeCore.Battle;
namespace DbzLotss.RemakeRuntime;

public static class PcEnemyCopy
{
    // Effect5F/A5C8 drains the caster's Ki;command3D/85:D330 then
    // copies the eligible physical row with highest CURRENT HP,later on ties.
    public static int Apply(BattleRecord actor,IReadOnlyList<BattleRecord> players)
    {
        var source=BattleRecordFlags.SelectStrongestCopySource(players)
            ??throw new InvalidOperationException("Copy needs an eligible physical player record.");
        var index=Enumerable.Range(0,players.Count).Single(i=>ReferenceEquals(players[i],source));
        actor.CurrentKi=0;actor.PreviousCardId=actor.CardId;actor.CardId=actor.QueuedCardId=source.CardId;
        actor.CurrentHp=source.CurrentHp;actor.MaxHp=source.MaxHp;
        var power=source.BaseBattlePower&0xFFFFFF;
        actor.BaseBattlePower=actor.EffectiveBattlePower=power-(power>>2);
        actor.ActorPoseState|=128;return index;
    }
}
public sealed partial class PcSession
{
    private static void ValidateEnemyCopies(PcSave state,PcBattleState? battle)
    {
        // Copy belongs to Imite5. A player retains its physical roster slot
        // and explicit body flags across field/save returns; no new origin IDs.
        if(state.Party.Concat(state.StoredParty).Any(p=>p.CopyOrigin is not null&&
            (p.CopyOrigin!=5||p.Curve is null||p.BodyFlags is null)))
            throw new InvalidDataException("Invalid copied player origin.");
        if(battle?.Enemies.Any(e=>e.CopyOrigin is not null&&(e.CopyOrigin!=5||e.FormationSlot is <0 or >4||
                state.EnemyCardIdentities[e.FormationSlot]!=5||e.Curve is not null||e.BodyFlags is null||e.BattleRage is null||e.BattleFavorite is null))==true)
            throw new InvalidDataException("Invalid copied enemy origin.");
    }
}
