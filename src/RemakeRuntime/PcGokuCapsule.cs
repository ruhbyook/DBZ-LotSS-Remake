namespace DbzLotss.RemakeRuntime;

public sealed class PcGokuCapsuleData
{
    public string[] Frames { get; set; }=[];
    public PcNamekReturnPause[] Pauses { get; set; }=[];
}
public enum PcGokuCapsulePhase { Landing, PrepareFadeOut, PrepareFadeIn, MovieFadeOut, Playback, ReturnFadeIn, ArrivalDialogue, ChallengeDialogue, GinyuBattleRequest }
public sealed class PcGokuCapsuleState
{
    public PcGokuCapsulePhase Phase { get; set; }
    public int Script { get; set; }
    public int OriginX { get; set; }
    public int OriginY { get; set; }
    public int Timer { get; set; }
    public int Frame { get; set; }
    public int Survivor { get; set; }
    public bool ActorsRelocated { get; set; }
    public int[] RelocatedNpcIds { get; set; }=[];
    public PcFlightTransition? Landing { get; set; }
    public PcGinyuFieldState? FieldParent { get; set; }
    public PcGinyuDuoState? DuoParent { get; set; }
    public int[] WaitingOrder { get; set; }=[];
}
public sealed partial class PcSession
{
    private bool GokuCapsuleConfirmation=>State.Story?.GokuCapsule is{Phase:PcGokuCapsulePhase.Playback} n&&Data.GokuCapsule.Pauses.Any(p=>p.Frame==n.Frame);
    private bool GokuCapsuleNeedsTicks=>State.Story?.GokuCapsule is{} n&&n.Phase is not(PcGokuCapsulePhase.ArrivalDialogue or PcGokuCapsulePhase.ChallengeDialogue)&&!GokuCapsuleConfirmation;
    private void BeginGokuCapsule(int script)
    {
        if(script is not(47 or 48 or 50)||State.Map!=16||State.RoomDoor is not null||State.Phase!=PcPhase.Field||State.Battle is not null||State.Dialogue is not null||!State.StoredParty.Any(p=>p.Curve==0))throw new InvalidOperationException("No trained Goku arrival is ready.");
        var n=new PcGokuCapsuleState{Script=script,OriginX=State.X,OriginY=State.Y,Survivor=QuestFlag(28)?46:43,FieldParent=State.Story?.GinyuField,DuoParent=State.Story?.GinyuDuo};
        if(script==50)
        {
            if(State.PendingFieldScript!=50||!QuestFlag(31)||QuestFlag(34))throw new InvalidOperationException("No northern Ginyu arrival request.");
            State.PendingFieldScript=null;QuestFlag(34,true);
            n.Phase=QuestFlag(8)?PcGokuCapsulePhase.Landing:PcGokuCapsulePhase.PrepareFadeOut;
            if(n.Phase==PcGokuCapsulePhase.Landing)n.Landing=new(){Landing=true,Pose=Data.StandingPoses[State.Facing]};
        }
        else
        {
            if(script==47?n.FieldParent?.Phase!=PcGinyuFieldPhase.EarlyGokuRequest:n.DuoParent?.Phase!=PcGinyuDuoPhase.EarlyGokuRequest)throw new InvalidOperationException("No earlier Goku arrival request.");
            n.Phase=PcGokuCapsulePhase.MovieFadeOut;
        }
        State.LastMovedTick=-1;State.Story=new(){Stage=PcStoryStage.NamekGokuCapsule,GokuCapsule=n};
    }
    private void TickGokuCapsule()
    {
        var n=State.Story!.GokuCapsule!;if(n.Phase==PcGokuCapsulePhase.GinyuBattleRequest){BeginGinyuSolo();return;}State.Ticks++;
        void Next(PcGokuCapsulePhase phase){n.Phase=phase;n.Timer=0;}
        switch(n.Phase)
        {
            case PcGokuCapsulePhase.Landing:
                if(n.Landing!.Advance(Data,State.Facing,(int)(State.Ticks-1))){State.Flying=false;n.Landing=null;Next(PcGokuCapsulePhase.PrepareFadeOut);}break;
            case PcGokuCapsulePhase.PrepareFadeOut:
                if(++n.Timer==33){n.RelocatedNpcIds=VisibleNpcs.Take(2).Select(p=>p.Id).ToArray();n.ActorsRelocated=true;State.Facing=1;Next(PcGokuCapsulePhase.PrepareFadeIn);}break;
            case PcGokuCapsulePhase.PrepareFadeIn:
                if(++n.Timer==33)
                {
                    if(QuestFlag(18)){State.WorldPlayerGroup=0;QuestFlag(33,true);Next(PcGokuCapsulePhase.MovieFadeOut);}
                    else BeginGinyuChallenge(n);
                }break;
            case PcGokuCapsulePhase.MovieFadeOut:
                if(++n.Timer==33){Next(PcGokuCapsulePhase.Playback);State.Story.Scene=new(){Kind=PcEarlySceneKind.NamekGokuCapsule};}break;
            case PcGokuCapsulePhase.Playback:AdvanceGokuCapsuleFrame(false);break;
            case PcGokuCapsulePhase.ReturnFadeIn:
                if(++n.Timer==33){Next(PcGokuCapsulePhase.ArrivalDialogue);StartMessage(365);}break;
            default:throw new InvalidOperationException("No timed Goku capsule phase.");
        }
    }
    private void AdvanceGokuCapsuleFrame(bool confirmation)
    {
        var n=State.Story!.GokuCapsule!;
        if(confirmation)State.Ticks++;
        n.Frame++;State.Story.Scene!.Frames++;
        if(n.Frame==Data.GokuCapsule.Frames.Length)
        {State.Story.Scene=null;n.Phase=PcGokuCapsulePhase.ReturnFadeIn;n.Timer=0;State.Facing=1;State.Flying=false;}
    }
    private void BeginGinyuChallenge(PcGokuCapsuleState n)
    {
        State.Facing=1;QuestFlag(30,true);n.Timer=0;n.Phase=PcGokuCapsulePhase.ChallengeDialogue;
        StartMessage(240);State.Dialogue!.SourceValue=n.Survivor;State.Dialogue.SourceKind="actor";
    }
    private void ContinueGokuCapsuleDialogue()
    {
        var n=State.Story!.GokuCapsule!;
        if(n.Phase==PcGokuCapsulePhase.ArrivalDialogue)
        {
            // Source2B/00 copies the actual stored record into the first free
            // party slot. Setting its ready flags does not heal or retrain him.
            var skipped=State.Party.All(p=>p.Curve!=0)&&!RestoreStoredStoryFighter(State.StoredParty.Single(p=>p.Curve==0));
            if(n.Script==47)
            {
                var parent=n.FieldParent!;parent.GokuRestoreSkipped=skipped;parent.Phase=PcGinyuFieldPhase.Battle;State.Story=new(){Stage=PcStoryStage.NamekGinyuField,GinyuField=parent};
                State.Facing=1;QuestFlag(31,false);QuestFlag(27,false);foreach(var f in new[]{20,21,22,23})QuestFlag(f,true);BeginBattleCore(77);
            }
            else if(n.Script==48)
            {
                var parent=n.DuoParent!;parent.GokuRestoreSkipped=skipped;parent.Phase=PcGinyuDuoPhase.Battle;State.Story=new(){Stage=PcStoryStage.NamekGinyuDuo,GinyuDuo=parent};State.Facing=1;QuestFlag(31,true);QuestFlag(27,true);BeginBattleCore(78);
            }
            else BeginGinyuChallenge(n);
        }
        else if(n.Phase==PcGokuCapsulePhase.ChallengeDialogue)
        {
            // Native29 stores the current order/records and separates Goku.
            // The next encounter needs its body-change owner,not generic AI.
            n.WaitingOrder=State.Party.Where(p=>!p.Unavailable&&p.Hp>0&&p.Curve!=0).Select(p=>p.Curve!.Value).ToArray();
            StoreActiveParty();var goku=State.Party.SingleOrDefault(p=>p.Curve==0&&!p.Unavailable);
            // Native29 clears its temporary buffers before isolating Goku.
            // A full2B failure leaves no Goku record andthe source copies an
            // empty roster. The PC correction uses the real prepared banked
            // Goku here,without inventing stats orhealing him.
            if(goku is null&&SkippedGokuRestoreValid(State,Data))goku=State.StoredParty.Single(p=>p.Curve==0);
            if(goku is null)throw new NotSupportedException("Ginyu's solo handoff requires Goku orhis prepared full-party stored record.");
            var solo=CloneFighter(goku);solo.StatusGate=State.Party[0].StatusGate;
            State.Party=[solo];State.WorldPlayerGroup=1;QuestFlag(11,false);n.Phase=PcGokuCapsulePhase.GinyuBattleRequest;
        }
        else throw new InvalidOperationException("No Goku capsule dialogue continuation.");
    }
    private static void ValidateGokuCapsule(PcSave s,PcGameData data)
    {
        var story=s.Story!;var n=story.GokuCapsule;
        if(n is null||!Enum.IsDefined(n.Phase)||n.Script is not(47 or 48 or 50)||n.Survivor is not(43 or 46)||s.Map!=16||s.RoomDoor is not null||s.Phase!=PcPhase.Field||s.Battle is not null||s.PendingFieldScript is not null||s.X!=n.OriginX||s.Y!=n.OriginY||s.StoredGravityWins is null||n.WaitingOrder is null||n.RelocatedNpcIds is null||s.NamekField is not null||s.GokuShipField is not null||s.PiccoloField is not null||story.RemainingTicks!=0)throw new InvalidDataException("Invalid Goku capsule owner.");
        if((n.Script==47)!=(n.FieldParent is not null)||(n.Script==48)!=(n.DuoParent is not null)||n.Script==47&&n.FieldParent!.Phase!=PcGinyuFieldPhase.EarlyGokuRequest||n.Script==48&&n.DuoParent!.Phase!=PcGinyuDuoPhase.EarlyGokuRequest||n.Script==50&&!s.StoryFlags.Contains("quest:34"))throw new InvalidDataException("Invalid Goku capsule parent.");
        if(n.Phase==PcGokuCapsulePhase.Landing?(n.Landing is not{Landing:true} l||l.Stage is not(0 or 1 or 2 or 4 or 5 or 6)||l.Offset is <0 or >24||l.Wait is <0 or >16||!s.Flying):n.Landing is not null||s.Flying)throw new InvalidDataException("Invalid capsule landing.");
        if(s.WorldPlayerGroup!=(n.Phase==PcGokuCapsulePhase.GinyuBattleRequest?1:s.StoryFlags.Contains("quest:33")?0:1)||n.ActorsRelocated!=(n.Script==50&&n.Phase>=PcGokuCapsulePhase.PrepareFadeIn)||n.Script==47&&(n.FieldParent!.Timer!=0||n.FieldParent.FreezeClock<=0||n.FieldParent.FreezeClock>s.Ticks||!s.StoryFlags.Contains("quest:16"))||n.Script==48&&(n.DuoParent!.OriginX!=s.X||n.DuoParent.OriginY!=s.Y||n.DuoParent.RetainedEnemyHp is not{Length:0}||!s.StoryFlags.Contains("quest:17")))throw new InvalidDataException("Invalid capsule retained chapter state.");
        if(n.FieldParent?.GokuRestoreSkipped==true||n.DuoParent?.GokuRestoreSkipped==true)throw new InvalidDataException("Premature skipped Goku restoration.");
        if(n.DuoParent is not null)ValidateGinyuChase(s,n.DuoParent);
        if(n.ActorsRelocated?(n.RelocatedNpcIds.Length!=2||n.RelocatedNpcIds[0]!=81||n.RelocatedNpcIds[1]!=(n.Survivor==43?83:82)):n.RelocatedNpcIds.Length!=0)throw new InvalidDataException("Invalid relocated Ginyu physical NPC slots.");
        var timed=n.Phase is PcGokuCapsulePhase.PrepareFadeOut or PcGokuCapsulePhase.PrepareFadeIn or PcGokuCapsulePhase.MovieFadeOut or PcGokuCapsulePhase.ReturnFadeIn;
        if(n.Timer<0||n.Timer>=(timed?33:1)||n.Frame<0||n.Frame>data.GokuCapsule.Frames.Length||n.Phase==PcGokuCapsulePhase.Playback&&n.Frame==data.GokuCapsule.Frames.Length||n.Phase<PcGokuCapsulePhase.Playback&&n.Frame!=0||n.Phase>=PcGokuCapsulePhase.ReturnFadeIn&&n.Phase!=PcGokuCapsulePhase.ChallengeDialogue&&n.Phase!=PcGokuCapsulePhase.GinyuBattleRequest&&n.Frame!=data.GokuCapsule.Frames.Length)throw new InvalidDataException("Invalid capsule clock.");
        if(n.Phase==PcGokuCapsulePhase.Playback?(story.Scene is not{Kind:PcEarlySceneKind.NamekGokuCapsule} scene||scene.Frames!=n.Frame||scene.Step!=0||scene.Timer!=0||scene.PlayerX!=0||scene.PlayerY!=0||scene.Takeoff!=0||scene.ExitFadeTicks!=0||scene.Departure is not null||scene.Actors.Count!=0):story.Scene is not null)throw new InvalidDataException("Invalid capsule image owner.");
        var message=n.Phase==PcGokuCapsulePhase.ArrivalDialogue?365:n.Phase==PcGokuCapsulePhase.ChallengeDialogue?240:-1;
        if(message<0?s.Dialogue is not null:s.Dialogue is not{} d||d.Script!=message||d.SourceValue!=(message==240?n.Survivor:null)||d.SourceKind!=(message==240?"actor":null)||d.TargetValue is not null||d.Npc is not null||d.WaitTicks!=0||d.Choice is not null||d.PendingGift is not null||d.UnportedEvent is not null||d.StopBeforeOperation is not null)throw new InvalidDataException("Invalid capsule dialogue.");
        if(n.Phase==PcGokuCapsulePhase.GinyuBattleRequest?(s.Party.Count!=1||s.Party[0].Curve!=0||s.WorldPlayerGroup!=1||n.WaitingOrder.Any(i=>i is <1 or >12||!s.StoredParty.Any(p=>p.Curve==i))||n.WaitingOrder.Distinct().Count()!=n.WaitingOrder.Length):n.WaitingOrder.Length!=0)throw new InvalidDataException("Invalid Ginyu stored party handoff.");
    }
}
