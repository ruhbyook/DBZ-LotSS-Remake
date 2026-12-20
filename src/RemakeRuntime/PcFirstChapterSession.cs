namespace DbzLotss.RemakeRuntime;

// Named PC chapter owners, not an interpreter for the cartridge script bank.
public enum PcStoryStage
{
    PopoIntroduction, PopoBeforeFadeWait, PopoFade, PopoAfterFadeWait,
    PopoStepBack, PopoBattle, PopoReward,
    RaditzBattle, RaditzVictoryBoundary, RaditzAftermath,
    PiccoloPreparation, PiccoloBattle, PiccoloReward, PiccoloFarewell, PiccoloVictoryCaption, PiccoloVictoryBoundary, TrainingJourney,
    KingKaiIntroduction, KingKaiRefusal, KingKaiInstructions, KingKaiTraining, KingKaiDuelOffer, KingKaiDuel, KingKaiDeparture, KingKaiDepartureBoundary, EarthReturn, GokuArrival, EarthRecruitment, SaiyanCampaign, NamekJourney, NamekSurvivors, NamekVillage, NamekChild, NamekCaveBoulder, NamekCaveBall, NamekCui, NamekDodoria, NamekGokuShip, NamekGravitySetup, NamekPiccoloInterlude, NamekVegetaCutaway, NamekFieldReturn, NamekCaveQuest, NamekFairy, NamekBobo, NamekGuru, NamekZarbon, NamekTrainingReturn, NamekGinyuArrival, NamekGinyuField, NamekGinyuDuo, NamekGokuCapsule, NamekGinyuSolo, NamekGinyuParty, NamekCopyFrieza, NamekSummoning, NamekNail, NamekDende, NamekFirstFrieza, NamekMap24, NamekFusion, NamekGuards, NamekChase, NamekThirdFrieza, NamekFinalFrieza, FieldRecovery, FieldEscape, Opening, FieldSearch, NamekCardExchange, OptionalTraining, NamekHealingTank, NamekWarriors, CaveGuard, RaditzReady, NailDouble
}
public sealed class PcStoryState
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcCaveGuardState? CaveGuard {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNailDoubleState? NailDouble {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNamekWarriorState? Warriors {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcHealingTankState? HealingTank { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcOptionalTraining? OptionalTraining { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNamekCardExchange? CardExchange { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcOpeningState? Opening { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcSearchState? Search { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcFieldEscape? Escape { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcFieldRecovery? Recovery { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcCopyFriezaState? CopyFrieza { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcSummoningState? Summoning { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNailState? Nail { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcDendeState? Dende { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcFirstFriezaState? Frieza { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcMap24State? Map24 { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNamekFusionState? NamekFusion { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNamekGuardState? Guards { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNamekChaseState? Chase { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcThirdFriezaState? ThirdFrieza { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcFinalFriezaState? FinalFrieza { get; set; }
    public PcGinyuPartyState? GinyuParty { get; set; }
    public PcGinyuSoloState? GinyuSolo { get; set; }
    public PcGokuCapsuleState? GokuCapsule { get; set; }
    public PcGinyuDuoState? GinyuDuo { get; set; }
    public PcGinyuFieldState? GinyuField { get; set; }
    public PcGinyuArrivalState? GinyuArrival { get; set; }
    public PcTrainingReturnState? TrainingReturn { get; set; }
    public PcZarbonState? Zarbon { get; set; }
    public PcGuruState? Guru { get; set; }
    public PcNamekBoboState? Bobo { get; set; }
    public PcNamekFairyState? Fairy { get; set; }
    public PcNamekCaveQuestState? CaveQuest { get; set; }
    public PcNamekFieldReturnState? FieldReturn { get; set; }
    public PcNamekCutawayState? Cutaway { get; set; }
    public PcNamekPiccoloState? Piccolo { get; set; }
    public PcGravitySetupState? Gravity { get; set; }
    public PcGokuShipState? GokuShip { get; set; }
    public PcNamekDodoriaState? Dodoria { get; set; }
    public PcNamekCuiState? Cui { get; set; }
    public PcNamekChildState? Child { get; set; }
    public PcNamekVillageState? Village { get; set; }
    public PcNamekSurvivorState? Survivors { get; set; }
    public PcNamekJourneyState? Namek { get; set; }
    public PcSaiyanState? Saiyan { get; set; }
    public PcRecruitmentState? Recruitment { get; set; }
    public PcEarlySceneState? Scene { get; set; }
    public PcStoryStage Stage { get; set; }
    public int RemainingTicks { get; set; }
}

public sealed partial class PcSession
{
    public bool StoryNeedsTicks => State.Phase == PcPhase.Field && (IslandBattleNeedsTicks || NailDoubleNeedsTicks || CaveGuardNeedsTicks || HealingTankNeedsTicks || OpeningActive || NativeKiTrainingActive || KiExerciseNeedsTicks || CardExchangeNeedsTicks || SearchNeedsTicks || State.Story?.Stage is PcStoryStage.FieldRecovery or PcStoryStage.FieldEscape || LateGokuMovieActive || TransformationActive || FinalFriezaNeedsTicks || NamekChaseNeedsTicks || NamekGuardsNeedsTicks || NamekFusionNeedsTicks || Map24NeedsTicks || FirstFriezaNeedsTicks || DendeNeedsTicks || NailNeedsTicks || PendingSummoning || SummoningNeedsTicks || CopyFriezaNeedsTicks || GinyuVictoryNeedsTicks || GinyuSoloNeedsTicks || GokuCapsuleNeedsTicks || GinyuDuoNeedsTicks || GinyuFieldNeedsTicks || GinyuArrivalNeedsTicks || TrainingReturnNeedsTicks || ZarbonNeedsTicks || GuruNeedsTicks || BoboNeedsTicks || FairyNeedsTicks || NamekFieldReturnNeedsTicks || NamekCutawayNeedsTicks || NamekPiccoloNeedsTicks || GravityNeedsTicks || GokuShipNeedsTicks || DodoriaNeedsTicks || CuiNeedsTicks || NamekCaveBoulderActive || NamekChildNeedsTicks || VillageNeedsTicks || NamekSurvivorNeedsTicks || NamekJourneyNeedsTicks || SaiyanNeedsTicks || GokuArrivalNeedsTicks || EarthReturnNeedsTicks || TrainingJourneyNeedsTicks || State.Dialogue is null &&
        (State.Story?.Stage is PcStoryStage.RaditzAftermath or PcStoryStage.PiccoloPreparation || State.Story?.Stage is PcStoryStage.PopoBeforeFadeWait or PcStoryStage.PopoFade or
            PcStoryStage.PopoAfterFadeWait or PcStoryStage.PopoStepBack));

    private void StartPendingStory(bool resumeOriginal = false)
    {
        if (State.Story is not null || State.Dialogue is not null || State.Phase != PcPhase.Field) return;
        if(State.PiccoloField is not null&&State.PendingFieldScript!=76)return;
        if (!resumeOriginal && TryCampaignEdit()) return;
        if(State.PendingFieldScript==64&&State.Map==24&&State.LateFriezaField is not null){BeginFinalFrieza();return;}
        if(State.PendingFieldScript==63&&State.Map==24&&State.ChaseField?.FollowingRequested==true){BeginThirdFrieza();return;}
        if(State.PendingFieldScript is 61 or 63&&State.Map==24&&State.ChaseField?.FollowingRequested!=true){BeginNamekChase();return;}
        if(State.PendingFieldScript==62&&State.Map==24){BeginNamekGuards();return;}
        if(State.PendingFieldScript==60&&State.Map==24){BeginNamekFusion();return;}
        if(State.PendingFieldScript==66&&State.Map==22){BeginTimedFrieza();return;}
        if(State.PendingFieldScript==54&&State.Map==22){BeginFirstFrieza();return;}
        if(State.PendingFieldScript is 55 or 57&&State.Map==22){BeginNailFusion(State.PendingFieldScript.Value);return;}
        if(State.PendingFieldScript==52&&State.Map==16&&State.RoomDoor is null){BeginSummoningPrelude();return;}
        if(State.PendingFieldScript==51&&State.Map==17&&State.RoomDoor is null){BeginCopyFrieza();return;}
        if(State.PendingFieldScript==50&&State.Map==16&&State.RoomDoor is null){BeginGokuCapsule(50);return;}
        if(State.PendingFieldScript==49&&State.Map==16&&State.RoomDoor is null){BeginGinyuChase();return;}
        if(State.PendingFieldScript==48&&State.Map==16&&State.RoomDoor is null){BeginGinyuDuo();return;}
        if(State.PendingFieldScript==46&&State.Map==11&&State.RoomDoor is null){BeginZarbon();return;}
        if(State.PendingFieldScript is 44 or 81&&State.Map==11&&State.RoomDoor is null||State.PendingFieldScript==42&&State.RoomDoor==63||State.PendingFieldScript is 43 or 45&&State.RoomDoor==50){BeginGuruRequest();return;}
        if(State.PendingFieldScript==40&&State.Map==15){BeginNamekBobo();return;}
        if(State.PendingFieldScript is 31 or 32&&State.Map==12){BeginNamekFairy();return;}
        if(State.PendingFieldScript==65&&State.RoomDoor==62){BeginCardExchange();return;}
        if(State.PendingFieldScript==29&&State.Map==11||State.PendingFieldScript is >=33 and <=39&&State.Map==State.PendingFieldScript+2){BeginNamekCaveQuest();return;}
        if (State.PendingFieldScript == 76) { StartPiccoloInterludeTalk(); return; }
        if (State.PendingFieldScript == 69) { BeginGravitySetup(); return; }
        if (State.PendingFieldScript == 26) { BeginNamekDodoria(); return; }
        if (State.PendingFieldScript == 25) { BeginNamekCui(); return; }
        if (State.PendingFieldScript == 23&&State.Map==9&&State.RoomDoor is null) { BeginCuiContact(); return; }
        if (State.PendingFieldScript == 24) { BeginNamekCaveBall(); return; }
        if (State.PendingFieldScript == 22) { BeginNamekVillage(); return; }
        if(State.PendingFieldScript==3&&CaveGuardContact()){BeginCaveGuard();return;}
        if(State.PendingFieldScript==20&&NamekWarriorContact() is{} warriors){BeginNamekWarriors(warriors);return;}
        if (State.PendingFieldScript == 21) { BeginNamekSurvivors(); return; }
        if (State.PendingFieldScript == 73) { StartSaiyanContact(); return; }
        if (State.PendingFieldScript == 17) { StartSaiyanIntroduction(); return; }
        if (State.PendingFieldScript == 10) { StartGokuArrival(); return; }
        if (State.PendingFieldScript is >=6 and <=9) { StartEarthRecruitment(State.PendingFieldScript.Value); return; }
        if (State.PendingFieldScript == 67) { StartKingKai(); return; }
        if (State.PendingFieldScript == 4) { StartPiccoloTraining(); return; }
        if (State.PendingFieldScript == 41 && State.Map == 34 && State.RoomDoor is null) { BeginNailDouble(); return; }
        if (State.PendingFieldScript == 2) { BeginRaditzLevelEvent(); return; }
        if (State.PendingFieldScript == 0)
        {
            if (State.RoomDoor != 4) throw new InvalidOperationException("Popo's ambush requires his room.");
            State.PendingFieldScript = null;
            State.Story = new() { Stage = PcStoryStage.PopoIntroduction };
            StartMessage(0x18);
        }
        else if (State.PendingFieldScript == 1)
        {
            if (State.RoomDoor is not null) throw new InvalidOperationException("Raditz contact requires the outdoor field.");
            State.PendingFieldScript = null;
            State.Story = new() { Stage = PcStoryStage.RaditzBattle };
            BeginBattleCore(5);
            if(Data.BattleUi?.RaditzDialogue is not null)
            {State.Battle!.RaditzStoryDialogue=true;BeginRaditzOpening();}
        }
    }

    private void ContinueStoryAfterDialogue()
    {
        var story = State.Story;
        if (story?.Stage == PcStoryStage.NailDouble) { ContinueNailDoubleDialogue(); return; }
        if (story?.Stage == PcStoryStage.RaditzReady) { ContinueRaditzLevelEvent(); return; }
        if(story?.Stage==PcStoryStage.CaveGuard){ContinueCaveGuardDialogue();return;}
        if(story?.Stage==PcStoryStage.OptionalTraining){ContinueOptionalTrainingDialogue();return;}
        if(story?.Stage==PcStoryStage.NamekCardExchange){ContinueCardExchange();return;}
        if(story?.Stage==PcStoryStage.FieldSearch){ContinueSearchDialogue();return;}
        if (story?.Stage == PcStoryStage.PopoIntroduction)
        {
            // 06:D1B3..D1B8: hide defeated/vanishing Saibamen, then wait16.
            QuestFlag(3, true); story.Stage = PcStoryStage.PopoBeforeFadeWait; story.RemainingTicks = 16;
        }
        else if (story?.Stage == PcStoryStage.PopoReward) State.Story = null;
        else if (story?.Stage == PcStoryStage.RaditzAftermath) ContinueEarlySceneDialogue();
        else if(story?.Stage==PcStoryStage.NamekFinalFrieza)ContinueFinalFriezaDialogue();
        else if(story?.Stage==PcStoryStage.NamekThirdFrieza)ContinueThirdFriezaDialogue();
        else if(story?.Stage==PcStoryStage.NamekChase)ContinueNamekChaseDialogue();
        else if(story?.Stage==PcStoryStage.NamekGuards)ContinueNamekGuardDialogue();
        else if(story?.Stage==PcStoryStage.NamekFusion)ContinueNamekFusionDialogue();
        else if(story?.Stage==PcStoryStage.NamekMap24)State.Story=null;
        else if(story?.Stage==PcStoryStage.NamekFirstFrieza)ContinueFirstFriezaDialogue();
        else if(story?.Stage==PcStoryStage.NamekDende)ContinueDendeDialogue();
        else if(story?.Stage==PcStoryStage.NamekNail)ContinueNailDialogue();
        else if(story?.Stage==PcStoryStage.NamekSummoning)ContinueSummoningPreludeDialogue();
        else if(story?.Stage==PcStoryStage.NamekCopyFrieza)ContinueCopyFriezaDialogue();
        else if(story?.Stage==PcStoryStage.NamekGinyuParty)ContinueGinyuPartyDialogue();
        else if(story?.Stage==PcStoryStage.NamekGokuCapsule)ContinueGokuCapsuleDialogue();
        else if(story?.Stage==PcStoryStage.NamekGinyuDuo)ContinueGinyuChaseDialogue();
        else if(story?.Stage==PcStoryStage.NamekGinyuField)ContinueGinyuFieldDialogue();
        else if(story?.Stage==PcStoryStage.NamekTrainingReturn)ContinueTrainingReturnDialogue();
        else if(story?.Stage==PcStoryStage.NamekZarbon)ContinueZarbonDialogue();
        else if(story?.Stage==PcStoryStage.NamekGuru)ContinueGuruDialogue();
        else if(story?.Stage==PcStoryStage.NamekFairy)ContinueNamekFairyDialogue();
        else if(story?.Stage==PcStoryStage.NamekCaveQuest)ContinueNamekCaveQuestDialogue();
        else if(story?.Stage==PcStoryStage.NamekFieldReturn)ContinueNamekFieldReturnDialogue();
        else if(story?.Stage==PcStoryStage.NamekVegetaCutaway)ContinueNamekCutawayDialogue();
        else if(story?.Stage==PcStoryStage.NamekPiccoloInterlude)ContinueNamekPiccoloDialogue();
        else if (story?.Stage == PcStoryStage.NamekGokuShip) ContinueGokuShipDialogue();
        else if (story?.Stage == PcStoryStage.NamekDodoria) ContinueNamekDodoriaDialogue();
        else if (story?.Stage == PcStoryStage.NamekCui) ContinueNamekCuiDialogue();
        else if (story?.Stage == PcStoryStage.NamekCaveBall) State.Story=null;
        else if (story?.Stage == PcStoryStage.NamekChild) ContinueNamekChildDialogue();
        else if (story?.Stage == PcStoryStage.NamekVillage) ContinueNamekVillageDialogue();
        else if (story?.Stage == PcStoryStage.NamekSurvivors) ContinueNamekSurvivorDialogue();
        else if (story?.Stage == PcStoryStage.NamekJourney) ContinueNamekJourneyDialogue();
        else if (story?.Stage == PcStoryStage.SaiyanCampaign) ContinueSaiyanDialogue();
        else if (story?.Stage == PcStoryStage.GokuArrival) ContinueGokuArrivalDialogue();
        else if (story?.Stage == PcStoryStage.EarthRecruitment) ContinueRecruitmentDialogue();
        else if (story?.Stage == PcStoryStage.EarthReturn) ContinueEarthReturnDialogue();
        else if (story?.Stage >= PcStoryStage.KingKaiIntroduction) ContinueKingKaiDialogue();
        else if (story?.Stage == PcStoryStage.TrainingJourney) ContinueTrainingJourneyDialogue();
        else if (story is not null) ContinuePiccoloDialogue();
    }

    public void TickStory()
    {
        if(NailDoubleNeedsTicks){TickNailDouble();return;}
        if(CaveGuardNeedsTicks){TickCaveGuard();return;}
        if(NativeKiTrainingActive){TickNativeKiTraining();return;}
        if(KiExerciseNeedsTicks){TickKiTraining();return;}
        if(CardExchangeNeedsTicks){TickCardExchange();return;}
        if(State.Story?.Search?.Effect is not null){TickSearchEffect();return;}
        if(HealingTankNeedsTicks){TickHealingTank();return;}
        if(OpeningActive){TickOpening();return;}
        if(State.Story?.Stage==PcStoryStage.FieldEscape){TickFieldEscape();return;}
        if(State.Story?.Stage==PcStoryStage.FieldRecovery){TickFieldRecovery();return;}
        if (!StoryNeedsTicks) throw new InvalidOperationException("No timed field story is active.");
        if(TickIslandBattle())return;
        if(LateGokuMovieActive){TickLateGokuMovie();return;}
        if(DendeDeathActive){TickDendeDeath();return;}
        if(State.Story?.ThirdFrieza is{Phase:PcThirdFriezaPhase.TransformPlayback}){if(TickTransformation())FinishThirdFriezaTransformation();return;}
        if(EndingNeedsTicks){TickEnding();return;}
        if(State.Story?.Stage==PcStoryStage.NamekFinalFrieza){TickFinalFrieza();return;}
        if(State.Story?.Stage==PcStoryStage.NamekChase){TickNamekChase();return;}
        if(State.Story?.Stage==PcStoryStage.NamekGuards){TickNamekGuards();return;}
        if(State.Story?.Stage==PcStoryStage.NamekFusion){TickNamekFusion();return;}
        if(State.Story?.Stage==PcStoryStage.NamekMap24){TickMap24();return;}
        if(State.Story?.Stage==PcStoryStage.NamekFirstFrieza){TickFirstFrieza();return;}
        if(PendingDende||State.Story?.Stage==PcStoryStage.NamekDende){TickDendeStory();return;}
        if(PendingNail||State.Story?.Stage==PcStoryStage.NamekNail){TickNailStory();return;}
        if(PendingSummoning){BeginSummoningPrelude();return;}
        if(State.Story?.Stage==PcStoryStage.NamekSummoning){TickSummoningPrelude();return;}
        if(State.Story?.Stage==PcStoryStage.NamekCopyFrieza){TickCopyFriezaReveal();return;}
        if(State.Story?.Stage==PcStoryStage.NamekGinyuParty){TickGinyuVictory();return;}
        if(State.Story?.Stage==PcStoryStage.NamekGinyuSolo){TickGinyuSolo();return;}
        if(State.Story?.Stage==PcStoryStage.NamekGokuCapsule){TickGokuCapsule();return;}
        if(State.Story?.Stage==PcStoryStage.NamekGinyuDuo){TickGinyuDuo();return;}
        if(State.Story?.Stage==PcStoryStage.NamekGinyuField){TickGinyuField();return;}
        if(State.Story?.Stage==PcStoryStage.NamekGinyuArrival){TickGinyuArrival();return;}
        if(State.Story?.Stage==PcStoryStage.NamekTrainingReturn){TickTrainingReturn();return;}
        if(State.Story?.Stage==PcStoryStage.NamekZarbon){TickZarbon();return;}
        if(State.Story?.Stage==PcStoryStage.NamekGuru){TickGuru();return;}
        if(State.Story?.Stage==PcStoryStage.NamekBobo){TickNamekBobo();return;}
        if(State.Story?.Stage==PcStoryStage.NamekFairy){TickNamekFairy();return;}
        if(State.Story?.Stage==PcStoryStage.NamekFieldReturn){TickNamekFieldReturn();return;}
        if(State.Story?.Stage==PcStoryStage.NamekVegetaCutaway){TickNamekCutaway();return;}
        if(State.Story?.Stage==PcStoryStage.NamekPiccoloInterlude){TickNamekPiccolo();return;}
        if(State.Story?.Stage==PcStoryStage.NamekGravitySetup){TickGravity();return;}
        if(State.Story?.Stage==PcStoryStage.NamekGokuShip){TickGokuShip();return;}
        if(State.Story?.Stage==PcStoryStage.NamekDodoria){TickNamekDodoria();return;}
        if(State.Story?.Stage==PcStoryStage.NamekCui){TickNamekCui();return;}
        if (NamekCaveBoulderActive) { TickNamekCaveBoulder(0,0); return; }
        if (State.Story?.Stage == PcStoryStage.NamekChild) { TickNamekChild(); return; }
        if (State.Story?.Stage == PcStoryStage.NamekVillage) { TickNamekVillage(); return; }
        if (State.Story?.Stage == PcStoryStage.NamekSurvivors) { TickNamekSurvivors(); return; }
        if (State.Story?.Stage == PcStoryStage.NamekJourney) { TickNamekJourney(); return; }
        if (State.Story?.Stage == PcStoryStage.SaiyanCampaign) { TickSaiyanStory(); return; }
        if (State.Story?.Stage == PcStoryStage.GokuArrival) { TickGokuArrival(); return; }
        if (State.Story?.Stage == PcStoryStage.EarthReturn) { TickEarthReturn(); return; }
        if (State.Story?.Stage == PcStoryStage.TrainingJourney) { TickTrainingJourney(); return; }
        if (State.Story?.Stage == PcStoryStage.RaditzAftermath) { TickEarlyScene(); return; }
        if (State.Story?.Stage == PcStoryStage.PiccoloPreparation) { TickPiccoloPreparation(); return; }
        var story = State.Story!; State.Ticks++;
        if (story.Stage == PcStoryStage.PopoStepBack)
        {
            // Movement list0E is down/speed1/duration10h. The native player
            // countdown ends before its final move, producing15 pixels.
            if (--story.RemainingTicks > 0)
            { State.Y++; State.Facing = 0; State.LastMovedTick = State.Ticks; return; }
            story.Stage = PcStoryStage.PopoBattle;
            BeginBattleCore(8); return;
        }
        if (--story.RemainingTicks > 0) return;
        switch (story.Stage)
        {
            case PcStoryStage.PopoBeforeFadeWait:
                // Source03:B31E/05:C20D: fifteen offline-decoded bit-plane
                // frames dissolve the four live actors before the battle.
                story.Stage = PcStoryStage.PopoFade; story.RemainingTicks = 15; break;
            case PcStoryStage.PopoFade:
                story.Stage = PcStoryStage.PopoAfterFadeWait; story.RemainingTicks = 16; break;
            case PcStoryStage.PopoAfterFadeWait:
                story.Stage = PcStoryStage.PopoStepBack; story.RemainingTicks = 16; break;
        }
    }

    private void ReturnFromStoryVictory()
    {
        var story = State.Story; if (story is null) return;
        if(story.Stage==PcStoryStage.NailDouble){ReturnFromNailDoubleVictory();return;}
        if(story.Stage==PcStoryStage.CaveGuard){ReturnFromCaveGuardVictory();return;}
        if(story.Stage==PcStoryStage.NamekWarriors){ReturnFromNamekWarriorVictory();return;}
        if(story.Stage==PcStoryStage.NamekFirstFrieza&&InFriezaCombat){ReturnFromFriezaCombatVictory();return;}
        if(story.Stage==PcStoryStage.NamekCopyFrieza)return; // Retained reveal request owns the next section.
        if(story.Stage==PcStoryStage.NamekGinyuParty){ReturnFromGinyuPartyVictory();return;}
        if(story.Stage==PcStoryStage.NamekGinyuSolo){ReturnFromGinyuSoloVictory();return;}
        if(story.Stage==PcStoryStage.NamekGinyuDuo){ReturnFromGinyuDuoVictory();return;}
        if(story.Stage==PcStoryStage.NamekGinyuField){ReturnFromGinyuVictory();return;}
        if(story.Stage==PcStoryStage.NamekZarbon){ReturnFromZarbonVictory();return;}
        if(story.Stage==PcStoryStage.NamekBobo){ReturnFromBoboVictory();return;}
        if(story.Stage==PcStoryStage.NamekPiccoloInterlude){ReturnFromPiccoloStoryVictory();return;}
        if (story.Stage == PcStoryStage.NamekDodoria) { ReturnFromDodoriaVictory(); return; }
        if (story.Stage == PcStoryStage.NamekCui) { ReturnFromCuiVictory(); return; }
        if (story.Stage == PcStoryStage.SaiyanCampaign) { ReturnFromSaiyanVictory(); return; }
        if (story.Stage == PcStoryStage.KingKaiDuel) { ReturnFromKingKaiDuelVictory(); return; }
        if (story.Stage == PcStoryStage.PiccoloBattle) { ReturnFromPiccoloVictory(); return; }
        if (story.Stage == PcStoryStage.PopoBattle)
        {
            // 00:8C3C calls SetSpawn for an interior battle return; it does
            // not retain the scripted15-pixel step-back position.
            var room = Data.Rooms.Single(r => r.Door == 4);
            State.X = room.SpawnX; State.Y = room.SpawnY;
            // D1CC prepares item1A, then message19 executes the existing gift
            // operation, including its saved full-inventory replacement owner.
            story.Stage = PcStoryStage.PopoReward;
            State.Dialogue = new() { Script = 0x19, SourceValue = 0x1A, SourceKind = "item" };
            PumpDialogue();
        }
        else if (story.Stage == PcStoryStage.RaditzBattle)
        {
            story.Stage = PcStoryStage.RaditzAftermath;
            BeginEarlyScene(PcEarlySceneKind.Aftermath);
        }
    }

    private static void ValidateStorySave(PcGameData data, PcSave state)
    {
        ValidateFirstFrieza(state,data);
        if (state.Story is not {} story) return;
        if(story.NailDouble is not null&&story.Stage!=PcStoryStage.NailDouble)throw new InvalidDataException("Orphaned Nail-double owner.");
        if(story.Stage==PcStoryStage.NailDouble){ValidateNailDouble(state);return;}
        if(story.CaveGuard is not null&&story.Stage!=PcStoryStage.CaveGuard)throw new InvalidDataException("Orphaned cave guard owner.");
        if(story.Stage==PcStoryStage.CaveGuard){ValidateCaveGuard(data,state);return;}
        if(story.Warriors is not null&&story.Stage!=PcStoryStage.NamekWarriors)throw new InvalidDataException("Orphaned warrior battle owner.");
        if(story.Stage==PcStoryStage.NamekWarriors){ValidateNamekWarriors(data,state);return;}
        if(story.HealingTank is not null&&story.Stage!=PcStoryStage.NamekHealingTank)throw new InvalidDataException("Orphaned healing tank owner.");
        if(story.Stage==PcStoryStage.NamekHealingTank){ValidateHealingTank(data,state);return;}
        if(story.Opening is not null&&story.Stage!=PcStoryStage.Opening)throw new InvalidDataException("Orphaned opening owner.");
        if(story.Stage==PcStoryStage.Opening){ValidateOpening(data,state);return;}
        if(story.OptionalTraining is not null&&story.Stage!=PcStoryStage.OptionalTraining)throw new InvalidDataException("Orphaned optional training.");
        if(story.Stage==PcStoryStage.OptionalTraining){ValidateOptionalTraining(data,state);return;}
        if(story.CardExchange is not null&&story.Stage!=PcStoryStage.NamekCardExchange)throw new InvalidDataException("Orphaned card exchange.");
        if(story.Stage==PcStoryStage.NamekCardExchange){ValidateCardExchange(data,state);return;}
        if(story.Stage==PcStoryStage.FieldSearch){ValidateFieldSearch(data,state);return;}
        if(story.Escape is not null&&story.Stage!=PcStoryStage.FieldEscape)throw new InvalidDataException("Orphaned Escape owner.");
        if(story.Stage==PcStoryStage.FieldEscape){ValidateFieldEscape(data,state);return;}
        if(story.Recovery is not null&&story.Stage!=PcStoryStage.FieldRecovery)throw new InvalidDataException("Orphaned field recovery owner.");
        if(story.Stage==PcStoryStage.FieldRecovery){ValidateFieldRecovery(data,state);return;}
        if(story.FinalFrieza is not null&&story.Stage!=PcStoryStage.NamekFinalFrieza)throw new InvalidDataException("Orphaned final Frieza owner.");
        if(story.Stage==PcStoryStage.NamekFinalFrieza){ValidateFinalFrieza(state,data);return;}
        if(story.ThirdFrieza is not null&&story.Stage!=PcStoryStage.NamekThirdFrieza)throw new InvalidDataException("Orphaned third Frieza owner.");
        if(story.Stage==PcStoryStage.NamekThirdFrieza){ValidateThirdFrieza(state,data);return;}
        if(story.Chase is not null&&story.Stage!=PcStoryStage.NamekChase)throw new InvalidDataException("Orphaned chase owner.");
        if(story.Stage==PcStoryStage.NamekChase){ValidateNamekChase(state,data);return;}
        if(story.Guards is not null&&story.Stage!=PcStoryStage.NamekGuards)throw new InvalidDataException("Orphaned guard owner.");
        if(story.Stage==PcStoryStage.NamekGuards){ValidateNamekGuards(state,data);return;}
        if(story.NamekFusion is not null&&story.Stage!=PcStoryStage.NamekFusion)throw new InvalidDataException("Orphaned fusion owner.");
        if(story.Stage==PcStoryStage.NamekFusion){ValidateNamekFusion(state,data);return;}
        if(story.Map24 is not null&&story.Stage!=PcStoryStage.NamekMap24)throw new InvalidDataException("Orphaned map24 owner.");
        if(story.Stage==PcStoryStage.NamekMap24){ValidateMap24(state,data);return;}
        if(story.Frieza is not null&&story.Stage!=PcStoryStage.NamekFirstFrieza)throw new InvalidDataException("Orphaned first-Frieza owner.");
        if(story.Stage==PcStoryStage.NamekFirstFrieza){if(state.FirstFriezaField is null)throw new InvalidDataException("Missing first-Frieza field.");return;}
        if(story.Dende is not null&&story.Stage!=PcStoryStage.NamekDende)throw new InvalidDataException("Orphaned Dende owner.");
        if(story.Stage==PcStoryStage.NamekDende){ValidateDendeStory(state,data);return;}
        if(story.Nail is not null&&story.Stage!=PcStoryStage.NamekNail)throw new InvalidDataException("Orphaned Nail owner.");
        if(story.Stage==PcStoryStage.NamekNail){ValidateNailStory(state,data);return;}
        if(story.Summoning is not null&&story.Stage!=PcStoryStage.NamekSummoning)throw new InvalidDataException("Orphaned summoning owner.");
        if(story.Stage==PcStoryStage.NamekSummoning){ValidateSummoningPrelude(state,data);return;}
        if(story.CopyFrieza is not null&&story.Stage!=PcStoryStage.NamekCopyFrieza)throw new InvalidDataException("Orphaned copy-Frieza owner.");
        if(story.Stage==PcStoryStage.NamekCopyFrieza){ValidateCopyFrieza(state, data);return;}
        if(story.GinyuParty is not null&&story.Stage!=PcStoryStage.NamekGinyuParty)throw new InvalidDataException("Orphaned Ginyu party.");
        if(story.Stage==PcStoryStage.NamekGinyuParty){ValidateGinyuParty(state,data);return;}
        if(story.GinyuSolo is not null&&story.Stage!=PcStoryStage.NamekGinyuSolo)throw new InvalidDataException("Orphaned solo Ginyu.");
        if(story.Stage==PcStoryStage.NamekGinyuSolo){ValidateGinyuSolo(state,data);return;}
        if(story.GokuCapsule is not null&&story.Stage!=PcStoryStage.NamekGokuCapsule)throw new InvalidDataException("Orphaned Goku capsule.");
        if(story.Stage==PcStoryStage.NamekGokuCapsule)
        {
            if(story.GinyuDuo is not null||story.GinyuField is not null||story.GinyuArrival is not null||story.TrainingReturn is not null||story.Zarbon is not null||story.Guru is not null||story.Bobo is not null||story.Fairy is not null||story.CaveQuest is not null||story.FieldReturn is not null||story.Cutaway is not null||story.Piccolo is not null||story.Gravity is not null||story.GokuShip is not null||story.Dodoria is not null||story.Cui is not null||story.Child is not null||story.Village is not null||story.Namek is not null||story.Survivors is not null||story.Saiyan is not null||story.Recruitment is not null)throw new InvalidDataException("Conflicting capsule owner.");
            ValidateGokuCapsule(state,data);return;
        }
        if(story.GinyuDuo is not null&&story.Stage!=PcStoryStage.NamekGinyuDuo)throw new InvalidDataException("Orphaned Ginyu pair.");
        if(story.Stage==PcStoryStage.NamekGinyuDuo){ValidateGinyuDuo(state,data);return;}
        if(story.GinyuField is not null&&story.Stage!=PcStoryStage.NamekGinyuField)throw new InvalidDataException("Orphaned Ginyu field.");
        if(story.Stage==PcStoryStage.NamekGinyuField){ValidateGinyuField(state,data);return;}
        if(story.GinyuArrival is not null&&story.Stage!=PcStoryStage.NamekGinyuArrival)throw new InvalidDataException("Orphaned Ginyu arrival.");
        if(story.Stage==PcStoryStage.NamekGinyuArrival){ValidateGinyuArrival(state,data);return;}
        if(story.TrainingReturn is not null&&story.Stage!=PcStoryStage.NamekTrainingReturn)throw new InvalidDataException("Orphaned training return.");
        if(story.Stage==PcStoryStage.NamekTrainingReturn){ValidateTrainingReturn(state);return;}
        if(story.Zarbon is not null&&story.Stage!=PcStoryStage.NamekZarbon)throw new InvalidDataException("Orphaned Zarbon story.");
        if(story.Stage==PcStoryStage.NamekZarbon){ValidateZarbon(state,data);return;}
        if(story.Guru is not null&&story.Stage!=PcStoryStage.NamekGuru)throw new InvalidDataException("Orphaned Guru story.");
        if(story.Stage==PcStoryStage.NamekGuru){ValidateGuru(state,data);return;}
        if(story.Bobo is not null&&story.Stage!=PcStoryStage.NamekBobo)throw new InvalidDataException("Orphaned western guard state.");
        if(story.Stage==PcStoryStage.NamekBobo){ValidateNamekBobo(state);return;}
        if(story.Fairy is not null&&story.Stage!=PcStoryStage.NamekFairy)throw new InvalidDataException("Orphaned fairy state.");
        if(story.Stage==PcStoryStage.NamekFairy){ValidateNamekFairy(state,data);return;}
        if(story.CaveQuest is not null&&story.Stage!=PcStoryStage.NamekCaveQuest)throw new InvalidDataException("Orphaned Namek cave quest.");
        if(story.Stage==PcStoryStage.NamekCaveQuest){ValidateNamekCaveQuest(state,data);return;}
        if(story.FieldReturn is not null&&story.Stage!=PcStoryStage.NamekFieldReturn)throw new InvalidDataException("Orphaned Namek field return.");
        if(story.Stage==PcStoryStage.NamekFieldReturn){ValidateNamekFieldReturn(state);return;}
        if(story.Cutaway is not null&&story.Stage!=PcStoryStage.NamekVegetaCutaway)throw new InvalidDataException("Orphaned Namek cutaway.");
        if(story.Stage==PcStoryStage.NamekVegetaCutaway){ValidateNamekCutaway(state,data);return;}
        if(story.Piccolo is not null&&story.Stage!=PcStoryStage.NamekPiccoloInterlude)throw new InvalidDataException("Orphaned Piccolo interlude.");
        if(story.Stage==PcStoryStage.NamekPiccoloInterlude){ValidateNamekPiccolo(state,data);return;}
        if(story.Gravity is not null&&story.Stage!=PcStoryStage.NamekGravitySetup)throw new InvalidDataException("Orphaned gravity setup.");
        if(story.Stage==PcStoryStage.NamekGravitySetup){ValidateGravitySetup(state);return;}
        if(story.GokuShip is not null&&story.Stage!=PcStoryStage.NamekGokuShip)throw new InvalidDataException("Orphaned Goku ship story.");
        if(story.Stage==PcStoryStage.NamekGokuShip){ValidateGokuShipStory(state,data);return;}
        if(story.Dodoria is not null&&story.Stage!=PcStoryStage.NamekDodoria)throw new InvalidDataException("Orphaned Dodoria owner.");
        if(story.Stage==PcStoryStage.NamekDodoria){ValidateNamekDodoria(state,data);return;}
        if(story.Cui is not null&&story.Stage!=PcStoryStage.NamekCui)throw new InvalidDataException("Orphaned Cui owner.");
        if(story.Stage==PcStoryStage.NamekCui){ValidateNamekCui(state);return;}
        if(story.Stage is PcStoryStage.NamekCaveBoulder or PcStoryStage.NamekCaveBall){ValidateNamekCaveStory(state);return;}
        if(story.Child is not null&&story.Stage!=PcStoryStage.NamekChild)throw new InvalidDataException("Orphaned hidden child.");
        if(story.Stage==PcStoryStage.NamekChild){ValidateNamekChild(state);return;}
        if(story.Village is not null&&story.Stage!=PcStoryStage.NamekVillage)throw new InvalidDataException("Orphaned village owner.");
        if(story.Stage==PcStoryStage.NamekVillage){ValidateNamekVillage(data,state);return;}
        if(story.Survivors is not null&&story.Stage!=PcStoryStage.NamekSurvivors)throw new InvalidDataException("Orphaned Namek survivors.");
        if(story.Stage==PcStoryStage.NamekSurvivors){ValidateNamekSurvivors(data,state);return;}
        if(story.Namek is not null&&story.Stage!=PcStoryStage.NamekJourney)throw new InvalidDataException("Orphaned Namek journey.");
        if (story.Stage==PcStoryStage.NamekJourney){ValidateNamekJourney(data,state);return;}
        if(story.Saiyan is not null&&story.Stage!=PcStoryStage.SaiyanCampaign)throw new InvalidDataException("Orphaned Saiyan state.");
        if(story.Scene?.Departure is not null&&story.Scene.Kind!=PcEarlySceneKind.VegetaDeparture)throw new InvalidDataException("Orphaned departure scene.");
        if(story.Recruitment is not null&&story.Stage!=PcStoryStage.EarthRecruitment)throw new InvalidDataException("Orphaned recruitment state.");
        if (!Enum.IsDefined(story.Stage) || state.PendingFieldScript is not null || state.Flying&&!(story.Stage==PcStoryStage.SaiyanCampaign&&story.Saiyan?.Phase==PcSaiyanPhase.VegetaRelocation&&story.Scene?.Step==0))
            throw new InvalidDataException("Invalid PC story owner.");
        if (story.Stage == PcStoryStage.SaiyanCampaign) { ValidateSaiyanStorySave(data,state); return; }
        if (story.Stage == PcStoryStage.RaditzAftermath) { ValidateEarlyStorySave(data, state); return; }
        if (story.Stage is PcStoryStage.GokuArrival or PcStoryStage.EarthRecruitment) { ValidateEarthPartyStorySave(data,state); return; }
        if (story.Stage == PcStoryStage.EarthReturn) { ValidateEarthReturnSave(data,state); return; }
        if (story.Stage == PcStoryStage.RaditzReady) { ValidateRaditzLevelEvent(state); return; }
        if (story.Stage >= PcStoryStage.KingKaiIntroduction) { ValidateKingKaiStorySave(state); return; }
        if (story.Stage == PcStoryStage.TrainingJourney) { ValidateTrainingJourneySave(data, state); return; }
        if (story.Stage >= PcStoryStage.PiccoloPreparation) { ValidatePiccoloStorySave(state); return; }
        if (story.Scene is not null) throw new InvalidDataException("Unexpected saved cinematic owner.");
        var ambush = story.Stage <= PcStoryStage.PopoReward;
        if (ambush && state.RoomDoor != 4 || !ambush && state.RoomDoor is not null)
            throw new InvalidDataException("Saved story disagrees with its location.");
        if(ambush&&state.StoryFlags.Contains("quest:3")!=(story.Stage!=PcStoryStage.PopoIntroduction))throw new InvalidDataException("Invalid saved ambush visibility flag.");
        var battleStage = story.Stage is PcStoryStage.PopoBattle or PcStoryStage.RaditzBattle;
        if (battleStage != (state.Battle is not null) || battleStage && state.Battle!.Encounter != (ambush ? 8 : 5))
            throw new InvalidDataException("Saved story disagrees with its battle.");
        var timed = story.Stage is PcStoryStage.PopoBeforeFadeWait or PcStoryStage.PopoFade or PcStoryStage.PopoAfterFadeWait or PcStoryStage.PopoStepBack;
        if (timed ? story.RemainingTicks is < 1 or > 16 || story.Stage==PcStoryStage.PopoFade&&story.RemainingTicks>15 : story.RemainingTicks != 0)
            throw new InvalidDataException("Invalid saved story countdown.");
        var message = story.Stage == PcStoryStage.PopoIntroduction ? 0x18 : story.Stage == PcStoryStage.PopoReward ? 0x19 : -1;
        if (message >= 0 ? state.Dialogue?.Script != message : state.Dialogue is not null)
            throw new InvalidDataException("Saved story disagrees with its dialogue.");
        if (story.Stage == PcStoryStage.PopoReward && (state.Dialogue!.SourceKind != "item" || state.Dialogue.SourceValue != 0x1A))
            throw new InvalidDataException("Invalid saved ambush reward.");
    }
}
