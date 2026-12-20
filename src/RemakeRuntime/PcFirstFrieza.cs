namespace DbzLotss.RemakeRuntime;

public sealed class PcFirstFriezaData
{
    public long[] ArrivalPower { get; set; }=[];
    public string[] FusionFrames { get; set; }=[];
    public PcNailFusionFilmData? FusionFilm
    {
        get => deferredFusionFilm?.Value ?? storedFusionFilm;
        set { deferredFusionFilm = null; storedFusionFilm = value; }
    }
    private PcNailFusionFilmData? storedFusionFilm;
    internal Lazy<PcNailFusionFilmData>? deferredFusionFilm;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcFirstFriezaTransformFilmData? TransformationFilm
    {
        get => deferredTransformationFilm?.Value ?? storedTransformationFilm;
        set { deferredTransformationFilm = null; storedTransformationFilm = value; }
    }
    private PcFirstFriezaTransformFilmData? storedTransformationFilm;
    internal Lazy<PcFirstFriezaTransformFilmData>? deferredTransformationFilm;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcMap24FilmData? Map24Film
    {
        get => deferredMap24Film?.Value ?? storedMap24Film;
        set { deferredMap24Film = null; storedMap24Film = value; }
    }
    private PcMap24FilmData? storedMap24Film;
    internal Lazy<PcMap24FilmData>? deferredMap24Film;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNamekFusionFilmData? NamekFusionFilm
    {
        get => deferredNamekFusionFilm?.Value ?? storedNamekFusionFilm;
        set { deferredNamekFusionFilm = null; storedNamekFusionFilm = value; }
    }
    private PcNamekFusionFilmData? storedNamekFusionFilm;
    internal Lazy<PcNamekFusionFilmData>? deferredNamekFusionFilm;
}
public sealed class PcFirstFriezaField
{
    public int[] WaitingOrder { get; set; }=[];
    public int[] ReviveOrder { get; set; }=[];
    public int OriginX { get; set; }
    public int OriginY { get; set; }
    public PcFighter? Opponent { get; set; }
    public bool Arrived { get; set; }
    public bool Fused { get; set; }
    public long FusionPower { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool EarlyFormVictory { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool TimedEncounter { get; set; }
}
public enum PcFirstFriezaPhase { Battle,CaptionFadeOut,CaptionFadeIn,Caption,CaptionExit,ArrivalFade,ArrivalDialogue,Warning,FusionDialogue,BeforeFusion,Blink,FusionFadeOut,Fusion,FusionReturn,PowerDialogue,ResumeFadeOut,ResumeCaptionFadeIn,ResumeCaption,ResumeCaptionExit,ResumeFieldFade,Meeting,BeforeMeetingBattle,NextBattleRequest,EarlyVictoryRequest,PostFusionBattle,EarlyTransformDialogue,EarlyTransformAnnouncement,EarlyTransformPlayback,TimedIntro }
public sealed class PcFirstFriezaState
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcTransformationState? Transformation { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcFriezaCombatState? Combat { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public byte FusionCadence { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int FusionClockOffset { get; set; }
    public PcFirstFriezaPhase Phase { get; set; }
    public int Timer { get; set; }
    public int Frame { get; set; }
    public bool BlinkHidden { get; set; }
}
public sealed partial class PcSession
{
    private bool FirstFriezaNeedsTicks
    {
        get
        {
            if(State.Story?.Frieza is not{} n||State.Dialogue is not null)return false;
            if(n.Phase is PcFirstFriezaPhase.NextBattleRequest or PcFirstFriezaPhase.EarlyVictoryRequest)return true;
            if(n.Combat is not null)return FriezaCombatNeedsTicks;
            return n.Phase is not(PcFirstFriezaPhase.Battle or PcFirstFriezaPhase.Caption or PcFirstFriezaPhase.ArrivalDialogue or PcFirstFriezaPhase.Warning or PcFirstFriezaPhase.FusionDialogue or PcFirstFriezaPhase.PowerDialogue or PcFirstFriezaPhase.ResumeCaption or PcFirstFriezaPhase.Meeting or PcFirstFriezaPhase.EarlyVictoryRequest);
        }
    }

    private void BeginFirstFrieza()
    {
        if(State.Map!=22||State.RoomDoor is not null||State.Flying||QuestFlag(29)||State.FirstFriezaField is not null)throw new InvalidOperationException("No first Frieza contact.");
        InitializeFirstFriezaField();State.PendingFieldScript=null;
        QuestFlag(26,false);QuestFlag(27,false);QuestFlag(29,true);
        State.Story=new(){Stage=PcStoryStage.NamekFirstFrieza,Frieza=new()};BeginBattleCore(83);
    }
    private void InitializeFirstFriezaField()
    {
        var waiting=State.Party.Where(p=>p.ToRecord(Data).SlotFlags>=192).Select(p=>p.RosterIdentity??p.Curve!.Value).ToArray();
        var revive=State.StoredParty.Where(p=>p.Curve is >=3 and <=7&&p.ToRecord(Data).SlotFlags<192).OrderBy(p=>p.Curve).Select(p=>p.Curve!.Value).ToArray();
        if(!State.StoredParty.Any(p=>p.Curve==2))throw new InvalidOperationException("Piccolo's earned stored record is required.");
        State.FirstFriezaField=new(){WaitingOrder=waiting,ReviveOrder=revive,OriginX=State.X,OriginY=State.Y};
    }
    private void TryFirstFriezaRound()
    {
        if(State.Story?.Frieza is not{Phase:PcFirstFriezaPhase.Battle} n||State.Phase!=PcPhase.Battle||State.Battle is not{Round:>=2} b||b.EventCursor!=b.Events.Count)return;
        // 03:FD25 checks C40!=0 and excludes Game Over. It does not inspect HP.
        // The item arrival can finish this round too. Retire its temporary
        // helper before clearing combat and later storing the waiting roster.
        RestoreBattlePower();RemoveVegetaSupport(b);foreach(var p in State.Party)p.BattleDefense=null;
        State.FirstFriezaField!.Opponent=CloneFighter(b.Enemies.Single());State.Battle=null;State.Phase=PcPhase.Field;
        n.Phase=PcFirstFriezaPhase.CaptionFadeOut;State.Story.Scene=new(){Kind=PcEarlySceneKind.NamekFirstFrieza};
    }
    private void RetainFirstFriezaEarlyVictory()
    {
        var n=State.Story!.Frieza!;n.Transformation=PrepareTransformation(State.Battle!,53);RestoreBattlePower();RemoveVegetaSupport(State.Battle!);foreach(var p in State.Party)p.BattleDefense=null;State.FirstFriezaField!.Opponent=CloneFighter(State.Battle!.Enemies.Single());
        State.Battle=null;State.Phase=PcPhase.Field;n.Phase=PcFirstFriezaPhase.EarlyVictoryRequest;State.Story.Scene=new(){Kind=PcEarlySceneKind.NamekFirstFrieza};
        // Retain the pre-reward save boundary; the next named tick grants
        // the ordinary first-form XP and resumes the original transformation.
    }
    private void BeginNailFusion(int script)
    {
        if(script==55&&TryPreArrivalNailWarning())return;
        if(State.FirstFriezaField is not{Arrived:true}||State.Map!=22||State.Flying)throw new InvalidOperationException("Piccolo's returned field is required.");
        var piccolo=State.Party.Any(p=>p.ToRecord(Data).SlotFlags>=128&&(p.RosterIdentity??p.Curve)==2);
        if(piccolo)QuestFlag(1,true);State.PendingFieldScript=null;
        var phase=script==57?PcFirstFriezaPhase.Meeting:QuestFlag(1)?PcFirstFriezaPhase.FusionDialogue:PcFirstFriezaPhase.Warning;
        State.Story=new(){Stage=PcStoryStage.NamekFirstFrieza,Frieza=new(){Phase=phase},Scene=new(){Kind=PcEarlySceneKind.NamekFirstFrieza}};
        StartMessage(script==57?258:phase==PcFirstFriezaPhase.Warning?253:254);
    }
    private void TickFirstFrieza()
    {
        var n=State.Story!.Frieza!;if(TickNailFusionFilm())return;if(n.Phase==PcFirstFriezaPhase.TimedIntro){TickTimedFriezaIntro();return;}if(n.Phase==PcFirstFriezaPhase.EarlyTransformPlayback){if(TickTransformation())FinishEarlyFirstFriezaTransformation();return;}if(n.Phase==PcFirstFriezaPhase.EarlyVictoryRequest){TickEarlyFirstFriezaVictory();return;}if(n.Phase==PcFirstFriezaPhase.NextBattleRequest){BeginFriezaCombat();return;}if(n.Combat is not null){TickFriezaCombat();return;}State.Ticks++;
        void Next(PcFirstFriezaPhase phase){n.Phase=phase;n.Timer=0;}
        bool Wait(int ticks)=>++n.Timer==ticks;
        switch(n.Phase)
        {
            case PcFirstFriezaPhase.CaptionFadeOut:if(Wait(33))Next(PcFirstFriezaPhase.CaptionFadeIn);break;
            case PcFirstFriezaPhase.CaptionFadeIn:if(Wait(33)){Next(PcFirstFriezaPhase.Caption);StartMessage(134);}break;
            case PcFirstFriezaPhase.CaptionExit:if(Wait(33)){State.Flying=false;State.FlightMotion=null;State.FastFlightTick=null;State.X=2240;State.Y=1256;State.Facing=0;State.WorldPlayerGroup=2;Next(PcFirstFriezaPhase.ArrivalFade);}break;
            case PcFirstFriezaPhase.ArrivalFade:if(Wait(33)){Next(PcFirstFriezaPhase.ArrivalDialogue);StartMessage(257);}break;
            case PcFirstFriezaPhase.BeforeFusion:if(Wait(32))Next(PcFirstFriezaPhase.Blink);break;
            case PcFirstFriezaPhase.Blink:
                if(n.Timer>0&&(State.Ticks&4)==0)n.BlinkHidden=true;
                if(Wait(66)){n.BlinkHidden=false;QuestFlag(28,true);Next(PcFirstFriezaPhase.FusionFadeOut);}break;
            case PcFirstFriezaPhase.FusionFadeOut:if(Wait(33))Next(PcFirstFriezaPhase.Fusion);break;
            case PcFirstFriezaPhase.Fusion:if(++n.Frame==Data.FirstFrieza.FusionFrames.Length)Next(PcFirstFriezaPhase.FusionReturn);break;
            case PcFirstFriezaPhase.FusionReturn:if(Wait(33)){Next(PcFirstFriezaPhase.PowerDialogue);StartMessage(255);}break;
            case PcFirstFriezaPhase.ResumeFadeOut:if(Wait(33))Next(PcFirstFriezaPhase.ResumeCaptionFadeIn);break;
            case PcFirstFriezaPhase.ResumeCaptionFadeIn:if(Wait(33)){Next(PcFirstFriezaPhase.ResumeCaption);StartMessage(256);}break;
            case PcFirstFriezaPhase.ResumeCaptionExit:
                if(Wait(33)){State.X=576;State.Y=648;State.Facing=0;State.WorldPlayerGroup=1;Next(PcFirstFriezaPhase.ResumeFieldFade);}break;
            case PcFirstFriezaPhase.ResumeFieldFade:if(Wait(33))PrepareNextFriezaBattle();break;
            case PcFirstFriezaPhase.BeforeMeetingBattle:if(Wait(32))PrepareNextFriezaBattle();break;
            default:throw new InvalidOperationException("No timed first-Frieza phase.");
        }
    }
    private void ContinueFirstFriezaDialogue()
    {
        var n=State.Story!.Frieza!;if(n.Combat is not null){ContinueFriezaCombatDialogue();return;}if(n.Phase is PcFirstFriezaPhase.EarlyTransformDialogue or PcFirstFriezaPhase.EarlyTransformAnnouncement){ContinueEarlyFirstFriezaVictory();return;}n.Timer=0;
        switch(n.Phase)
        {
            case PcFirstFriezaPhase.Caption:n.Phase=PcFirstFriezaPhase.CaptionExit;break;
            case PcFirstFriezaPhase.ArrivalDialogue:RestorePiccoloArrival();break;
            case PcFirstFriezaPhase.Warning:State.Story=null;break;
            case PcFirstFriezaPhase.FusionDialogue:
                n.Phase=PcFirstFriezaPhase.BeforeFusion;
                if(Data.FirstFrieza.FusionFilm is not null){n.FusionCadence=1;State.Ticks++;}
                break;
            case PcFirstFriezaPhase.PowerDialogue:
                n.FusionCadence=0;n.FusionClockOffset=0;
                var p=State.Party.First(p=>(p.RosterIdentity??p.Curve)==2);GrantScriptedLevels(p,5);QuestFlag(1,false);
                var exclude=State.Party.Where(p=>p.ToRecord(Data).SlotFlags>=192&&(p.RosterIdentity??p.Curve)!=2).Select(p=>p.RosterIdentity??p.Curve!.Value).ToHashSet();
                StoreActiveParty();var field=State.FirstFriezaField!;field.Fused=true;field.FusionPower=p.Bp;
                State.Party=new[]{1,3,4,5,6,7,11}.Where(c=>!exclude.Contains(c)&&State.StoredParty.Any(p=>(p.RosterIdentity??p.Curve)==c&&p.ToRecord(Data).SlotFlags>=192)).Select(c=>CloneFighter(State.StoredParty.Single(p=>(p.RosterIdentity??p.Curve)==c))).ToList();
                if(State.Party.Count==0)throw new InvalidOperationException("No original waiting fighter can return.");
                QuestFlag(154,true);n.Phase=PcFirstFriezaPhase.ResumeFadeOut;break;
            case PcFirstFriezaPhase.ResumeCaption:n.Phase=PcFirstFriezaPhase.ResumeCaptionExit;break;
            case PcFirstFriezaPhase.Meeting:
                // Native36 saves the current ready order, puts Piccolo first,
                // then appends the original ready candidates in table order.
                StoreActiveParty();State.Party=new[]{2,1,3,4,5,6,7,11}.Where(c=>State.StoredParty.Any(p=>(p.RosterIdentity??p.Curve)==c&&p.ToRecord(Data).SlotFlags>=192)).Select(c=>CloneFighter(State.StoredParty.Single(p=>(p.RosterIdentity??p.Curve)==c))).ToList();
                n.Phase=PcFirstFriezaPhase.BeforeMeetingBattle;break;
            default:throw new InvalidOperationException("No first-Frieza dialogue continuation.");
        }
    }
    private void RestorePiccoloArrival()
    {
        State.Inventory=State.Inventory.Select(item=>{var attr=Data.Items.Single(i=>i.Id==item.Id).Attributes;return item with{Attributes=(byte)(attr|((attr&0xC0)==0x80?1:0))};}).ToList();
        var field=State.FirstFriezaField!;StoreActiveParty();var order=new[]{2}.Concat(field.ReviveOrder).ToArray();
        foreach(var c in order)
        {
            var p=State.StoredParty.Single(p=>(p.RosterIdentity??p.Curve)==c);p.Unavailable=false;p.BodyFlags=192;p.PowerCard=null;p.Kaioken=null;p.BattlePowerBackup=null;p.Hp=p.MaxHp;p.Ki=p.MaxKi;
        }
        State.Party=order.Select(c=>CloneFighter(State.StoredParty.Single(p=>(p.RosterIdentity??p.Curve)==c))).ToList();
        foreach(var p in State.Party){p.Status=0;p.StatusGate=0;p.ActionCursor=0;}
        // 03:C5BA's three-byte table replaces only the active leader's BP.
        State.Party[0].Bp=Data.FirstFrieza.ArrivalPower[State.Party[0].Level];field.Arrived=true;State.EncounterDelay=59;State.LastMovedTick=-1;State.Story=null;
    }
    private void PrepareNextFriezaBattle()
    {
        QuestFlag(26,true);QuestFlag(27,true);QuestFlag(25,false);
        State.Story!.Frieza!.Phase=PcFirstFriezaPhase.NextBattleRequest;State.Story.Frieza.Timer=0;
        // Source script3A's encounter53/background04 is retained explicitly.
        // TickStory resumes this request in the native two-form combat owner.
    }
    private static void ValidateFirstFrieza(PcSave s,PcGameData d)
    {
        var f=s.FirstFriezaField;if(f is null)return;
        var fieldMap=s.RoomDoor is{} room?d.Rooms.SingleOrDefault(r=>r.Door==room)?.ExteriorMap:s.Map;
        if(fieldMap!=22||s.NamekField is not null||s.PiccoloField is not null||s.GokuShipField is not null||f.WaitingOrder is null||f.WaitingOrder.Length is <1 or >9||f.WaitingOrder.Distinct().Count()!=f.WaitingOrder.Length||f.WaitingOrder.Any(c=>!s.StoredParty.Any(p=>(p.RosterIdentity??p.Curve)==c))||f.ReviveOrder is null||f.ReviveOrder.Any(c=>c is <3 or >7||!s.StoredParty.Any(p=>(p.RosterIdentity??p.Curve)==c))||!f.ReviveOrder.SequenceEqual(f.ReviveOrder.Distinct().Order())||!s.StoredParty.Any(p=>p.Curve==2)||f.FusionPower is <0 or >0xFFFFFF||!f.Fused&&f.FusionPower!=0)throw new InvalidDataException("Invalid first-Frieza field records.");
        if(f.OriginX<16||f.OriginY<16||f.OriginX>d.Map(22).Width-16||f.OriginY>d.Map(22).Height-16||f.Opponent is{} enemy&&!EnemyHasIdentity(enemy,f.EarlyFormVictory?54:53))throw new InvalidDataException("Invalid first-Frieza contact/opponent.");
        var n=s.Story?.Frieza;
        var early=n?.Phase is PcFirstFriezaPhase.EarlyVictoryRequest or PcFirstFriezaPhase.EarlyTransformDialogue or PcFirstFriezaPhase.EarlyTransformAnnouncement or PcFirstFriezaPhase.EarlyTransformPlayback;
        if(f.EarlyFormVictory&&(f.Opponent is null||early||n?.Phase==PcFirstFriezaPhase.Battle))throw new InvalidDataException("Invalid transformed first-contact Frieza history.");
        if(n is null)
        {if(s.Story is not null&&s.Story.Stage is not(PcStoryStage.FieldRecovery or PcStoryStage.FieldEscape or PcStoryStage.OptionalTraining)||!f.Arrived||s.WorldPlayerGroup!=2||f.Fused||!Enum.IsDefined(s.Phase)||(s.Phase==PcPhase.Field)!=(s.Battle is null)||s.PendingFieldScript is not null&&s.PendingFieldScript is not(55 or 57))throw new InvalidDataException("Invalid Piccolo free field.");return;}
        if(s.Story!.Stage!=PcStoryStage.NamekFirstFrieza||!Enum.IsDefined(n.Phase)||s.PendingFieldScript is not null||s.Story.RemainingTicks!=0)throw new InvalidDataException("Invalid first-Frieza story owner.");
        if(typeof(PcStoryState).GetProperties().Any(p=>p.Name is not(nameof(PcStoryState.Frieza) or nameof(PcStoryState.Scene) or nameof(PcStoryState.Stage) or nameof(PcStoryState.RemainingTicks))&&p.GetValue(s.Story) is not null))throw new InvalidDataException("Conflicting first-Frieza owners.");
        if(n.Phase==PcFirstFriezaPhase.TimedIntro){ValidateTimedFriezaIntro(s,d);return;}
        if(n.Phase==PcFirstFriezaPhase.PostFusionBattle&&n.Combat is null)throw new InvalidDataException("Missing Frieza combat owner.");
        if(n.Combat is not null){if(n.Combat.DrawingClockOffset!=0&&d.FirstFrieza.TransformationFilm is null&&d.FriezaReinforcementCinematic?.CompleteFilm is null)throw new InvalidDataException("Unsupported Frieza drawing clock.");ValidateFriezaReinforcement(s,d);ValidateFriezaCombat(s);return;}
        var battle=n.Phase==PcFirstFriezaPhase.Battle;
        if(battle?(s.Phase is not(PcPhase.Battle or PcPhase.Victory or PcPhase.Defeat)||s.Battle is not{Encounter:83} b||b.Round is <1 or >2||s.Story.Scene is not null):s.Phase!=PcPhase.Field||s.Battle is not null||s.Story.Scene is not{Kind:PcEarlySceneKind.NamekFirstFrieza,Frames:0,Step:0,Timer:0,PlayerX:0,PlayerY:0,Takeoff:0,ExitFadeTicks:0,Departure:null} scene||scene.Actors.Count!=0)throw new InvalidDataException("Invalid first-Frieza battle/display.");
        if((n.Phase==PcFirstFriezaPhase.Battle)!=(f.Opponent is null)||n.Phase==PcFirstFriezaPhase.Battle&&f.Arrived||n.Phase is >=PcFirstFriezaPhase.CaptionFadeOut and <=PcFirstFriezaPhase.ArrivalDialogue&&f.Arrived||battle&&s.Phase==PcPhase.Battle&&s.Battle!.Round==2&&s.Battle.EventCursor==s.Battle.Events.Count)throw new InvalidDataException("Invalid first-Frieza round handoff.");
        if((n.Phase<=PcFirstFriezaPhase.CaptionExit||early)&&(s.X!=f.OriginX||s.Y!=f.OriginY)||n.Phase is PcFirstFriezaPhase.ArrivalFade or PcFirstFriezaPhase.ArrivalDialogue&&(s.X!=2240||s.Y!=1256||s.WorldPlayerGroup!=2))throw new InvalidDataException("Invalid first-Frieza field placement.");
        if(n.FusionCadence>1||n.FusionClockOffset is < -1024 or >0||
            n.FusionCadence==0&&n.FusionClockOffset!=0||
            n.FusionCadence==1&&(d.FirstFrieza.FusionFilm is null||n.Phase is not
                (PcFirstFriezaPhase.BeforeFusion or PcFirstFriezaPhase.Blink or PcFirstFriezaPhase.FusionFadeOut or
                 PcFirstFriezaPhase.Fusion or PcFirstFriezaPhase.FusionReturn or PcFirstFriezaPhase.PowerDialogue)))
            throw new InvalidDataException("Invalid Nail fusion presentation cadence.");
        var fusionFrames=n.FusionCadence==1&&n.Phase is(PcFirstFriezaPhase.Fusion or PcFirstFriezaPhase.FusionReturn)?d.FirstFrieza.FusionFilm!.Frames.Length:d.FirstFrieza.FusionFrames.Length;
        if(n.Phase==PcFirstFriezaPhase.NextBattleRequest&&(n.Frame!=(f.Fused?d.FirstFrieza.FusionFrames.Length:0)||f.Fused&&(s.X!=576||s.Y!=648||s.WorldPlayerGroup!=1)))throw new InvalidDataException("Invalid following Frieza request.");
        if(early&&n.Frame!=0||s.Flying&&!f.TimedEncounter||n.Frame<0||n.Frame>fusionFrames||n.Phase<PcFirstFriezaPhase.Fusion&&n.Frame!=0||n.Phase==PcFirstFriezaPhase.Fusion&&n.Frame==fusionFrames||n.Phase is >=PcFirstFriezaPhase.FusionReturn and <=PcFirstFriezaPhase.ResumeFieldFade&&n.Frame!=fusionFrames||n.BlinkHidden&&n.Phase!=PcFirstFriezaPhase.Blink)throw new InvalidDataException("Invalid fusion effect cursor.");
        var limit=n.Phase switch{PcFirstFriezaPhase.BeforeFusion or PcFirstFriezaPhase.BeforeMeetingBattle=>32,PcFirstFriezaPhase.Blink=>66,PcFirstFriezaPhase.CaptionFadeOut or PcFirstFriezaPhase.CaptionFadeIn or PcFirstFriezaPhase.CaptionExit or PcFirstFriezaPhase.ArrivalFade or PcFirstFriezaPhase.FusionFadeOut or PcFirstFriezaPhase.FusionReturn or PcFirstFriezaPhase.ResumeFadeOut or PcFirstFriezaPhase.ResumeCaptionFadeIn or PcFirstFriezaPhase.ResumeCaptionExit or PcFirstFriezaPhase.ResumeFieldFade=>33,_=>1};
        if(n.FusionCadence==1)limit=n.Phase switch{PcFirstFriezaPhase.BeforeFusion=>48,PcFirstFriezaPhase.Blink=>68,PcFirstFriezaPhase.FusionFadeOut=>5,PcFirstFriezaPhase.FusionReturn=>d.FirstFrieza.FusionFilm!.ReturnBrightness.Length,_=>limit};
        if(n.Timer<0||n.Timer>=limit)throw new InvalidDataException("Invalid first-Frieza clock.");
        var message=n.Phase switch{PcFirstFriezaPhase.Caption=>134,PcFirstFriezaPhase.ArrivalDialogue=>257,PcFirstFriezaPhase.Warning=>253,PcFirstFriezaPhase.FusionDialogue=>254,PcFirstFriezaPhase.PowerDialogue=>255,PcFirstFriezaPhase.ResumeCaption=>256,PcFirstFriezaPhase.Meeting=>258,PcFirstFriezaPhase.EarlyTransformDialogue=>65536+248,PcFirstFriezaPhase.EarlyTransformAnnouncement=>65536+61,_=>0};
        if(message==0?s.Dialogue is not null:s.Dialogue is not{} q||q.Script!=message||q.SourceValue!=(message>65536?53:(int?)null)||q.SourceKind!=(message>65536?"actor":null)||q.TargetValue is not null||q.Npc is not null||q.PendingGift is not null||q.Choice is not null||q.WaitTicks!=0||q.UnportedEvent is not null||q.StopBeforeOperation is not null)throw new InvalidDataException("Invalid first-Frieza dialogue.");
        if(!f.Arrived&&n.Phase>PcFirstFriezaPhase.ArrivalDialogue&&!early||f.Fused!=(n.Phase is >=PcFirstFriezaPhase.ResumeFadeOut and <=PcFirstFriezaPhase.ResumeFieldFade||n.Phase==PcFirstFriezaPhase.NextBattleRequest&&f.Fused))throw new InvalidDataException("Invalid first-Frieza roster transition.");
    }
}
