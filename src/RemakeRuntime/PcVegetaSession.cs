namespace DbzLotss.RemakeRuntime;

public sealed class PcVegetaState
{
    public List<PcFighter> Survivors { get; set; }=[];
    public bool Rejoined { get; set; }
    public PcFighter? WaitingGoku { get; set; }
    public int[] EnemyCards { get; set; }=[];
    public int OriginX { get; set; }
    public int OriginY { get; set; }
    public int RouteClock { get; set; }
    public PcBattleState? RetainedBattle { get; set; }
}
public sealed record PcRouteFrame(int X,int Y,int Facing);
public static class PcVegetaRoute
{
    public static IReadOnlyList<PcRouteFrame> Frames { get; }=Build();
    private static PcRouteFrame[] Build()
    {
        // Field command27, route2 at06:DFDC. Each decrement-to-zero tick
        // changes stage without moving; setup/load/terminator ticks also remain.
        (int Direction,int Speed,int Duration)[] route=[(2,4,80),(0,4,112),(3,4,64),(0,4,62),(3,4,163)];
        var x=0;var y=0;var facing=-1;var frames=new List<PcRouteFrame>{new(x,y,facing)};
        foreach(var row in route)
        {
            frames.Add(new(x,y,facing));
            for(var remaining=row.Duration-1;remaining>=0;remaining--)
            {
                if(remaining>0){facing=row.Direction;x+=row.Direction==3?row.Speed:row.Direction==2?-row.Speed:0;y+=row.Direction==0?row.Speed:row.Direction==1?-row.Speed:0;}
                frames.Add(new(x,y,facing));
            }
        }
        frames.Add(new(x,y,facing));return frames.ToArray();
    }
}
public sealed partial class PcSession
{
    private void BeginVegetaRelocation()
    {
        var owner=State.Story!.Saiyan!;
        if(owner.Vegeta is not null||State.Party.Any(p=>p.Curve is null)||State.Party.Count(p=>p.Curve==0)>1||
            !State.Party.Any(p=>p.Curve==0)&&!State.StoredParty.Any(p=>p.Curve==0))
            throw new InvalidOperationException("Vegeta relocation requires the earned Goku party.");
        // Native0C normalizes giant identities, stores the current roster,
        // then keeps active non-Goku survivors separately from the solo record.
        foreach(var p in State.Party)p.Id=p.Id switch{16=>9,17=>15,77=>66,_=>p.Id};
        StoreActiveParty();owner.OriginalOrder=State.Party.Select(p=>p.Curve!.Value).ToArray();
        // Native0C reloads identity0 from storage even when the stage8 fight
        // was won before its timed arrival. Do not invent a second arrival.
        if(!State.Party.Any(p=>p.Curve==0)){RestoreEarnedGoku();State.StoryFlags.Add("goku:earth-arrival");}
        owner.Vegeta=new(){OriginX=State.X,OriginY=State.Y,Survivors=State.Party.Where(p=>p.Curve!=0&&p.Hp>0&&!p.Unavailable).Select(CloneFighter).ToList()};
        State.Party=[CloneFighter(State.Party.Single(p=>p.Curve==0))];State.WorldPlayerGroup=0;State.Flying=true;
        owner.Phase=PcSaiyanPhase.VegetaRelocation;State.Story.Scene=new(){Kind=PcEarlySceneKind.VegetaRelocation};
    }
    private void TickVegetaRelocation()
    {
        var owner=State.Story!.Saiyan!;var v=owner.Vegeta!;var scene=State.Story.Scene!;scene.Frames++;
        if(scene.Step==0)
        {
            var frame=PcVegetaRoute.Frames[v.RouteClock++];State.X=v.OriginX+frame.X;State.Y=v.OriginY+frame.Y;
            if(frame.Facing>=0)State.Facing=frame.Facing;State.LastMovedTick=State.Ticks;
            if(v.RouteClock==PcVegetaRoute.Frames.Count)
            {State.Flying=false;QuestFlag(8,true);QuestFlag(9,false);QuestFlag(10,false);State.Facing=1;scene.Step=1;scene.Timer=0;}
        }
        else if(++scene.Timer==24)
        {
            if(scene.Step==1){scene.Actors=[new(19,State.X,State.Y-40,0)];scene.Step=2;scene.Timer=0;}
            else{owner.Phase=PcSaiyanPhase.VegetaChallenge;StartMessage(0xA1);scene.Timer=0;}
        }
    }
    private void BeginVegetaSoloBattle()
    {
        var owner=State.Story!.Saiyan!;owner.SourceStage=10;owner.Phase=PcSaiyanPhase.VegetaSoloBattle;State.Story.Scene=null;BeginBattleCore(21);
    }
    private void TryFinishVegetaSoloRound()
    {
        if(State.Phase!=PcPhase.Battle||State.Story?.Saiyan?.Phase!=PcSaiyanPhase.VegetaSoloBattle||State.Battle is not {} b||b.Round!=2||b.EventCursor!=b.Events.Count)return;
        // Stage10's03:E093 requests field return after the first retained round.
        State.Story.Saiyan.Vegeta!.EnemyCards=State.EnemyCardIdentities.ToArray();State.Story.Saiyan.Vegeta.RetainedBattle=b;State.Battle=null;State.Phase=PcPhase.Field;State.Story.Saiyan.Phase=PcSaiyanPhase.VegetaSoloReturnBoundary;
    }
    private static void ValidateVegeta(PcGameData data,PcSave state,PcSaiyanState? fieldOwner=null)
    {
        var owner=fieldOwner??state.Story!.Saiyan!;var v=owner.Vegeta;
        var needed=owner.Phase is PcSaiyanPhase.VegetaRelocation or PcSaiyanPhase.VegetaChallenge or PcSaiyanPhase.VegetaSoloBattle or PcSaiyanPhase.VegetaSoloReturnBoundary or PcSaiyanPhase.VegetaVictoryBoundary or PcSaiyanPhase.VegetaReturnMessage or PcSaiyanPhase.VegetaRejoinField or PcSaiyanPhase.VegetaRejoinedBattle or PcSaiyanPhase.VegetaDeparture or PcSaiyanPhase.VegetaDepartureCaption or PcSaiyanPhase.NamekDepartureBoundary;
        if(needed!=(v is not null))throw new InvalidDataException("Orphaned Vegeta party split.");
        if(v is null)return;
        if(v.Rejoined||owner.Phase is PcSaiyanPhase.VegetaReturnMessage or PcSaiyanPhase.VegetaRejoinField or PcSaiyanPhase.VegetaRejoinedBattle)
        {ValidateVegetaReturn(data,state,owner,fieldOwner is not null);return;}
        if(v.Survivors.Count>8||v.Survivors.Any(p=>p.Curve is null or 0||p.Hp<=0||p.Unavailable)||v.Survivors.Select(p=>p.Curve).Distinct().Count()!=v.Survivors.Count||
            state.Party.Count!=1||state.Party[0].Curve!=0||state.WorldPlayerGroup!=0||v.RouteClock<0||v.RouteClock>PcVegetaRoute.Frames.Count||v.OriginX<316||v.OriginY<0||
            v.OriginX+584>=data.Map(5).Width||v.OriginY+688>=data.Map(5).Height)
            throw new InvalidDataException("Invalid Vegeta survivor split.");
        var step=v.RouteClock==0?new PcRouteFrame(0,0,-1):PcVegetaRoute.Frames[v.RouteClock-1];
        if(state.X!=v.OriginX+step.X||state.Y!=v.OriginY+step.Y)throw new InvalidDataException("Invalid retained Vegeta route position.");
        if(owner.Phase is PcSaiyanPhase.VegetaRelocation or PcSaiyanPhase.VegetaChallenge)
        {
            var scene=state.Story?.Scene??throw new InvalidDataException("Missing Vegeta relocation scene.");
            var expectedFrames=scene.Step==0?v.RouteClock:scene.Step==1?PcVegetaRoute.Frames.Count+scene.Timer:PcVegetaRoute.Frames.Count+(owner.Phase==PcSaiyanPhase.VegetaChallenge?48:24+scene.Timer);
            if(scene.Kind!=PcEarlySceneKind.VegetaRelocation||scene.Frames!=expectedFrames||scene.Step is <0 or >2||scene.Timer is <0 or >=24||scene.Frames<0||
                scene.Step==0&&(v.RouteClock>=PcVegetaRoute.Frames.Count||scene.Frames!=v.RouteClock||!state.Flying||scene.Timer!=0)||
                scene.Step>0&&(v.RouteClock!=PcVegetaRoute.Frames.Count||state.Flying)||
                scene.Step<2&&scene.Actors.Count!=0||scene.Step==2&&(scene.Actors.Count!=1||scene.Actors[0]!=new PcStoryActor(19,state.X,state.Y-40,0))||
                owner.Phase==PcSaiyanPhase.VegetaChallenge&&(scene.Step!=2||state.Dialogue?.Script!=161)||
                owner.Phase==PcSaiyanPhase.VegetaRelocation&&state.Dialogue is not null)
                throw new InvalidDataException("Invalid Vegeta relocation scene.");
        }
        else if(v.RouteClock!=PcVegetaRoute.Frames.Count||state.Flying)throw new InvalidDataException("Incomplete Vegeta flight.");
        var retained=v.RetainedBattle;
        if((owner.Phase==PcSaiyanPhase.VegetaSoloReturnBoundary)!=(retained is not null))throw new InvalidDataException("Orphaned Vegeta battle return.");
        if(retained is not null)ValidateRetainedVegeta(data,v);
        if(retained is not null&&(retained.Encounter!=21||retained.Enemies.Count!=1||retained.Enemies[0].Id is not(15 or 17)||retained.Enemies[0].Hp<=0||retained.Round!=2||retained.RewardsGranted||retained.EventCursor!=retained.Events.Count))
            throw new InvalidDataException("Invalid retained Vegeta duel.");
    }
}
