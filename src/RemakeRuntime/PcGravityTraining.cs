namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    public bool InGravityTraining=>State.Story?.Gravity?.Phase==PcGravityPhase.Training;
    private bool GravityNeedsTicks=>State.Story?.Gravity?.Phase is PcGravityPhase.Entry or PcGravityPhase.Return or PcGravityPhase.PiccoloMapRequest or PcGravityPhase.NamekReturnRequest;
    public bool CanCompleteGravityAttempt=>InGravityTraining&&State.Phase is PcPhase.Victory or PcPhase.Defeat&&State.Battle!.EventCursor==State.Battle.Events.Count;
    private void TickGravity()
    {
        if(State.Story!.Gravity!.Phase==PcGravityPhase.NamekReturnRequest){BeginTrainingReturn();return;}
        if(State.Story!.Gravity!.Phase==PcGravityPhase.PiccoloMapRequest){BeginNamekPiccolo();TickNamekPiccolo();return;}
        var n=State.Story.Gravity;State.Ticks++;n.Timer++;
        if(n.Phase==PcGravityPhase.Entry)
        {
            if(n.Timer==66){n.Phase=PcGravityPhase.Training;n.Timer=0;BeginBattleCore(GravityEncounter);}return;
        }
        var limit=n.Won?QuestFlag(1)?10:5:256;
        if(n.Timer==39&&n.Won)
        {
            var day=(n.StartDay+1)&255;
            for(var bit=0;bit<8;bit++)QuestFlag(128+bit,(day&(1<<bit))!=0);
            var wins=State.GokuShipField!.GravityWins;wins[n.Setting]=unchecked((byte)(wins[n.Setting]+1));
            if(day>=limit)QuestFlag(0,true);
        }
        var handoff=n.Won&&((n.StartDay+1)&255)>=limit;
        if(n.Timer<(handoff?50:44))return;
        State.X=128;State.Y=142;State.Facing=1;State.LastMovedTick=-1;State.EncounterDelay=59;StoreActiveParty();
        if(handoff){n.Phase=QuestFlag(1)?PcGravityPhase.NamekReturnRequest:PcGravityPhase.PiccoloMapRequest;n.Timer=0;}
        else State.Story=null;
    }
    public void ChooseGravityCommand(int command)
    {
        var n=State.Story?.Gravity;
        if(!InGravityTraining||State.Phase!=PcPhase.Battle||State.Battle!.EventCursor!=State.Battle.Events.Count||n!.Menu!=PcKingKaiMenu.Commands||command is <0 or >2)
            throw new InvalidOperationException("Choose a current gravity-training command.");
        if(State.Battle.UsedCards.Count==5)RefillKingKaiCards();
        n.Menu=command switch{0=>PcKingKaiMenu.Cards,1=>PcKingKaiMenu.StopConfirmation,_=>PcKingKaiMenu.GeneralMenu};
    }
    public void BackFromGravityMenu()
    {
        if(!InGravityTraining||State.Phase!=PcPhase.Battle||State.Battle!.EventCursor!=State.Battle.Events.Count||State.Story!.Gravity!.Menu==PcKingKaiMenu.Commands)
            throw new InvalidOperationException("No gravity panel is open.");
        State.Story.Gravity.Menu=PcKingKaiMenu.Commands;
    }
    public void ConfirmGravityStop(bool stop)
    {
        if(!InGravityTraining||State.Phase!=PcPhase.Battle||State.Battle!.EventCursor!=State.Battle.Events.Count||State.Story!.Gravity!.Menu!=PcKingKaiMenu.StopConfirmation)
            throw new InvalidOperationException("No gravity stop confirmation.");
        if(!stop){State.Story.Gravity.Menu=PcKingKaiMenu.Commands;return;}
        ReturnFromGravity(false);
    }
    public void CommitGravityCard(int card)
    {
        if(!InGravityTraining||State.Story!.Gravity!.Menu!=PcKingKaiMenu.Cards)throw new InvalidOperationException("Choose Jump first.");
        CommitRound([new(0,card,0,0)]);State.Story.Gravity.Menu=PcKingKaiMenu.Commands;
    }
    public void CompleteGravityAttempt()
    {
        if(!CanCompleteGravityAttempt)throw new InvalidOperationException("No completed gravity result.");
        var won=State.Phase==PcPhase.Victory;var p=State.Party.Single();
        RestoreBattlePower();
        if(won){p.Experience=Data.GravityRewardExperience[p.Level];AwardExperience(0);}
        else p.Hp=6;
        ReturnFromGravity(won);
    }
    private void ReturnFromGravity(bool won)
    {
        RestoreBattlePower();RefillKingKaiCards();var p=State.Party.Single();p.Status=0;p.ActionCursor=0;p.BattleDefense=null;
        State.Battle=null;State.Phase=PcPhase.Field;var n=State.Story!.Gravity!;n.Phase=PcGravityPhase.Return;n.Timer=0;n.Won=won;n.Menu=PcKingKaiMenu.Commands;
    }
}
