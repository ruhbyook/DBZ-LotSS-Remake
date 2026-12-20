namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private bool VillageAnimatesDialogue=>State.Story?.Stage==PcStoryStage.NamekVillage&&State.Story.Village?.Phase is PcVillagePhase.FriezaDialogue or PcVillagePhase.PostAttackDialogue;
    private bool VillageNeedsTicks=>State.Story?.Stage==PcStoryStage.NamekVillage&&State.Story.Village?.Phase is not (PcVillagePhase.FirstBattleBoundary or PcVillagePhase.CatchDialogue or PcVillagePhase.RescueBoundary or PcVillagePhase.RescueNarration or PcVillagePhase.OutcomeDialogue);
    private void BeginNamekVillage()
    {
        if(State.Map!=9||State.RoomDoor is not null||State.Flying)throw new InvalidOperationException("Village event requires grounded Namek field control.");
        State.PendingFieldScript=null;
        State.Story=new(){Stage=PcStoryStage.NamekVillage,Village=new(){OriginX=State.X,OriginY=State.Y},Scene=new(){Kind=PcEarlySceneKind.NamekVillage}};
    }
    private void PrepareNamekVillage()
    {
        var owner=State.Story!.Village!;
        // Script16/native1C retains location; flags and ally construction precede
        // the cinematic. Native49 captures active order,stores records,swaps a
        // rescued child0C with the following identity once,and restores order.
        QuestFlag(7,true);QuestFlag(5,true);QuestFlag(30,true);
        if(QuestFlag(4))
        {if(QuestFlag(6)&&!QuestFlag(28))QuestFlag(6,false);QuestFlag(28,true);}
        var slot=State.Party.FindIndex(p=>p.Hp==0||p.Unavailable);
        if(slot<0)slot=State.Party.Count<9?State.Party.Count:0;
        var ally=PcFighter.Create(Data,Data.NamekVillage.Ally,11,1);
        if(slot==State.Party.Count)State.Party.Add(ally);
        else
        {
            var previous=State.Party[slot];ally.ActionCursor=previous.ActionCursor;ally.Status=previous.Status;ally.StatusGate=previous.StatusGate;
            ally.Attack=previous.Attack;ally.Defense=previous.Defense;ally.Style=previous.Style;State.Party[slot]=ally;
        }
        var order=State.Party.Where(p=>p.Hp>0&&!p.Unavailable).Select(p=>p.Curve!.Value).ToList();
        StoreActiveParty();var child=order.IndexOf(12);if(child>=0&&child+1<order.Count)(order[child],order[child+1])=(order[child+1],order[child]);
        State.Party=order.Select(c=>CloneFighter(State.StoredParty.Single(p=>p.Curve==c))).ToList();owner.PartyOrder=order.ToArray();
        if(State.NamekField is {} field)field.ReminderTicks=0;
        owner.Phase=PcVillagePhase.EntryFade;owner.Timer=0;
    }
    private void TickNamekVillage()
    {
        var owner=State.Story!.Village!;var scene=State.Story.Scene!;
        var clock=(int)State.Ticks;State.Ticks++;scene.Frames++;
        try { switch(owner.Phase)
        {
            case PcVillagePhase.Prelude:PrepareNamekVillage();break;
            case PcVillagePhase.EntryFade:
                if(++owner.Timer<33)return;
                owner.Phase=PcVillagePhase.FriezaDialogue;owner.Timer=0;StartMessage(0x63);break;
            case PcVillagePhase.FriezaDialogue:
            case PcVillagePhase.PostAttackDialogue:
                // 04:BDD2 gently moves the two close-up layouts every8 clocks.
                if((clock&7)==0)owner.FloatY+=(clock&32)==0?1:-1;
                owner.Timer=Math.Min(33,owner.Timer+1);break;
            case PcVillagePhase.BattleFade:
                if(++owner.Timer<33)return;
                owner.Phase=PcVillagePhase.FirstBattle;owner.Timer=0;break;
            case PcVillagePhase.FirstBattle:
                if(++owner.Timer<Data.NamekVillage.FirstBattleFrames.Length)return;
                owner.Phase=PcVillagePhase.PostAttackDialogue;owner.Timer=0;StartMessage(0x64);break;
            case PcVillagePhase.RescueFade:
                if(++owner.Timer<33)return;
                owner.Phase=PcVillagePhase.SecondBattle;owner.Timer=0;break;
            case PcVillagePhase.SecondBattle:
                if(++owner.Timer<Data.NamekVillage.SecondBattleFrames.Length)return;
                owner.Phase=PcVillagePhase.CatchDialogue;owner.Timer=0;StartMessage(0x15A);break;
            case PcVillagePhase.RescueUpload:
                if(++owner.Timer<15)return;
                owner.Phase=PcVillagePhase.RescueNarration;owner.Timer=0;QuestFlag(25,true);StartMessage(0x15B);break;
            case PcVillagePhase.Pursuit:AdvanceNamekPursuit(0);break;
            case PcVillagePhase.ReturnFade:
                if(++owner.Timer<33)return;
                owner.Phase=PcVillagePhase.OutcomeDialogue;owner.Timer=0;
                if(QuestFlag(19)){State.Dialogue=new(){Script=0x15C,SourceValue=6,SourceKind="item",GiftAttributes=(byte)Data.NamekPursuit.RewardAttributes};PumpDialogue();}
                else StartMessage(0x15D);break;
            default:throw new InvalidOperationException("No timed village cinematic is active.");
        }} finally { EnsureVillageAudio(); }
    }
    private void ContinueNamekVillageDialogue()
    {
        var owner=State.Story!.Village!;
        if(owner.Phase==PcVillagePhase.OutcomeDialogue){State.Story=null;return;}
        if(owner.Phase==PcVillagePhase.RescueNarration){owner.Pursuit=new();}
        owner.Phase=owner.Phase switch
        {
            PcVillagePhase.FriezaDialogue=>PcVillagePhase.BattleFade,
            PcVillagePhase.PostAttackDialogue=>PcVillagePhase.RescueFade,
            PcVillagePhase.CatchDialogue=>PcVillagePhase.RescueUpload,
            PcVillagePhase.RescueNarration=>PcVillagePhase.Pursuit,
            _=>throw new InvalidOperationException("Unexpected village dialogue.")
        };
        owner.Timer=0;EnsureVillageAudio();
    }
    private static void ValidateNamekVillage(PcGameData data,PcSave state)
    {
        var story=state.Story!;var n=story.Village;var scene=story.Scene;
        if(n is null||!Enum.IsDefined(n.Phase)||state.Map!=9||state.RoomDoor is not null||state.Flying||state.Phase!=PcPhase.Field||state.Battle is not null||state.PendingFieldScript is not null||
            story.Namek is not null||story.Survivors is not null||story.Saiyan is not null||story.Recruitment is not null||story.RemainingTicks!=0||scene?.Kind!=PcEarlySceneKind.NamekVillage||scene.Departure is not null||
            scene.Step!=0||scene.Timer!=0||scene.Actors.Count!=0||scene.ExitFadeTicks!=0||scene.Frames<0||(n.Phase is PcVillagePhase.ReturnFade or PcVillagePhase.OutcomeDialogue?state.X!=2688||state.Y!=2680:n.OriginX!=state.X||n.OriginY!=state.Y)||n.Timer<0||n.Phase is PcVillagePhase.FirstBattleBoundary or PcVillagePhase.RescueBoundary||n.FloatY is <92 or >100)
            throw new InvalidDataException("Invalid Namek village context.");
        if(n.Phase==PcVillagePhase.Prelude)
        {if(n.PartyOrder.Length!=0||n.Timer!=0||scene.Frames!=0)throw new InvalidDataException("Invalid unprepared village.");}
        else if(n.PartyOrder.Length==0||n.PartyOrder.Length>9||!n.PartyOrder.SequenceEqual(state.Party.Select(p=>p.Curve!.Value))||!state.Party.Any(p=>p.Curve==11)||new[]{5,7,30}.Any(f=>!state.StoryFlags.Contains($"quest:{f}")))
            throw new InvalidDataException("Invalid prepared village roster/flags.");
        ValidateVillageAudio(data,n);
        var limit=n.Phase switch
        {
            PcVillagePhase.FirstBattle=>data.NamekVillage.FirstBattleFrames.Length-1,
            PcVillagePhase.SecondBattle=>data.NamekVillage.SecondBattleFrames.Length-1,
            PcVillagePhase.EntryFade or PcVillagePhase.BattleFade or PcVillagePhase.RescueFade=>32,
            PcVillagePhase.FriezaDialogue or PcVillagePhase.PostAttackDialogue=>33,
            PcVillagePhase.RescueUpload=>14,PcVillagePhase.ReturnFade=>32,
            _=>0
        };
        if(n.Phase is PcVillagePhase.Pursuit or PcVillagePhase.ReturnFade or PcVillagePhase.OutcomeDialogue)
        {
            if(n.Pursuit is null)throw new InvalidDataException("Missing pursuit state.");PcNamekPursuit.Validate(n.Pursuit);
            if((n.Phase!=PcVillagePhase.Pursuit)!=n.Pursuit.Completed||!state.StoryFlags.Contains("quest:25"))throw new InvalidDataException("Pursuit completion/flags disagree.");
        }
        else if(n.Pursuit is not null)throw new InvalidDataException("Premature pursuit state.");
        if(n.Pursuit?.Completed==true&&(!state.StoryFlags.Contains("quest:153")||n.Pursuit.Hits==0&&!state.StoryFlags.Contains("quest:19")))
            throw new InvalidDataException("Missing pursuit outcome flags.");
        if(n.Phase==PcVillagePhase.OutcomeDialogue&&state.StoryFlags.Contains("quest:19")&&
            (state.Dialogue?.SourceValue!=6||state.Dialogue.SourceKind!="item"||state.Dialogue.GiftAttributes!=data.NamekPursuit.RewardAttributes||state.Dialogue.PendingGift is {} gift&&gift!=6))
            throw new InvalidDataException("Invalid pursuit reward context.");
        if(n.Timer>limit)throw new InvalidDataException("Invalid village phase clock.");
        var script=n.Phase switch{PcVillagePhase.FriezaDialogue=>0x63,PcVillagePhase.PostAttackDialogue=>0x64,PcVillagePhase.CatchDialogue=>0x15A,PcVillagePhase.RescueNarration=>0x15B,PcVillagePhase.OutcomeDialogue=>state.StoryFlags.Contains("quest:19")?0x15C:0x15D,_=>-1};
        if(script>=0?state.Dialogue?.Script!=script:state.Dialogue is not null)throw new InvalidDataException("Invalid village narration.");
    }
}
