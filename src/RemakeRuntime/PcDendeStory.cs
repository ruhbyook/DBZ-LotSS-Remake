namespace DbzLotss.RemakeRuntime;

public sealed class PcDendeData
{
    public PcDendeClip[] Variants { get; set; }=[];
    public byte[][]? MovieFooters { get; set; }
    public Dictionary<string,byte[]>? SettledPages { get; set; }
    public PcBattleUiSprite? SummoningBalls { get; set; }
    public PcPorungaRewardData? Rewards { get; set; }
    public PcDendeClip Clip(PcSave s)=>s.Story!.Dende is{RewardItem:20} n&&Rewards is{} rewards?rewards.MoonVariants[n.Variant>>1]:Variants[s.Story!.Dende!.Variant];
    public PcFlightSegment[][] Routes { get; set; }=[];
    public byte[][] ShadowHeights { get; set; }=[];
    public string Player(int group,int pose,bool mirror=false)=>$"story/namek/dende/{group}/player/{pose}{(mirror?"-mirror":"")}";
    public string Streak(int group,int facing)=>$"story/namek/dende/{group}/streak/{facing}";
    public string Actor(int pose)=>$"story/namek/dende/41/{pose}";
    internal void ValidateMovieFooters()
    {
        var clips=Variants.Concat(Rewards?.MoonVariants??[]).ToArray();
        if(SettledPages is not null&&(MovieFooters is null||SettledPages.Count is <1 or >64||
            SettledPages.Any(p=>p.Value is not{Length:244736}||!clips.Any(c=>c.Pauses.Any(page=>c.Frames[page.Frame]==p.Key)))))
            throw new InvalidDataException("Invalid complete Porunga pages.");
        if(MovieFooters is null)
        {
            if(clips.Any(c=>c.FooterFrames is not null))throw new InvalidDataException("Missing Porunga movie footers.");
            return;
        }
        if(MovieFooters.Length is <1 or >512||MovieFooters.Any(p=>p is not{Length:15360}||Enumerable.Range(0,3840).Any(i=>p[i*4+3]!=255))||
            clips.Any(c=>c.FooterFrames is null||c.FooterFrames.Length!=c.Frames.Length||c.FooterFrames.Any(i=>(uint)i>=(uint)MovieFooters.Length)))
            throw new InvalidDataException("Invalid full-height Porunga movie.");
    }
    public IEnumerable<string> RequiredArt=>new[]{17,19}.SelectMany(g=>Enumerable.Range(0,25).SelectMany(p=>new[]{false,true}.Select(m=>Player(g,p,m))).Concat(Enumerable.Range(0,4).Select(f=>Streak(g,f)))).Concat(new[]{Actor(0),Actor(1)});
}
public enum PcDendePhase { CaptionFadeOut,CaptionFadeIn,Caption,CaptionExit,FieldFadeIn,BeforeTalk,Talk,Takeoff,Travel,Landing,Spot,MovieFadeOut,Playback,Gift,ReturnFadeOut,ReturnFadeIn,ReturnTakeoff,ReturnTravel,ReturnLanding }
public sealed class PcDendeState
{
    public PcDendePhase Phase { get; set; }
    public int Timer { get; set; }
    public int Frame { get; set; }
    public bool CardGranted { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? RewardItem { get; set; }
    public int Variant { get; set; }
    public HashSet<string> OriginalFlags { get; set; }=[];
    public PcNailState Nail { get; set; }=new();
    public PcFlightTransition? Transition { get; set; }
    public PcScriptedFlight? Route { get; set; }
}
public sealed partial class PcSession
{
    private bool PendingDende=>State.Story?.Nail?.Phase==PcNailPhase.ReturnCaptionRequest;
    private bool DendeConfirmation=>State.Story?.Dende is{Phase:PcDendePhase.Playback} n&&Data.Dende.Clip(State).Pauses.Any(p=>p.Frame==n.Frame);
    private bool DendeNeedsTicks=>PendingDende||State.Story?.Dende is{} n&&State.Dialogue is null&&n.Phase is not(PcDendePhase.Caption or PcDendePhase.Talk or PcDendePhase.Spot or PcDendePhase.Gift)&&!DendeConfirmation;
    private void BeginDendeStory()
    {
        var nail=State.Story!.Nail!;
        if(nail.Phase!=PcNailPhase.ReturnCaptionRequest||nail.NextCaption!=24)throw new InvalidOperationException("No Dende return request.");
        State.Story=new(){Stage=PcStoryStage.NamekDende,Dende=new(){Nail=nail,Variant=(QuestFlag(0)?1:0)|(QuestFlag(7)?2:0),OriginalFlags=new(State.StoryFlags)},Scene=new(){Kind=PcEarlySceneKind.NamekDende}};
    }
    private void TickDendeStory()
    {
        if(PendingDende){BeginDendeStory();State.Ticks++;return;}
        var n=State.Story!.Dende!;State.Ticks++;
        void Next(PcDendePhase phase){n.Phase=phase;n.Timer=0;}
        bool Wait(int count)=>++n.Timer==count;
        void Takeoff(PcDendePhase phase){Next(phase);n.Transition=new(){Pose=Data.StandingPoses[State.Facing]};}
        switch(n.Phase)
        {
            case PcDendePhase.CaptionFadeOut:if(Wait(33))Next(PcDendePhase.CaptionFadeIn);break;
            case PcDendePhase.CaptionFadeIn:if(Wait(33)){Next(PcDendePhase.Caption);StartMessage(136);}break;
            case PcDendePhase.CaptionExit:
                if(Wait(33)){State.Map=16;State.X=1920;State.Y=888;State.Facing=1;Next(PcDendePhase.FieldFadeIn);}break;
            case PcDendePhase.FieldFadeIn:if(Wait(33))Next(PcDendePhase.BeforeTalk);break;
            case PcDendePhase.BeforeTalk:
                if(Wait(32))
                {
                    Next(PcDendePhase.Talk);var message=QuestFlag(33)?QuestFlag(7)?313:311:QuestFlag(7)?312:250;
                    StartMessage(message);if(message is 311 or 313){State.Dialogue!.SourceValue=message==311?53:15;State.Dialogue.SourceKind="actor";}
                }break;
            case PcDendePhase.Takeoff:case PcDendePhase.ReturnTakeoff:
                if(n.Transition!.Advance(Data,State.Facing,unchecked((int)(State.Ticks-1))))
                {n.Transition=null;n.Route=new();State.Flying=true;Next(n.Phase==PcDendePhase.Takeoff?PcDendePhase.Travel:PcDendePhase.ReturnTravel);}break;
            case PcDendePhase.Travel:case PcDendePhase.ReturnTravel:
                var returning=n.Phase==PcDendePhase.ReturnTravel;
                if(n.Route!.Advance(Data.Dende.Routes[returning?1:0],out var dx,out var dy,out var facing))
                {n.Route=null;Next(returning?PcDendePhase.ReturnLanding:PcDendePhase.Landing);n.Transition=new(){Landing=true,Pose=Data.StandingPoses[State.Facing]};}
                else{State.X=(State.X+dx)&65535;State.Y=(State.Y+dy)&65535;if(facing is{} f)State.Facing=f;}
                break;
            case PcDendePhase.Landing:case PcDendePhase.ReturnLanding:
                if(n.Transition!.Advance(Data,State.Facing,unchecked((int)(State.Ticks-1))))
                {
                    n.Transition=null;State.Flying=false;
                    if(n.Phase==PcDendePhase.ReturnLanding){State.Story=null;State.LastMovedTick=-1;State.EncounterDelay=59;}
                    else{Next(PcDendePhase.Spot);StartMessage(251);}
                }break;
            case PcDendePhase.MovieFadeOut:if(Wait(33))Next(PcDendePhase.Playback);break;
            case PcDendePhase.Playback:AdvanceDendeFrame(false);break;
            case PcDendePhase.ReturnFadeOut:
                if(Wait(47))
                {
                    // Scene-six's common03:EA1E prefix first stores Nail's real
                    // record. Map16hex skips E4D1, retaining the earlier ready order.
                    StoreActiveParty();State.Party=n.Nail.Prelude.ReadyOrder.Select(c=>CloneFighter(State.StoredParty.Single(p=>(p.RosterIdentity??p.Curve)==c))).ToList();
                    foreach(var p in State.Party){p.Status=0;p.StatusGate=0;p.ActionCursor=0;}
                    for(var flag=0;flag<128;flag++)QuestFlag(flag,flag is 25 or 26 or 27||flag==29&&QuestFlag(152));
                    State.Inventory=State.Inventory.Select(item=>{var attr=Data.Items.Single(i=>i.Id==item.Id).Attributes;return item with{Attributes=(byte)(attr|((attr&0xC0)==0x80?1:0))};}).ToList();
                    // 83:EEB2 resets the actual ordinary encounter history before map22 returns.
                    State.FieldEncounterCount=0;
                    State.Map=22;SeedFieldTravel(22);State.X=1136;State.Y=2672;State.Facing=1;State.Region=0; State.FieldEncounterInitialized=false;State.EncounterRate=0;State.LastMovedTick=-1;Next(PcDendePhase.ReturnFadeIn);
                }break;
            case PcDendePhase.ReturnFadeIn:if(Wait(33))Takeoff(PcDendePhase.ReturnTakeoff);break;
            default:throw new InvalidOperationException("No timed Dende phase.");
        }
    }
    private void ContinueDendeDialogue()
    {
        var n=State.Story!.Dende!;n.Timer=0;
        switch(n.Phase)
        {
            case PcDendePhase.Caption:n.Phase=PcDendePhase.CaptionExit;break;
            case PcDendePhase.Talk:n.Phase=PcDendePhase.Takeoff;n.Transition=new(){Pose=7};break;
            case PcDendePhase.Spot:n.Phase=PcDendePhase.MovieFadeOut;break;
            case PcDendePhase.Gift:n.CardGranted=true;n.Phase=PcDendePhase.Playback;break;
            default:throw new InvalidOperationException("No Dende dialogue continuation.");
        }
    }
    private void AdvanceDendeFrame(bool confirmation)
    {
        var n=State.Story!.Dende!;if(confirmation)State.Ticks++;n.Frame++;
        if(n.Frame==Data.Dende.Clip(State).GiftFrame)
        {
            // The fixed media already displayed its receipt. Event12 owns only
            // the one-time inventory mutation and full-bag replacement here.
            n.Phase=PcDendePhase.Gift;State.Dialogue=new(){Script=94,Operation=1,SourceValue=n.RewardItem??15,SourceKind="item",GiftAttributes=0,StopBeforeOperation=2};PumpDialogue();
        }
        if(n.Frame==Data.Dende.Clip(State).Frames.Length){n.Phase=PcDendePhase.ReturnFadeOut;n.Timer=0;}
    }
    private static void ValidateDendeStory(PcSave s,PcGameData d)
    {
        var story=s.Story!;var n=story.Dende;
        if(n is null||!Enum.IsDefined(n.Phase)||s.Phase!=PcPhase.Field||s.Battle is not null||s.PendingFieldScript is not null||s.RoomDoor is not null||s.WorldPlayerGroup!=1||s.NamekField is not null||s.GokuShipField is not null||s.PiccoloField is not null||story.RemainingTicks!=0||story.Scene is not{Kind:PcEarlySceneKind.NamekDende,Frames:0,Step:0,Timer:0,PlayerX:0,PlayerY:0,Takeoff:0,ExitFadeTicks:0,Departure:null} scene||scene.Actors.Count!=0)throw new InvalidDataException("Invalid Dende story owner.");
        if(typeof(PcStoryState).GetProperties().Any(p=>p.Name is not(nameof(PcStoryState.Dende) or nameof(PcStoryState.Scene) or nameof(PcStoryState.Stage) or nameof(PcStoryState.RemainingTicks))&&p.GetValue(story) is not null))throw new InvalidDataException("Conflicting Dende story owners.");
        if(n.Nail is not{Phase:PcNailPhase.ReturnCaptionRequest,NextCaption:24,BallsRemoved:true,Outcome:not null} nail||nail.Prelude is not{ReadyOrder:not null} prelude||nail.WaitingParty is null||prelude.ReadyOrder.Length is <1 or >9||prelude.ReadyOrder.Distinct().Count()!=prelude.ReadyOrder.Length||prelude.ReadyOrder.Any(c=>!s.StoredParty.Any(p=>(p.RosterIdentity??p.Curve)==c)))throw new InvalidDataException("Invalid Dende waiting records.");
        if(n.Variant is <0 or >3||n.OriginalFlags is null||n.Variant!=((n.OriginalFlags.Contains("quest:0")?1:0)|(n.OriginalFlags.Contains("quest:7")?2:0)))throw new InvalidDataException("Invalid retained Porunga branch.");
        PcPorungaRewardData.ValidateChoice(s,d);
        var clip=d.Dende.Clip(s);
        var retained=new PcSave{Phase=PcPhase.Field,Map=11,X=896,Y=1144,WorldPlayerGroup=1,Party=[nail.Outcome],StoryFlags=n.OriginalFlags,Story=new(){Stage=PcStoryStage.NamekNail,Nail=nail,Scene=new(){Kind=PcEarlySceneKind.NamekNail}}};
        ValidateNailStory(retained,d);
        var restored=n.Phase>=PcDendePhase.ReturnFadeIn;
        if(restored?!s.Party.Select(p=>p.RosterIdentity??p.Curve).SequenceEqual(prelude.ReadyOrder.Select(c=>(int?)c)):s.Party.Count!=1||s.Party[0].Curve!=8||s.Party[0].Hp!=nail.Outcome.Hp||s.Party[0].Ki!=nail.Outcome.Ki||s.Party[0].Experience!=nail.Outcome.Experience)throw new InvalidDataException("Invalid Dende active roster.");
        if(n.Frame<0||n.Frame>clip.Frames.Length||n.Phase<PcDendePhase.Playback&&n.Frame!=0||n.Phase is PcDendePhase.Playback or PcDendePhase.Gift&&n.Frame>=clip.Frames.Length||n.Phase>=PcDendePhase.ReturnFadeOut&&n.Frame!=clip.Frames.Length||n.CardGranted!=(clip.GiftFrame>=0&&n.Frame>=clip.GiftFrame&&n.Phase!=PcDendePhase.Gift)||n.Phase==PcDendePhase.Gift&&n.Frame!=clip.GiftFrame)throw new InvalidDataException("Invalid Porunga frame/receipt.");
        var limit=n.Phase switch{PcDendePhase.CaptionFadeOut or PcDendePhase.CaptionFadeIn or PcDendePhase.CaptionExit or PcDendePhase.FieldFadeIn or PcDendePhase.MovieFadeOut or PcDendePhase.ReturnFadeIn=>33,PcDendePhase.BeforeTalk=>32,PcDendePhase.ReturnFadeOut=>47,_=>1};
        if(n.Timer<0||n.Timer>=limit)throw new InvalidDataException("Invalid Dende phase clock.");
        var transition=n.Phase is PcDendePhase.Takeoff or PcDendePhase.Landing or PcDendePhase.ReturnTakeoff or PcDendePhase.ReturnLanding;var route=n.Phase is PcDendePhase.Travel or PcDendePhase.ReturnTravel;
        if(transition!=(n.Transition is not null)||route!=(n.Route is not null)||s.Flying!=(n.Phase is PcDendePhase.Travel or PcDendePhase.Landing or PcDendePhase.ReturnTravel or PcDendePhase.ReturnLanding))throw new InvalidDataException("Invalid Dende flight owner.");
        if(n.Transition is{} t&&(t.Stage is not(0 or 1 or 2 or 4 or 5 or 6)||t.Wait<0||t.Wait>=(t.Stage==5&&t.Landing?2:t.Stage is 1 or 5?16:1)||t.Offset<0||t.Offset>25||t.Pose is <0 or >24||t.Landing!=(n.Phase is PcDendePhase.Landing or PcDendePhase.ReturnLanding)))throw new InvalidDataException("Invalid Dende takeoff/landing.");
        if(restored?Enumerable.Range(0,128).Any(f=>s.StoryFlags.Contains("quest:"+f)!=(f is 25 or 26 or 27||f==29&&s.StoryFlags.Contains("quest:152"))):!s.StoryFlags.SetEquals(n.OriginalFlags))throw new InvalidDataException("Invalid Dende field quest reset.");
        var x=restored?1136:1920;var y=restored?2672:888;var segments=d.Dende.Routes[restored?1:0];var after=restored?n.Phase>=PcDendePhase.ReturnLanding:n.Phase>=PcDendePhase.Landing;
        void Add(PcFlightSegment seg,int steps){if(seg.Direction<2)y+=(seg.Direction==0?1:-1)*seg.Speed*steps;else x+=(seg.Direction==3?1:-1)*seg.Speed*steps;}
        if(after)foreach(var seg in segments)Add(seg,seg.Duration-1);
        else if(n.Route is{} f)
        {
            if(f.Stage is <0 or >2||f.Segment<0||f.Segment>segments.Length||f.Stage==0&&(f.Segment!=0||f.Remaining!=0)||f.Stage==2&&(f.Segment==0||f.Remaining<1||f.Remaining>segments[f.Segment-1].Duration)||f.Stage==1&&f.Remaining!=0)throw new InvalidDataException("Invalid Dende route cursor.");
            for(var i=0;i<f.Segment;i++)Add(segments[i],i==f.Segment-1&&f.Stage==2?segments[i].Duration-f.Remaining:segments[i].Duration-1);
        }
        var beforeField=n.Phase<PcDendePhase.FieldFadeIn;
        if(s.Map!=(beforeField?11:restored?22:16)||s.X!=(beforeField?896:x)||s.Y!=(beforeField?1144:y))throw new InvalidDataException("Invalid Dende location.");
        var message=n.Phase switch{PcDendePhase.Caption=>136,PcDendePhase.Talk=>s.StoryFlags.Contains("quest:33")?s.StoryFlags.Contains("quest:7")?313:311:s.StoryFlags.Contains("quest:7")?312:250,PcDendePhase.Spot=>251,PcDendePhase.Gift=>94,_=>0};
        if(message==0?s.Dialogue is not null:s.Dialogue is not{} dialog||dialog.Script!=message||dialog.Choice is not null||dialog.UnportedEvent is not null||dialog.WaitTicks!=0)throw new InvalidDataException("Invalid Dende dialogue.");
        if(s.Dialogue is{} q)
        {
            var value=message==311?53:message==94?n.RewardItem??15:message==313?15:(int?)null;var kind=message==94?"item":value is not null?"actor":null;
            if(q.SourceValue!=value||q.SourceKind!=kind||q.TargetValue is not null||q.Npc is not null||message!=94&&(q.PendingGift is not null||q.StopBeforeOperation is not null)||message==94&&(q.Operation!=1||q.PendingGift!=(n.RewardItem??15)||q.StopBeforeOperation!=2))throw new InvalidDataException("Invalid Dende receipt/name context.");
        }
    }
}
