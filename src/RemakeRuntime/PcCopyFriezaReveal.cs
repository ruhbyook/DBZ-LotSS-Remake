namespace DbzLotss.RemakeRuntime;

public static class PcCopyFriezaArtIds
{
    public static string Field(string stage,int frame,int pose)=>$"story/namek/copy-frieza/field/{stage}/{frame}/{pose}";
    public static string Battle(string stage,int frame)=>$"story/namek/copy-frieza/battle/{stage}/{frame}";
    public const string Ball="story/namek/copy-frieza/ball";
    public static string Puff(int pose)=>$"story/namek/copy-frieza/puff/{pose}";
    public static IEnumerable<string> All=>new[]{"frieza-out","puff-in","puff-out"}.SelectMany(s=>Enumerable.Range(0,15).SelectMany(f=>Enumerable.Range(0,2).Select(p=>Field(s,f,p)))).Append(Ball).Concat(Enumerable.Range(0,2).Select(Puff)).Concat(new[]{"frieza-out","imite-in"}.SelectMany(s=>Enumerable.Range(0,15).Select(f=>Battle(s,f))));
}
public sealed partial class PcSession
{
    private bool CopyFriezaNeedsTicks=>State.Story?.CopyFrieza is{Phase:>=PcCopyFriezaPhase.RevealRequest} n&&n.Phase is not(PcCopyFriezaPhase.Dialogue or PcCopyFriezaPhase.Receipt);
    public bool CopyFriezaBattleReveal=>State.Story?.CopyFrieza is{} n&&(n.Phase is PcCopyFriezaPhase.TimedFriezaOut or PcCopyFriezaPhase.TimedWait or PcCopyFriezaPhase.ImiteIn or PcCopyFriezaPhase.ImiteHold||n.Phase==PcCopyFriezaPhase.RevealRequest&&QuestFlag(25));
    private void TickCopyFriezaReveal()
    {
        var n=State.Story!.CopyFrieza!;State.Ticks++;
        void Go(PcCopyFriezaPhase phase){n.Phase=phase;n.Timer=0;}
        bool Wait(int ticks)=>++n.Timer>=ticks;
        switch(n.Phase)
        {
            case PcCopyFriezaPhase.RevealRequest:if(n.RevealCadence==2)CleanupNamekFieldRecords();Go(QuestFlag(25)?PcCopyFriezaPhase.TimedFriezaOut:PcCopyFriezaPhase.FastWait);break;
            case PcCopyFriezaPhase.FastWait:
                if(Wait(CopyFriezaTimerLimit(n)))Go(PcCopyFriezaPhase.FriezaOut);
                if(n.RevealCadence==2&&n.Timer>=33)n.ExitCaption=null;break;
            case PcCopyFriezaPhase.FriezaOut:if(Wait(CopyFriezaTimerLimit(n)))Go(PcCopyFriezaPhase.AfterFrieza);break;
            case PcCopyFriezaPhase.AfterFrieza:if(Wait(CopyFriezaTimerLimit(n)))Go(PcCopyFriezaPhase.PuffIn);break;
            case PcCopyFriezaPhase.PuffIn:if(Wait(CopyFriezaTimerLimit(n)))Go(PcCopyFriezaPhase.PuffHold);break;
            case PcCopyFriezaPhase.PuffHold:if(Wait(CopyFriezaTimerLimit(n)))Go(PcCopyFriezaPhase.PuffOut);break;
            case PcCopyFriezaPhase.PuffOut:
                if(Wait(CopyFriezaTimerLimit(n)))
                {
                    // 06:DA02 jumps directly to DA17. Only the timed branch
                    // reloads the cave and executes native2C's upward flight.
                    if(n.RevealCadence==2)Go(PcCopyFriezaPhase.AfterRise);else Reload();
                }break;
            case PcCopyFriezaPhase.TimedFriezaOut:if(Wait(CopyFriezaTimerLimit(n)))Go(PcCopyFriezaPhase.TimedWait);break;
            case PcCopyFriezaPhase.TimedWait:if(Wait(CopyFriezaTimerLimit(n)))Go(PcCopyFriezaPhase.ImiteIn);break;
            case PcCopyFriezaPhase.ImiteIn:if(Wait(CopyFriezaTimerLimit(n)))Go(PcCopyFriezaPhase.ImiteHold);break;
            case PcCopyFriezaPhase.ImiteHold:if(Wait(CopyFriezaTimerLimit(n)))Reload();break;
            case PcCopyFriezaPhase.Reload:if(Wait(CopyFriezaTimerLimit(n)))Go(PcCopyFriezaPhase.BeforeRise);break;
            case PcCopyFriezaPhase.BeforeRise:if(Wait(CopyFriezaTimerLimit(n)))Go(PcCopyFriezaPhase.Rise);break;
            case PcCopyFriezaPhase.Rise:
                n.Timer++;if(n.Timer is >=2 and <=97)n.RisePixels+=6;
                if(n.Timer==99)Go(PcCopyFriezaPhase.AfterRise);break;
            case PcCopyFriezaPhase.AfterRise:
                if(Wait(CopyFriezaTimerLimit(n)))
                {
                    QuestFlag(26,true);QuestFlag(10,true);
                    n.KrillinPresent=State.Party.Any(p=>p.Curve==3&&p.ToRecord(Data).SlotFlags>=0xC0);QuestFlag(24,n.KrillinPresent);
                    Go(PcCopyFriezaPhase.Dialogue);StartMessage(n.KrillinPresent?310:241);
                }break;
            case PcCopyFriezaPhase.Cleanup:State.Story=null;State.EncounterDelay=59;break;
            default:throw new InvalidOperationException("No timed copy-Frieza reveal phase.");
        }
        void Reload(){CleanupNamekFieldRecords();State.LastMovedTick=-1;Go(PcCopyFriezaPhase.Reload);}
    }
    internal byte CopyFriezaReloadBrightness(PcCopyFriezaState n)
        =>n.RevealCadence==1?(n.Timer<148?(byte)0:Data.TrainingJourney.FieldEntryBrightness[n.Timer-148])
            :Data.TrainingJourney.FieldEntryBrightness[n.Timer];
    internal int? CopyFriezaReturnFrame=>State.Story?.CopyFrieza is{RevealCadence:2} n
        ?n.Phase==PcCopyFriezaPhase.RevealRequest?0:n.Phase==PcCopyFriezaPhase.FastWait?n.Timer+1:null:null;
    internal long CopyFriezaFieldClock(PcCopyFriezaState n)=>n.RevealCadence==2?n.Phase switch
    {
        PcCopyFriezaPhase.RevealRequest=>0,
        PcCopyFriezaPhase.FastWait=>Math.Max(0,n.Timer+1-183),
        PcCopyFriezaPhase.FriezaOut=>n.Timer==0?70:71+(n.Timer-1)/3,
        PcCopyFriezaPhase.AfterFrieza=>86+n.Timer,
        PcCopyFriezaPhase.PuffIn=>n.Timer==0?122:123+(n.Timer-1)/2,
        PcCopyFriezaPhase.PuffHold=>137+n.Timer,
        PcCopyFriezaPhase.PuffOut=>204+n.Timer/2,
        PcCopyFriezaPhase.AfterRise=>219+n.Timer,
        _=>State.Ticks
    }:n.RevealCadence==1?n.Phase switch
    {
        PcCopyFriezaPhase.Reload=>512+Math.Max(0,n.Timer-149),
        PcCopyFriezaPhase.BeforeRise=>544+n.Timer,
        PcCopyFriezaPhase.Rise=>581+n.Timer,
        PcCopyFriezaPhase.AfterRise=>680+n.Timer,
        _=>State.Ticks
    }:State.Ticks;
    private void ContinueCopyFriezaDialogue()
    {
        var n=State.Story!.CopyFrieza!;
        if(n.Phase==PcCopyFriezaPhase.Dialogue)n.Phase=PcCopyFriezaPhase.Receipt;
        else if(n.Phase==PcCopyFriezaPhase.Receipt)n.NextBall++;
        else throw new InvalidOperationException("Unexpected cave dialogue continuation.");
        if(n.NextBall==40){n.Phase=PcCopyFriezaPhase.Cleanup;return;}
        State.Dialogue=new(){Script=242,SourceValue=n.NextBall,SourceKind="item",GiftAttributes=0x25,Money=n.NextBall-32};PumpDialogue();
    }
    private static int CopyFriezaTimerLimit(PcCopyFriezaState n)
        =>n.RevealCadence==2?n.Phase switch
        {
            PcCopyFriezaPhase.FastWait=>252,PcCopyFriezaPhase.FriezaOut=>46,
            PcCopyFriezaPhase.AfterFrieza=>36,PcCopyFriezaPhase.PuffIn or PcCopyFriezaPhase.PuffOut=>30,
            PcCopyFriezaPhase.PuffHold=>67,PcCopyFriezaPhase.AfterRise=>48,_=>1
        }:n.RevealCadence==1&&n.Phase switch
        {PcCopyFriezaPhase.TimedFriezaOut or PcCopyFriezaPhase.ImiteIn=>true,
         PcCopyFriezaPhase.TimedWait or PcCopyFriezaPhase.ImiteHold or PcCopyFriezaPhase.Reload or PcCopyFriezaPhase.BeforeRise=>true,_=>false}
        ?n.Phase switch
        {PcCopyFriezaPhase.TimedFriezaOut or PcCopyFriezaPhase.ImiteIn=>30,PcCopyFriezaPhase.TimedWait=>27,
         PcCopyFriezaPhase.ImiteHold=>66,PcCopyFriezaPhase.Reload=>181,_=>37}
        :n.Phase switch
    {
        PcCopyFriezaPhase.FastWait or PcCopyFriezaPhase.AfterFrieza or PcCopyFriezaPhase.Reload or PcCopyFriezaPhase.BeforeRise or PcCopyFriezaPhase.AfterRise=>33,
        PcCopyFriezaPhase.FriezaOut or PcCopyFriezaPhase.PuffIn or PcCopyFriezaPhase.PuffOut or PcCopyFriezaPhase.TimedFriezaOut or PcCopyFriezaPhase.ImiteIn=>15,
        PcCopyFriezaPhase.PuffHold or PcCopyFriezaPhase.ImiteHold=>65,PcCopyFriezaPhase.TimedWait=>17,PcCopyFriezaPhase.Rise=>99,_=>1
    };
    private static void ValidateCopyFriezaReveal(PcSave s,PcGameData data,PcCopyFriezaState n)
    {
        if(n.Timer<0||n.Timer>=CopyFriezaTimerLimit(n)||n.NextBall<(n.Phase==PcCopyFriezaPhase.Cleanup?40:34)||n.NextBall>(n.Phase==PcCopyFriezaPhase.Cleanup?40:n.Phase==PcCopyFriezaPhase.Receipt?39:34))throw new InvalidDataException("Invalid cave reveal clock or receipt cursor.");
        var rise=n.RevealCadence==2?0:n.Phase==PcCopyFriezaPhase.Rise?Math.Clamp(n.Timer-1,0,96)*6:n.Phase>PcCopyFriezaPhase.Rise?576:0;
        if(n.RisePixels!=rise||n.Phase<PcCopyFriezaPhase.Dialogue&&n.KrillinPresent||n.Phase>=PcCopyFriezaPhase.Dialogue&&(s.StoryFlags.Contains("quest:24")!=n.KrillinPresent||!s.StoryFlags.Contains("quest:26")))throw new InvalidDataException("Invalid cave rise/dialogue flags.");
        if(n.Phase is >=PcCopyFriezaPhase.FastWait and <=PcCopyFriezaPhase.PuffOut&&s.StoryFlags.Contains("quest:25")||n.Phase is >=PcCopyFriezaPhase.TimedFriezaOut and <=PcCopyFriezaPhase.ImiteHold&&!s.StoryFlags.Contains("quest:25"))throw new InvalidDataException("Invalid cave visual outcome branch.");
        var script=n.Phase==PcCopyFriezaPhase.Dialogue?n.KrillinPresent?310:241:n.Phase==PcCopyFriezaPhase.Receipt?242:0;
        if(script==0?s.Dialogue is not null:s.Dialogue is not{} d||d.Script!=script||d.Npc is not null||d.TargetValue is not null||d.Choice is not null||d.WaitTicks!=0||d.UnportedEvent is not null||d.StopBeforeOperation is not null)throw new InvalidDataException("Invalid cave message owner.");
        if(s.Dialogue is{} message)
        {
            if(n.Phase==PcCopyFriezaPhase.Receipt?(message.SourceValue!=n.NextBall||message.SourceKind!="item"||message.GiftAttributes!=0x25||message.Money!=n.NextBall-32||message.PendingGift is{} gift&&gift!=n.NextBall):(message.SourceValue is not null||message.SourceKind is not null||message.GiftAttributes is not null||message.PendingGift is not null||message.Money!=0))throw new InvalidDataException("Invalid cave Dragon Ball receipt.");
        }
        _=data.Messages.Single(m=>m.Id==242);
    }
}
