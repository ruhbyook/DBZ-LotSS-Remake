using DbzLotss.RemakeRuntime;
using Raylib_cs;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    private PcBattleUiMode originalBattleMode;
    private int originalBattleCursor;
    private PcBattleState? originalBattleOwner;
    private int originalBattleRound;
    private bool originalEnemyInfoHeld;
    private bool OriginalBattleUiAvailable => content.Data.BattleUi is not null;
    private readonly record struct OriginalBattleInput(int Direction = 0, bool Confirm = false,
        bool Cancel = false, bool Fight = false, bool Items = false, bool Run = false, bool Dende = false, int Horizontal = 0)
    {
        public bool EnemyInfo { get; init; }
        public bool FinishSelection { get; init; }
    }

    private void ResetOriginalBattleUi()
    {
        raditzSpCaption = null; raditzSpDebt = 0; raditzSpReservations.Clear();
        originalEnemyInfoHeld = false;
        originalBattlePartyMenu = null;
        originalBattleMenuCursor = 0;
        originalBattleMode = PcBattleUiMode.Commands;
        originalBattleCursor = 0;
        originalBattleOwner = session.State.Battle;
        originalBattleRound = session.State.Battle?.Round ?? 0;
    }

    // Called only after story/training/reward and event-playback ownership.
    private bool UpdateOriginalBattlePlanning(OriginalBattleInput? injected = null)
    {
        bool Pressed(KeyboardKey key) => injected is not { } input ? Key(key) : key switch
        {
            KeyboardKey.Down or KeyboardKey.Right or KeyboardKey.S or KeyboardKey.D => input.Direction > 0,
            KeyboardKey.Up or KeyboardKey.Left or KeyboardKey.W or KeyboardKey.A => input.Direction < 0,
            KeyboardKey.H => input.Confirm,
            KeyboardKey.Enter => false,
            KeyboardKey.G => input.Cancel,
            KeyboardKey.Space => input.Fight,
            KeyboardKey.Y => input.FinishSelection,
            KeyboardKey.I => input.Items,
            KeyboardKey.R => input.Run,
            KeyboardKey.K => input.Dende,
            _ => false
        };
        if (!OriginalBattleUiAvailable) return false;
        if(session.RaditzDialogueActive||session.ItemActivationActive)return true;
        var battle = session.State.Battle!;
        if (!ReferenceEquals(originalBattleOwner, battle) || originalBattleRound != battle.Round)
            ResetOriginalBattleUi();
        // 01:9A36 reads47 &40: SNES X (keyboard Y/north face).
        // 01:9E12 accepts A/Yes; B or No returns to fighter selection.
        if(originalBattleMode==PcBattleUiMode.FightConfirmation)
        {
            var finishDirection=Pressed(KeyboardKey.Down)||Pressed(KeyboardKey.Right)||Pressed(KeyboardKey.S)||Pressed(KeyboardKey.D)?1:
                Pressed(KeyboardKey.Up)||Pressed(KeyboardKey.Left)||Pressed(KeyboardKey.W)||Pressed(KeyboardKey.A)?-1:0;
            if(finishDirection!=0){MoveOriginalCursor(2,finishDirection);AudioBattleMenu(1);}
            if(Pressed(KeyboardKey.G)){AudioBattleMenu(2);SelectBattleMode(PcBattleUiMode.Fighters);}
            else if(Pressed(KeyboardKey.H))
            {AudioBattleMenu(2);if(originalBattleCursor==0)CommitOriginalOrders();else SelectBattleMode(PcBattleUiMode.Fighters);}
            return true;
        }
        if(originalBattleMode==PcBattleUiMode.Fighters&&orders.Count>0&&Pressed(KeyboardKey.Y))
        {AudioBattleMenu(2);SelectBattleMode(PcBattleUiMode.FightConfirmation);return true;}
        // 01:A0A2 waits for A, or B back to the card chooser. Pending
        // group confirmation cannot be bypassed by PC fight/item/run shortcuts.
        if (originalBattleMode == PcBattleUiMode.AllTargets)
        {
            if (Pressed(KeyboardKey.G)) { AudioBattleMenu(2); SelectBattleMode(PcBattleUiMode.Cards); }
            else if (Pressed(KeyboardKey.H))
            { AudioBattleMenu(2); AssignOriginalOrder(session.PlanningPlayers.ToArray()); }
            return true;
        }
        if (originalBattleMode == PcBattleUiMode.NeedKi)
        {
            if (Pressed(KeyboardKey.H) || Pressed(KeyboardKey.G))
            {
                var row = originalBattleCursor;
                SelectBattleMode(PcBattleUiMode.Skills);
                originalBattleCursor = row;
                AudioBattleMenu(2);
            }
            return true;
        }
        if (UpdateRaditzSpPlanning(injected)) return true;
        originalEnemyInfoHeld = (injected?.EnemyInfo ?? Held(KeyboardKey.Y)) &&
            originalBattleMode == PcBattleUiMode.Commands && session.CanInspectBattleEnemies;
        if (originalEnemyInfoHeld) return true;
        if (UpdateOriginalBattleItems(injected)) return true;
        if (session.CanOpenBattleItems && battleItemsOpen)
        {
            originalBattleMode = PcBattleUiMode.Items;
            UpdateBattleItems();
            if (!battleItemsOpen) SelectBattleMode(PcBattleUiMode.Commands);
            return true;
        }
        if (session.CanOpenDendeRecovery && Pressed(KeyboardKey.K)) { originalBattlePartyMenu = null; OpenDendeRecovery(); return true; }
        if (session.CanOpenBattleItems && Pressed(KeyboardKey.I)) { AudioBattleMenu(2); OpenOriginalBattleItems(); return true; }
        if (session.CanAttemptRun && Pressed(KeyboardKey.R))
        {
            if(session.InBountyCourse){session.TryRun();ResetOrders();}
            else AttemptOriginalRun();
            return true;
        }
        var players = session.PlanningPlayers.ToArray();
        if (players.Length == 0) { session.CommitRound([]); ResetOrders(); return true; }
        if (originalBattleMode != PcBattleUiMode.Status && !players.Contains(activePlayer) ||
            (uint)activePlayer >= session.State.Party.Count) activePlayer = players[0];
        // Native Start/Select do not confirm or commit an incomplete round.
        var cancel = Pressed(KeyboardKey.G);
        var accept = Pressed(KeyboardKey.H);
        var direction = Pressed(KeyboardKey.Down) || Pressed(KeyboardKey.Right) || Pressed(KeyboardKey.S) || Pressed(KeyboardKey.D) ? 1 :
            Pressed(KeyboardKey.Up) || Pressed(KeyboardKey.Left) || Pressed(KeyboardKey.W) || Pressed(KeyboardKey.A) ? -1 : 0;
        if (direction != 0) AudioBattleMenu(1);
        if (accept || cancel) AudioBattleMenu(2);
        if (UpdateOriginalBattlePartyMenu(injected)) return true;
        switch (originalBattleMode)
        {
            case PcBattleUiMode.Commands:
                MoveOriginalCursor(session.InBountyCourse ? 3 : RaditzSpRootAvailable ? 5 : 4, direction);
                if(session.InBountyCourse)
                {
                    if(!accept)break;
                    if(originalBattleCursor==0)
                    {
                        if(session.OptionalTrainingMenuActive)session.ChooseOptionalTraining(0);
                        SelectBattleMode(PcBattleUiMode.Attack);
                    }
                    else if(originalBattleCursor==1){session.TryRun();ResetOrders();}
                    else SelectBattleMode(PcBattleUiMode.Status);
                    break;
                }
                if (cancel && orders.Count > 0) { ClearOrdersPreservingSpBindings(); notice = ""; }
                if (!accept) break;
                if (RaditzSpRootAvailable && originalBattleCursor == 0)
                { SelectBattleMode(PcBattleUiMode.RaditzSpRoster); break; }
                switch (originalBattleCursor - (RaditzSpRootAvailable ? 1 : 0))
                {
                    case 0: SelectBattleMode(PcBattleUiMode.Attack); break;
                    case 1: OpenOriginalBattleItems(); break;
                    case 2: AttemptOriginalRun(); break;
                    case 3:
                        SelectBattleMode(session.Data.FieldMenuArtwork?.Party is not null
                            ? PcBattleUiMode.GeneralMenu : PcBattleUiMode.Status);
                        if (originalBattleMode == PcBattleUiMode.GeneralMenu) session.BeginBattleMenuClock();
                        break;
                }
                break;
            case PcBattleUiMode.GeneralMenu:
                MoveOriginalCursor(3, direction);
                originalBattleMenuCursor = originalBattleCursor;
                if (cancel) SelectBattleMode(PcBattleUiMode.Commands);
                else if (accept) OpenOriginalBattlePartyMenu();
                break;
            case PcBattleUiMode.Attack:
                MoveOriginalCursor(2, direction);
                if (cancel) SelectBattleMode(PcBattleUiMode.Commands);
                else if (accept)
                {
                    if (originalBattleCursor == 0) SelectBattleMode(PcBattleUiMode.Fighters);
                    else AutoOriginalOrders(players);
                }
                break;
            case PcBattleUiMode.Fighters:
            case PcBattleUiMode.Status:
                var roster = originalBattleMode == PcBattleUiMode.Status
                    ? Enumerable.Range(0, session.State.Party.Count).ToArray() : players.Where(player => !orders.Any(order => order.Player == player && order.Skill == PcSession.GrabSkill)).ToArray();
                if (roster.Length == 0) { SelectBattleMode(PcBattleUiMode.Commands); break; }
                if (!roster.Contains(activePlayer)) activePlayer=roster[0];
                if (direction != 0)
                    activePlayer = roster[(Array.IndexOf(roster, activePlayer) + direction + roster.Length) % roster.Length];
                if (cancel)
                {
                    if (originalBattleMode == PcBattleUiMode.Status) SelectBattleMode(PcBattleUiMode.Commands);
                    else UndoPreviousOriginalOrder();
                    break;
                }
                if (!accept || originalBattleMode == PcBattleUiMode.Status) break;
                if (TryOpenSelectedDendeRecovery(activePlayer)) break;
                // Reassigning one fighter returns only that fighter's draft card.
                orders.RemoveAll(order => order.Player == activePlayer);
                var free = FreeOriginalCards();
                if (session.IsChargingSpiritBomb(activePlayer))
                {
                    selectedSkill = session.ManualSkills(activePlayer, -1).FirstOrDefault();
                    SelectBattleMode(PcBattleUiMode.Skills);
                }
                else if (free.Length == 0)
                    notice = "All five cards are assigned. Choose an assigned fighter to change that order.";
                else { selectedCard = free[0]; SelectBattleMode(PcBattleUiMode.Cards); }
                break;
            case PcBattleUiMode.Cards:
                var cards = FreeOriginalCards();
                if (cards.Length == 0) { SelectBattleMode(PcBattleUiMode.Fighters); break; }
                if (!cards.Contains(selectedCard)) selectedCard = cards[0];
                if (direction != 0)
                    selectedCard = cards[(Array.IndexOf(cards, selectedCard) + direction + cards.Length) % cards.Length];
                if (cancel) { SelectBattleMode(PcBattleUiMode.Fighters); break; }
                if (!accept) break;
                var choices = session.RaditzSupportArtworkAvailable ? session.OrdinaryCardSkills(activePlayer, selectedCard) : session.ManualSkills(activePlayer, selectedCard);
                if (choices.Count == 0) { notice = "No available action for this card."; break; }
                selectedSkill = choices[0];
                if (choices.Count == 1 && choices[0] <= 0) OpenOriginalTargets();
                else SelectBattleMode(session.RaditzSupportArtworkAvailable && session.RaditzSpPlayers.Contains(activePlayer) ? PcBattleUiMode.RaditzCardSkills : PcBattleUiMode.Skills);
                break;
            case PcBattleUiMode.Skills:
            case PcBattleUiMode.RaditzCardSkills:
                var skills = session.RaditzSupportArtworkAvailable ? session.OrdinaryCardSkills(activePlayer, selectedCard) : session.ManualSkills(activePlayer, selectedCard);
                if (skills.Count == 0) { SelectBattleMode(PcBattleUiMode.Fighters); break; }
                MoveOriginalCursor(skills.Count, direction);
                selectedSkill = skills[originalBattleCursor];
                if (cancel) SelectBattleMode(session.IsChargingSpiritBomb(activePlayer) ? PcBattleUiMode.Fighters : PcBattleUiMode.Cards);
                else if (accept)
                {
                    if (!session.AvailableSkills(activePlayer, selectedCard).Contains(selectedSkill))
                    {
                        var row = originalBattleCursor;
                        SelectBattleMode(PcBattleUiMode.NeedKi);
                        originalBattleCursor = row;
                    }
                    else OpenOriginalTargets();
                }
                break;
            case PcBattleUiMode.Targets:
                var targets = OriginalEnemyTargets();
                if (targets.Length == 0) { SelectBattleMode(PcBattleUiMode.Cards); break; }
                if (!targets.Contains(selectedTarget)) selectedTarget = targets[0];
                if (direction != 0)
                    selectedTarget = targets[(Array.IndexOf(targets, selectedTarget) + direction + targets.Length) % targets.Length];
                if (cancel) ReturnFromOriginalTargets();
                else if (accept) AssignOriginalOrder(players);
                break;
            case PcBattleUiMode.Run:
                // Script16's command25 is an immediate action owner.
                AttemptOriginalRun();
                break;
            default:
                SelectBattleMode(PcBattleUiMode.Commands);
                break;
        }
        return true;
    }

    private void MoveOriginalCursor(int count, int direction)
        => originalBattleCursor = count == 0 ? 0 : (originalBattleCursor + direction + count) % count;

    private void SelectBattleMode(PcBattleUiMode mode)
    {
        if (mode != PcBattleUiMode.GeneralMenu) originalBattlePartyMenu = null;
        originalBattleMode = mode;
        originalBattleCursor = 0;
        debt = 0;
    }

    private int[] FreeOriginalCards() => Enumerable.Range(0, session.State.Hand.Count)
        .Where(card => !orders.Any(order => PcSession.UsesBattleCard(order) && order.Card == card)&&!raditzSpReservations.Any(row=>row.Card==card)).ToArray();

    // Chooser order follows the displayed rows, while orders retain enemy IDs.
    private int[] OriginalEnemyTargets() => session.BattleOrderTargets(activePlayer,
        PcSession.IsSpiritContinuation(selectedSkill) ? -1 : selectedCard, selectedSkill)
        .OrderBy(target => target < 0 ? int.MinValue : content.Data.BattleUi!.EnemyRows[
            Math.Clamp(session.State.Battle!.Enemies[target].FormationSlot, 0, 4)]).ToArray();

    private void OpenOriginalTargets()
    {
        var targets = OriginalEnemyTargets();
        if (targets.Length == 0) { notice = "No available target."; return; }
        selectedTarget = targets[0];
        if (targets.Length == 1 && selectedTarget == PcSession.AllBattleTargets)
        {
            // Physical favorite/Z/status cards use 01:9CC5/A0A2's prompt.
            // Forced group Ki skills retain 01:9EF0's direct assignment.
            if (session.State.Hand[selectedCard].Style != 5)
                SelectBattleMode(PcBattleUiMode.AllTargets);
            else AssignOriginalOrder(session.PlanningPlayers.ToArray());
            return;
        }
        SelectBattleMode(PcBattleUiMode.Targets);
    }

    private void AssignOriginalOrder(int[] players)
    {
        var card = PcSession.IsSpiritContinuation(selectedSkill) ? -1 : selectedCard;
        if (card >= 0 && orders.Any(order => order.Card == card))
        { notice = "This card is assigned."; SelectBattleMode(PcBattleUiMode.Cards); return; }
        orders.RemoveAll(order => order.Player == activePlayer);
        orders.Add(new(activePlayer, card, selectedSkill, selectedTarget));
        var remaining = players.Where(player => !orders.Any(order => order.Player == player)).ToArray();
        var spiritRemaining = remaining.Any(session.IsChargingSpiritBomb);
        if (remaining.Length == 0 || FreeOriginalCards().Length == 0 && !spiritRemaining)
        { CommitOriginalOrders(); return; }
        activePlayer = remaining[0];
        SelectBattleMode(PcBattleUiMode.Fighters);
    }

    private IReadOnlyList<int> OriginalManualSkills() => session.RaditzSupportArtworkAvailable
        ? session.OrdinaryCardSkills(activePlayer, selectedCard) : session.ManualSkills(activePlayer, selectedCard);

    private void ReturnFromOriginalTargets()
    {
        // 01:9F6D clears the staged action and reopens the skill owner at row0.
        // Ordinary physical cards (and depleted Ki-card fallback) return Cards.
        var skills = OriginalManualSkills();
        if (session.IsChargingSpiritBomb(activePlayer) ||
            session.State.Hand[selectedCard].Style == 5 && skills.Any(skill => skill > 0))
        {
            SelectBattleMode(PcBattleUiMode.Skills);
            selectedSkill = skills[0];
        }
        else SelectBattleMode(PcBattleUiMode.Cards);
    }

    private void UndoPreviousOriginalOrder()
    {
        // 01:9AE6..9BF5 removes the last ordinary ready record and restores
        // its native chooser. Cardless/bound SP has a distinct retained owner.
        var prior = orders.LastOrDefault(order => order.Skill != PcSession.GrabSkill);
        if (prior is null) { SelectBattleMode(PcBattleUiMode.Attack); return; }
        orders.Remove(prior);
        activePlayer = prior.Player; selectedCard = prior.Card;
        selectedSkill = prior.Skill; selectedTarget = prior.Target;
        if (session.IsChargingSpiritBomb(activePlayer) ||
            session.State.Hand[selectedCard].Style == 5 && OriginalManualSkills().Any(skill => skill > 0))
        { SelectBattleMode(PcBattleUiMode.Skills); selectedSkill = OriginalManualSkills()[0]; }
        else if (prior.Target == PcSession.AllBattleTargets)
            SelectBattleMode(PcBattleUiMode.Cards);
        else SelectBattleMode(PcBattleUiMode.Targets);
    }

    // A card or skill can change after the target cursor was set. Recheck
    // retained orders too, including a manual draft handed over to Auto.
    private bool ValidateBattleDraft()
    {
        for(int i=0;i<orders.Count;i++)
        {
            var order=orders[i];
            var targets=session.BattleOrderTargets(order.Player,order.Card,order.Skill);
            if(targets.Contains(order.Target))continue;
            if(targets is [PcSession.AllBattleTargets] && order.Target>=0 &&
               order.Target<session.State.Battle!.Enemies.Count)
            {
                orders[i]=order with { Target=PcSession.AllBattleTargets };
                continue;
            }

            // Never substitute a different skill or pick a new enemy for the player.
            orders.RemoveAt(i);
            activePlayer=order.Player;
            selectedCard=order.Card;
            selectedSkill=0;
            selectedTarget=0;
            SelectBattleMode(PcBattleUiMode.Fighters);
            notice="Action unavailable. Choose another card or skill.";
            return false;
        }
        return true;
    }

    private void CommitOriginalOrders()
    {
        if(!ValidateBattleDraft())return;
        session.CommitRoundWithSpReservations(orders,raditzSpReservations);
        ResetOrders();
        ResetOriginalBattleUi();
    }

    private void AutoOriginalOrders(int[] players)
    {
        if(!ValidateBattleDraft())return;
        session.CommitAutomaticRoundWithSpReservations(orders,raditzSpReservations);
        ResetOrders();
        ResetOriginalBattleUi();
    }

    private void OpenOriginalBattleItems()
    {
        if (!session.CanOpenBattleItems) { notice = "Items are unavailable."; return; }
        battleItemSlot = Math.Clamp(battleItemSlot, 0, Math.Max(0, session.State.Inventory.Count - 1));
        battleItemTarget = session.BattleItemTargets(battleItemSlot).FirstOrDefault();
        originalBattleItems = content.Data.FieldMenuArtwork is null ? null : new(session, battleItemSlot);
        battleItemsOpen = true;
        SelectBattleMode(PcBattleUiMode.Items);
    }

    private PcBattleUiSelection OriginalBattleSelection()
    {
        var mode = originalBattleItems is { Active: true } ? PcBattleUiMode.Commands : originalBattleMode;
        var cursor = originalBattleCursor;
        if (session.InKingKaiTraining || session.InGravityTraining || session.InPiccoloTraining || session.PiccoloTrainingIntroductionActive)
        {
            var menu = session.InKingKaiTraining ? session.State.KingKaiMenu : session.InPiccoloTraining || session.PiccoloTrainingIntroductionActive
                ? session.State.Story!.Piccolo!.Menu : session.State.Story!.Gravity!.Menu;
            mode = menu switch
            {
                PcKingKaiMenu.Commands => PcBattleUiMode.TrainingCommands,
                PcKingKaiMenu.Cards => PcBattleUiMode.Cards,
                PcKingKaiMenu.StopConfirmation => PcBattleUiMode.TrainingStop,
                _ => PcBattleUiMode.TrainingMenu
            };
            cursor = menu==PcKingKaiMenu.StopConfirmation ? trainingStopChoice : kingKaiChoice;
        }
        return new(mode, cursor, activePlayer, selectedCard, selectedSkill, selectedTarget, orders.ToArray())
        {
            SpReservations = raditzSpReservations.ToArray(),
            SupportCaption = raditzSpCaption,
            EnemyInfo = originalEnemyInfoHeld,
            EnemyCardPreview = PiccoloCardPreviewTarget(),
            PartyMenu = originalBattlePartyMenu?.View,
            Item = battleItemSlot, ItemTarget = battleItemTarget,
            Wish = porungaOpen ? porungaWish : null, Drop = inventoryDrop is not null, DropYes = dropYes
        };
    }

    private void DrawOriginalBattleUi()
    {
        var pixels=ComposeOriginalBattleItems(PcBattleUiRenderer.Render(session,
            OriginalBattleSelection(), session.MoonPresentationCaption ?? notice));
        if (session.ModBattlePage is {} page)
            pixels=PcDialogueRenderer.ComposePage(session,pixels,page,displayFrame:0,revealing:false,continuation:true);
        DrawGameScreen(pixels);
    }
}
