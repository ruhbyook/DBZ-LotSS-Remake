using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeRuntime;

// Optional source artwork keeps older qualified content playable through its
// existing bound-card Grab API until the SP resources have been converted.
public sealed record PcRaditzSpArtwork(Dictionary<int,PcBattleUiWindow> Windows, EffectGraphicsResource[] Resources);
public sealed record PcRaditzSpReservation(int Round,int Player,int Card,PcCard Value,int Target=0);
public sealed record PcRaditzSpInput(int Step, byte Confirm, byte Cancel);
public sealed record PcRaditzSpCaption(int Steps, byte Speed, PcRaditzSpInput[] Inputs)
{
    public static EffectVmMemory Start(IEffectGraphicsData data, byte speed)
    {
        if(speed>4)throw new InvalidDataException("Invalid SP text speed.");
        var m=new EffectVmMemory(new byte[0x20000]);
        m.WriteByte(0x61,1);m.WriteByte(0x25,2);m.WriteByte(0x27,2);
        m.WriteByte(0xD66,0x39);m.WriteByte(0x1D0,speed);
        new EffectMessageWindows(data,m).Redraw();
        new EffectBattleVisualScript(data,m).InitializeFieldTable();
        new EffectBattleVisualScript(data,m).Start(15);
        return m;
    }
    private EffectVmMemory Replay(PcRaditzSpArtwork art)
    {
        if(Steps is <0 or >512 || Speed>4 || Inputs is null || Inputs.Length>Steps ||
            Inputs.Any(input=>input is null||input.Step<0||input.Step>=Steps||
                input.Confirm is not (0 or 128)||input.Cancel is not (0 or 128)||
                (input.Confirm|input.Cancel)==0) ||
            !Inputs.Select(input=>input.Step).SequenceEqual(Inputs.Select(input=>input.Step).Distinct().Order()))
            throw new InvalidDataException("Invalid saved SP caption clock/input.");
        var data=new EffectGraphicsData(art.Resources);var memory=Start(data,Speed);
        var messages=new EffectBattleMessages(data,memory,sound:_=>{});
        for(var tick=0;tick<Steps;tick++)
        {
            if(!messages.Active)throw new InvalidDataException("SP caption passed its source completion.");
            var input=Inputs.FirstOrDefault(input=>input.Step==tick);
            if(messages.PendingGate is not null&&input is null)
                throw new InvalidDataException("Saved SP caption advanced an unconfirmed source gate.");
            memory.WriteWord(0x4F,tick);memory.WriteWord(0x51,tick);
            messages.SetInput(input?.Confirm??0,input?.Cancel??0);messages.ExecuteTick();
        }
        return memory;
    }
    public void Validate(PcRaditzSpArtwork art)=>_=Replay(art);
    public bool Complete(PcRaditzSpArtwork art)=>Replay(art).ReadByte(0x71B)<128;
    public PcRaditzSpCaption Advance(PcRaditzSpArtwork art,byte confirm=0,byte cancel=0)
    {
        var memory=Replay(art);var messages=new EffectBattleMessages(new EffectGraphicsData(art.Resources),memory,sound:_=>{});
        if(!messages.Active||messages.PendingGate is not null&&(confirm|cancel)==0)return this;
        if(Steps==512)throw new InvalidDataException("SP caption did not finish in its bounded source lifecycle.");
        return this with{Steps=Steps+1,Inputs=(confirm|cancel)==0?Inputs:[..Inputs,new(Steps,confirm,cancel)]};
    }
    public ushort[] Tiles(PcRaditzSpArtwork art,ushort elapsedClock)
    {
        var memory=Replay(art);var messages=new EffectBattleMessages(new EffectGraphicsData(art.Resources),memory,sound:_=>{});
        if(messages.PendingGate is not null)
        {memory.WriteWord(0x4F,elapsedClock);messages.SetInput(0,0);messages.ExecuteTick();}
        return Enumerable.Range(0,1024).Select(i=>(ushort)memory.ReadWord(0x3000+i*2)).ToArray();
    }
}

public sealed partial class PcSession
{
    public void ValidateRaditzSpReservations(IReadOnlyList<PcRaditzSpReservation> reservations)
    {
        if(reservations is null||reservations.Count>5||reservations.Any(row=>row is null)||
            reservations.Select(row=>row.Card).Distinct().Count()!=reservations.Count)
            throw new InvalidDataException("Invalid SP reserved-card owner.");
        foreach(var row in reservations)
            if(State.Phase!=PcPhase.Battle||State.Battle is not{} battle||row.Round!=battle.Round||
                battle.EventCursor!=battle.Events.Count||!LegacyRaditzSpPlayers.Contains(row.Player)||
                (uint)row.Card>=State.Hand.Count||row.Value is null||row.Value!=State.Hand[row.Card]||
                row.Target is <AllBattleTargets or >0)
                throw new InvalidDataException("Stale or ineligible SP reserved card.");
    }
    public void CommitRoundWithSpReservations(IReadOnlyList<PcOrder> orders,IReadOnlyList<PcRaditzSpReservation> reservations)
    {
        ValidateRaditzSpReservations(reservations);
        var candidate=new PcSession(Content,System.Text.Json.JsonSerializer.Deserialize<PcSave>(Save())!);
        candidate.ResolveRound(orders,reservedSpCards:reservations);State=candidate.State;
    }
    public void CommitAutomaticRoundWithSpReservations(IReadOnlyList<PcOrder> orders,IReadOnlyList<PcRaditzSpReservation> reservations)
    {
        ValidateRaditzSpReservations(reservations);
        var candidate=new PcSession(Content,System.Text.Json.JsonSerializer.Deserialize<PcSave>(Save())!);
        candidate.ResolveRound(orders,automatic:true,reservedSpCards:reservations);State=candidate.State;
    }
    public static bool IsCardlessGrab(PcOrder order)=>order.Skill==GrabSkill&&order.Card==-1;
    public static bool UsesBattleCard(PcOrder order)=>!IsSpiritContinuation(order.Skill)&&!IsCardlessGrab(order);
    public bool RaditzSupportArtworkAvailable=>Data.BattleUi?.RaditzSupport is not null;
    // Keep old admitted command/save validation separate from the player menu.
    // Requested sequence: the intervention must finish before SP is offered.
    internal IReadOnlyList<int> LegacyRaditzSpPlayers=>PlanningPlayers.Where(CanGrab).ToArray();
    public bool RaditzInterventionPending=>State.Battle is{Encounter:5,GohanSupportFlags:32};
    public IReadOnlyList<int> RaditzSpPlayers=>!ItemActivationActive&&State.Phase==PcPhase.Battle&&
        State.Battle is{GohanSupportFlags:48,Presentation:null} b&&b.EventCursor==b.Events.Count
        ?LegacyRaditzSpPlayers:[];
    public IReadOnlyList<int> OrdinaryCardSkills(int player,int card)=>ManualSkills(player,card).Where(skill=>skill!=GrabSkill).ToArray();
}
