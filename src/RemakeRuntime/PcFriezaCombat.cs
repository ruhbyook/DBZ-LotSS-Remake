using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;

namespace DbzLotss.RemakeRuntime;

public enum PcFriezaCombatPhase { FirstBattle,TransformDialogue,TransformAnnouncement,SecondBattle,AfterBattle,BeforePartyDialogue,PartyDialogue,SceneRequest,DropReceipt,SecondIntroduction,CallPiccolo,ArrivalDialogue,TransformPlayback,ReinforcementPlayback,ReinforcementReturn }
public sealed class PcFriezaCombatState
{
    public PcFriezaCombatPhase Phase { get; set; }
    public int Timer { get; set; }
    public int OriginX { get; set; }
    public int OriginY { get; set; }
    public int Victories { get; set; }
    public PcFighter? Opponent { get; set; }
    public bool InterventionComplete { get; set; }
    public int[] ReinforcementOrder { get; set; }=[];
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcBattleState? SuspendedBattle { get; set; }
    public int RewardForm { get; set; }
    public int? PendingDrop { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? RewardExperience { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int DrawingClockOffset { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? ReinforcementFrame { get; set; }
}
public static class PcFriezaThreshold
{
    // 05:A4F8..A52C: Zarbon and the first three Frieza forms share this
    // identity-based rule. Only a surviving opponent damage result runs it.
    public static bool Apply(BattleRecord target,BattleResultState result)
    {
        if(result.HitCount==0||result.Rank<2||result.Damage24==0||target.CurrentHp==0)return false;
        var threshold=target.CardId switch{30=>30,53=>300,54=>20,55=>50,_=>-1};
        if(target.CurrentHp>threshold||threshold<0)return false;
        target.CurrentHp=threshold;target.SlotFlags=0;return true;
    }
}
public sealed partial class PcSession
{
    private bool InFriezaCombat=>State.Story?.Frieza?.Combat is not null;
    private bool FriezaCombatNeedsTicks=>State.Story?.Frieza?.Combat is{Phase:PcFriezaCombatPhase.BeforePartyDialogue or PcFriezaCombatPhase.SceneRequest or PcFriezaCombatPhase.TransformPlayback or PcFriezaCombatPhase.ReinforcementPlayback or PcFriezaCombatPhase.ReinforcementReturn};
    private void BeginFriezaCombat()
    {
        var n=State.Story!.Frieza!;if(n.Phase!=PcFirstFriezaPhase.NextBattleRequest)throw new InvalidOperationException("No post-Piccolo Frieza request.");
        if(State.Party.Any(p=>p.ToRecord(Data).SlotFlags>=128&&(p.RosterIdentity??p.Curve)==2))QuestFlag(1,true);
        State.X=576;State.Y=648;State.Facing=1;
        n.Phase=PcFirstFriezaPhase.PostFusionBattle;n.Combat=new(){OriginX=State.X,OriginY=State.Y};State.Story.Scene=null;
        BeginBattleCore(83);
    }
    private void CompleteFriezaCombatVictory()
    {
        var battle=State.Battle!;var n=State.Story!.Frieza!.Combat!;
        if(n.Phase is not(PcFriezaCombatPhase.FirstBattle or PcFriezaCombatPhase.SecondBattle))throw new InvalidOperationException("No Frieza victory reward.");
        if(battle.Encounter==83)State.Story!.Frieza!.Transformation=PrepareTransformation(battle,53);
        RestoreBattlePower();RemoveVegetaSupport(battle);foreach(var p in State.Party)p.BattleDefense=null;
        n.Opponent=CloneFighter(battle.Enemies.Single());n.RewardForm=battle.Encounter;
        // 17C1 retains identity53 after the form2 load. EA3 changes to84
        // for its Shenron drop, while the result still awards8000XP.
        n.RewardExperience=OrdinaryReward(Data,State,battle);
        var drop=Data.BattleDropChoices[battle.Encounter][State.AttackRandom&15].FirstOrDefault(-1);
        State.Battle=null;State.Phase=PcPhase.Field;State.EncounterDelay=59;
        if(drop>=0&&State.Inventory.Count<24)
        {
            n.PendingDrop=drop;n.Phase=PcFriezaCombatPhase.DropReceipt;State.Inventory.Add(new(drop,0));
            StartMessage(65536+100);State.Dialogue!.SourceValue=drop;State.Dialogue.SourceKind="item";State.Dialogue.Money=n.RewardExperience.Value;
        }
        else FinishFriezaReward();
    }
    private void FinishFriezaReward()
    {
        var n=State.Story!.Frieza!.Combat!;var encounter=n.RewardForm;
        if(encounter is not(83 or 84))throw new InvalidOperationException("No pending Frieza XP.");
        if(n.RewardExperience is not null)State.FieldClockOffset=n.DrawingClockOffset==0?null:n.DrawingClockOffset;
        AwardExperience(n.RewardExperience??Data.Actor(encounter==83?53:54).Experience);n.Victories++;n.PendingDrop=null;n.RewardForm=0;n.RewardExperience=null;
        n.Phase=encounter==83?PcFriezaCombatPhase.FirstBattle:PcFriezaCombatPhase.SecondBattle;ReturnFromFriezaCombatVictory();
    }
    private void ReturnFromFriezaCombatVictory()
    {
        var n=State.Story!.Frieza!.Combat!;
        if(n.Phase==PcFriezaCombatPhase.FirstBattle){n.Phase=PcFriezaCombatPhase.TransformDialogue;StartFriezaBattleText(248);}
        else if(n.Phase==PcFriezaCombatPhase.SecondBattle){n.Phase=PcFriezaCombatPhase.AfterBattle;StartMessage(259);}
        else throw new InvalidOperationException("No original Frieza victory continuation.");
    }
    private void StartFriezaBattleText(int text)
    {
        StartMessage(65536+text);State.Dialogue!.SourceValue=53;State.Dialogue.SourceKind="actor";
    }
    private void ContinueFriezaCombatDialogue()
    {
        var n=State.Story!.Frieza!.Combat!;
        switch(n.Phase)
        {
            case PcFriezaCombatPhase.DropReceipt:FinishFriezaReward();break;
            case PcFriezaCombatPhase.TransformDialogue:
                if(State.Story!.Frieza!.Transformation?.FullFrame is not null){BeginTransformation(53);n.Phase=PcFriezaCombatPhase.TransformPlayback;State.Ticks++;}
                else{n.Phase=PcFriezaCombatPhase.TransformAnnouncement;StartFriezaBattleText(61);}
                break;
            case PcFriezaCombatPhase.TransformAnnouncement:
                if(BeginTransformation(53))n.Phase=PcFriezaCombatPhase.TransformPlayback;else FinishFriezaTransformation();break;
            case PcFriezaCombatPhase.SecondIntroduction:ResumeFriezaBattle();break;
            case PcFriezaCombatPhase.CallPiccolo:JoinFriezaReinforcements();break;
            case PcFriezaCombatPhase.ArrivalDialogue:n.InterventionComplete=true;ResumeFriezaBattle();break;
            case PcFriezaCombatPhase.AfterBattle:n.Phase=PcFriezaCombatPhase.BeforePartyDialogue;n.Timer=0;break;
            case PcFriezaCombatPhase.PartyDialogue:n.Phase=PcFriezaCombatPhase.SceneRequest;break;
            default:throw new InvalidOperationException("No Frieza dialogue continuation.");
        }
    }
    private void FinishFriezaTransformation()
    {
        var complete=State.Story!.Frieza!.Transformation?.FullFrame is not null;
        State.Story.Frieza.Transformation=null;var n=State.Story.Frieza.Combat!;
        n.Phase=PcFriezaCombatPhase.SecondBattle;n.Opponent=null;BeginBattleCore(84);State.EnemyCardIdentities[0]=53;SuspendFriezaBattle(PcFriezaCombatPhase.SecondIntroduction,271);
        if(complete&&State.Dialogue?.Reveal is{} reveal){reveal.Cursor=CurrentDialoguePage!.Text.Length;reveal.Pace=0;reveal.TailTicks=0;}
    }
    private void TickFriezaCombat()
    {
        var n=State.Story!.Frieza!.Combat!;
        if(FriezaReinforcementActive){TickFriezaReinforcementCinematic();return;}
        if(n.Phase==PcFriezaCombatPhase.TransformPlayback){if(TickTransformation())FinishFriezaTransformation();return;}
        if(n.Phase==PcFriezaCombatPhase.SceneRequest){BeginMap24();return;}
        if(n.Phase!=PcFriezaCombatPhase.BeforePartyDialogue)throw new InvalidOperationException("No timed Frieza phase.");
        State.Ticks++;if(++n.Timer==32){n.Timer=0;n.Phase=PcFriezaCombatPhase.PartyDialogue;StartMessage(QuestFlag(1)?314:260);}
    }
    private static void ValidateFriezaCombat(PcSave s)
    {
        var n=s.Story!.Frieza!;var c=n.Combat!;
        if(c.DrawingClockOffset is < -131072 or >0)throw new InvalidDataException("Invalid Frieza drawing clock.");
        if(n.Frame!=(s.FirstFriezaField!.Fused?165:0)||n.Phase!=PcFirstFriezaPhase.PostFusionBattle||!Enum.IsDefined(c.Phase)||c.Phase is not(PcFriezaCombatPhase.ReinforcementPlayback or PcFriezaCombatPhase.ReinforcementReturn)&&s.Story.Scene is not null||s.PendingFieldScript is not null||s.Flying||n.BlinkHidden||n.Timer!=0||!s.FirstFriezaField!.Arrived||s.X!=c.OriginX||s.Y!=c.OriginY)throw new InvalidDataException("Invalid Frieza combat owner.");
        var suspended=c.Phase is PcFriezaCombatPhase.SecondIntroduction or PcFriezaCombatPhase.CallPiccolo or PcFriezaCombatPhase.ArrivalDialogue or PcFriezaCombatPhase.ReinforcementPlayback or PcFriezaCombatPhase.ReinforcementReturn;
        if(suspended?(c.SuspendedBattle is not{Encounter:84} retained||retained.Enemies.Count!=1||!EnemyHasIdentity(retained.Enemies[0],54)||retained.Enemies[0].Hp<=0||!retained.Enemies[0].BattlePresent||retained.EventCursor!=retained.Events.Count||(c.Phase==PcFriezaCombatPhase.SecondIntroduction?retained.Round!=1:retained.Round<2)):c.SuspendedBattle is not null)throw new InvalidDataException("Invalid suspended Frieza fight.");
        if(c.ReinforcementOrder is null||!c.ReinforcementOrder.SequenceEqual(c.ReinforcementOrder.Distinct())||c.ReinforcementOrder.Any(id=>!s.Party.Any(p=>(p.RosterIdentity??p.Curve)==id))||c.ReinforcementOrder.Length>0&&c.ReinforcementOrder[0]!=2)throw new InvalidDataException("Invalid Frieza reinforcement order.");
        if(c.ReinforcementOrder.Length>0&&!c.ReinforcementOrder.SequenceEqual(new[]{2}.Concat(s.FirstFriezaField!.ReviveOrder))||c.Phase is PcFriezaCombatPhase.ArrivalDialogue or PcFriezaCombatPhase.ReinforcementPlayback or PcFriezaCombatPhase.ReinforcementReturn&&c.ReinforcementOrder.Length==0||c.Phase is PcFriezaCombatPhase.CallPiccolo or PcFriezaCombatPhase.ArrivalDialogue or PcFriezaCombatPhase.ReinforcementPlayback or PcFriezaCombatPhase.ReinforcementReturn&&c.InterventionComplete)throw new InvalidDataException("Invalid Piccolo intervention continuation.");
        var battle=c.Phase is PcFriezaCombatPhase.FirstBattle or PcFriezaCombatPhase.SecondBattle;
        var wins=c.Phase==PcFriezaCombatPhase.DropReceipt?c.RewardForm-83:c.Phase==PcFriezaCombatPhase.FirstBattle?0:c.Phase<=PcFriezaCombatPhase.SecondBattle||c.Phase==PcFriezaCombatPhase.TransformPlayback||suspended?1:2;
        if(c.Victories!=wins||c.Timer<0||c.Timer>=(c.Phase==PcFriezaCombatPhase.BeforePartyDialogue?32:c.Phase==PcFriezaCombatPhase.ReinforcementPlayback?97:c.Phase==PcFriezaCombatPhase.ReinforcementReturn?33:1))throw new InvalidDataException("Invalid Frieza reward/timer state.");
        if(battle?(s.Phase is not(PcPhase.Battle or PcPhase.Victory or PcPhase.Defeat)||s.Battle is not{} b||b.Encounter!=(c.Phase==PcFriezaCombatPhase.FirstBattle?83:84)||b.Enemies.Count!=1||!EnemyHasIdentity(b.Enemies[0],c.Phase==PcFriezaCombatPhase.FirstBattle?53:54)||c.Opponent is not null):s.Phase!=PcPhase.Field||s.Battle is not null||(suspended?c.Opponent is not null:c.Opponent is null))throw new InvalidDataException("Invalid Frieza battle/result.");
        if(c.RewardExperience is{} xp&&(c.Phase!=PcFriezaCombatPhase.DropReceipt||xp!=8000&&!(xp==10000&&c.RewardForm==84&&s.EnemyCardIdentities[0]==54)))throw new InvalidDataException("Invalid retained Frieza reward amount.");
        var resultForm=c.Phase==PcFriezaCombatPhase.DropReceipt?c.RewardForm: wins==1?83:84;
        if(c.Phase==PcFriezaCombatPhase.DropReceipt?(c.RewardForm is not(83 or 84)||c.PendingDrop!=(c.RewardForm==83?0:14)||s.Inventory.Count==0||s.Inventory[^1].Id!=c.PendingDrop):c.RewardForm!=0||c.PendingDrop is not null)throw new InvalidDataException("Invalid Frieza pending drop/XP.");
        if(!battle&&!suspended&&(!EnemyHasIdentity(c.Opponent,resultForm==83?53:54)||c.Opponent!.BodyChangeOrigin is null&&c.Opponent.Hp>(resultForm==83?300:20)||c.Opponent.BodyFlags!=0))throw new InvalidDataException("Invalid retained Frieza form.");
        var message=c.Phase switch{PcFriezaCombatPhase.SecondIntroduction=>271,PcFriezaCombatPhase.CallPiccolo=>273,PcFriezaCombatPhase.ArrivalDialogue=>272,PcFriezaCombatPhase.DropReceipt=>65536+100,PcFriezaCombatPhase.TransformDialogue=>65536+248,PcFriezaCombatPhase.TransformAnnouncement=>65536+61,PcFriezaCombatPhase.AfterBattle=>259,PcFriezaCombatPhase.PartyDialogue=>s.StoryFlags.Contains("quest:1")?314:260,_=>0};
        if(message==0?s.Dialogue is not null:s.Dialogue is not{} d||d.Script!=message||d.UnportedEvent is not null||d.Choice is not null||d.PendingGift is not null||d.WaitTicks!=0||d.Npc is not null||d.TargetValue is not null||d.StopBeforeOperation is not null||d.Money!=(c.Phase==PcFriezaCombatPhase.DropReceipt?(c.RewardExperience??(c.RewardForm==83?8000:10000)):0)||d.SourceValue!=(c.Phase==PcFriezaCombatPhase.DropReceipt?c.PendingDrop:message>65536?53:null)||d.SourceKind!=(c.Phase==PcFriezaCombatPhase.DropReceipt?"item":message>65536?"actor":null))throw new InvalidDataException("Invalid Frieza narration.");
    }
}
