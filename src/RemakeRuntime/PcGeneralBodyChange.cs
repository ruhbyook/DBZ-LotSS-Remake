using System.Text.Json.Serialization;

namespace DbzLotss.RemakeRuntime;

public sealed partial class PcBattleState
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public PcPartyBodyState? BodyChange {get;set;}
}

public sealed partial class PcSession
{
    private PcPartyBodyState? PartyBodyOwner=>InGinyuParty?State.Story!.GinyuParty!.Body:State.Battle?.BodyChange;
    private bool UsesPartyBodyAi(int id)=>InGinyuParty||InGinyuSolo&&id==74||State.Battle?.BodyChange is not null&&PcGinyuPartyAi.Supports(id);

    // The original15F1/15F2/15F4 state belongs to a battle, not to chapter50.
    // New optional metadata leaves old saves byte-canonical until this path is used.
    private void EnsureGeneralBodyChange()
    {
        if(State.Battle is not{} b||InGinyuCombat||b.BodyChange is null&&
            !State.Party.Any(p=>p.Id==49)&&!b.Enemies.Any(e=>e.Id is 49 or 98))return;
        b.BodyChange??=new();
        foreach(var p in State.Party.Concat(b.Enemies))
        {
            var record=p.ToRecord(Data);p.BodyChangeOrigin??=p.Curve is null&&p.FormationSlot>=0?State.EnemyCardIdentities[p.FormationSlot]:p.Id;
            p.BodyFlags=record.SlotFlags;p.BattleRage=record.PriorityValue;p.BattleFavorite=record.FavoriteCardStyle;
        }
    }

    // Command47 clears shared C36/C37/1EE after the body prefix moves.
    // Other fighters retain their current BP; their next action has no upkeep.
    private void ClearBodyChangeCharges()
    {
        State.Battle!.SpiritBomb=null;
        foreach(var fighter in State.Party)fighter.Kaioken=null;
    }

    // Physical opponent identity can change while its encounter/reward identity
    // remains in the original card table. Story callbacks must not undo the swap.
    private static bool EnemyHasIdentity(PcFighter? enemy,int identity)=>enemy is not null&&
        (enemy.Id==identity||enemy.BodyChangeOrigin==identity);
    private static bool EnemyDefeated(PcFighter? enemy)=>enemy is not null&&(enemy.Hp==0||!enemy.BattlePresent);

    private static void ValidateGeneralBodyChange(PcSave state,PcGameData data,PcBattleState battle)
    {
        var body=battle.BodyChange;
        if(body is null)
        {
            if(battle.Enemies.Any(e=>e.BodyChangeOrigin is not null))throw new InvalidDataException("Missing battle Body Change owner.");
            return;
        }
        if(state.Story?.GinyuParty is not null||state.Story?.GinyuSolo is not null||body.State is not(0 or 2 or 128)||
            body.Player < -1||body.Player>=state.Party.Count||body.Enemy < -1||body.Enemy>=battle.Enemies.Count||
            body.State!=0&&(body.Player<0||body.Enemy<0)||body.SavedEnemyFavorite>7||
            body.State==2&&!data.Actors.Any(a=>a.Id==body.SavedEnemyId)||(body.AdaptiveFlags&15)!=0||
            body.RemovedEnemies is null||body.RemovedEnemies.Any(i=>(uint)i>=battle.Enemies.Count||battle.Enemies[i].BodyFlags!=0))
            throw new InvalidDataException("Invalid general physical Body Change pair.");
        foreach(var enemy in battle.Enemies)
            if(enemy.BodyChangeOrigin is{} origin&&(enemy.FormationSlot is <0 or >4||
                state.EnemyCardIdentities[enemy.FormationSlot]!=origin||enemy.Curve is not null||
                enemy.BodyFlags is null||enemy.BattleRage is null||enemy.BattleFavorite is null))
                throw new InvalidDataException("Invalid Body Change enemy origin.");
    }
}
