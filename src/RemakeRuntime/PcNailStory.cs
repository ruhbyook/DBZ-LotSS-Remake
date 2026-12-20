namespace DbzLotss.RemakeRuntime;
public sealed class PcNailData
{
    public string[] FlightFrames { get; set; }=[];
    public PcBattleUiSprite[]? Messenger { get; set; }
    public string Art(int type,int pose)=>$"story/namek/nail/{type}/{pose}";
    public static IEnumerable<string> RequiredArt=>new[]{29,39,40}.SelectMany(t=>new[]{0,1}.Select(p=>$"story/namek/nail/{t}/{p}")).Concat(new[]{2,3,4,5}.Select(p=>$"story/namek/nail/7/{p}"));
}
public static class PcNailRoundRules
{
    public static int PlanningCounter(int round)=>round<1?throw new ArgumentOutOfRangeException(nameof(round)):Math.Min(128,round-1);
}
public enum PcNailPhase { CaptionFadeOut, CaptionFadeIn, Caption, GuruFadeIn, GuruWait, GuruDialogue, ExteriorFade, FriezaDialogue, Flight, LandingFade, BattleRequest, Battle, ReturnFade, AfterBattleWait, AfterBattleDialogue, AfterBattlePause, CaveOutcomeDialogue, BurstShake, BurstOrbs, FriezaThreat, ReturnCaptionRequest, MessengerArrival }
public sealed class PcNailState
{
    public PcNailPhase Phase { get; set; }
    public int Timer { get; set; }
    public int Frame { get; set; }
    public int RoundIndex { get; set; }
    public bool Won { get; set; }
    public bool BallsRemoved { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool MessengerPresent { get; set; }
    public PcSummoningState Prelude { get; set; }=new();
    public List<PcFighter> WaitingParty { get; set; }=[];
    public PcFighter? Outcome { get; set; }
    public int NextCaption { get; set; }
}
public sealed partial class PcSession
{
    private bool PendingNail=>State.Story?.Summoning?.Phase==PcSummoningPhase.GuruCutawayRequest;
    private bool InNailBattle=>State.Story?.Nail?.Phase==PcNailPhase.Battle;
    private bool NailNeedsTicks=>PendingNail||State.Story?.Nail is{} n&&n.Phase is not(PcNailPhase.Caption or PcNailPhase.GuruDialogue or PcNailPhase.FriezaDialogue or PcNailPhase.Battle or PcNailPhase.AfterBattleDialogue or PcNailPhase.CaveOutcomeDialogue or PcNailPhase.FriezaThreat or PcNailPhase.ReturnCaptionRequest);
    private void BeginNailStory()
    {
        var prelude=State.Story?.Summoning;if(prelude?.Phase!=PcSummoningPhase.GuruCutawayRequest)throw new InvalidOperationException("No Guru cutaway request.");
        State.Story=new(){Stage=PcStoryStage.NamekNail,Nail=new(){Prelude=prelude},Scene=new(){Kind=PcEarlySceneKind.NamekNail}};
    }
    private void NailMessage(PcNailPhase phase,int message)
    {var n=State.Story!.Nail!;n.Timer=0;n.Phase=phase;StartMessage(message);}
    private void TickNailStory()
    {
        if(PendingNail){BeginNailStory();State.Ticks++;return;}
        var n=State.Story!.Nail!;State.Ticks++;
        void Next(PcNailPhase phase){n.Phase=phase;n.Timer=0;}
        bool Wait(int ticks)=>++n.Timer==ticks;
        switch(n.Phase)
        {
            case PcNailPhase.CaptionFadeOut:if(Wait(33))Next(PcNailPhase.CaptionFadeIn);break;
            case PcNailPhase.CaptionFadeIn:if(Wait(33))NailMessage(PcNailPhase.Caption,245);break;
            case PcNailPhase.GuruFadeIn:if(Wait(33))Next(PcNailPhase.GuruWait);break;
            case PcNailPhase.GuruWait:if(Wait(32))NailMessage(PcNailPhase.GuruDialogue,246);break;
            case PcNailPhase.ExteriorFade:if(Wait(33))NailMessage(PcNailPhase.FriezaDialogue,247);break;
            case PcNailPhase.Flight:
                if(++n.Frame==Data.Nail.FlightFrames.Length){State.X=640;State.Y=1144;Next(PcNailPhase.LandingFade);}break;
            case PcNailPhase.LandingFade:if(Wait(33))Next(PcNailPhase.BattleRequest);break;
            case PcNailPhase.BattleRequest:
                // Native30 stores actual current records,clears active slots,
                // then constructs curve8/requested36's fixed Nail record.
                n.WaitingParty=State.Party.Select(CloneFighter).ToList();StoreActiveParty();State.Party=[CloneFighter(Data.Guru.Nail!)];State.Story.Scene=null;n.Phase=PcNailPhase.Battle;BeginBattleCore(87);break;
            case PcNailPhase.ReturnFade:if(Wait(33))Next(PcNailPhase.AfterBattleWait);break;
            case PcNailPhase.AfterBattleWait:
                if(Wait(16))
                {
                    // Native68 removes one entry per numbered ball,as01:C69B.
                    for(var id=33;id<=39;id++){var slot=State.Inventory.FindIndex(i=>i.Id==id);if(slot>=0)State.Inventory.RemoveAt(slot);}
                    n.BallsRemoved=true;if(n.RoundIndex>=6)QuestFlag(0,true);NailMessage(PcNailPhase.AfterBattleDialogue,248);
                }break;
            case PcNailPhase.AfterBattlePause:
                if(Wait(32))
                {
                    if(!QuestFlag(25))NailMessage(PcNailPhase.FriezaThreat,249);
                    else if(Data.Nail.Messenger is not null){n.MessengerPresent=true;Next(PcNailPhase.MessengerArrival);}
                    else NailMessage(PcNailPhase.CaveOutcomeDialogue,361);
                }break;
            case PcNailPhase.MessengerArrival:
                // Script34 spawns actor7 at656/1008, then motion0A: setup,
                // load,136 one-pixel steps, underflow and terminator ticks.
                if(Wait(140))NailMessage(PcNailPhase.CaveOutcomeDialogue,361);break;
            // Native31:one setup tick,65 signed countdown ticks,then16
            // four-orb motion ticks andone cleanup tick. Sound stays separate.
            case PcNailPhase.BurstShake:if(Wait(66))Next(PcNailPhase.BurstOrbs);break;
            case PcNailPhase.BurstOrbs:if(Wait(18)){n.MessengerPresent=false;NailMessage(PcNailPhase.FriezaThreat,249);}break;
            default:throw new InvalidOperationException("No timed Nail story phase.");
        }
    }
    private void ContinueNailDialogue()
    {
        var n=State.Story!.Nail!;n.Timer=0;
        switch(n.Phase)
        {
            case PcNailPhase.Caption:n.Phase=PcNailPhase.GuruFadeIn;break;
            case PcNailPhase.GuruDialogue:State.Map=11;State.X=1408;State.Y=544;n.Phase=PcNailPhase.ExteriorFade;break;
            case PcNailPhase.FriezaDialogue:n.Phase=PcNailPhase.Flight;n.Frame=0;break;
            case PcNailPhase.AfterBattleDialogue:n.Phase=PcNailPhase.AfterBattlePause;break;
            case PcNailPhase.CaveOutcomeDialogue:n.Phase=PcNailPhase.BurstShake;break;
            case PcNailPhase.FriezaThreat:n.Phase=PcNailPhase.ReturnCaptionRequest;n.NextCaption=24;break;
            default:throw new InvalidOperationException("No Nail dialogue continuation.");
        }
    }
    public bool CanReturnFromNailLoss=>InNailBattle&&State.Phase==PcPhase.Defeat&&State.Battle is{} b&&b.EventCursor==b.Events.Count;
    public void CompleteNailLoss()
    {if(!CanReturnFromNailLoss)throw new InvalidOperationException("No completed Nail loss.");CompleteNailOutcome(false);}
    private void CompleteNailOutcome(bool won)
    {
        var b = State.Battle!;
        var n = State.Story!.Nail!;
        RestoreBattlePower();
        // The original field return removes the temporary ID4A guest.
        // The retained result is Nail's own physical record.
        RemoveVegetaSupport(b);
        foreach (var fighter in State.Party)
            fighter.BattleDefense = null;
        // Encounter57hex always takes the story return,including defeat.
        // No XP,level pass,revival or waiting-party restoration occurs here.
        n.Outcome=CloneFighter(State.Party.Single());n.Won=won;n.RoundIndex=PcNailRoundRules.PlanningCounter(b.Round);
        b.RewardsGranted=won;State.Battle=null;State.Phase=PcPhase.Field;State.X=896;State.Y=1144;State.EncounterDelay=59;
        n.Phase=PcNailPhase.ReturnFade;n.Timer=0;State.Story.Scene=new(){Kind=PcEarlySceneKind.NamekNail};
    }
    private static void ValidateNailStory(PcSave s,PcGameData data)
    {
        var story=s.Story!;var n=story.Nail;if(n is null||!Enum.IsDefined(n.Phase)||n.Prelude is not{Phase:PcSummoningPhase.GuruCutawayRequest,GuruDoor:50,NextCinematic:25}||n.WaitingParty is null||n.Timer<0||n.Frame<0||n.Frame>data.Nail.FlightFrames.Length||n.RoundIndex is <0 or >128||s.RoomDoor is not null||s.Flying||s.WorldPlayerGroup!=1||s.PendingFieldScript is not null||story.RemainingTicks!=0||s.NamekField is not null||s.GokuShipField is not null||s.PiccoloField is not null||new[]{2,10,12,26}.Any(f=>!s.StoryFlags.Contains("quest:"+f)))throw new InvalidDataException("Invalid Nail story owner.");
        if(story.Summoning is not null||story.CopyFrieza is not null||story.GinyuParty is not null||story.GinyuSolo is not null||story.GokuCapsule is not null||story.GinyuDuo is not null||story.GinyuField is not null||story.GinyuArrival is not null||story.TrainingReturn is not null||story.Zarbon is not null||story.Guru is not null||story.Bobo is not null||story.Fairy is not null||story.CaveQuest is not null||story.FieldReturn is not null||story.Cutaway is not null||story.Piccolo is not null||story.Gravity is not null||story.GokuShip is not null||story.Dodoria is not null||story.Cui is not null||story.Child is not null||story.Village is not null||story.Survivors is not null||story.Namek is not null||story.Saiyan is not null||story.Recruitment is not null)throw new InvalidDataException("Conflicting Nail owners.");
        var battle=n.Phase==PcNailPhase.Battle;var post=n.Phase>PcNailPhase.Battle;
        var waiting=n.Phase<PcNailPhase.Battle?s.Party:n.WaitingParty;
        if(n.Prelude.ReadyOrder is null||n.Prelude.Actors is null||n.Prelude.ReadyOrder.Distinct().Count()!=n.Prelude.ReadyOrder.Length||!n.Prelude.ReadyOrder.SequenceEqual(waiting.Where(p=>p.ToRecord(data).SlotFlags>=192).Select(p=>p.RosterIdentity??p.Curve!.Value)))throw new InvalidDataException("Invalid Nail waiting order.");
        var members=waiting.Take(6).Select(p=>p.ToRecord(data)).Where(p=>p.SlotFlags>=128&&p.OriginalRosterIndex is >=3 and <=7).ToArray();
        if(s.StoryFlags.Contains("quest:3")||s.StoryFlags.Contains("quest:33")!=((n.Prelude.OriginalRosterFlags&8)!=0||members.Any(p=>p.OriginalRosterIndex==3)))throw new InvalidDataException("Invalid Nail Krillin presence memory.");
        if(n.Prelude.Actors.Length!=members.Length+1||members.Length>5)throw new InvalidDataException("Invalid Nail preceding formation.");
        for(var i=0;i<n.Prelude.Actors.Length;i++){var at=i==members.Length?data.Summoning.Coordinates[^1]:data.Summoning.Coordinates[i];var actor=new PcSummoningActor(i==members.Length?54:data.Summoning.TypesByCurve[members[i].OriginalRosterIndex],i==members.Length?0:data.Summoning.Poses[i],at.X,at.Y);if(actor!=n.Prelude.Actors[i])throw new InvalidDataException("Invalid retained formation actor.");}
        if(n.Phase==PcNailPhase.CaveOutcomeDialogue&&data.Messages.Single(m=>m.Id==361).Operations.All(op=>op.Pages is null||op.Pages.Length==0))throw new InvalidDataException("Empty original text cannot retain a page wait.");
        var limit=n.Phase switch{PcNailPhase.CaptionFadeOut or PcNailPhase.CaptionFadeIn or PcNailPhase.GuruFadeIn or PcNailPhase.ExteriorFade or PcNailPhase.LandingFade or PcNailPhase.ReturnFade=>33,PcNailPhase.GuruWait or PcNailPhase.AfterBattlePause=>32,PcNailPhase.AfterBattleWait=>16,PcNailPhase.BurstShake=>66,PcNailPhase.BurstOrbs=>18,PcNailPhase.MessengerArrival=>140,_=>1};
        if(n.Timer>=limit||n.Phase<PcNailPhase.Flight&&n.Frame!=0||n.Phase==PcNailPhase.Flight&&n.Frame>=data.Nail.FlightFrames.Length||n.Phase>PcNailPhase.Flight&&n.Frame!=data.Nail.FlightFrames.Length||n.BallsRemoved!=(n.Phase>=PcNailPhase.AfterBattleDialogue)||n.NextCaption!=(n.Phase==PcNailPhase.ReturnCaptionRequest?24:0))throw new InvalidDataException("Invalid Nail clocks/receipts/request.");
        var map=n.Phase<PcNailPhase.ExteriorFade?16:11;var x=n.Phase<PcNailPhase.ExteriorFade?1920:n.Phase<=PcNailPhase.Flight?1408:post?896:640;var y=n.Phase<PcNailPhase.ExteriorFade?888:n.Phase<=PcNailPhase.Flight?544:1144;
        if(s.Map!=map||s.X!=x||s.Y!=y||(battle?(s.Phase is not(PcPhase.Battle or PcPhase.Victory or PcPhase.Defeat)||s.Battle?.Encounter!=87):s.Phase!=PcPhase.Field||s.Battle is not null))throw new InvalidDataException("Invalid Nail location/battle.");
        if(battle?story.Scene is not null:story.Scene is not{Kind:PcEarlySceneKind.NamekNail,Frames:0,Step:0,Timer:0,PlayerX:0,PlayerY:0,Takeoff:0,ExitFadeTicks:0,Departure:null} scene||scene.Actors.Count!=0)throw new InvalidDataException("Invalid Nail display owner.");
        if (n.Phase < PcNailPhase.Battle)
        {
            if (n.WaitingParty.Count != 0 || n.Outcome is not null || n.Won || n.RoundIndex != 0)
                throw new InvalidDataException("Invalid Nail party/outcome.");
        }
        else
        {
            var hasSupport = battle && s.Battle is { VegetaSupportUsed: true };
            var partyCount = hasSupport ? 2 : 1;
            if (n.WaitingParty.Count is < 1 or > 9 || s.Party.Count != partyCount ||
                s.Party[0] is not { Curve: 8, Id: 34 } ||
                hasSupport && s.Party[1] is not { Curve: 7, Id: 74, RosterIdentity: 7 } ||
                post != (n.Outcome is not null) || !post && (n.Won || n.RoundIndex != 0))
                throw new InvalidDataException("Invalid Nail party/outcome.");
        }
        if(post&&(n.Outcome!.Hp!=s.Party[0].Hp||n.Outcome.Ki!=s.Party[0].Ki||!n.Won&&n.Outcome.Hp!=0))throw new InvalidDataException("Invalid retained Nail resources.");
        var message=n.Phase switch{PcNailPhase.Caption=>245,PcNailPhase.GuruDialogue=>246,PcNailPhase.FriezaDialogue=>247,PcNailPhase.AfterBattleDialogue=>248,PcNailPhase.CaveOutcomeDialogue=>361,PcNailPhase.FriezaThreat=>249,_=>0};
        if(message==0?s.Dialogue is not null:s.Dialogue is not{} d||d.Script!=message||d.SourceValue is not null||d.SourceKind is not null||d.TargetValue is not null||d.Npc is not null||d.WaitTicks!=0||d.PendingGift is not null||d.Choice is not null||d.UnportedEvent is not null||d.StopBeforeOperation is not null)throw new InvalidDataException("Invalid Nail dialogue cursor.");
        if(n.MessengerPresent&&(data.Nail.Messenger is not{Length:2}||!s.StoryFlags.Contains("quest:25")||n.Phase is not(PcNailPhase.MessengerArrival or PcNailPhase.CaveOutcomeDialogue or PcNailPhase.BurstShake or PcNailPhase.BurstOrbs))||n.Phase==PcNailPhase.MessengerArrival&&!n.MessengerPresent)throw new InvalidDataException("Invalid Nail messenger owner.");
        if(n.Phase is PcNailPhase.BurstShake or PcNailPhase.BurstOrbs&&!s.StoryFlags.Contains("quest:25"))throw new InvalidDataException("Unexpected Nail cave-outcome effect.");
    }
}
