using System.Numerics;
using System.Windows.Forms;
using DbzLotss.RemakeDesktop;
using DbzLotss.RemakeRuntime;
using Raylib_cs;
using Color = Raylib_cs.Color;
using Image = Raylib_cs.Image;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost(PcContent? initialContent,string audioPath,PcAudioBank? preparedAudio = null, string? saveDirectory = null) : IDisposable
{
    private readonly DesktopUiRenderer ui = new();
    private readonly Dictionary<string, Texture2D> textures = [];
    private PcContent content = initialContent!;
    private PcSession session = initialContent == null ? null! : PcSession.New(initialContent);
    private Texture2D field;
    private bool opened, title = true, paused;
    private bool battleItemsOpen,fieldItemsOpen,porungaOpen;
    private bool radarZoomPending,radarClosePending;
    private PcInventoryDropChoice? inventoryDrop;
    private bool dropYes;
    private int porungaWish;
    private int battleItemSlot, battleItemTarget;
    private double debt,battleClockDebt;
    private bool motionAudioOnlyClock;
    private int kingKaiChoice;
    private int trainingStopChoice
    {
        get => session.State.TrainingStopChoice;
        set => session.State.TrainingStopChoice = value;
    }
    private int activePlayer, selectedCard, selectedTarget, selectedSkill, giftSlot;
    private int tabSpeed = PcFastForwardPreferences.Read(saveDirectory);
    private int dialogueChoice
    {
        get => session.State.Dialogue?.SelectedChoice ?? 0;
        set { if (session.State.Dialogue is {} dialogue) dialogue.SelectedChoice = value; }
    }
    private readonly List<PcOrder> orders = [];
    private string notice = "";
    private static readonly Color Back = new(19, 29, 28, 255), Panel = new(35, 48, 45, 255), Ink = new(232, 240, 236, 255), Accent = new(242, 198, 66, 255);

    internal void StartTrial(PcModTrial start)
    {
        session=PcSession.StartTrial(content,start);
        title=false;
        ResetOrders();
    }

    internal static void OpenWindow()
    {
        if (Raylib.IsWindowReady()) return;
        Raylib.SetTraceLogLevel(TraceLogLevel.Warning);
#if LOTSS_MCP
        Raylib.SetConfigFlags(ConfigFlags.HiddenWindow);
#else
        Raylib.SetConfigFlags(ConfigFlags.ResizableWindow | ConfigFlags.VSyncHint);
#endif
        Raylib.InitWindow(1280, 800, "Dragon Ball Z | Legend of the Super Saiyan");
        unsafe { PcWindowIcon.Apply((nint)Raylib.GetWindowHandle()); }
        Raylib.SetWindowMinSize(960, 600);
        Raylib.SetExitKey(KeyboardKey.Null);
        Raylib.SetTargetFPS(60);
#if LOTSS_MCP
        // Test windows never read or write the player's display preferences.
#else
        PcDisplay.ApplyAtStartup();
#endif
    }

    private void InitializeWindow()
    {
        OpenWindow();
        opened = true;
        field = Texture(new byte[256 * 224 * 4], 256, 224);
#if LOTSS_MCP
        // Automated sessions do not open audio hardware.
#else
        if (content != null || preparedAudio != null) OpenAudio();
#endif
    }

    public void Run()
    {
        if (!opened) InitializeWindow();
        using var preparation = new PcGameplayWarmup(content);
        var lesson = StudioTest ? PcTutorialRun.FromLaunch() : null;
        while (!restartForMods && !Raylib.WindowShouldClose())
        {
#if LOTSS_MCP
            if (!BeginAutomationFrame()) break;
#endif
            try
            {
                // Consume Alt+Enter before it can confirm an action or a save.
                if (PcDisplay.HandleShortcut()) debt = battleClockDebt = 0;
                else if (slots is not null) UpdateSlots();
                else
                {
                    UpdateWithBattleBoundary();
                    if (slots is null) PrepareBattlePresentationForDraw();
                }
            }
            catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or IOException or InvalidDataException or NotSupportedException)
            {
#if LOTSS_MCP
                frameError = ex.Message;
#endif
                paused = true; notice = ex.Message;
            }
            if (!title) lesson?.Observe(session);
            if (!title) preparation.Prefetch(session.State.Story?.Stage);
            UpdateAudio();
            Raylib.BeginDrawing(); Raylib.ClearBackground(Color.Black);
            ui.Begin(Raylib.GetScreenWidth(), Raylib.GetScreenHeight(), Raylib.GetRenderWidth() / (float)Math.Max(1, Raylib.GetScreenWidth()));
            if (!PcDisplay.Fullscreen) Raylib.DrawRectangle(0, 0, 1280, 800, Back);
            Draw();
            if (StudioTest && inspecting) DrawTrial(); else if (journalOpen) DrawJournal();
            ui.End();
#if LOTSS_MCP
            CaptureAutomationFrame();
#endif
            Raylib.EndDrawing();
#if LOTSS_MCP
            FinishAutomationFrame();
#endif
        }
    }
    private bool Key(KeyboardKey key) => KeyboardPressed(key)||ControllerPressed(key);
    private void Update()
    {
        SampleController();
#if !LOTSS_MCP
        if (!Raylib.IsWindowFocused()) { debt = 0; return; }
        if (trainerWalk != null) { TickTrainerWalk(Raylib.GetFrameTime()); return; }
#endif
        if (UpdateKeyboardEditor()) return;
        if (!title && !inspecting && !paused && content.ModStory!=null && Key(KeyboardKey.F10))
        {journalOpen=!journalOpen;journalOffset=0;debt=0;return;}
        if(journalOpen)
        {
            if(Key(KeyboardKey.Escape))journalOpen=false;
            if(Key(KeyboardKey.Up))journalOffset--;
            if(Key(KeyboardKey.Down))journalOffset++;
            return;
        }
        if (StudioTest && !title && TrialInput()) return;
        if (openModsRequested || (paused || title) && Key(KeyboardKey.F4)) { openModsRequested = false; OpenMods(); return; }
        if (paused && Key(KeyboardKey.F3)) { OpenKeyboardEditor(); return; }
        if (Key(KeyboardKey.Escape) || Key(KeyboardKey.F1)) { paused = !paused; debt = 0; controllerInput.Suspend(); }
        if (!session.ContentModuleActive && Key(KeyboardKey.F2)) { OpenCharacters(); return; }
        if (!session.ContentModuleActive && Key(KeyboardKey.P)) { OpenPartyStatusFromInput(); return; }
        if (Key(KeyboardKey.F5))
        {
            if (Raylib.IsKeyDown(KeyboardKey.LeftShift) || Raylib.IsKeyDown(KeyboardKey.RightShift)) ExportSave();
            else OpenSlots(saving: true);
            return;
        }
        if (Key(KeyboardKey.F9))
        {
            Load(import: Raylib.IsKeyDown(KeyboardKey.LeftShift) || Raylib.IsKeyDown(KeyboardKey.RightShift));
            return;
        }
        if (paused)
        {
            AudioControls();
            if (Key(KeyboardKey.Three)) SetFastForwardSpeed(3);
            if (Key(KeyboardKey.Five)) SetFastForwardSpeed(5);
            if (Key(KeyboardKey.Eight)) SetFastForwardSpeed(8);
            if(Key(KeyboardKey.Left))session.SetTextSpeed((session.TextSpeed+4)%5);
            if(Key(KeyboardKey.Right))session.SetTextSpeed((session.TextSpeed+1)%5);
            return;
        }
        if (title)
        { UpdateGraphicalTitle();return; }
        ClearGraphicalTitle();
        if (session.ModFilmActive)
        {
            debt = Math.Min(debt + Math.Min(Raylib.GetFrameTime(), .1) * (Held(KeyboardKey.Tab) ? tabSpeed : 1), .15);
            while (debt >= 1.0 / 60 && session.ModFilmActive)
            {
                debt -= 1.0 / 60;
                session.TickModFilm();
            }
            if (!session.ModFilmActive) debt = 0;
            return;
        }
        if (UpdateContentModule()) return;
        if (UpdateOriginalGameOver()) return;
        if(UpdateSaiyanContact())return;
        if (UpdateFullBagGift()) return;
        if (UpdateHandChange()) return;
        if (UpdateBattleRecovery()) return;
        if (UpdateItemActivation()) return;
        if (UpdateRaditzDialogue()) return;
        if (UpdateVictoryPresentation()) return;
        if (UpdateOriginalRunResult()) return;
        if (UpdateBattleBoundary()) return;
        if(session.FinalPlanningActive)
        {
            debt=Math.Min(debt+Math.Min(Raylib.GetFrameTime(),.1)*(Held(KeyboardKey.Tab)?tabSpeed:1),.15);
            for(var i=0;debt>=1.0/60&&i<9&&session.FinalPlanningActive;i++){debt-=1.0/60;session.TickMotionAudioRelease();session.TickFinalPlanning();}
            return;
        }
        if (UpdateEncounterIntroduction()) return;
        var battleMovieClock = session.State.Battle is { RewardReceipt: null } playbackBattle &&
            session.State.Dialogue is null && !session.CardUtilityActive && !session.DendeRecoveryActive &&
            (playbackBattle.Presentation is not null || playbackBattle.EventCursor < playbackBattle.Events.Count);
        var battleClockActive=fieldItemsOpen&&session.CanOpenFieldItems||!battleMovieClock&&!session.DendeRecoveryActive&&!session.CardUtilityActive&&session.State.Phase==PcPhase.Battle&&session.State.Battle?.ScouterScan is null&&session.State.Dialogue is not{WaitTicks:>0};
        AdvanceBackgroundAudioClock(Raylib.GetFrameTime(), battleClockActive, battleMovieClock,
            Held(KeyboardKey.Tab) ? tabSpeed : 1);
        if(UpdateEndingRecovery())return;
        if(session.RadarActive){UpdateRadar();return;}
        if(session.CardUtilityActive){UpdateCardUtility();return;}
        if(session.OptionalTrainingMenuActive && !(session.InBountyCourse && OriginalBattleUiAvailable)){UpdateOptionalTraining();return;}
        if(session.OpeningActive){UpdateOpening();return;}
        if(session.HumanTrainingActive){UpdateHumanTraining();return;}
        if(session.PendingDodoriaAftermath){notice="The next part of the story is still being rebuilt. Your progress can be saved here.";return;}
        if (session.State.Dialogue is not null) { UpdateDialogue();return; }
        if(session.NeedsNamekHealingCard){UpdateNamekHealingCard();return;}
        if (session.State.PendingFieldScript is not null && session.State.Story is null && !session.ContinuePendingStory()) { notice="This part of the story is still being rebuilt. The full game is not ready yet."; return; }
        if(session.ScouterScanning){UpdateScouter();return;}
        if (session.State.Phase != PcPhase.Field) { UpdateBattle(); return; }
        if (session.State.Story is not null)
        {
            if(session.SaiyanArrivalActive){UpdateSaiyanArrivalInput(Key(KeyboardKey.H)||Key(KeyboardKey.Enter)||Held(KeyboardKey.Tab),Math.Min(Raylib.GetFrameTime(),.1)*(Held(KeyboardKey.Tab)?tabSpeed:1));return;}
            if(session.EarthDragonActive)
            {
                UpdateEarthDragonInput(Key(KeyboardKey.H)||Key(KeyboardKey.Enter)||Held(KeyboardKey.Tab),Math.Min(Raylib.GetFrameTime(),.1)*(Held(KeyboardKey.Tab)?tabSpeed:1));
                return;
            }
            if(session.PorungaRewardChoosing)
            {
                UpdatePorungaRewardInput(Key(KeyboardKey.Up)||Key(KeyboardKey.W)||Key(KeyboardKey.Down)||Key(KeyboardKey.S),
                    Key(KeyboardKey.H)||Key(KeyboardKey.Enter));return;
            }
            if(session.NamekStoryConfirmation)
            {
                UpdateNamekStoryWaitInput(Key(KeyboardKey.H)||Key(KeyboardKey.Enter)||Held(KeyboardKey.Tab),
                    Raylib.GetFrameTime(),Held(KeyboardKey.Tab),Key(KeyboardKey.G));return;
            }
            if(session.NamekCaveBoulderActive)
            {
                var caveDx=Held(KeyboardKey.Right)||Held(KeyboardKey.D)?1:Held(KeyboardKey.Left)||Held(KeyboardKey.A)?-1:0;
                var caveDy=Held(KeyboardKey.Down)||Held(KeyboardKey.S)?1:Held(KeyboardKey.Up)||Held(KeyboardKey.W)?-1:0;
                debt=Math.Min(debt+Math.Min(Raylib.GetFrameTime(),.1)*(Held(KeyboardKey.Tab)?tabSpeed:1),.15);
                for(var i=0;debt>=1.0/60&&i<9&&session.NamekCaveBoulderActive;i++){debt-=1.0/60;session.TickNamekCaveBoulder(caveDx,caveDy);}
                notice="";return;
            }
            if(session.NamekPursuitActive)
            {
                ushort held=0;
                if(Held(KeyboardKey.Right)||Held(KeyboardKey.D))held|=0x100;
                if(Held(KeyboardKey.Left)||Held(KeyboardKey.A))held|=0x200;
                if(Held(KeyboardKey.Down)||Held(KeyboardKey.S))held|=0x400;
                if(Held(KeyboardKey.Up)||Held(KeyboardKey.W))held|=0x800;
                debt=Math.Min(debt+Math.Min(Raylib.GetFrameTime(),.1)*(Held(KeyboardKey.Tab)?tabSpeed:1),.15);
                for(var i=0;debt>=1.0/60&&i<9&&session.NamekPursuitActive;i++){debt-=1.0/60;session.TickNamekPursuit(held);}
                notice="Dodge Dodoria's attacks with WASD or the arrow keys.";return;
            }
            if (session.StoryNeedsTicks)
            {
                if(session.NativeFinalApproachActive)
                {
                    if(Key(KeyboardKey.H)||Key(KeyboardKey.Enter)||Held(KeyboardKey.Tab))session.ConfirmFinalApproach();
                    else if(Key(KeyboardKey.G))session.CancelFinalApproach();
                }
                if(session.NativeGokuReturnActive)
                {
                    if(Key(KeyboardKey.H)||Key(KeyboardKey.Enter)||Held(KeyboardKey.Tab))session.ConfirmGokuReturn();
                    else if(Key(KeyboardKey.G))session.CancelGokuReturn();
                }
                if(session.DendeDeathActive)
                {
                    if(Key(KeyboardKey.H)||Key(KeyboardKey.Enter)||Held(KeyboardKey.Tab))session.ConfirmDendeDeath();
                    else if(Key(KeyboardKey.G))session.CancelDendeDeath();
                }
                var regenerating=session.HealingTankActive;
                debt = Math.Min(debt + Math.Min(Raylib.GetFrameTime(), .1) * (Held(KeyboardKey.Tab) ? tabSpeed : 1), .15);
                for (var i = 0; debt >= 1.0 / 60 && i < 9 && session.StoryNeedsTicks; i++)
                { debt -= 1.0 / 60; SynchronizeBattleAudio();session.TickStory(); }
                if(regenerating)notice=session.HealingTankActive?"Regenerating...":"Regeneration complete.";
            }
            else notice = session.SearchDefeated?"The party was defeated. F9 loads a saved game.":"The next story scene is still being rebuilt.";
            return;
        }
        if(session.FieldFlightActive){UpdateFieldFlight();return;}
        if(UpdateOriginalFieldMenu())return;
        if(OriginalFieldUiAvailable && session.CanOpenFieldItems && Key(KeyboardKey.I)){OpenOriginalFieldItems();return;}
        if(session.FieldCommandMenuActive){UpdateFieldCommands();return;}
        if(!fieldItemsOpen&&session.CanOpenPartyStatus&&Key(KeyboardKey.Space)){OpenPartyStatusFromInput();return;}
        if(fieldItemsOpen&&session.CanOpenFieldItems){UpdateFieldItems();debt=0;return;}
        if(session.CanOpenFieldItems&&Key(KeyboardKey.I))
        {battleItemSlot=Math.Clamp(battleItemSlot,0,Math.Max(0,session.State.Inventory.Count-1));battleItemTarget=FieldItemMenuTargets(battleItemSlot).FirstOrDefault();session.BeginFieldMenuClock();fieldItemsOpen=true;AudioMenuOpen();debt=0;return;}
        if (Key(KeyboardKey.J)&&!session.State.Flying) { session.Search(); return; }
        if (Key(KeyboardKey.G)) { OpenFieldCommandsFromInput(); return; }
        if (Key(KeyboardKey.H) && !session.State.Flying) { session.Talk(); return; }
        var heldDirections = FieldDirectionButtons(pressed: false);
        pendingFlightDirections |= FieldDirectionButtons(pressed: true);
        pendingFlightStop |= session.State.Flying && Key(KeyboardKey.J);
        pendingFlightFast |= session.State.Flying && Key(KeyboardKey.Y);
        pendingFlightSlow |= session.State.Flying && (Key(KeyboardKey.K) || Key(KeyboardKey.T));
        pendingFlightToggle |= session.State.Flying && Key(KeyboardKey.H);
        debt = Math.Min(debt + Math.Min(Raylib.GetFrameTime(), .1) * (Held(KeyboardKey.Tab) ? tabSpeed : 1), .15);
        var steps = 0;
        while (debt >= 1.0 / 60 && steps++ < 9 && session.State.Phase == PcPhase.Field)
        {
            debt -= 1.0 / 60;
            TickFieldMovementFromInput(heldDirections, pendingFlightDirections, pendingFlightFast, pendingFlightStop, pendingFlightSlow, pendingFlightToggle);
            ClearPendingFieldMovement();
        }
        if (!Held(KeyboardKey.Tab)) debt = Math.Min(debt, 1.0 / 60);
    }
    private void UpdateRadar()
    {
        debt=Math.Min(debt+Math.Min(Raylib.GetFrameTime(),.1)*(Held(KeyboardKey.Tab)?tabSpeed:1),.15);
        radarZoomPending|=Key(KeyboardKey.H)||Key(KeyboardKey.Enter);radarClosePending|=Key(KeyboardKey.G);var held=Held(KeyboardKey.H)||Held(KeyboardKey.Enter);
        for(var i=0;debt>=1.0/60&&i<9&&session.RadarActive;i++){debt-=1.0/60;session.TickRadar(radarZoomPending,radarClosePending,held);radarZoomPending=false;radarClosePending=false;}
        notice=session.RadarActive?"Dragon Radar: H / Enter changes zoom; G closes. Hold Tab to speed up.":"Dragon Radar closed.";
    }
    private void UpdateCardUtility()
    {
        var piccolo=session.State.CardUtility?.Item==29;
        debt=Math.Min(debt+Math.Min(Raylib.GetFrameTime(),.1)*(Held(KeyboardKey.Tab)?tabSpeed:1),.15);
        for(var i=0;debt>=1.0/60&&i<9&&session.CardUtilityActive;i++){debt-=1.0/60;session.TickCardUtility();}
        if(session.CardUtilityAcknowledgmentActive)session.UpdateCardUtilityAcknowledgment(new(Confirm:Key(KeyboardKey.H),Cancel:Key(KeyboardKey.G)));
        else if(session.CardUtilityNeedsConfirmation&&(Key(KeyboardKey.H)||Key(KeyboardKey.Enter)||Held(KeyboardKey.Tab)))session.ConfirmCardUtility();
        notice=piccolo&&!session.CardUtilityActive?"Piccolo lowered the enemy's current card.":"";
    }
    private void DrawCardUtility()
    {
        if(RenderOriginalPiccoloCard() is{} native){DrawGameScreen(native);return;}
        if(PcFieldMenuRenderer.UtilityAcknowledgmentAvailable(session))
        {
            var frame=session.State.Phase==PcPhase.Field?PcFieldRenderer.RenderMenu(session):PcBattleUiRenderer.Render(session,OriginalBattleSelection());
            DrawGameScreen(PcFieldMenuRenderer.ComposeUtilityAcknowledgment(session,frame));return;
        }
        var owner=session.State.CardUtility!;
        if(owner.Item==25&&PcFieldMenuRenderer.HandChangeAvailable(session))
        {
            var frame=session.State.Phase==PcPhase.Field?PcFieldRenderer.RenderMenu(session):PcBattleUiRenderer.Render(session,OriginalBattleSelection());
            DrawGameScreen(PcFieldMenuRenderer.ComposeHandUtility(session,frame));return;
        }
        Raylib.DrawRectangle(180,260,920,390,Back);
        Text(content.Data.Items.Single(i=>i.Id==owner.Item).Name,220,290,28);
        if(owner.Item==29)
        {
            var target=owner.EnemyTarget!;var enemy=session.State.Battle!.Enemies[target.Index];
            Text($"Enemy {target.PhysicalSlot+1}: {FighterName(enemy)}",220,350,25);
            Text($"Card: ATK {enemy.Attack}  DEF {enemy.Defense}",220,410,28);
            Text("Piccolo lowers this card to attack 1 and defense 1.",220,475,22);
            Text("Hold Tab to speed up",220,565,21);return;
        }
        if(owner.Item!=25){Text("The next five qualifying encounters are prevented.",220,365,24);Text("H / Enter: continue",220,550,21);return;}
        Text("Swapping attack and defense on all five cards",220,340,23);
        for(var i=0;i<5;i++){var card=session.State.Hand[i];var x=220+i*166;Raylib.DrawRectangle(x,400,150,115,i==owner.Cursor?Accent:Panel);Text($"Card {i+1}",x+10,410,20,i==owner.Cursor?Back:Ink);Text($"ATK {card.Attack}  DEF {card.Defense}",x+10,450,17,i==owner.Cursor?Back:Ink);}
        Text("Hold Tab to speed up",220,565,21);
    }
    private void UpdateOpening()
    {
        debt=Math.Min(debt+Math.Min(Raylib.GetFrameTime(),.1)*(Held(KeyboardKey.Tab)?tabSpeed:1),.15);
        for(var i=0;debt>=1.0/60&&i<9&&session.OpeningActive;i++){debt-=1.0/60;session.TickStory();}
        if(session.CanConfirmOpening&&(Key(KeyboardKey.H)||Key(KeyboardKey.Enter)||Held(KeyboardKey.Tab)))session.ConfirmOpening();
        notice="";
    }
    private void UpdateHumanTraining()
    {
        var revealing=session.HumanTrainingTextRevealing;
        debt=Math.Min(debt+Math.Min(Raylib.GetFrameTime(),.1)*(Held(KeyboardKey.Tab)?tabSpeed:1),.15);
        for(var i=0;debt>=1.0/60&&i<9&&session.HumanTrainingActive;i++){debt-=1.0/60;session.TickStory();}
        if(session.HumanTrainingActive&&(!revealing||session.HumanTrainingTextRevealing)&&(Key(KeyboardKey.H)||Key(KeyboardKey.Enter)||Held(KeyboardKey.Tab)))session.ConfirmHumanTrainingDialogue();
        notice="";
    }
    private void UpdateDialogue()
    {
        if(session.ShopOpen){UpdateShop();debt=0;return;}
        var state=session.State.Dialogue!;var textTickedWithStory=false;var textWasRevealing=session.DialogueTextRevealing;
        if (session.StoryNeedsTicks)
        {
            debt=Math.Min(debt+Math.Min(Raylib.GetFrameTime(),.1)*(Held(KeyboardKey.Tab)?tabSpeed:1),.15);
            for(var i=0;debt>=1.0/60&&i<9&&session.StoryNeedsTicks;i++){debt-=1.0/60;session.TickStory();session.TickDialogueText(false);textTickedWithStory=true;}
        }
        if(!ReferenceEquals(state,session.State.Dialogue)){debt=0;return;}
        if(state.WaitTicks>0)
        {
            debt=Math.Min(debt+Math.Min(Raylib.GetFrameTime(),.1)*(Held(KeyboardKey.Tab)?tabSpeed:1),.15);
            for(var i=0;debt>=1.0/60&&i<9;i++){debt-=1.0/60;session.TickDialogue();}
            return;
        }
        if(state.PendingGift.HasValue)
        {
            if ((Key(KeyboardKey.G) || Key(KeyboardKey.I)) && session.CanDeclinePendingGift)
            {
                session.DeclinePendingGift(); notice = "Gift declined. Existing cards kept."; return;
            }
            if(Key(KeyboardKey.Up))giftSlot=(giftSlot+session.State.Inventory.Count-1)%session.State.Inventory.Count;
            if(Key(KeyboardKey.Down))giftSlot=(giftSlot+1)%session.State.Inventory.Count;
            if((Key(KeyboardKey.H)||Key(KeyboardKey.Enter))&&PcSession.CanDiscard(session.State.Inventory[giftSlot]))session.ReplaceForGift(giftSlot);
            return;
        }
        // Text and a fee choice can share a source page. A press used to
        // reveal that page must never also pay for a course in the same frame.
        if(textWasRevealing||session.DialogueTextRevealing)
        {
            if(!textTickedWithStory&&!session.StoryNeedsTicks&&session.DialogueTextRevealing)
            {
                debt=Math.Min(debt+Math.Min(Raylib.GetFrameTime(),.1)*(Held(KeyboardKey.Tab)?tabSpeed:1),.15);
                for(var i=0;debt>=1.0/60&&i<9;i++){debt-=1.0/60;session.TickDialogueText();}
            }
            if(session.DialogueTextRevealing&&(Key(KeyboardKey.H)||Key(KeyboardKey.Enter)||Held(KeyboardKey.Tab)))session.ConfirmDialogue();
            return;
        }
        if(!textTickedWithStory)AdvanceWaitingDialogueClock(Raylib.GetFrameTime(),Held(KeyboardKey.Tab));
        if(UpdateInlineDialogueChoice())return;
        if(state.Choice.HasValue)
        {
            int total=state.Choice==7 && session.Responses.Length>0 ? session.Responses.Length : 2;
            if(Key(KeyboardKey.Up)||Key(KeyboardKey.W))dialogueChoice=(dialogueChoice+total-1)%total;
            if(Key(KeyboardKey.Down)||Key(KeyboardKey.S))dialogueChoice=(dialogueChoice+1)%total;
            if(Key(KeyboardKey.H)||Key(KeyboardKey.Enter))ConfirmTrainerDialogue(dialogueChoice);
            return;
        }
        if(state.UnportedEvent is {} pending){notice="This service is still being rebuilt.";return;}
        if(TryGuardEscapeDialogueInput(Key(KeyboardKey.H)||Key(KeyboardKey.Enter)||Held(KeyboardKey.Tab),Key(KeyboardKey.G)))return;
        if(Key(KeyboardKey.H)||Key(KeyboardKey.Enter)||Held(KeyboardKey.Tab))session.ConfirmDialogue();
    }
    private void AdvanceWaitingDialogueClock(double elapsed,bool fastForward)
    {
        if(!session.DialogueWaitingForConfirmation)return;
        debt=Math.Min(debt+Math.Min(elapsed,.1)*(fastForward?tabSpeed:1),.15);
        for(var i=0;debt>=1.0/60&&i<9&&session.DialogueWaitingForConfirmation;i++)
        {debt-=1.0/60;session.TickWaitingDialogueClock();}
    }
    private void UpdateNamekHealingCard(PcFieldMenuInput? injected=null)
    {
        if(injected is null)
        {
            debt=Math.Min(debt+Math.Min(Raylib.GetFrameTime(),.1)*(Held(KeyboardKey.Tab)?tabSpeed:1),.15);
            for(var i=0;debt>=1.0/60&&i<9;i++){debt-=1.0/60;session.TickNamekHealingCard();}
        }
        var input=injected??new PcFieldMenuInput(Up:Key(KeyboardKey.Up)||Key(KeyboardKey.W),Down:Key(KeyboardKey.Down)||Key(KeyboardKey.S),
            Left:Key(KeyboardKey.Left)||Key(KeyboardKey.A),Right:Key(KeyboardKey.Right)||Key(KeyboardKey.D),Confirm:Key(KeyboardKey.H),Cancel:Key(KeyboardKey.G));
        session.UpdateNamekHealingCard(input);
    }
    private void DrawNamekHealingCard()
    {
        if(PcFieldMenuRenderer.NamekHealingCardAvailable(session))
        {DrawGameScreen(PcFieldMenuRenderer.ComposeNamekHealingCard(session,PcFieldRenderer.RenderMenu(session)));return;}
        Raylib.DrawRectangle(170,475,920,245,Panel);Text("Choose a recovery card for the Namekians",200,495,23);
        var selected=session.State.Story!.Survivors!.Selection;var first=Math.Clamp(selected-2,0,Math.Max(0,session.State.Inventory.Count-5));
        for(var i=first;i<Math.Min(first+5,session.State.Inventory.Count);i++)
        {var item=session.State.Inventory[i];var eligible=PcSession.IsNamekHealingCard(item.Id);Text((i==selected?"> ":"  ")+content.Data.Items.Single(d=>d.Id==item.Id).Name+(eligible?"":" (cannot offer)"),215,535+(i-first)*26,20,i==selected?Accent:Ink);}
    }
    private void DrawDialogue()
    {
        if(session.FullBagGiftPresentation)return;
        if(session.HealerServiceActive)return;
        if(session.ShopPresentationActive)return;
        if(session.ModFilmActive || session.ModCueActive || PcDialogueRenderer.Available(session))return;
        var state=session.State.Dialogue!;
        var page=session.CurrentDialoguePage??session.InlineDialogueChoice?.Page;
        var lines=page?.Text.Split('\n').Length??0;var top=Math.Min(475,Math.Max(110,650-lines*31-(page is not null&&state.Choice==7?45:0)));
        Raylib.DrawRectangle(170,top,920,720-top,Panel);
        if(page is not null)
        {
            if(!string.IsNullOrWhiteSpace(page.Speaker))Text(page.Speaker,200,top+15,23,Accent);
            var y=top+(page.Speaker is null?25:50);
            foreach(var line in session.VisibleDialoguePage!.Text.Split('\n')){Text(line,205,y,25);y+=31;}
            if(state.Choice==7&&!session.DialogueTextRevealing)Text("Choose: "+(session.Responses.Length>0?session.Responses[dialogueChoice].Text:dialogueChoice==0?"Yes":"No")+"  (Up / Down)",210,650,22);
            Text(session.DialogueTextRevealing?"H / Enter: speed up text":state.Choice==7?"H / Enter: confirm choice":"H / Enter: continue",200,680,16);
        }
        else if(state.PendingGift is {} gift)
        {
            Text("Inventory full. Choose a card to discard for "+content.Data.Items.Single(i=>i.Id==gift).Name,200,495,21);
            Text(session.CanDeclinePendingGift ? "H / Enter: replace   G: decline this gift" : "H / Enter: replace. This important gift must be kept.",200,680,16);
            var first=Math.Clamp(giftSlot-2,0,Math.Max(0,session.State.Inventory.Count-5));
            for(var i=first;i<Math.Min(first+5,session.State.Inventory.Count);i++)
            {
                var item=session.State.Inventory[i];var label=content.Data.Items.Single(d=>d.Id==item.Id).Name;
                Text((i==giftSlot?"> ":"  ")+label+(PcSession.CanDiscard(item)?"":" (protected)"),215,535+(i-first)*26,20,i==giftSlot?Accent:Ink);
            }
        }
        else if(state.Choice is {} kind)
        {
            var choices=kind==31?new[]{"Fusion","Keep Dende"}:kind==37?new[]{"Eat","Nothing"}:kind==11?new[]{"Rest","Shop"}:new[]{"Yes","No"};
            if(kind==25)Text("Offer a recovery card to the Namekians?",210,510,23);
            if(kind is 28 or 29)Text("Look inside?",210,510,23);
            if(kind==27)Text("Regenerate the party's HP and Ki?",210,510,23);
            Text("Choose: "+choices[dialogueChoice]+"  (Up / Down, H to confirm)",210,550,24);
        }
        else Text(state.WaitTicks>0?(session.State.Story?.Stage==PcStoryStage.NamekGravitySetup?"Adjusting gravity...":"Resting..."):state.UnportedEvent is not null?"This service is still being rebuilt.":"",210,550,22);
    }
    private void UpdateScouter()=>AdvanceScouterClock(Raylib.GetFrameTime(),Held(KeyboardKey.Tab));
    private void AdvanceScouterClock(double elapsed,bool fastForward)
    {
        // The source overload/broken chain has no acknowledgement input.
        // Tab accelerates its ordinary clock instead of skipping the message.
        debt=Math.Min(debt+elapsed*60*(fastForward?tabSpeed:1),120);
        while(debt>=1&&session.ScouterScanning){session.TickScouter();debt--;}
        if(!session.ScouterScanning){debt=0;ResetOrders();}
    }
    private void DrawScouter()
    {
        var scan=session.State.Battle!.ScouterScan!;
        Raylib.DrawRectangle(250,160,780,330,Panel);Text(session.State.Scouter!.Item==16?"Scouter A":"Scouter B",290,195,30);
        if(scan.Targets.Count==0){Text("Enemies approach...",290,265,25);return;}
        var target=scan.Targets[scan.Cursor];Text(content.Data.Actor(target.Identity).Name,290,255,25);Text($"Battle power: {scan.Reading}",290,305,30);
        Text(scan.Phase is PcScouterPhase.Overload or PcScouterPhase.Broken?"Overload! The Scouter broke.":$"Reading {scan.Cursor+1} of {scan.Targets.Count}",290,365,24);
        Text("Hold Tab to speed up",290,430,18);
    }
    private void DrawEnemy(PcFighter fighter,int x,int y)
    {
        if(session.ScouterActive){Fighter(fighter,x,y,14,22);Text($"BP {fighter.Bp}",x,y+66,14);return;}
        Text(FighterName(fighter),x,y,14);Text("HP",x,y+23,14);Raylib.DrawRectangle(x,y+45,90,8,Panel);
        Raylib.DrawRectangle(x,y+45,(int)(90L*fighter.Hp/Math.Max(1,fighter.MaxHp)),8,Accent);
    }
    private void UpdateBattle()
    {
        var state = session.State; var battle = state.Battle!;
        if(session.ModBattlePage!=null)
        {
            if(session.CanSkipPhase && Key(KeyboardKey.J)){session.SkipPhase();ResetOrders();}
            else if(Key(KeyboardKey.H)||Key(KeyboardKey.Enter)){session.AdvanceModBattle();ResetOrders();}
            return;
        }
        if(session.DendeRecoveryActive||dendeMenuOpen){UpdateDendeRecovery();return;}
        if(battle.RewardReceipt is not null)
        {
            notice="Received "+content.Data.Items.Single(item=>item.Id==battle.Events[^1].Damage).Name+". H/Enter: continue.";
            if(Key(KeyboardKey.H)||Key(KeyboardKey.Enter)||Held(KeyboardKey.Tab)){session.AdvanceEvent();ResetOrders();}
            return;
        }
        if (battle.EventCursor < battle.Events.Count)
        {
            if(content.Data.BattleArtwork is not null)
            {
                if(!session.BattlePresentationActive){session.BeginBattlePresentation();DescribeBattleEvent(battle.Events[battle.EventCursor],battle);}
                if(session.NativeSelectionGate is { Kind: DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Page or DbzLotss.RemakeCore.Content.Effects.EffectCaptionGateKind.Confirmation })
                {
                    notice="H / Enter: continue";
                    if(Key(KeyboardKey.H)||Key(KeyboardKey.Enter))session.ConfirmNativeSelection();
                }
                if(session.ActiveSuperSaiyan is not null)
                {
                    notice=session.SuperSaiyanNeedsConfirmation?"H / Enter: continue":"";
                    if(!session.NativeSuperSaiyanSceneActive&&session.SuperSaiyanNeedsConfirmation&&(Key(KeyboardKey.H)||Key(KeyboardKey.Enter))){session.ConfirmSuperSaiyanCaption();SynchronizeBattleAudio();}
                }
                debt=Math.Min(debt+Math.Min(Raylib.GetFrameTime(),.1)*(Held(KeyboardKey.Tab)?tabSpeed:1),.15);
                for(var i=0;debt>=1.0/60&&i<9&&session.BattlePresentationActive;i++){debt-=1.0/60;TickBattlePresentationFromInput();}
                if(!session.BattlePresentationActive)ResetOrders();
                return;
            }
            if (Key(KeyboardKey.H) || Key(KeyboardKey.Enter) || Held(KeyboardKey.Tab))
            {
                var ev = session.AdvanceEvent()!;
                DescribeBattleEvent(ev,battle);
            }
            return;
        }
        if(session.CanCompletePiccoloTraining)
        {
            notice=state.Phase==PcPhase.Victory?"Piccolo training complete. H/Enter: collect experience.":"Training ended. H/Enter: return to King Kai.";
            if(Key(KeyboardKey.H)||Key(KeyboardKey.Enter)){AcknowledgeTrainingOutcome();}return;
        }
        if(session.InPiccoloTraining&&state.Phase==PcPhase.Battle){UpdateGravityMenu();return;}
        if(session.CanCompleteGravityAttempt)
        {
            notice=state.Phase==PcPhase.Victory?"Gravity training complete. H/Enter: collect the training reward.":"Training ended. H/Enter: recover and return to the ship.";
            if(Key(KeyboardKey.H)||Key(KeyboardKey.Enter)){AcknowledgeTrainingOutcome();}return;
        }
        if(session.InGravityTraining&&state.Phase==PcPhase.Battle){UpdateGravityMenu();return;}
        if (session.CanCompleteKingKaiAttempt)
        {
            notice=state.Phase==PcPhase.Victory?"Training complete. H/Enter: collect experience.":state.Phase==PcPhase.TrainingTimeout?"Card limit reached. H/Enter: return with partial experience.":"Training ended. H/Enter: return to the field.";
            if(Key(KeyboardKey.H)||Key(KeyboardKey.Enter)){AcknowledgeTrainingOutcome();}return;
        }
        if (session.InKingKaiTraining && state.Phase==PcPhase.Battle) { UpdateKingKaiMenu(); return; }
        if (state.Phase == PcPhase.Victory)
        { notice = session.InBountyCourse?"Course victory. H/Enter: return to the trainer.":battle.Enemies.All(e=>e.Unavailable)?"The enemies escaped. H/Enter: return to the field.":"Victory. H/Enter: collect experience and return to the field."; if (Key(KeyboardKey.H) || Key(KeyboardKey.Enter)) { if (!session.BeginVictoryPresentation()) session.CompleteVictory(); ResetOrders(); } return; }
        if (state.Phase == PcPhase.Defeat)
        {
            if(session.CanReturnFromNailLoss)
            {notice="H/Enter: continue Nailâ€™s story.";if(Key(KeyboardKey.H)||Key(KeyboardKey.Enter)){session.CompleteNailLoss();ResetOrders();}}
            else if(session.CanReturnFromSaiyanContactLoss)
            {notice="H/Enter: return to the other fighters.";if(Key(KeyboardKey.H)||Key(KeyboardKey.Enter)){session.CompleteSaiyanContactLoss();ResetOrders();}}
            else if (session.CanReturnFromTrainingLoss)
            { notice = "Training ended. H/Enter: return to the field."; if (Key(KeyboardKey.H) || Key(KeyboardKey.Enter)) { session.CompleteTrainingLoss(); ResetOrders(); } }
            else UpdateDefeatRecovery();
            return;
        }
        if(!OriginalBattleUiAvailable&&session.InBountyCourse&&state.Phase==PcPhase.Battle&&state.Battle!.EventCursor==state.Battle.Events.Count&&Key(KeyboardKey.G)){session.LeaveOptionalTraining();ResetOrders();return;}
        if(UpdateOriginalBattlePlanning())return;
        if(session.CanOpenBattleItems&&battleItemsOpen){UpdateBattleItems();return;}
        if(session.CanOpenDendeRecovery&&Key(KeyboardKey.K)){OpenDendeRecovery();return;}
        if(session.CanAttemptRun&&Key(KeyboardKey.R)){var escaped=session.TryRun();ResetOrders();notice=escaped?"Escaped. No experience or item rewards.":"Unable to escape. Every card loses one attack and defense point; fight a round before retrying.";return;}
        if(session.CanOpenBattleItems&&Key(KeyboardKey.I))
        {battleItemSlot=Math.Clamp(battleItemSlot,0,Math.Max(0,state.Inventory.Count-1));battleItemTarget=session.BattleItemTargets(battleItemSlot).FirstOrDefault();battleItemsOpen=true;AudioMenuOpen();return;}
        var living = session.PlanningPlayers.ToArray();
        if (living.Length == 0) { session.CommitRound([]); ResetOrders(); return; }
        if (!living.Contains(activePlayer)) activePlayer = living[0];
        var available=living.Where(i=>!orders.Any(o=>o.Player==i)).ToArray();
        if(available.Length>0&&(Key(KeyboardKey.PageUp)||Key(KeyboardKey.PageDown)))
        {var at=Array.IndexOf(available,activePlayer);activePlayer=available[(at+(Key(KeyboardKey.PageUp)?available.Length-1:1)+available.Length)%available.Length];selectedSkill=0;}
        if(Key(KeyboardKey.Space)&&orders.Count>0){if(!ValidateBattleDraft())return; session.CommitRound(orders);ResetOrders();return;}
        if (Key(KeyboardKey.Right)) selectedCard = (selectedCard + 1) % state.Hand.Count;
        if (Key(KeyboardKey.Left)) selectedCard = (selectedCard + state.Hand.Count - 1) % state.Hand.Count;
        var skills = session.ManualSkills(activePlayer, selectedCard);
        if (!skills.Contains(selectedSkill)) selectedSkill = skills.FirstOrDefault();
        if(skills.Count==0){notice="Goku needs at least30 Ki to continue the Spirit Bomb. Use an item or choose another fighter.";return;}
        if (Key(KeyboardKey.Q) || Key(KeyboardKey.E))
        {
            var skillIndex = skills.ToList().IndexOf(selectedSkill);
            selectedSkill = skills[(skillIndex + (Key(KeyboardKey.Q) ? skills.Count - 1 : 1)) % skills.Count];
        }
        if (Key(KeyboardKey.G)) { ResetOrders(); return; }
        var targets=session.BattleOrderTargets(activePlayer,PcSession.IsSpiritContinuation(selectedSkill)?-1:selectedCard,selectedSkill).ToArray();
        if(targets.Length==0){notice="Action unavailable. Choose another card or skill.";return;}
        if(!targets.Contains(selectedTarget))selectedTarget=targets[0];
        if(Key(KeyboardKey.Down)||Key(KeyboardKey.Up))selectedTarget=targets[(Array.IndexOf(targets,selectedTarget)+(Key(KeyboardKey.Up)?targets.Length-1:1))%targets.Length];
        if (Key(KeyboardKey.H) || Key(KeyboardKey.Enter))
        {
            if (!PcSession.IsSpiritContinuation(selectedSkill)&&orders.Any(o => o.Card == selectedCard)) { notice = "That card is already assigned."; return; }
            orders.Add(new(activePlayer, PcSession.IsSpiritContinuation(selectedSkill)?-1:selectedCard, selectedSkill, selectedTarget));
            if (orders.Count==living.Length||orders.Count(o=>!PcSession.IsSpiritContinuation(o.Skill))==state.Hand.Count&&!living.Any(i=>session.IsChargingSpiritBomb(i)&&!orders.Any(o=>o.Player==i))) { if(!ValidateBattleDraft())return; session.CommitRound(orders); ResetOrders(); }
            else { activePlayer = living.First(i => !orders.Any(o => o.Player == i)); selectedSkill = 0; }
        }
    }
    private void UpdateBattleItems()
    {
        if(inventoryDrop is not null){UpdateInventoryDrop();return;}
        if(porungaOpen){UpdatePorunga();return;}
        if(Key(KeyboardKey.G)||Key(KeyboardKey.I)){battleItemsOpen=false;return;}
        var count=session.State.Inventory.Count;if(count==0){notice="No item cards.";return;}
        battleItemSlot=Math.Clamp(battleItemSlot,0,count-1);
        if(Key(KeyboardKey.Up))battleItemSlot=(battleItemSlot+count-1)%count;
        if(Key(KeyboardKey.Down))battleItemSlot=(battleItemSlot+1)%count;
        if(Key(KeyboardKey.D)||Key(KeyboardKey.Delete)){OpenInventoryDrop();return;}
        if(session.CanUsePorunga(battleItemSlot)&&(Key(KeyboardKey.H)||Key(KeyboardKey.Enter)))
        {porungaOpen=true;porungaWish=(int)session.AvailablePorungaWishes(battleItemSlot)[0];battleItemTarget=0;return;}
        var targets=session.BattleItemTargets(battleItemSlot);
        if(!targets.Contains(battleItemTarget))battleItemTarget=targets.FirstOrDefault();
        if(targets.Count>0&&(Key(KeyboardKey.Left)||Key(KeyboardKey.Right)))
        {var at=targets.ToList().IndexOf(battleItemTarget);battleItemTarget=targets[(at+(Key(KeyboardKey.Left)?targets.Count-1:1))%targets.Count];}
        if((targets.Count>0||session.CanUseShenron(battleItemSlot)||session.CanAttemptLaunch(battleItemSlot)||session.CanUseVegetaSupport(battleItemSlot)||session.CanUseMoon(battleItemSlot)||session.CanUseGohanSupport(battleItemSlot)||session.CanUseOolong(battleItemSlot)||session.CanUseCardUtility(battleItemSlot))&&(Key(KeyboardKey.H)||Key(KeyboardKey.Enter)))
        {
            if(session.CanAttemptLaunch(battleItemSlot)&&targets.Count==0&&!session.CanUseLaunchAlternate(battleItemSlot)){notice="No eligible ally for Launch.";return;}
            var result=session.UseBattleItem(battleItemSlot,session.CanUseShenron(battleItemSlot)||session.CanUseLaunchAlternate(battleItemSlot)||session.CanUseVegetaSupport(battleItemSlot)||session.CanUseMoon(battleItemSlot)||session.CanUseGohanSupport(battleItemSlot)||session.CanUseOolong(battleItemSlot)||session.CanUseCardUtility(battleItemSlot)?-1:battleItemTarget);
            var name=content.Data.Items.Single(i=>i.Id==result.Item).Name;
            notice=result.Item==29?"Piccolo is weakening the selected enemy card.":result.Item is 24 or 25?(result.Item==25?"Turtle is swapping all five cards.":"Turtle encounter protection activated."):result.Item==14?"Shenron restores the party."+(result.Levels>0?" Saiyan recovery increased power.":""):result.Item==9?(result.Target<0?"Launch does not help this time.":"Launch enables all-enemy attacks for this battle."):PcSession.SupportedHandItem(result.Item)?$"Card {result.Target+1} changed.":result.Item==18?"Yajirobe support queued for the chosen enemy.":result.Item==13?"Oolong redraws all five cards.":result.Item==26?"Gohan support queued. Goku can now grab Raditz.":result.Item==20?"Moon queued for the end of this round.":name+" used on "+FighterName(result.Item is 7 or 18 or 29?session.State.Battle!.Enemies[result.Target]:session.State.Party[result.Target])+"."+(result.Levels>0?" Recovered stronger!":"");
            if(result.Item is 13 or 25||PcSession.SupportedHandItem(result.Item))ResetOrders();
            battleItemsOpen=false;
        }
    }
    private void OpenInventoryDrop()
    {
        if(!session.CanDropInventoryItem(battleItemSlot)){notice="This card cannot be dropped.";return;}
        inventoryDrop=session.PrepareInventoryDrop(battleItemSlot);dropYes=false;
    }
    private void UpdateInventoryDrop()
    {
        var choice=inventoryDrop!;
        if(!session.CanConfirmInventoryDrop(choice)){inventoryDrop=null;notice="Choose the card again.";return;}
        if(Key(KeyboardKey.G)||Key(KeyboardKey.I))
        {session.ConfirmInventoryDrop(choice,false);inventoryDrop=null;notice="Card kept.";return;}
        if(Key(KeyboardKey.Left)||Key(KeyboardKey.Right)||Key(KeyboardKey.Up)||Key(KeyboardKey.Down))dropYes=!dropYes;
        if(Key(KeyboardKey.H)||Key(KeyboardKey.Enter))
        {
            var removed=session.ConfirmInventoryDrop(choice,dropYes);inventoryDrop=null;
            notice=removed?content.Data.Items.Single(i=>i.Id==choice.Item.Id).Name+" dropped.":"Card kept.";
            battleItemSlot=Math.Clamp(choice.Slot,0,Math.Max(0,session.State.Inventory.Count-1));
            battleItemTarget=(fieldItemsOpen?FieldItemMenuTargets(battleItemSlot):session.BattleItemTargets(battleItemSlot)).FirstOrDefault();
        }
    }
    private void DrawInventoryDrop()
    {
        var choice=inventoryDrop!;
        Raylib.DrawRectangle(180,250,920,350,Back);
        Text("Drop "+content.Data.Items.Single(i=>i.Id==choice.Item.Id).Name+"?",220,290,28);
        Text("The selected card will be removed from your bag.",220,350,22);
        Text((dropYes?"  ":"> ")+"No",290,420,28,dropYes?Ink:Accent);
        Text((dropYes?"> ":"  ")+"Yes",560,420,28,dropYes?Accent:Ink);
        Text("Arrows: choose   H/Enter: confirm   G/I: cancel",220,535,20);
        if(controllerInput.Connected)Text("Pad: arrows choose, A (south) confirm, B (east) cancel",220,565,18);
    }
    private void UpdatePorunga()
    {
        if(Key(KeyboardKey.G)||Key(KeyboardKey.I)){porungaOpen=false;return;}
        var available=session.AvailablePorungaWishes(battleItemSlot);
        if(available.Count==0){porungaOpen=false;return;}
        if(!available.Contains((PcPorungaWish)porungaWish))porungaWish=(int)available[0];
        var index=available.ToList().IndexOf((PcPorungaWish)porungaWish);
        if(Key(KeyboardKey.Up))porungaWish=(int)available[(index+available.Count-1)%available.Count];
        if(Key(KeyboardKey.Down))porungaWish=(int)available[(index+1)%available.Count];
        var targets=session.PorungaLevelTargets(battleItemSlot);
        if(!targets.Contains(battleItemTarget))battleItemTarget=targets.FirstOrDefault();
        if(porungaWish==1&&targets.Count>0&&(Key(KeyboardKey.Left)||Key(KeyboardKey.Right)))
        {var at=targets.ToList().IndexOf(battleItemTarget);battleItemTarget=targets[(at+(Key(KeyboardKey.Left)?targets.Count-1:1))%targets.Count];}
        if(Key(KeyboardKey.H)||Key(KeyboardKey.Enter))
        {
            if(porungaWish==1&&targets.Count==0){notice="No eligible ally for this wish.";return;}
            var keepOpen=session.AvailablePorungaWishes(battleItemSlot).Count>1;
            session.UsePorunga(battleItemSlot,(PcPorungaWish)porungaWish,porungaWish==1?battleItemTarget:-1);
            notice=porungaWish switch{0=>"Porunga gives all five cards maximum attack/defense and Ki.",1=>"Porunga raises the chosen ally's level.",_=>"Porunga halves enemy HP."};
            var slot=battleItemSlot;ResetOrders();
            if(keepOpen)
            {
                battleItemSlot=slot;battleItemsOpen=porungaOpen=true;
                porungaWish=(int)session.AvailablePorungaWishes(slot)[0];
            }
        }
    }
    private void DrawPorunga()
    {
        Raylib.DrawRectangle(180,130,920,550,Back);Text($"Porunga: {session.AvailablePorungaWishes(battleItemSlot).Count} wishes left",215,155,28);
        string[] wishes=["All five cards: attack 8, defense 8, Ki","Raise one ally's level","Halve enemy HP"];
        for(var i=0;i<wishes.Length;i++)
        {
            var unused=session.CanUsePorungaWish(battleItemSlot,(PcPorungaWish)i);
            Text((i==porungaWish?"> ":"  ")+wishes[i]+(unused?"":" (used)"),220,240+i*58,24,unused?(i==porungaWish?Accent:Ink):new Color(140,150,145,255));
        }
        if(porungaWish==1)
        {
            var targets=session.PorungaLevelTargets(battleItemSlot);
            Text(targets.Contains(battleItemTarget)?"Target: "+FighterName(session.State.Party[battleItemTarget]):"No eligible ally.",220,485,24);
            Text("Current HP and Ki are kept when the level increases.",220,535,20);
        }
        Text("Up/Down: wish   Left/Right: ally   H/Enter: confirm   G/I: back",220,615,18);
    }
    private IReadOnlyList<int> FieldItemMenuTargets(int slot)=>session.ItemTargetsHand(slot)?session.HandItemTargets(slot):session.FieldItemTargets(slot);
    private static string HandItemEffect(int item)=>item switch
    {
        10=>"Set attack to maximum (8).",11=>"Set defense to maximum (8).",
        12=>"Change this card to Ki.",28=>"Set attack/defense to 8 and change the symbol to Z.",_=>""
    };
    private void UpdateFieldItems()
    {
        if(inventoryDrop is not null){UpdateInventoryDrop();return;}
        if(Key(KeyboardKey.G)||Key(KeyboardKey.I)){fieldItemsOpen=false;return;}
        var count=session.State.Inventory.Count;if(count==0){notice="No item cards.";return;}
        battleItemSlot=Math.Clamp(battleItemSlot,0,count-1);
        if(Key(KeyboardKey.Up))battleItemSlot=(battleItemSlot+count-1)%count;
        if(Key(KeyboardKey.Down))battleItemSlot=(battleItemSlot+1)%count;
        if(Key(KeyboardKey.D)||Key(KeyboardKey.Delete)){OpenInventoryDrop();return;}
        var targets=FieldItemMenuTargets(battleItemSlot);if(!targets.Contains(battleItemTarget))battleItemTarget=targets.FirstOrDefault();
        if(targets.Count>0&&(Key(KeyboardKey.Left)||Key(KeyboardKey.Right)))
        {var at=targets.ToList().IndexOf(battleItemTarget);battleItemTarget=targets[(at+(Key(KeyboardKey.Left)?targets.Count-1:1))%targets.Count];}
        if((targets.Count>0||session.CanUseFieldUtility(battleItemSlot))&&(Key(KeyboardKey.H)||Key(KeyboardKey.Enter)))
        {var name=content.Data.Items.Single(i=>i.Id==session.State.Inventory[battleItemSlot].Id).Name;if(session.CanUseFieldUtility(battleItemSlot)){var item=session.UseFieldUtility(battleItemSlot);notice=item==23?"Dragon Radar opened.":item is 21 or 25?(item==25?"Turtle is swapping all five cards.":"Bubbles encounter protection activated."):item==22?"Returning to the retained field entry.":item==13?"Oolong redraws all five cards.":item==15?"Porunga gives all five cards maximum attack/defense and Ki.":name+" activated.";}else if(session.ItemTargetsHand(battleItemSlot)){session.UseHandItem(battleItemSlot,battleItemTarget);notice=$"Card {battleItemTarget+1} changed.";}else{session.BeginFieldRecovery(battleItemSlot,battleItemTarget);notice="Using "+name+".";}fieldItemsOpen=false;}
    }
    private void DrawFieldRecovery()
    {
        var owner=session.State.Story!.Recovery!;var target=owner.Targets[owner.Cursor];var p=session.State.Party[target.Index];
        Raylib.DrawRectangle(180,380,920,280,Back);Text("Using "+content.Data.Items.Single(i=>i.Id==owner.Item).Name,215,405,28);
        Text(FighterName(p)+(owner.Item==14?$" ({owner.Cursor+1}/{owner.Targets.Length})":""),220,460,24);
        Text($"HP {p.Hp}/{p.MaxHp}   Ki {p.Ki}/{p.MaxKi}",220,505,24);
        Text(owner.Phase==PcFieldRecoveryPhase.Wait?"Recovery complete...":"Recovering...",220,555,21);Text("Hold Tab to speed up",220,610,18);
    }
    private void DrawBattleItems()
    {
        if(inventoryDrop is not null){DrawInventoryDrop();return;}
        if(porungaOpen){DrawPorunga();return;}
        Raylib.DrawRectangle(180,130,920,550,Back);Text("Item cards",215,155,28);
        var stock=session.State.Inventory;
        if(stock.Count==0){Text("No item cards.",220,240,24);Text("G/I: back",220,615,18);return;}
        battleItemSlot=Math.Clamp(battleItemSlot,0,stock.Count-1);
        Text(session.CanDropInventoryItem(battleItemSlot)?(controllerInput.Connected?"D / Delete / Pad Y (west): drop selected card":"D / Delete: drop selected card"):"Selected card cannot be dropped.",220,180,18);
        var first=Math.Clamp(battleItemSlot-3,0,Math.Max(0,stock.Count-8));
        for(var i=first;i<Math.Min(first+8,stock.Count);i++)
        {var item=stock[i];var available=fieldItemsOpen?FieldItemMenuTargets(i).Count>0||session.CanUseFieldUtility(i):session.BattleItemTargets(i).Count>0||session.CanUseShenron(i)||session.CanUsePorunga(i)||session.CanAttemptLaunch(i)||session.CanUseVegetaSupport(i)||session.CanUseMoon(i)||session.CanUseGohanSupport(i)||session.CanUseOolong(i)||session.CanUseCardUtility(i);Text((i==battleItemSlot?"> ":"  ")+content.Data.Items.Single(d=>d.Id==item.Id).Name+(available?"":" (unavailable)"),220,210+(i-first)*33,22,i==battleItemSlot?Accent:Ink);}
        var targets=fieldItemsOpen?FieldItemMenuTargets(battleItemSlot):session.BattleItemTargets(battleItemSlot);
        if(session.CanUseCardUtility(battleItemSlot)){Text(stock[battleItemSlot].Id==25?"Swap attack and defense on all five cards.":"Prevent the next five qualifying encounters.",220,505,24);Text("H/Enter: use   G/I: back",220,615,18);return;}
        if(session.ItemTargetsHand(battleItemSlot))
        {
            if(targets.Count>0)
            {
                var card=session.State.Hand[battleItemTarget];var symbol=card.Style==5?"Ki":card.Style==7?"Z":$"Symbol {card.Style}";
                Text($"Card {battleItemTarget+1}: attack {card.Attack}, defense {card.Defense}, {symbol}",220,505,24);
                Text(HandItemEffect(stock[battleItemSlot].Id),220,548,21);
            }
            else Text("No eligible hand card.",220,505,24);
            Text("Up/Down: item   Left/Right: hand card   H/Enter: use   G/I: back",220,615,18);return;
        }
        if(!fieldItemsOpen&&session.CanUseShenron(battleItemSlot)){Text("Restore the whole party's HP and Ki.",220,505,24);Text("H/Enter: use   G/I: back",220,615,18);return;}
        if((!fieldItemsOpen&&session.CanUsePorunga(battleItemSlot))||(fieldItemsOpen&&session.CanUseFieldUtility(battleItemSlot)&&stock[battleItemSlot].Id==15))
        {Text(fieldItemsOpen?"All five cards: attack 8, defense 8, Ki":"Choose one of Porunga's three wishes.",220,505,24);Text(fieldItemsOpen?"H/Enter: use   G/I: back":"H/Enter: choose wish   G/I: back",220,615,18);return;}
        if(fieldItemsOpen&&targets.Contains(PcSession.WholeFieldParty)){Text("Target: whole party",220,505,24);Text("Up/Down: card   H/Enter: use   G/I: back",220,615,18);return;}
        var enemyTargets=!fieldItemsOpen&&session.BattleItemTargetsEnemies(battleItemSlot);
        var fighters=enemyTargets?session.State.Battle!.Enemies:session.State.Party;
        Text(session.CanAttemptLaunch(battleItemSlot)?(targets.Count==0?"Launch may help. H/Enter to try.":"Target: "+FighterName(session.State.Party[battleItemTarget])):session.CanUseOolong(battleItemSlot)?"Oolong: redraw all five cards.":fieldItemsOpen&&session.CanUseFieldUtility(battleItemSlot)?(stock[battleItemSlot].Id==23?"Dragon Radar: scan nearby Dragon Balls.":stock[battleItemSlot].Id==22?"Escape: return to the retained field entry.":"Activate Scouter for upcoming encounters."):session.CanUseGohanSupport(battleItemSlot)?"Gohan helps Goku get a hold of Raditz.":session.CanUseMoon(battleItemSlot)?"Moon: transforms the first ready Gohan after this round.":session.CanUseVegetaSupport(battleItemSlot)?"Vegeta joins for this battle.":targets.Count==0?"No eligible target.":(enemyTargets?"Enemy "+(fighters[battleItemTarget].FormationSlot+1)+": ":"Target: ")+FighterName(fighters[battleItemTarget]),220,505,24);
        if(enemyTargets&&targets.Count>0)Text(stock[battleItemSlot].Id==29?"Set the selected enemy card to attack 1 and defense 1.":stock[battleItemSlot].Id==18?"Queues Yajirobe for a single strike this round.":"Stops an enemy action; repeated cards extend the effect.",220,548,21);
        else if(!fieldItemsOpen&&stock[battleItemSlot].Id==9&&targets.Count>0)Text("Enable all-enemy attacks for this battle.",220,548,21);
        else if(targets.Count>0){var p=fighters[battleItemTarget];Text($"HP {p.Hp}/{p.MaxHp}   Ki {p.Ki}/{p.MaxKi}   BP {p.Bp}",220,548,21);}
        Text("Up/Down: card   Left/Right: target   H/Enter: use   G/I: back",220,615,18);
    }
    private void UpdateGravityMenu(OriginalBattleInput? injected = null)
    {
        if (UpdateOriginalTrainingMenu(injected)) return;
        var state=session.State;var piccolo=session.InPiccoloTraining;
        var menu=piccolo?state.Story!.Piccolo!.Menu:state.Story!.Gravity!.Menu;
        void Command(int value){if(piccolo)session.ChoosePiccoloTrainingCommand(value);else session.ChooseGravityCommand(value);}
        void Back(){if(piccolo)session.BackFromPiccoloTrainingMenu();else session.BackFromGravityMenu();}
        void Stop(bool yes){if(piccolo)session.ConfirmPiccoloTrainingStop(yes);else session.ConfirmGravityStop(yes);}
        void Card(int slot){if(piccolo)session.CommitPiccoloTrainingCard(slot);else session.CommitGravityCard(slot);}
        if(menu==PcKingKaiMenu.Commands)
        {
            if(Key(KeyboardKey.Down)||Key(KeyboardKey.Right))kingKaiChoice=(kingKaiChoice+1)%3;
            if(Key(KeyboardKey.Up)||Key(KeyboardKey.Left))kingKaiChoice=(kingKaiChoice+2)%3;
            notice=(piccolo?$"Piccolo training {state.PiccoloField!.TrainingStage+1}: ":$"Gravity {session.SelectedGravity}x: ")+new[]{"Jump","Stop","Menu"}[kingKaiChoice];
            if(Key(KeyboardKey.H)||Key(KeyboardKey.Enter)){Command(kingKaiChoice);if(kingKaiChoice==1)trainingStopChoice=0;selectedCard=Enumerable.Range(0,5).FirstOrDefault(i=>!state.Battle!.UsedCards.Contains(i));}
        }
        else if(menu==PcKingKaiMenu.Cards)
        {
            if(Key(KeyboardKey.G)){Back();return;}
            var cards=Enumerable.Range(0,5).Where(i=>!state.Battle!.UsedCards.Contains(i)).ToArray();
            if(!cards.Contains(selectedCard))selectedCard=cards[0];
            if(Key(KeyboardKey.Left)||Key(KeyboardKey.Right))selectedCard=cards[(Array.IndexOf(cards,selectedCard)+(Key(KeyboardKey.Left)?cards.Length-1:1))%cards.Length];
            notice="Choose a card to Jump. H/Enter: use. G: back.";
            if(Key(KeyboardKey.H)||Key(KeyboardKey.Enter))Card(selectedCard);
        }
        else if(menu==PcKingKaiMenu.StopConfirmation)
        {
            if(Key(KeyboardKey.Up)||Key(KeyboardKey.W)||Key(KeyboardKey.Down)||Key(KeyboardKey.S))trainingStopChoice^=1;
            notice=$"Stop training? {(trainingStopChoice==0?"Yes":"No")} â€” H/Enter: confirm. G: keep training.";
            if(Key(KeyboardKey.G))Stop(false);
            else if(Key(KeyboardKey.H)||Key(KeyboardKey.Enter))Stop(trainingStopChoice==0);
        }
        else
        {
            notice="Training menu: H/Enter opens party status. G: return.";
            if(Key(KeyboardKey.H)||Key(KeyboardKey.Enter))OpenPartyStatusFromInput();
            if(Key(KeyboardKey.G))Back();
        }
    }
    private void UpdateKingKaiMenu(OriginalBattleInput? injected = null)
    {
        if (UpdateOriginalTrainingMenu(injected)) return;
        var state=session.State;
        if(state.KingKaiMenu==PcKingKaiMenu.Commands)
        {
            if(Key(KeyboardKey.Down)||Key(KeyboardKey.Right))kingKaiChoice=(kingKaiChoice+1)%3;
            if(Key(KeyboardKey.Up)||Key(KeyboardKey.Left))kingKaiChoice=(kingKaiChoice+2)%3;
            notice=$"Training stage {state.KingKaiStage+1} â€” card {state.Battle!.Round}/{session.KingKaiCardLimit}: "+new[]{"Jump","Stop","Menu"}[kingKaiChoice];
            if(Key(KeyboardKey.H)||Key(KeyboardKey.Enter)){session.ChooseKingKaiCommand(kingKaiChoice);if(kingKaiChoice==1)trainingStopChoice=0;selectedCard=Enumerable.Range(0,5).FirstOrDefault(i=>!state.Battle.UsedCards.Contains(i));}
        }
        else if(state.KingKaiMenu==PcKingKaiMenu.Cards)
        {
            if(Key(KeyboardKey.G)){session.BackFromKingKaiMenu();return;}
            var cards=Enumerable.Range(0,5).Where(i=>!state.Battle!.UsedCards.Contains(i)).ToArray();
            if(!cards.Contains(selectedCard))selectedCard=cards[0];
            if(Key(KeyboardKey.Left)||Key(KeyboardKey.Right))selectedCard=cards[(Array.IndexOf(cards,selectedCard)+(Key(KeyboardKey.Left)?cards.Length-1:1))%cards.Length];
            notice="Choose a card to Jump. H/Enter: use card. G: back.";
            if(Key(KeyboardKey.H)||Key(KeyboardKey.Enter))session.CommitKingKaiCard(selectedCard);
        }
        else if(state.KingKaiMenu==PcKingKaiMenu.StopConfirmation)
        {
            if(Key(KeyboardKey.Up)||Key(KeyboardKey.W)||Key(KeyboardKey.Down)||Key(KeyboardKey.S))trainingStopChoice^=1;
            notice=$"Stop training? {(trainingStopChoice==0?"Yes":"No")} â€” H/Enter: confirm. G: keep training.";
            if(Key(KeyboardKey.G))session.ConfirmKingKaiStop(false);
            else if(Key(KeyboardKey.H)||Key(KeyboardKey.Enter))session.ConfirmKingKaiStop(trainingStopChoice==0);
        }
        else
        {
            notice="Training menu: H/Enter opens party status. G: return.";
            if(Key(KeyboardKey.H)||Key(KeyboardKey.Enter))OpenPartyStatusFromInput();
            if(Key(KeyboardKey.G))session.BackFromKingKaiMenu();
        }
    }
    private void ResetOrders() { ClearGraphicalTitle(); ClearBattleBoundary();ClearPendingFieldMovement();originalBattleItems = null;originalFieldMenu = null;ResetOriginalBattleUi();session.CloseFieldCommands();dendeMenuOpen=false;inventoryDrop=null;dropYes=false;radarZoomPending=false;radarClosePending=false;battleItemsOpen=false;fieldItemsOpen=false;porungaOpen=false; orders.Clear(); activePlayer = session.PlanningPlayers.FirstOrDefault(); selectedCard = 0; selectedTarget = 0; selectedSkill = 0; }
    private bool DrawToolbar()
    {
        Text("DRAGON BALL Z", 30, 22, 25); Text("Legend of the Super Saiyan", 30, 55, 14);
        if (content.Mod is {} mod) Text("Mod: " + (mod.Name.Length > 48 ? mod.Name[..48] + "..." : mod.Name), 30, 78, 13, Accent);
        if(!title&&session.GameOverActive)
        {if(Button("Title screen",550,24,145))ReturnToTitleFromGameOver();}
        else if (!session.ContentModuleActive && Button("Party", 550, 24, 145)) OpenPartyStatusFromInput();
        if (!session.ContentModuleActive && Button("Characters", 710, 24, 145)) OpenCharacters();
        if (!title && Button(SaveButtonLabel, 870, 24)) { OpenSlots(saving: true); DrawSlots(); return true; }
        if (Button("Load", 990, 24)) { Load(); DrawSlots(); return true; }
        if (Button("Pause", 1110, 24)) { paused = !paused; debt = 0; controllerInput.Suspend(); }
        return false;
    }

    private void Draw()
    {
        if (trainerWalk != null) { DrawGameScreen(PcFieldRenderer.Render(trainerWalk,256,239)); return; }
        if (slots is not null) { DrawSlots(); return; }
        if (keyboardEditorOpen) { DrawKeyboardEditor(); return; }
        if (!PcDisplay.Fullscreen && DrawToolbar()) return;
        if (title)
        {
            DrawGraphicalTitle();
        }
        else if (session.ModFilmActive) DrawGameScreen(session.RenderModFilm());
        else if (session.NativeKiTrainingActive) DrawNativeKiExercise();
        else if (session.ContentModuleActive) DrawGameScreen(PcModuleRenderer.Render(session));
        else if (BattleBoundaryActive) DrawBattleBoundary();
        else if (session.VictoryPresentationActive) DrawGameScreen(session.RenderVictoryPresentation()!);
        else if (OriginalRunResultActive) DrawOriginalRunResult();
        else if(session.FullBagGiftPresentation)DrawGameScreen(PcFullBagGiftRenderer.Render(session));
        else if (session.State.Phase == PcPhase.Field)
        {
            var frame=session.TransformationActive?PcTransformationRenderer.Render(session):(PcFirstFriezaTransformPresentation.Active(session)||session.FriezaCombatDialogueActive||session.State.Story?.Scene is not null) ? PcEarlyStoryRenderer.Render(session) : OriginalFieldMenuActive ? PcFieldRenderer.RenderMenu(session) : PcFieldRenderer.Render(session,256,239);
            if (!session.ModCueActive) frame = PcDialogueRenderer.Compose(session, frame, dialogueChoice);
            if (session.ShopPresentationActive) frame = PcFieldMenuRenderer.ComposeShop(session, frame, (long)(Raylib.GetTime() * 60));
            if (OriginalFieldUiAvailable && OriginalFieldMenuActive)
                frame = PcFieldMenuRenderer.Compose(session, frame, OriginalFieldMenuView, session.FrameCounter);
            DrawGameScreen(frame);

            if(!session.GameOverActive&&session.SearchDefeated&&Button("New game", 940, 650, 220)){session=NewSession();ResetOrders();ResetAudio();}
            if (!OriginalFieldUiAvailable)
            {
            var spacing=Math.Min(110,480/session.State.Party.Count);var small=session.State.Party.Count>4;
            for (var i = 0; i < session.State.Party.Count; i++) Fighter(session.State.Party[i], 940, 130 + i * spacing,small?15:19,small?20:25);
            if(EndCardRecoveryAvailable)DrawEndingRecovery();
            else
            {
                if(!session.SearchDefeated)Text(session.State.Flying ? "Flight H toggle turbo / K normal / J stop / G menu" : session.State.RoomDoor.HasValue ? "H: Talk" : "H: Talk / J: Search / G: menu", 940, 650, 16);
                Text($"Zeni {session.State.Zeni}   Items {session.State.Inventory.Count}/24 (I)",940,685,16);
            }
            }
        }
        else
        {
            if(content.Data.BattleArtwork is not null)DrawNativeBattle();
            else
            {
            Raylib.DrawRectangle(50, 110, 1180, 390, Panel);
            for (var i = 0; i < session.State.Party.Count; i++)
            {
                var fighter = session.State.Party[i];
                if(session.State.Party.Count<=3){DrawActor(fighter.Id,180+i*140,360,3,false);Fighter(fighter,80+i*250,420);}
                else{var columns=session.State.Party.Count>8?5:4;var gap=columns==5?110:135;var column=i%columns;var row=i/columns;DrawActor(fighter.Id,130+column*gap,240+row*180,2,false);Fighter(fighter,70+column*gap,250+row*180,12,17);}
            }
            var enemies = session.State.Battle!.Enemies;
            for (var i = 0; i < enemies.Count; i++)
            { if(enemies[i].Unavailable)continue;DrawActor(enemies[i].Id, 720 + i * 100, 330, 2, true); DrawEnemy(enemies[i],680+i*105,375); }
            for (var i = 0; i < session.State.Hand.Count; i++)
            {
                var card = session.State.Hand[i]; var x = 80 + i * 210;
                if ((session.InKingKaiTraining||session.InGravityTraining||session.InPiccoloTraining) && session.State.Battle!.UsedCards.Contains(i))
                { Raylib.DrawRectangle(x,540,190,100,Panel); Text("Used",x+60,575,19); continue; }
                Raylib.DrawRectangle(x, 540, 190, 100, selectedCard == i ? Accent : Panel);
                Text($"ATK {card.Attack}  DEF {card.Defense}", x + 10, 560, 19, selectedCard == i ? Back : Ink);
                Text($"Style {card.Style}", x + 10, 595, 18, selectedCard == i ? Back : Ink);
            }
            }
            if (!OriginalBattleUiAvailable || session.ScouterScanning)
            {
            if(session.InPiccoloTraining)
            {
                Text($"Piccolo stage {session.State.PiccoloField!.TrainingStage+1}: {session.State.Battle!.Round}/{session.PiccoloCardLimit} cards",70,655,20);
                Text("Left/Right or Up/Down: choose   H/Enter: confirm   G: back",70,690,18);
            }
            else if(session.InGravityTraining)
            {
                Text($"Gravity {session.SelectedGravity}x â€” card {session.State.Battle!.Round}",70,655,20);
                Text("Left/Right or Up/Down: choose   H/Enter: confirm   G: back",70,690,18);
            }
            else if (session.InKingKaiTraining)
            {
                Text($"Stage {session.State.KingKaiStage+1}: {session.State.Battle!.Round}/{session.KingKaiCardLimit} cards",70,655,20);
                Text("Left/Right or Up/Down: choose   H/Enter: confirm   G: back",70,690,18);
            }
            else if (!session.ScouterScanning && session.State.Phase == PcPhase.Battle && session.State.Battle!.EventCursor == session.State.Battle.Events.Count)
            {
                if (!session.ManualSkills(activePlayer, selectedCard).Contains(selectedSkill)) selectedSkill = session.ManualSkills(activePlayer,selectedCard).FirstOrDefault();
                Text($"{FighterName(session.State.Party[activePlayer])}: Q/E skill â€” {session.SkillName(activePlayer, selectedCard, selectedSkill)} (Ki {session.SkillCost(activePlayer, selectedCard, selectedSkill)})", 70, 655, 20);
                Text($"PgUp/PgDn fighter; arrows card/target {(selectedTarget==PcSession.AllBattleTargets?"all":(selectedTarget+1).ToString())}; H assign; Space fight; G clear; I items; R run"+(session.CanOpenDendeRecovery?"; K Dende":""), 70, 690, 18);
            }
            }
        }
        if(DefeatRecoveryAvailable)DrawDefeatRecovery();
        if(!OriginalBattleUiAvailable&&battleItemsOpen&&session.CanOpenBattleItems||!OriginalFieldUiAvailable&&fieldItemsOpen&&session.CanOpenFieldItems)DrawBattleItems();
        if(dendeMenuOpen||session.DendeRecoveryActive)DrawDendeRecovery();
        if(session.CardUtilityActive)DrawCardUtility();
        if(session.HandChangeActive)DrawHandChange();
        if(session.ItemActivationActive)DrawItemActivation();
        if(session.BattleRecoveryActive)DrawBattleRecovery();
        if(!title&&session.GameOverActive)DrawOriginalGameOver();
        if(session.State.Story?.Recovery is not null && !PcFieldMenuRenderer.RecoveryAvailable(session))DrawFieldRecovery();
        if(session.ScouterScanning && content.Data.BattleUi?.Scouter is null)DrawScouter();
        if(!DefeatRecoveryAvailable && !(OriginalFieldUiAvailable || OriginalBattleUiAvailable))DrawControllerHint();
        if (paused || !(OriginalFieldUiAvailable || OriginalBattleUiAvailable)) Text(session.MoonPresentationCaption??notice, 30, 755, 15);
        if (!paused && !session.BattlePresentationActive &&
            (session.CanCompleteKingKaiAttempt || session.CanCompleteGravityAttempt || session.CanCompletePiccoloTraining))
            Text("H / Enter to continue", 30, 755, 15);
        if(session.NamekHealingCardPresentationActive)DrawNamekHealingCard();
        if (!session.OpeningActive&&(session.State.Dialogue is not null||session.OpeningHoldingPage)) DrawDialogue();
        DrawOptionalTrainingPanel();
        if(!OriginalFieldUiAvailable)DrawFieldCommands();
        if (paused)
        {
            if (PcDisplay.Fullscreen)
            {
                Raylib.DrawRectangle(0, 0, 1280, 100, Back);
                if (DrawToolbar() || !paused) return;
            }
            Raylib.DrawRectangle(250, 170, 780, 535, Back); Text("Paused", 300, 220, 32);
            Text("F2: Characters     F5: Save     F9: Load     F11: Fullscreen", 300, 295, 22);
            Text("Shift+F5: Save a copy     Shift+F9: Open another save", 300, 325, 18);
            Text($"Tab speed: {tabSpeed}x â€” press 3, 5 or 8", 300, 350, 22);
            Text(sound is null?audioStatus:$"Volume: {sound.Volume:P0} {(sound.Muted?"(muted)":"")} â€” M: mute   ,/.: volume",300,390,19);
            Text($"Text speed: {PcTextPacing.Name(session.TextSpeed)} â€” Left / Right",300,435,22);
            Text($"SNES: A={KeyboardButtonName(PcKeyboardButton.A)}   B={KeyboardButtonName(PcKeyboardButton.B)}   X={KeyboardButtonName(PcKeyboardButton.X)}   Y={KeyboardButtonName(PcKeyboardButton.Y)}",300,465,18);
            Text($"Hold {KeyboardButtonName(PcKeyboardButton.X)}: enemy BP. Flight: {KeyboardButtonName(PcKeyboardButton.X)} fast, {KeyboardButtonName(PcKeyboardButton.Y)} normal; {KeyboardButtonName(PcKeyboardButton.A)} toggle.",300,490,17);
            Text(controllerInput.Connected?"Esc / F1 / Pad Start+Select: return to game":"Esc / F1: return to game", 300, 520, 22);
            if(controllerInput.Connected)
            {
                Text("Pad: A south, B east, X north, Y west; arrows or left stick",300,555,18);
                Text("Pad: A confirm, B back, hold X enemy BP; Start+Select pause",300,590,17);
            }
        }
        if (paused && Button("Mods (F4)",730,635,230)) openModsRequested = true;
        if (paused && Button("Keyboard controls (F3)",300,635,420)) OpenKeyboardEditor();
        DrawSaveFeedbackOverlay();
    }
    private void Text(string value, int x, int y, int size, Color? color = null) => ui.Text(KeyboardHints(value), x, y, size, color ?? Ink, Math.Max(10, 1260 - x));
    private bool Button(string label, int x, int y, int width = 105)
    {
        var rect = new Rectangle(x, y, width, 40); Raylib.DrawRectangleRec(rect, Panel); Text(label, x + 15, y + 8, 19);
        return Raylib.IsMouseButtonPressed(MouseButton.Left) && Raylib.CheckCollisionPointRec(ui.ToLogical(Raylib.GetMousePosition()), rect);
    }
    private void DescribeBattleEvent(PcBattleEvent ev,PcBattleState battle)
    {
        if(ev.Kind==PcBattleEventKind.Damage&&(session.InKingKaiTraining||session.InPiccoloTraining||session.InGravityTraining)){notice=string.Empty;return;}
        var actor = ev.Kind==PcBattleEventKind.GohanSupport?"Gohan":ev.Kind==PcBattleEventKind.YajirobeSupport?"Yajirobe":ev.EnemyActor ? FighterName(battle.Enemies[ev.Actor]) : FighterName(session.State.Party[Math.Clamp(ev.Actor,0,session.State.Party.Count-1)]);
        notice = ev.Kind switch
        {
            PcBattleEventKind.EscapeAttempt => actor+" tries to escape!",
            PcBattleEventKind.EnemyEscape => actor+" escaped. No experience gained from that enemy.",
            PcBattleEventKind.Pursuit => actor+$" pursues the enemy and deals {ev.Damage} damage.",
            PcBattleEventKind.CardRefused => actor+" declines this turn.",
            PcBattleEventKind.CardTransfer => actor+" passes his card to "+FighterName(session.State.Party[ev.Target])+".",
            PcBattleEventKind.ForcedCardTurn => actor+" takes the first turn.",
            PcBattleEventKind.YajirobeSupport => ev.Missed?"Yajirobe misses his strike!":$"Yajirobe attacks for {ev.Damage} damage!",
            PcBattleEventKind.GohanSupport => "Gohan rushes at Raditz! Goku can grab him for Piccolo.",
            PcBattleEventKind.SupportArrival => "Vegeta joins for this battle and chooses his own attacks.",
            PcBattleEventKind.PowerBoost => ev.Action==0x33 ? "Goku activates Kaio-Ken. Later actions use 10 extra Ki." : actor+" increases battle power!",
            PcBattleEventKind.PowerRestored => "Kaio-Ken ends. Goku's original power returns.",
            PcBattleEventKind.SpiritCharge => "Goku gathers energy for the Spirit Bomb.",
            PcBattleEventKind.SpiritThrow => ev.Missed ? "The Spirit Bomb missed." : $"The Spirit Bomb deals {ev.Damage} damage!",
            PcBattleEventKind.SuperSaiyan => actor+" becomes a Super Saiyan!",
            PcBattleEventKind.Copy => "Imite copies "+content.Data.Actor(session.BattleHud.Party[ev.Target].Id).Name+"!",
            PcBattleEventKind.Transformation => actor+" transforms into a Great Ape!",
            PcBattleEventKind.TailCut => "The target's tail is cut. Its giant form ends!",
            PcBattleEventKind.Grab => "Goku grabs Raditz!",
            PcBattleEventKind.HoldDamage => $"Goku takes {ev.Damage} damage." + (ev.Ko ? " The hold breaks." : ""),
            PcBattleEventKind.NappaSacrifice => "Piccolo shields Gohan from Nappa.",
            PcBattleEventKind.Sacrifice => "Raditz is defeated. Goku is caught in the attack as well.",
            PcBattleEventKind.StatusSkipped => actor + " cannot move.",
            PcBattleEventKind.GohanFear => actor + " is afraid and cannot attack this turn.",
            PcBattleEventKind.GohanRage => actor + " becomes furious! His attacks grow stronger.",
            PcBattleEventKind.GroupAttack => actor + " attacks every active opponent!",
            PcBattleEventKind.Counterattack => actor + $" counterattacks for {ev.Damage} damage!",
            PcBattleEventKind.BodySwitch => ev.Missed ? "Body Change missed." : "Ginyu switches bodies! The switched ally has 10 HP.",
            PcBattleEventKind.Frog => "The N. Frog card stops Body Change and defeats its caster!",
            PcBattleEventKind.StoryDeparture => actor+" withdraws from the fight!",
            PcBattleEventKind.TimeFreeze => actor+" freezes the target in time!",
            PcBattleEventKind.SolarFlare => actor + (ev.Missed ? " failed to stun the target." : " stuns the target with Solar Flare."),
            PcBattleEventKind.Paralysis => actor + (ev.Missed ? " failed to paralyze the target." : " paralyzes the target!"),
            PcBattleEventKind.DefenseBoost => actor+" increases an ally's defense!",
            PcBattleEventKind.PsychoBeam => actor + (ev.Missed ? " missed with Psycho Beam." : " immobilizes the target with Psycho Beam."),
            PcBattleEventKind.ItemDrop => "Received " + content.Data.Items.Single(item=>item.Id==ev.Damage).Name + ".",
            PcBattleEventKind.KiDrain => actor + $" drains {ev.Damage} Ki from the target.",
            PcBattleEventKind.HpDrain => actor + (ev.Missed ? " failed to drain HP." : $" drains {ev.Damage} HP from the target."),
            _ => actor + (ev.Missed ? " missed." : $" dealt {ev.Damage} damage.")
        };
    }
    private string FighterName(PcBattleHudFighter fighter) => fighter.Kaioken?"Goku (Kaio-Ken)":content.Data.Actor(fighter.Id).Name;
    private void Fighter(PcBattleHudFighter fighter,int x,int y,int size=19,int lineHeight=25)
    {Text(FighterName(fighter),x,y,size);Text($"HP {fighter.Hp}/{fighter.MaxHp}",x,y+lineHeight,size);Text($"Ki {fighter.Ki}/{fighter.MaxKi}",x,y+lineHeight*2,size);}
    private void DrawEnemy(PcBattleHudFighter fighter,int x,int y)
    {
        if(session.ScouterActive){Fighter(fighter,x,y,14,22);Text($"BP {fighter.Bp}",x,y+66,14);return;}
        Text(FighterName(fighter),x,y,14);Text("HP",x,y+23,14);Raylib.DrawRectangle(x,y+45,90,8,Panel);
        Raylib.DrawRectangle(x,y+45,(int)(90L*fighter.Hp/Math.Max(1,fighter.MaxHp)),8,Accent);
    }
    private string FighterName(PcFighter fighter) => session.FighterLabel(fighter);
    private void Fighter(PcFighter fighter, int x, int y, int size = 19,int lineHeight=25)
    { Text(FighterName(fighter), x, y, size); Text($"HP {fighter.Hp}/{fighter.MaxHp}", x, y + lineHeight, size); Text($"Ki {fighter.Ki}/{fighter.MaxKi}", x, y + lineHeight*2, size); }
    private void DrawActor(int id, float x, float y, float scale, bool flip)
    {
        var image = content.Data.Images.FirstOrDefault(i => i.Id.StartsWith($"actors/{id}/", StringComparison.Ordinal));
        if (image is null) return;
        if (!textures.TryGetValue(image.Id, out var texture)) textures[image.Id] = texture = Texture(content.Pixels(image.Id), image.Width, image.Height);
        Raylib.DrawTexturePro(texture, new(0, 0, flip ? -image.Width : image.Width, image.Height), new(x - image.Width * scale / 2, y - image.Height * scale, image.Width * scale, image.Height * scale), Vector2.Zero, 0, Color.White);
    }
    private sealed class WindowOwner(IntPtr handle) : IWin32Window { public IntPtr Handle { get; } = handle; }
    private unsafe void OpenCharacters()
    {
        controllerInput.Suspend();
        debt = 0;
        if (title || !session.CanOpenCharacterTools)
        { notice = "Characters: available while walking, choosing battle orders or at the spaceship training menu (F2)."; return; }
        using var dialog = new PcCharacterTestDialog(session);
        dialog.ShowDialog(new WindowOwner((IntPtr)Raylib.GetWindowHandle()));
        debt = 0;
        if (dialog.Applied) { ResetOrders(); notice = "Testing edits applied. Save normally to keep this assisted session."; }
    }
    private static unsafe Texture2D Texture(byte[] rgba, int width, int height)
    {
        fixed (byte* pointer = rgba)
        { var image = new Image { Data = pointer, Width = width, Height = height, Mipmaps = 1, Format = PixelFormat.UncompressedR8G8B8A8 }; var result = Raylib.LoadTextureFromImage(image); Raylib.SetTextureFilter(result, TextureFilter.Point); return result; }
    }
    private static unsafe void Upload(Texture2D texture, byte[] rgba) { fixed (byte* pointer = rgba) Raylib.UpdateTexture(texture, pointer); }
    public void Dispose()
    {
        if(saveFeedbackTextureReady)Raylib.UnloadTexture(saveFeedbackTexture);
        if(battleSurfaceReady)Raylib.UnloadTexture(battleSurface);
        if(nativeCaptionSurfaceReady)Raylib.UnloadTexture(nativeCaptionSurface);
        if (!opened) return;
        CloseAudio();
        foreach (var texture in textures.Values) Raylib.UnloadTexture(texture);
        Raylib.UnloadTexture(field); ui.Dispose(); Raylib.CloseWindow();
    }
}
