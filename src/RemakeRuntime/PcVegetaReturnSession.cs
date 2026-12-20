namespace DbzLotss.RemakeRuntime;

public static class PcVegetaApproach
{
    // 03:F2DD uses a word add24 and unsigned compare52, not a symmetric radius.
    public static bool Near(int x,int y,int actorX,int actorY)=>unchecked((ushort)(actorX-x+24))<52&&unchecked((ushort)(actorY-y+24))<52;
}
public sealed partial class PcSession
{
    private void ReturnToVegetaSurvivors()
    {
        var owner=State.Story!.Saiyan!;var v=owner.Vegeta!;
        if(v.RetainedBattle is null||State.Party.Count!=1||State.Party[0].Curve!=0)throw new InvalidOperationException("Missing retained solo duel.");
        // 03:E25C exchanges the solo bank and waiting survivors; field return
        // uses the original location, while the duel's location stays retained.
        v.WaitingGoku=CloneFighter(State.Party[0]);StoreActiveParty();State.Party=v.Survivors.Select(CloneFighter).ToList();
        ClearFieldBattleState();State.X=v.OriginX;State.Y=v.OriginY;State.WorldPlayerGroup=1;State.Flying=false;State.Facing=1;
        State.Region=0; State.FieldEncounterInitialized=false;State.EncounterDelay=59;owner.Phase=PcSaiyanPhase.VegetaReturnMessage;StartMessage(0xA2);
    }
    private void ReleaseVegetaSurvivorField()
    {
        var owner=State.Story!.Saiyan!;owner.Phase=PcSaiyanPhase.VegetaRejoinField;State.SaiyanField=owner;State.Story=null;
    }
    private bool TryRejoinVegeta()
    {
        if(State.SaiyanField is not{Phase:PcSaiyanPhase.VegetaRejoinField} owner||State.Phase!=PcPhase.Field||State.Map!=5||State.RoomDoor is not null||
            State.Flying||State.Dialogue is not null||State.PendingFieldScript is not null||State.Story is not null)return false;
        if(!VisibleNpcs.Take(2).Any(n=>PcVegetaApproach.Near(State.X,State.Y,n.X,n.Y)))return false;
        var v=owner.Vegeta!;var battle=v.RetainedBattle??throw new InvalidOperationException("Missing retained Vegeta.");
        // 03:F247 restores Goku first, then merges the current live field party.
        // Ordinary field healing/rewards/KO changes belong to that current party.
        ClearFieldBattleState();
        State.Party=State.Party.Prepend(CloneFighter(v.WaitingGoku!)).ToList();v.WaitingGoku=null;v.RetainedBattle=null;v.Rejoined=true;
        foreach(var p in State.Party)p.BattlePowerBackup??=p.Bp;
        State.X=v.OriginX+584;State.Y=v.OriginY+688;State.WorldPlayerGroup=0;State.Facing=1;
        State.EnemyCardIdentities=v.EnemyCards.ToArray();State.SaiyanField=null;owner.SourceStage=11;owner.Phase=PcSaiyanPhase.VegetaRejoinedBattle;
        State.Story=new(){Stage=PcStoryStage.SaiyanCampaign,Saiyan=owner};State.Battle=battle;State.Phase=PcPhase.Battle;
        QuestFlag(31,true);return true;
    }
    private static void ValidateRetainedVegeta(PcGameData data,PcVegetaState v)
    {
        var b=v.RetainedBattle;
        if(b is null||b.Encounter!=21||b.Round!=2||b.Enemies.Count!=1||b.Enemies[0].Id is not(15 or 17)||b.Enemies[0].Hp<=0||b.RewardsGranted||b.EventCursor!=b.Events.Count||
            b.RaditzStage!=PcRaditzStage.Free||b.Holder is not null||b.AcidTargets.Any(i=>i!=0)||
            v.EnemyCards.Length!=5||v.EnemyCards.Any(id=>!data.Actors.Any(a=>a.Id==id))||b.Enemies.Any(e=>e.FormationSlot is <0 or >4||PcGiantForms.NormalIdentity(v.EnemyCards[e.FormationSlot])!=PcGiantForms.NormalIdentity(e.Id)))
            throw new InvalidDataException("Invalid retained Vegeta encounter.");
    }
    private static void ValidateVegetaReturn(PcGameData data,PcSave state,PcSaiyanState owner,bool detached)
    {
        var v=owner.Vegeta!;var waiting=!v.Rejoined;
        if(v.RouteClock!=PcVegetaRoute.Frames.Count||v.OriginX<316||v.OriginY<0||v.OriginX+584>=data.Map(5).Width||v.OriginY+688>=data.Map(5).Height||
            v.Survivors.Count>8||v.Survivors.Any(p=>p.Curve is null or 0)||v.Survivors.Select(p=>p.Curve).Distinct().Count()!=v.Survivors.Count)
            throw new InvalidDataException("Invalid Vegeta returned party context.");
        if(waiting)
        {
            ValidateRetainedVegeta(data,v);
            if(owner.SourceStage!=10||v.WaitingGoku is not{Curve:0,Hp:>0}||state.Party.Any(p=>p.Curve is null or 0)||state.Party.Count>8||
                owner.Phase==PcSaiyanPhase.VegetaRejoinField!=detached||owner.Phase==PcSaiyanPhase.VegetaReturnMessage&&(state.Map!=5||state.RoomDoor is not null||state.X!=v.OriginX||state.Y!=v.OriginY||state.WorldPlayerGroup!=1||state.Dialogue?.Script!=162))
                throw new InvalidDataException("Invalid waiting Vegeta party.");
        }
        else if(detached||owner.SourceStage!=11||v.WaitingGoku is not null||v.RetainedBattle is not null||!VegetaAfterVictory(owner.Phase)&&(state.Party.Count==0||state.Party[0].Curve!=0)||state.WorldPlayerGroup!=0||
            state.X!=v.OriginX+584||state.Y!=v.OriginY+688||(VegetaAfterVictory(owner.Phase)?state.Battle is not null:state.Battle?.Encounter!=21))
            throw new InvalidDataException("Invalid rejoined Vegeta battle.");
    }
    private static void ValidateSaiyanField(PcGameData data,PcSave state)
    {
        if(state.SaiyanField is not {} owner)return;
        if(owner.Phase!=PcSaiyanPhase.VegetaRejoinField||owner.Vegeta is null||state.Story?.Saiyan is not null||owner.OriginalOrder.Length>9||owner.OriginalOrder.Distinct().Count()!=owner.OriginalOrder.Length||owner.OriginalOrder.Any(c=>!state.StoredParty.Any(p=>p.Curve==c)))
            throw new InvalidDataException("Invalid detached Saiyan field quest.");
        ValidateVegeta(data,state,owner);
    }
}
