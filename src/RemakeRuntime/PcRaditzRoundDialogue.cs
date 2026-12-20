using System.Text.Json;
using System.Text.Json.Serialization;
namespace DbzLotss.RemakeRuntime;

public sealed record PcRaditzPendingRound(int Round,bool Automatic,PcOrder[] Orders,PcRaditzSpReservation[] Reservations);
public sealed partial class PcBattleState
{
    // Only new contacts own this history. Existing active saves never replay it.
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]public bool RaditzStoryDialogue {get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]public PcRaditzPendingRound? RaditzPendingRound {get;set;}
}
public sealed partial class PcSession
{
    // 03:DD0F selects61/62 for C40=0/1, before event15 admits scene84.
    // These are conversations before a real round, not invented empty turns.
    private bool TryBeginRaditzRoundDialogue(IReadOnlyList<PcOrder> orders,bool automatic,IReadOnlyList<PcRaditzSpReservation> reservations)
    {
        var b=State.Battle!;
        if(!b.RaditzStoryDialogue||b.Round is <1 or >2||b.RaditzStage!=PcRaditzStage.Free)return false;
        if(b.RaditzPendingRound is not null)throw new InvalidOperationException("A Raditz round is already waiting.");
        b.RaditzPendingRound=new(b.Round,automatic,orders.ToArray(),reservations.ToArray());
        if(!BeginRaditzDialogue(b.Round==1?0x61:0x62))throw new InvalidDataException("Missing Raditz round dialogue.");
        return true;
    }
    partial void OnRaditzDialogueCompleted(int script)
    {
        if(script is not(0x61 or 0x62))return;
        var pending=State.Battle!.RaditzPendingRound??throw new InvalidDataException("Missing waiting Raditz round.");
        var copy=new PcSession(Content,JsonSerializer.Deserialize<PcSave>(Save())!);
        copy.State.Battle!.RaditzPendingRound=null;
        copy.ResolveRound(pending.Orders,pending.Automatic,pending.Reservations,skipRaditzDialogue:true);
        State=copy.State;
    }
    private static void ValidateRaditzPendingRound(PcSession game)
    {
        if(game.State.Battle is not{} b)return;
        var n=b.RaditzDialogue;var pending=b.RaditzPendingRound;
        if(b.RaditzStoryDialogue&&(b.Encounter!=5||game.State.Story?.Stage!=PcStoryStage.RaditzBattle||game.Data.BattleUi?.RaditzDialogue is null)||
            n is not null&&!b.RaditzStoryDialogue||pending is null&&n?.Script is 0x61 or 0x62||
            pending is not null&&(!b.RaditzStoryDialogue||n is null||n.Script!=(b.Round==1?0x61:0x62)||b.Round is <1 or >2||pending.Round!=b.Round||b.RaditzStage!=PcRaditzStage.Free))
            throw new InvalidDataException("Invalid Raditz conversation/round continuation.");
        if(pending is null)return;
        if(pending.Orders is null||pending.Orders.Length>game.State.Party.Count||pending.Orders.Any(o=>o is null)||
            pending.Reservations is null||pending.Reservations.Any(o=>o is null))throw new InvalidDataException("Invalid waiting Raditz orders.");
        // Validate exactly the admitted selection without resolving damage,
        // spending stock/cards, advancing random state or materializing actors.
        var copy=new PcSession(game.Content,JsonSerializer.Deserialize<PcSave>(game.Save())!);
        copy.State.Battle!.RaditzDialogue=null;copy.State.Battle.RaditzPendingRound=null;
        copy.ValidateRaditzSpReservations(pending.Reservations);
        var orders=pending.Orders;var living=copy.PlanningPlayers;
        if(orders.Select(o=>o.Player).Distinct().Count()!=orders.Length||orders.Where(UsesBattleCard).Select(o=>o.Card).Distinct().Count()!=orders.Count(UsesBattleCard)||
            orders.Any(o=>!living.Contains(o.Player)||!copy.AvailableSkills(o.Player,o.Card).Contains(o.Skill)||IsSpiritContinuation(o.Skill)&&o.Card!=-1||
                !copy.BattleOrderTargets(o.Player,o.Card,o.Skill).Contains(o.Target)||UsesBattleCard(o)&&pending.Reservations.Any(row=>row.Card==o.Card)))
            throw new InvalidDataException("Ineligible waiting Raditz selection.");
        if(!pending.Automatic&&(orders.Length==0&&living.Count!=0||orders.Count(UsesBattleCard)+pending.Reservations.Length>copy.State.Hand.Count))
            throw new InvalidDataException("Invalid waiting Raditz hand.");
    }
}
