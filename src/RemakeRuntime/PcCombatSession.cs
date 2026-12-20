using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Actions;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Random;

namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    public const int GrabSkill = -1;
    // Galick Gun29 selects effect3C: no special result override in05:A291/A581.
    private static bool DamageAction(int action) => action is 0 or 1 or 2 or 3 or 5 or 6 or 7 or 8 or 9 or 10 or 12 or 13 or 14 or 15 or 16 or 17 or 18 or 19 or 20 or 21 or 22 or 23 or 24 or 25 or 27 or 55 or 28 or 29 or 32 or 33 or 35 or 38 or 39 or 40 or 41 or 43 or 0x34 or 36 or 48 or 50 or 53 or 54 or 42 or 45 or 63;
    public static bool SupportsSkillSelector(byte selector) => selector != 255 && (selector is 0 or 1 or 2 or 3 or 4 or 5 or 6 or 7 or 8 or 9 or 10 or 17 or 18 or 19 or 20 or 25 or 26 or 27 or 28 or 29 or 30 or 31 or 59 or 60 or 61 or 62 or 0x33 or 0x34 or 0x35 or 0x38 or 0x39 or 0x3A or 44 or 45 or 46 or 47 or 63 or 35 or 36 or 42 or 13 or 16 or 40 or 41 or 43 or 12 or 37 or 64);
    public IReadOnlyList<int> SupportedSkills(int actor) => Data.Actor(actor).Skills
        .Where(s => SupportsSkillSelector(s.Selector))
        .Select(s => s.Slot).ToArray();
    public IReadOnlyList<int> PlanningPlayers => SaiyanAmbushActive?[]:State.Party.Select((p, i) => (p, i))
        .Where(v => v.p.Hp > 0 && v.p.CanReceiveOrders && v.p.BattlePresent && !(State.Battle?.RaditzStage == PcRaditzStage.Held && State.Battle.Holder == v.i))
        .Select(v => v.i).ToArray();
    private bool CanGrab(int player) => State.Battle is { Encounter: 5, GohanSupportFlags: not 0, RaditzStage: PcRaditzStage.Free or PcRaditzStage.GrabQueued } &&
        State.Story?.Stage == PcStoryStage.RaditzBattle && State.Party[player].Curve == 0 && State.Party[player].Hp > 0 &&
        State.Battle.Enemies.Any(e => e.Id == 2 && e.Hp > 0);
    public IReadOnlyList<int> AvailableSkills(int player, int card)
    {
        if(RaditzDialogueActive||SaiyanAmbushActive||HandChangeActive||CardUtilityActive)return [];
        if((uint)player>=State.Party.Count||!PlanningPlayers.Contains(player))return [];
        if(IsChargingSpiritBomb(player))return State.Party[player].Ki>=30?new[]{KeepSpiritBomb,ThrowSpiritBomb}:[];
        if(card == -1 && CanGrab(player)) return [GrabSkill];
        if((uint)card>=State.Hand.Count)return [];
        if(InPiccoloTraining)return State.Story!.Piccolo!.Menu==PcKingKaiMenu.Cards&&!State.Battle!.UsedCards.Contains(card)?new[]{0}:[];
        if(InGravityTraining)return State.Story!.Gravity!.Menu==PcKingKaiMenu.Cards&&!State.Battle!.UsedCards.Contains(card)?new[]{0}:[];
        if (InKingKaiTraining) return State.KingKaiMenu == PcKingKaiMenu.Cards && !State.Battle!.UsedCards.Contains(card) ? new[] { 0 } : [];
        var fighter = State.Party[player]; var selected = State.Hand[card];
        if (ModHero(player) is {} hero)
            return Enumerable.Range(0, hero.Moves.Length)
                .Where(slot => slot == 0 || selected.Style == 5 && hero.Moves[slot].Source.KiCost <= fighter.Ki).ToArray();
        var skills = SupportedSkills(fighter.Id).Where(slot => slot == 0 || selected.Style == 5 && (fighter.Id!=58||slot!=6||(fighter.RosterIdentity??fighter.Curve)==0) &&
            Data.ResolveAction(fighter.Id, slot, selected.Attack).KiCost+(fighter.Id==58&&slot==6&&fighter.Kaioken is{Active:true}?10:0) <= fighter.Ki).ToList();
        if (CanGrab(player)) skills.Add(GrabSkill);
        return skills;
    }
    // 01:9C4A ->03:826F/87D6 tests whether any special action is payable.
    // 03:8717 then displays the complete list, not only affordable entries.
    // With no payable special, the Ki card follows the ordinary physical path.
    // AvailableSkills remains the strict command/Auto/save eligibility contract.
    public IReadOnlyList<int> ManualSkills(int player, int card)
    {
        var skills = AvailableSkills(player, card);
        if (InKingKaiTraining || InGravityTraining || InPiccoloTraining ||
            (uint)card >= State.Hand.Count || State.Hand[card].Style != 5) return skills;
        if (!skills.Any(slot => slot > 0)) return skills;
        var fighter = State.Party[player];
        if (ModHero(player) is {} hero) return Enumerable.Range(1, hero.Moves.Length - 1).ToArray();
        return SupportedSkills(fighter.Id).Where(slot => slot > 0 &&
            (fighter.Id != 58 || slot != 6 || (fighter.RosterIdentity ?? fighter.Curve) == 0))
            .Concat(skills.Where(slot => slot == GrabSkill)).ToArray();
    }

    // 01:97A3: X inspects ordinary opponents, except the source's eight
    // hidden Frieza records in physical slot0. It does not consume a Scouter.
    public bool CanInspectBattleEnemies => !RaditzDialogueActive && !EncounterIntroductionActive && State.Phase == PcPhase.Battle &&
        State.Battle is { ScouterScan: null } battle && battle.EventCursor == battle.Events.Count &&
        battle.Enemies.FirstOrDefault(enemy => enemy.FormationSlot == 0 && enemy.BattlePresent)?.Id
            is not (53 or 54 or 55 or 56 or 78 or 99 or 100 or 104);

    public string SkillName(int player, int card, int skill)
    {
        if (ModHero(player) is {} hero) return hero.Moves[skill].Source.Name ?? "Attack";
        if (skill == GrabSkill) return "Grab Raditz";
        if(skill==KeepSpiritBomb)return "Keep charging Spirit Bomb";
        if(skill==ThrowSpiritBomb)return (State.Battle!.SpiritBomb!.Charge&0x8F)>=0x85?"Throw charged Spirit Bomb":"Throw Spirit Bomb";
        if(State.Party[player].Id==58&&skill==6)return "Spirit Bomb: start charging";
        var action = Data.ResolveAction(State.Party[player].Id, skill, State.Hand[card].Attack);
        return action.ActionId == 9 && State.Party[player].Curve == 2 ? "Special Beam Cannon" : Data.Actions.Single(a => a.Id == action.ActionId).Name;
    }
    public int SkillCost(int player, int card, int skill) =>
        ModHero(player) is {} hero ? hero.Moves[skill].Source.KiCost : skill == GrabSkill ? 0 : IsSpiritContinuation(skill)?20+(State.Party[player].Kaioken is{Active:true}?10:0):Data.ResolveAction(State.Party[player].Id, skill, State.Hand[card].Attack).KiCost+(State.Party[player].Id==58&&skill==6&&State.Party[player].Kaioken is{Active:true}?10:0);

    // Resolve against a detached domain state so invalid/unported commands and
    // calculation failures never partially spend cards, Ki, HP or random state.
    public void CommitRound(IReadOnlyList<PcOrder> orders)
    {
        if(FinalPlanningActive)throw new InvalidOperationException("Battle planning is still loading.");
        if(InBountyCourse&&!State.Story!.OptionalTraining!.ChoosingCards)throw new InvalidOperationException("Choose Atk before selecting course cards.");
        var candidate = new PcSession(Content, JsonSerializer.Deserialize<PcSave>(Save())!);
        candidate.ResolveRound(orders); State = candidate.State;
    }
    private ActionListEntry RememberPartySelection(ActionListEntry action)
    {
        if(PartyBodyOwner is{} body)PcPartyBodyRules.RecordSelection(body,action);
        else if(InGinyuSolo&&action.SelectorKey is >=0x38 and <=0x3E)State.Battle!.SpiritRescanKey=(byte)(action.SelectorKey|128);
        return action;
    }
    private void ResolveRound(IReadOnlyList<PcOrder> orders, bool automatic = false, IReadOnlyList<PcRaditzSpReservation>? reservedSpCards = null, bool skipRaditzDialogue = false)
    {
        var admittedOrders=orders;
        var battle = State.Battle;
        reservedSpCards ??= [];
        ValidateRaditzSpReservations(reservedSpCards);
        if(orders.Any(order=>UsesBattleCard(order)&&reservedSpCards.Any(row=>row.Card==order.Card)))
            throw new ArgumentException("A spent SP card cannot be assigned again.");
        if (RaditzDialogueActive || SaiyanAmbushActive || HandChangeActive || BattleRecoveryActive || EncounterIntroductionActive || ItemActivationActive || DendeRecoveryActive || CardUtilityActive || State.Phase != PcPhase.Battle || battle is null || battle.ScouterScan is not null || battle.EventCursor != battle.Events.Count)
            throw new InvalidOperationException("Complete the current battle presentation first.");
        EnsureGeneralBodyChange();
        var players = State.Party.Select(p => p.ToRecord(Data)).ToArray();
        var aliveBeforeContact=players.Select(p=>p.CurrentHp>0&&(p.SlotFlags&64)!=0).ToArray();
        var roundRoster=players.Select(p=>p.CurrentHp>0).ToArray();
        if(State.Story?.FinalFrieza is{Phase:PcFinalFriezaPhase.Battle,KnockoutMask:null} oldFinal)
            oldFinal.KnockoutMask=players.Where(p=>p.CurrentHp==0).Aggregate((byte)0,(mask,p)=>(byte)(mask|PcFinalGokuForm.KnockoutBit(p.CardId)));
        // Defeat owns an already-lost scripted battle before round-entry rules.
        // This also makes HP edits safe when Gohan/Goku is a required survivor.
        if(ZarbonDefeated(players,roundEntry:roundRoster))
        {battle.Events.Clear();battle.ModMoves=null;battle.Hud=null;battle.PhysicalVisuals=null;battle.SkillVisuals=null;battle.NativeSkills=null;battle.NativeActionCompletions=null;battle.SuperSaiyanVisuals=null;battle.EventCursor=0;State.Phase=PcPhase.Defeat;return;}
        var living = PlanningPlayers;
        if (automatic)
            foreach (var retained in orders)
                if (!living.Contains(retained.Player) || !AvailableSkills(retained.Player, retained.Card).Contains(retained.Skill) ||
                    !BattleOrderTargets(retained.Player, retained.Card, retained.Skill).Contains(retained.Target))
                    throw new ArgumentException("Invalid retained automatic-round draft.");
        if (orders.Select(order => order.Player).Distinct().Count() != orders.Count ||
            orders.Where(order => UsesBattleCard(order)).Select(order => order.Card).Distinct().Count() !=
            orders.Count(order => UsesBattleCard(order)))
            throw new ArgumentException("Assign a different card to each participating fighter.");
        var automaticPlan = automatic ? PrepareAutomaticRound(players, orders, reservedSpCards) : null;
        if (automaticPlan is not null) orders = automaticPlan.Orders;
        if (orders.Count==0&&living.Count!=0 || orders.Count(o=>UsesBattleCard(o))+reservedSpCards.Count>State.Hand.Count ||
            orders.Select(o=>o.Player).Distinct().Count()!=orders.Count || orders.Any(o=>!living.Contains(o.Player)) ||
            orders.Where(o=>UsesBattleCard(o)).Select(o => o.Card).Distinct().Count() != orders.Count(o=>UsesBattleCard(o)))
            throw new ArgumentException("Assign a different card to each participating fighter.");
        foreach (var order in orders)
            if (!automatic && (!AvailableSkills(order.Player, order.Card).Contains(order.Skill) || IsSpiritContinuation(order.Skill)&&order.Card!=-1 || !BattleOrderTargets(order.Player,order.Card,order.Skill).Contains(order.Target)))
                throw new ArgumentException("Invalid, unaffordable or unported battle order.");
        if(!skipRaditzDialogue&&TryBeginRaditzRoundDialogue(admittedOrders,automatic,reservedSpCards))return;
        if(State.Story?.Saiyan?.Phase==PcSaiyanPhase.VegetaRejoinedBattle)QuestFlag(31,false);
        battle.RunFailureLatched=false;
        var random=Random();
        var enemies = battle.Enemies.Select(p => p.ToRecord(Data)).ToArray();
        int powerDivisor=PreparePowers(players,enemies);
        var selectedActions = new Dictionary<int, ActionListEntry>(); var targets = new Dictionary<int, int>();
        var autoPlayers = automaticPlan?.Players ?? new HashSet<int>();
        var newlyMarkedKaioken = new HashSet<int>();
        foreach (var order in orders)
        {
            var p = players[order.Player];
            if (automaticPlan?.ChargingPlayers.Contains(order.Player) == true)
            {
                p.Control = 0x80;
                selectedActions.Add(order.Player, Data.ResolveAction(p.CardId, 6, p.CardAttack, battle.SpiritBomb?.Charge ?? 0));
                targets.Add(order.Player, 0);
                continue;
            }
            if(IsSpiritContinuation(order.Skill))
            {
                var charge=battle.SpiritBomb!;charge.Charge=(byte)(charge.Charge&0xBF);if(order.Skill==ThrowSpiritBomb)charge.Charge|=64;
                p.Control=0x80;selectedActions.Add(order.Player,SpiritAction(order.Player,order.Skill));targets.Add(order.Player,order.Skill==KeepSpiritBomb?0:order.Target);continue;
            }
            if (IsCardlessGrab(order))
            {
                // Original05 entry forces raw3C on the already-ready Goku.
                // SP never marks a new hand slot or replaces his card fields.
                p.Control = 0x80; selectedActions.Add(order.Player, new(60,60,0,255,255));
                targets.Add(order.Player,0); battle.RaditzStage=PcRaditzStage.GrabQueued;
                battle.Holder=order.Player; continue;
            }
            var card = State.Hand[order.Card];
            p.CardAttack = card.Attack; p.CardDefense = card.Defense; p.Mode = card.Style; p.Control = (byte)(0x80 | (order.Target==AllBattleTargets?8:order.Target));
            selectedActions.Add(order.Player, ModHero(order.Player) is {} hero
                ? new(0, 0, hero.Moves[order.Skill].Source.KiCost, 16, 4)
                : order.Skill==GrabSkill?new(60,60,0,255,255):Data.ResolveAction(p.CardId,order.Skill,card.Attack)); targets.Add(order.Player, order.Target);
            if(!automatic&&p.CardId==58&&order.Skill==6&&ModHero(order.Player)==null)battle.SpiritBomb=new(){Owner=order.Player,Charge=128};
            if (order.Skill == GrabSkill) { battle.RaditzStage = PcRaditzStage.GrabQueued; battle.Holder = order.Player; }
        }
        if (automatic) battle.AutomaticActionsUsed = true;
        if (automatic)
            foreach (var player in selectedActions.Keys.Order().ToArray())
                if (ModHero(player) == null && !orders.Any(order => order.Player == player && IsCardlessGrab(order)))
                selectedActions[player] = MaterializeAutomaticPlayer(players[player], players, enemies, player,
                    selectedActions[player], random, newlyMarkedKaioken);
        for(var i=0;i<players.Length;i++)
            if(State.Party[i].Id==74&&ModHero(i)==null&&players[i].CurrentHp>0&&!State.Party[i].Unavailable)
                selectedActions.Add(i,PcVegetaSupport.Begin(Data,players[i],random,CardStyleSeed));
        for(var i=0;i<players.Length;i++)
        {
            var action=selectedActions.GetValueOrDefault(i)?.ActionId??0;
            if(action==0x33)State.Party[i].Kaioken??=new();
            State.Party[i].Kaioken?.BeginRound(players[i],action);
            if (newlyMarkedKaioken.Contains(i) && State.Party[i].Kaioken is { } marked)
                marked.PreviousActive = false;
        }
        var startingConditions=State.Ailments?.ToList();
        TickAilments(players,startingConditions);
        battle.GohanState = PcGohanReactions.Prepare(battle.GohanState, players, enemies);
        if (battle.RaditzStage == PcRaditzStage.Held && battle.Holder is {} locked) players[locked].Control = 0xF0;
        if (!automatic)
            foreach(var selected in selectedActions.OrderBy(pair=>pair.Key))RememberPartySelection(selected.Value);
        var enemySkills = enemies.Select(e => !UsesPartyBodyAi(e.CardId) && e.CurrentHp > 0 && !PcEnemyActions.Supports(e.CardId) ? EnemySkill(e) : 0).ToArray();
        var enemyActions=enemies.Select((e,i)=>UsesPartyBodyAi(e.CardId)?ResolvePartyEnemy(e,players,random.AttackByte,battle.Enemies[i].FormationSlot):e.CurrentHp>0&&PcEnemyActions.Supports(e.CardId)?ResolveStatefulEnemy(e,players,random,battle.Enemies[i].FormationSlot):Data.ResolveEnemyAction(e.CardId,enemySkills[i],e.CardAttack,e.Mode)).ToArray();
        // The source cursor retains the most recently materialized list,
        // even if that fighter is knocked out before Purple Comet's turn.
        var actionListOwner=enemies.LastOrDefault(BattleRecordFlags.IsLivingPresent)?.CardId??0;
        foreach(var selected in selectedActions)players[selected.Key].ActionId=selected.Value.ActionId;
        for(var i=0;i<enemies.Length;i++)
        {
            enemies[i].ActionId=enemyActions[i].ActionId;
            enemies[i].Control|=(byte)(128|(enemies[i].Mode!=5&&enemies[i].Mode==enemies[i].FavoriteCardStyle?8:0));
        }
        TurnPrioritySelector.MarkSpecialActionRecords(players,enemies);
        // Original round entry returns a queued Moon to stock; selection
        // consumes it only if a ready Gohan is actually found.
        if(battle.MoonPending)State.Inventory.Add(new(20,128));
        var transfer=PcCardTransfer.Prepare(players,unchecked((byte)State.Ticks),random.AttackByte,battle.CardTransferState,out var transferState);
        battle.CardTransferState=transferState;
        var yajirobe=PrepareYajirobeRound(random);
        battle.Events.Clear();battle.PhysicalVisuals=null;battle.SkillVisuals=null;battle.NativeSkills=null;battle.NativeActionCompletions=null;battle.SuperSaiyanVisuals=null; battle.EventCursor = 0;
        battle.ModMoves = null;
        using var hud=new BattleHudCapture(this,battle,players,enemies,powerDivisor!=1);
        if(transfer.Mode is 128 or 131)battle.AppendEvent(new(transfer.Actor,false,transfer.Recipient,0,0,false,false,transfer.Mode==131?PcBattleEventKind.CardTransfer:PcBattleEventKind.CardRefused));
        var iterations = 0;
        while (!ZarbonDefeated(players,enemies,roundRoster) && players.Where((p,i)=>State.Party[i].CanReceiveOrders).Any(p => p.CurrentHp > 0&&(p.SlotFlags&64)!=0) && enemies.Any(p => p.CurrentHp > 0&&(p.SlotFlags&64)!=0))
        {
            if(battle.FatalContact!=null || TryGinyuDuoDeparture(players,enemies))break;
            if (++iterations > 128) throw new InvalidDataException("Combat turn did not release its orders.");
            var forced=PcCardTransfer.ForcedActor(players,battle.CardTransferState,out var forcedState);battle.CardTransferState=forcedState;
            var next = forced is{} forcedIndex?new DbzLotss.RemakeCore.Battle.Events.BattleActorRef(BattleSide.Player,forcedIndex):OriginalTurnPriority.Select(players, enemies, random).Actor;
            if(battle.CardTransferState!=130&&yajirobe is{} assist&&PcYajirobeSupport.Wins(assist.Card,next is{} ordinary?(ordinary.Side==BattleSide.Opponent?enemies:players)[ordinary.Index]:null))
            {
                ResolveYajirobe(players,enemies,assist.Card,assist.Target,random);yajirobe=null;continue;
            }
            if (next is null)
            {
                if(ResolveGohanSupport(players,enemies,random))continue;
                if(ResolveMoon(players,enemies,selectedActions,autoPlayers,random))continue;
                break;
            }
            var enemy = next.Value.Side == BattleSide.Opponent; var index = next.Value.Index;
            var actor = (enemy ? enemies : players)[index];
            var actionFirstEvent = battle.Events.Count;
            PcNativePowerRestored? nativePowerRestored = null;
            var others = enemy ? players : enemies;
            var helper=!enemy&&actor.CardId==74&&ModHero(index)==null;
            var eligible=PcAttackGroups.Eligible(others,enemy,enemy?null:battle.Enemies.Select(e=>e.FormationSlot).ToArray());
            var marked=PcAttackGroups.Marked(actor);var grouped=marked&&eligible.Length>1;
            if(marked&&!grouped)actor.Control&=0xF7;
            byte? targetOverride=null;
            var targetIndex = marked?eligible[0]:enemy||helper||autoPlayers.Contains(index) ? AutomaticTarget(actor, others, random,out targetOverride,enemy) : targets.GetValueOrDefault(index);
            targetIndex = Enumerable.Range(0, others.Length).Select(i => (targetIndex + i) % others.Length).First(i => others[i].CurrentHp > 0 && (others[i].SlotFlags&64)!=0 && (!enemy || others[i].Control>=128));
            if (enemy && !grouped && OpponentAt(index) is {} strategyOwner && Tactics(strategyOwner) is {} plan)
                targetIndex = SagaTarget(plan,others,targetIndex);
            var target = others[targetIndex]; var latch = random.AdvanceAttack();
            if(!enemy&&TryFinalGokuForm(players,enemies,index,targetIndex,random,latch))
            {
                CaptureNativeActionCompletion(players,enemies,actionFirstEvent,index,enemy,targetIndex,random);
                continue;
            }
            var grab = !enemy && battle.RaditzStage == PcRaditzStage.GrabQueued && battle.Holder == index;
            var action = grab ? new ActionListEntry(60, 60, 0, 255, 255) : enemy ? enemyActions[index] : selectedActions[index];
            PcModMove? chosenMove = null;
            if (!enemy && ModHero(index) is {} hero)
            {
                int slot = orders.First(order => order.Player == index).Skill;
                chosenMove = hero.Moves[action.KiCost <= actor.CurrentKi ? slot : 0];
            }
            else if (enemy && OpponentAt(index) is {} foe && foe.Actor.Id == actor.CardId &&
                (foe.Independent || action.ActionId == 0))
            {
                chosenMove = PreferredMove(foe, actor) ?? foe.Pick(battle.Enemies[index].ZoneEnemy != null ? battle.Enemies[index].ZoneTurn : battle.ModTurn, actor.CurrentKi, actor.CurrentHp);
            }
            if (chosenMove != null)
            {
                action = new(0, 0, chosenMove.Source.KiCost, 16, 4);
                // The player's favorite/Z card still owns the whole formation.
                // Project enemy tactics continue to select a single target.
                if (enemy) grouped = false;
                targetOverride = null;
            }
            if(targetOverride is{} replacement)action=new(action.SelectorKey,replacement,Data.Actions.Single(a=>a.Id==replacement).KiCost,action.Metadata,action.Scale);
            byte? selectedAttackModifier=null;
            if(action.ActionId==41&&!actor.HasStatusSkip&&!PcPurpleCometRules.PartnersPresent(enemies))
            {
                // 05:865D deliberately refreshes the opposing physical record
                // even for a player-side raw29. Preserve that original rule.
                var opponent=enemy?index:targetIndex;var record=enemies[opponent];
                var slot=PcPurpleCometRules.SelectReplacement(Data,record,actionListOwner);
                var once=battle.EnemyOnceFlags;
                var refreshed=record.Mode==5&&record.CardId!=75&&PcEnemyActions.Supports(record.CardId)
                    ? record.CardId==56?PcFinalEnemyActions.ResolveSelected(Data,record,players,random,ref once,battle.Enemies[opponent].FormationSlot,slot)
                        :PcEnemyActions.ResolveSelected(Data,record,random.AttackByte,ref once,battle.Enemies[opponent].FormationSlot,slot,players.Any(p=>p.SlotFlags>=192&&(p.SlotFlags&2)!=0))
                    :Data.ResolveAction(record.CardId,slot,record.CardAttack);
                if(record.Mode==5&&record.CardId==75)
                {
                    var adaptive=battle.EnemyAdaptiveFlags;
                    refreshed=PcOptionalVegetaActions.ResolveSelected(Data,record,players,random.AttackByte,ref adaptive,battle.Enemies[opponent].FormationSlot,slot);battle.EnemyAdaptiveFlags=adaptive;
                }
                battle.EnemyOnceFlags=once;enemyActions[opponent]=refreshed;
                record.ActionId=refreshed.ActionId;record.ActionMetadata=refreshed.Metadata;record.ActionScale=refreshed.Scale;actionListOwner=record.CardId;
                if(enemy){action=refreshed;selectedAttackModifier=0;}
            }
            actor.ActionId = action.ActionId;
            if(battle.CardTransferState==130&&!actor.HasStatusSkip)
            {battle.CardTransferState=131;battle.AppendEvent(new(index,enemy,targetIndex,action.ActionId,0,false,false,PcBattleEventKind.ForcedCardTurn));}
            var contactsCompleted=false;
            void CompleteContact(int contact)
            {
                if(State.Story?.FinalFrieza is{Phase:PcFinalFriezaPhase.Battle} final)
                    for(var i=0;i<players.Length;i++)
                    {
                        var alive=players[i].CurrentHp>0&&(players[i].SlotFlags&64)!=0;
                        if(aliveBeforeContact[i]&&players[i].CurrentHp==0)final.KnockoutMask=(byte)((final.KnockoutMask??0)|PcFinalGokuForm.KnockoutBit(players[i].CardId));
                        aliveBeforeContact[i]=alive;
                    }
                TryForceGinyuBodySwitch(players,enemies,enemy,enemyActions);
                if(PartyBodyOwner is{} body)PcPartyBodyRules.Complete(players,enemies,enemy?contact:index,enemy?index:contact,body);
                if(InGinyuSolo){var solo=State.Story!.GinyuSolo!;PcGinyuBodyRules.RestoreKnockouts(players[solo.BodyPlayer],enemies[0],solo,(enemy?contact:index)==solo.BodyPlayer,(enemy?index:contact)==0);}
            }
            if (enemy && battle.RaditzStage == PcRaditzStage.Held && battle.Holder is {} holder)
            {
                targetIndex = holder; target = players[holder]; var amount = (latch & 7) + 4;
                HurtHolder(players, enemies, amount, index, true, PcBattleEventKind.HoldDamage);
            }
            else if (TurnControl.ConsumeStatusTurn(actor).SkippedAction)
            {
                battle.AppendEvent(new(index, enemy, targetIndex, action.ActionId, 0, true, false, PcBattleEventKind.StatusSkipped));
                CaptureNativeSkippedTurn(players,enemies,index,enemy,targetIndex,random);
            }
            else if (grab)
            {
                battle.RaditzStage = PcRaditzStage.Held;
                battle.AppendEvent(new(index, false, targetIndex, 60, 0, false, false, PcBattleEventKind.Grab));
                RecordRaditzSkillVisual(actor,target,grab:true);
            }
            else if(enemy && chosenMove == null && PcEnemyEscape.Attempts(actor,players,enemies,battle.Round,latch,battle.EscapePowerHighByte))
            {
                ResolveEnemyEscape(players,enemies,index,targetIndex,random,selectedActions);
                CaptureNativeActionCompletion(players,enemies,actionFirstEvent,index,enemy,targetIndex,random);
                continue;
            }
            else
            {
                if (action.KiCost > actor.CurrentKi) action = Data.ResolveAction(actor.CardId, 0, actor.CardAttack);
                var gohanState = battle.GohanState;
                var reaction = PcGohanReactions.Select(actor, enemy, ref gohanState); battle.GohanState = gohanState;
                if (reaction != PcGohanReaction.None)
                {
                    battle.AppendEvent(new(index, false, targetIndex, action.ActionId, 0, false, false,
                        reaction == PcGohanReaction.Fear ? PcBattleEventKind.GohanFear : PcBattleEventKind.GohanRage));
                    if(reaction==PcGohanReaction.Fear)
                        CaptureNativeGohanFear(players,enemies,index,targetIndex,action,latch,random);
                }
                if (reaction != PcGohanReaction.Fear)
                {
                    var first = battle.Events.Count;
                    if(grouped)
                    {
                        battle.AppendEvent(new(index,enemy,targetIndex,action.ActionId,0,false,false,PcBattleEventKind.GroupAttack));
                        var groupOrdinal=0;
                        foreach(var contact in eligible)
                        {
                            if((others[contact].SlotFlags&64)==0 || enemy&&others[contact].Control<128)continue;
                            if(actor.CurrentHp==0 || ZarbonDefeated(players,enemies,roundRoster) || !enemies.Any(p=>(p.SlotFlags&64)!=0&&p.CurrentHp>0) || !players.Where((p,i)=>State.Party[i].CanReceiveOrders).Any(p=>(p.SlotFlags&64)!=0&&p.CurrentHp>0))break;
                            if(contact!=eligible[0])latch=random.AdvanceAttack();
                            targetIndex=contact;ApplyAttack(players,enemies,index,enemy,contact,action,latch,retainedModifier:selectedAttackModifier,skillRandom:random,grouped:true,groupOrdinal:groupOrdinal++,groupCount:eligible.Length,
                                modDamagePercent:chosenMove?.Source.DamagePercent ?? 100, technique:chosenMove);
                            CompleteContact(contact);contactsCompleted=true;
                            // First group completion makes this record terminal;
                            // subsequent targets retain that actor and debit Ki once.
                            actor.Control|=0x70;
                            if(battle.FatalContact!=null || TryGinyuDuoDeparture(players,enemies))break;
                        }
                    }
                    else
                    {
                        ApplyAttack(players, enemies, index, enemy, targetIndex, action, latch,retainedModifier:selectedAttackModifier,
                            skillRandom:random, modDamagePercent:chosenMove?.Source.DamagePercent ?? 100, technique:chosenMove);
                    }
                    if (chosenMove != null)
                    {
                        if (enemy && battle.Enemies[index].ZoneEnemy != null) battle.Enemies[index].ZoneTurn++;
                        else if (enemy) battle.ModTurn++;
                        // Every contact needs the same authored clip, including misses.
                        for (int i = first; i < battle.Events.Count; i++)
                            if (battle.Events[i] is { Kind: PcBattleEventKind.Damage } hit && hit.EnemyActor == enemy && hit.Actor == index)
                                (battle.ModMoves ??= [])[i] = chosenMove.Source.Id;
                    }
                }
                var owner=(enemy?battle.Enemies:State.Party)[index];
                if(owner.Kaioken is {} boost)
                {
                    var upkeepBefore = Content.NativeBattleGraphics is null
                        ? null : BattleRecordSnapshot.FromRecord(actor);
                    var previousActive = boost.PreviousActive;
                    if (boost.Complete(actor, action.KiCost, !enemy, action.ActionId))
                    {
                        battle.SpiritBomb = null;
                        var restoredEvent = battle.Events.Count;
                        battle.AppendEvent(new(index, enemy, index, action.ActionId, 0, false, false, PcBattleEventKind.PowerRestored));
                        if (upkeepBefore is not null)
                            nativePowerRestored = PcNativePowerRestored.Capture(
                                restoredEvent, previousActive, upkeepBefore, actor);
                    }
                }
                else ActionKiConsumption.Apply(actor, checked((ushort)action.KiCost));
                // Source05:8B0B removes the active actor only for effect2C
                // (raw13). Goodbye/raw27 uses effect3A and normal completion;
                // later enemy retaliation must not be mistaken for self-KO.
                if((action.ActionId == 13 || chosenMove!=null && Content.ModStory?.Skills.GetValueOrDefault(chosenMove.Source.Id)?.Effect=="Self-destruct")
                    && reaction != PcGohanReaction.Fear)
                {
                    var hp=actor.CurrentHp;PostDamageController.ApplyKoCleanup(actor);
                    battle.AppendEvent(new(index,enemy,index,13,hp,false,true,PcBattleEventKind.SelfDestruct));
                }
            }
            if(!contactsCompleted)CompleteContact(targetIndex);
            if(battle.SpiritBomb is{} charge&&(players[charge.Owner].CurrentHp==0||players[charge.Owner].CardId!=58))battle.SpiritBomb=null;
            var profile = Data.Combat.ProgressProfiles[actor.CardId & 127];
            var delta = TurnProgression.ResolveDelta(actor, !enemy, 0, battle.GohanState, transfer.Mode, latch, profile, Data.Combat.ProgressDeltas);
            var progress = TurnProgression.Apply(actor, delta);
            if (battle.RaditzStage == PcRaditzStage.Held && battle.Holder is {} held) players[held].Control |= 0x70;
            if (progress.NeedsCardRefresh && actor.CurrentHp > 0)
            {
                if(!enemy&&actor.CardId==58){selectedActions[index]=RefreshSpiritBomb(actor,enemies,random,index);autoPlayers.Add(index);}
                else if(helper)selectedActions[index]=RememberPartySelection(PcVegetaSupport.Refresh(Data,actor,random));
                else if(!enemy){selectedActions[index]=RememberPartySelection(PcPlayerCardRefresh.Refresh(Data,actor,random));autoPlayers.Add(index);}
                else
                {
                    var card = random.GenerateBattlerCard(Data.Actor(actor.CardId).CardPolicy, Data.CardProfiles, Data.CardStyles);
                    actor.CardAttack = card.Attack; actor.CardDefense = card.Defense; actor.Mode = card.Mode;
                    actor.Control=(byte)((actor.Control&0xF0)|7|(actor.Mode==7||actor.Mode==actor.FavoriteCardStyle?8:0));actor.SlotFlags&=0xEF;
                    if(UsesPartyBodyAi(actor.CardId))enemyActions[index]=ResolvePartyEnemy(actor,players,random.AttackByte,battle.Enemies[index].FormationSlot);
                    else if(PcEnemyActions.Supports(actor.CardId))enemyActions[index]=ResolveStatefulEnemy(actor,players,random,battle.Enemies[index].FormationSlot);
                    else {enemySkills[index]=EnemySkill(actor);enemyActions[index]=Data.ResolveEnemyAction(actor.CardId,enemySkills[index],actor.CardAttack,actor.Mode);}
                }
                if (automatic && !enemy && !helper)
                    selectedActions[index] = MaterializeAutomaticPlayer(actor, players, enemies, index,
                        selectedActions[index], random, newlyMarkedKaioken);
                var refreshed=enemy?enemyActions[index]:selectedActions[index];actor.ActionId=refreshed.ActionId;actor.ActionMetadata=refreshed.Metadata;actor.ActionScale=refreshed.Scale;
                actionListOwner=actor.CardId;
            }
            TurnPrioritySelector.MarkSpecialActionRecords(players,enemies);
            hud.CompleteTurn();
            CaptureNativeActionCompletion(players, enemies, actionFirstEvent,
                index, enemy, targetIndex, random, nativePowerRestored);
            if(InGinyuSolo&&State.Story!.GinyuSolo is{ForcedBodySwitchHandoff:true,BodyState:2})break;
        }
        QueueNappaFinale(players,enemies);
        EndAilments(startingConditions);
        Keep(random);
        void Copy(BattleRecord record, PcFighter fighter)
        {
            if(fighter.Kaioken is {Active:false})fighter.Kaioken=null;
            CopyLaunchFlags(record,fighter);
            if(PartyBodyOwner is not null||State.Story?.Frieza is not null||State.Map==24||fighter.CopyOrigin is not null||fighter.Curve is null&&record.CardId is 30 or 53 or 54 or 55)fighter.BodyFlags=record.SlotFlags;
            if(InGinyuCombat||State.Battle?.BodyChange is not null||InFinalFrieza||fighter.CopyOrigin is not null)
            {
                fighter.Level=record.Level;fighter.MaxHp=record.MaxHp;fighter.MaxKi=record.MaxKi;fighter.BattleFavorite=record.FavoriteCardStyle;
                if(fighter.CopyOrigin is not null||State.Battle?.BodyChange is not null)fighter.BattleRage=record.PriorityValue;
                fighter.PowerCard=(record.SlotFlags&0x24) switch{0x20=>(byte)5,0x24=>(byte)6,_=>null};
                if(fighter.PowerCard is not null)fighter.BattlePowerBackup??=powerDivisor!=1 || Passive(fighter)?.Power>0 ? fighter.Bp : record.BaseBattlePower;
            }
            fighter.Id=record.CardId;if(powerDivisor==1 && !(Passive(fighter)?.Power>0))fighter.Bp=record.BaseBattlePower;fighter.BattleDefense=checked((byte)record.Defense);fighter.Hp = record.CurrentHp; fighter.Ki = record.CurrentKi; fighter.Status = record.StatusCounter == 0x80 ? (byte)0 : record.StatusCounter;
            fighter.Attack = record.CardAttack; fighter.Defense = record.CardDefense; fighter.Style = record.Mode; fighter.ActionCursor = record.ActionCursor; fighter.StatusGate = record.OriginalStatusGate;
        }
        for (var i = 0; i < players.Length; i++)
        {
            Copy(players[i], State.Party[i]);
            State.Party[i].QueuedAction=selectedActions.TryGetValue(i,out var queued)?queued.ActionId:State.Party[i].QueuedAction;
        }
        for (var i = 0; i < enemies.Length; i++) {Copy(enemies[i], battle.Enemies[i]);battle.Enemies[i].Unavailable=battle.EscapedSlots.Contains(i);}
        if(Content.ModStory?.Strategies.Count>0)
            for(int i=0;i<enemies.Length;i++)
                if(battle.Enemies[i] is {Hp:>0,Unavailable:false} alive && OpponentAt(i) is {} foe && Tactics(foe) is {Regen:>0} ai)
                    alive.Hp=Math.Min(alive.MaxHp,alive.Hp+Math.Max(1,alive.MaxHp*ai.Regen/100));
        if(Content.ModStory?.Saga.Abilities.Length>0)
            foreach(var p in State.Party.Concat(battle.Enemies))EndTurnAbility(p);
        // Phase changes take priority over regeneration on this turn.
        if(battle.FatalContact is int heldSlot && heldSlot>0 && heldSlot<=battle.Enemies.Count)
            battle.Enemies[heldSlot-1].Hp=1;
        int? caveRevealHandCount=null;
        if(InPiccoloTraining){foreach(var order in orders)battle.UsedCards.Add(order.Card);State.Story!.Piccolo!.Menu=PcKingKaiMenu.Commands;}
        else if(InGravityTraining){foreach(var order in orders)battle.UsedCards.Add(order.Card);State.Story!.Gravity!.Menu=PcKingKaiMenu.Commands;}
        else if (InKingKaiTraining)
        { foreach (var order in orders) battle.UsedCards.Add(order.Card); State.KingKaiCardsUsed = unchecked((byte)(State.KingKaiCardsUsed + 1)); State.KingKaiMenu = PcKingKaiMenu.Commands; }
        else
        {
            if (automaticPlan is not null) State.Hand = automaticPlan.RemainingHand.ToList();
            else foreach (var slot in orders.Where(o=>UsesBattleCard(o)).Select(o => o.Card).Concat(reservedSpCards.Select(row=>row.Card)).OrderDescending()) State.Hand.RemoveAt(slot);
            // The fifth-round cave reveal precedes the source's next
            // planning-hand refill. Retain its unspent count for that screen.
            if(State.Story?.CopyFrieza is{Phase:PcCopyFriezaPhase.Battle}&&battle.Round==5)
                caveRevealHandCount=State.Hand.Count;
            while (State.Hand.Count < 5)
            { var rng = Random(); var card = rng.GenerateCompactCard(Data.HandProfile,CardStyleSeed); Keep(rng); State.Hand.Add(new(card.Attack, card.Defense, card.Mode)); }
        }
        if(InGinyuSolo&&State.Story!.GinyuSolo!.ForcedBodySwitchHandoff)State.Phase=PcPhase.Defeat;
        else if(ZarbonDefeated(players,enemies,roundRoster))State.Phase=PcPhase.Defeat;
        // 05:9FA8 checks player defeat before the final opponent count.
        // A last fighter's self-destruct cannot return an empty field party.
        else if (State.Party.All(p => !p.CanReceiveOrders || !p.BattlePresent || p.Hp == 0)) State.Phase = PcPhase.Defeat;
        else if (!MissionResult(battle) && enemies.All(e => e.CurrentHp == 0||(e.SlotFlags&64)==0)) State.Phase = PcPhase.Victory;
        else if(battle.MissionFailed)State.Phase=PcPhase.Defeat;
        else if(InPiccoloTraining&&battle.Round>=PiccoloCardLimit)State.Phase=PcPhase.TrainingTimeout;
        else if (InKingKaiTraining && battle.Round >= KingKaiCardLimit) State.Phase = PcPhase.TrainingTimeout;
        else
        {
            battle.DendeRecoveryUsed=false; // 05:9768 -> 00:91BD resets the heal-use latch on the normal command return.
            battle.Round++; DrawEnemyCards();
            if(battle.Round==6&&caveRevealHandCount is{} unspent)
                State.Story!.CopyFrieza!.RevealHandCount=unspent;
            if (State.Story?.Stage == PcStoryStage.KingKaiDuel) State.KingKaiCardsUsed = unchecked((byte)(State.KingKaiCardsUsed + 1));
            if(battle.Events.Count==0){TryBeginNappaRoundStory();TryBeginLateVegetaStory();TryFinishVegetaSoloRound();TryFinishGinyuSoloRound();TryFinishCopyFriezaRound();TryFirstFriezaRound();TryFriezaIntervention();TryGuardRunnerExit();TryNamekChaseRoundExit();TryThirdFriezaArrival();}
        }
        RefillExhaustedTrainingHand();
    }
    private int AutomaticTarget(BattleRecord actor, BattleRecord[] targets, OriginalRandomState random,out byte? actionOverride,bool enemy=true)
    {
        var attributes = Enumerable.Range(0, 128).Select(i => CardBattlePowerAttribute(i)).ToArray();
        var selection = OriginalAutomaticTarget.Select(Data.Combat.TargetPolicies[actor.CardId & 127], enemy?BattleSide.Opponent:BattleSide.Player, actor,
            targets, Data.Combat.TargetWeights, attributes, random);
        actionOverride=selection.ActionOverride;
        // 05:B30B policy11 can replace a retained Ginyu player's automatic
        // action outside his chapter too. Its0/2/3/10 results already use the
        // native physical/energy owners; no story-only gate belongs here.
        return selection.PreferredIndex;
    }
    private static byte CardBattlePowerAttribute(int id) => DbzLotss.RemakeCore.Battle.Power.CardBattlePower.GetOriginalCardAttribute((byte)id);
    private int EnemySkill(BattleRecord actor)
    {
        if (actor.Mode == 5 && actor.CardId == 1)
        {
            var selectors = Data.Actor(actor.CardId).Skills.Select(s => s.Selector).ToArray();
            if (!OriginalActionCursor.HasAffordableSkill(selectors, Data.Combat.RawSelectorCosts, actor.CurrentKi)) return 0;
            var profile = Data.Combat.SelectorProfiles[actor.CardId];
            var selected = OriginalActionCursor.Select(profile, Data.Combat.SelectorSchedules[profile], actor.ActionCursor, selectors, Data.Combat.RawSelectorCosts, actor.CurrentKi);
            actor.ActionCursor = selected.NextCursor; return selected.ListIndex;
        }
        // Character-specific enemy proposals use PcEnemyActions above.
        return 0;
    }
    private void ApplyAttack(BattleRecord[] players, BattleRecord[] enemies, int index, bool enemy, int targetIndex, ActionListEntry action, byte latch, int? followUpCount=null, byte? retainedModifier=null,bool pursuit=false,OriginalRandomState? skillRandom=null,bool grouped=false,bool projectile=false,BattleResultState? retainedResult=null,BattleResultState? projectileOrigin=null,int groupOrdinal=0,int groupCount=0,int? physicalParentEvent=null,PcAttackContinuation? projectileEntry=null, int modDamagePercent=100, PcModMove? technique=null)
    {
        var battle = State.Battle!; var actor = (enemy ? enemies : players)[index]; var target = (enemy ? players : enemies)[targetIndex];
        PcNativeSelectedSkillRequest? nativeSkill = null;
        var nativeAttached = false;
        int? nativeEventIndex = null;
        var nativeSelection = skillRandom is null || pursuit || followUpCount.HasValue || projectile
            ? null : CaptureNativeSelectionBefore(players, enemies, index, enemy, targetIndex,
                action, latch, skillRandom);
        void AppendAttackEvent(PcBattleEvent value)
        {
            battle.AppendEvent(value);
            if (nativeAttached || nativeSkill is null || !NativeSelectedEvent(value) ||
                nativeSkill.Group is not null && !NativeGroupContact(value) ||
                value.Action != nativeSkill.Action || value.EnemyActor != enemy ||
                value.Actor != index || value.Target != NativeSelectedEventTarget(nativeSkill)) return;
            (battle.NativeSkills ??= []).Add(battle.Events.Count - 1, nativeSkill);
            nativeAttached = true;
            nativeEventIndex = battle.Events.Count - 1;
        }
        void NativePreparedResult(BattleResultState prepared)
        {
            if (nativeSkill is null) return;
            // The source applies these property flags after skill-specific result setup.
            var flags = ActionPropertyFlagConsumer.Apply(Data.Actions.Single(entry => entry.Id == action.ActionId).Flags,
                prepared.HitCount, prepared.Rank);
            nativeSkill = nativeSkill with { Result = nativeSkill.Result with
                { Hits = flags.HitCount, Rank = flags.Rank, Damage = prepared.Damage24, Companion = prepared.Companion } };
        }
        var displayIdentity=actor.CardId;
        actor.ActionId=action.ActionId;actor.ActionMetadata=action.Metadata;actor.ActionScale=action.Scale;
        if(action.ActionId==0x33)
        {
            var owner=(enemy?battle.Enemies:State.Party)[index];
            bool scaled=Content.ModStory!=null && (Passive(owner)?.Power>0 || CombatPowerDivisor()!=1);
            owner.BattlePowerBackup??=scaled ? owner.Bp : actor.BaseBattlePower;
            (owner.Kaioken??=new()).Activate(Data,actor);
        }
        var power = DbzLotss.RemakeCore.Battle.Power.CardBattlePower.CalculateEffectiveBattlePower(actor, id => (CardBattlePowerAttribute(id) & 128) != 0) & 0xFFFFFF;
        if(!enemy)power=Weakened(power,index);
        var targetPower = DbzLotss.RemakeCore.Battle.Power.CardBattlePower.CalculateEffectiveBattlePower(target, id => (CardBattlePowerAttribute(id) & 128) != 0) & 0xFFFFFF;
        var staged = (byte)battle.RaditzStage;
        var repeated = new RepeatedTargetState(battle.RepeatedSide, battle.RepeatedTarget, battle.RepeatedCount);
        if(!pursuit&&retainedResult is null)repeated=repeated.Select(enemy ? (byte)1 : (byte)0, (ushort)((enemy ? targetIndex : index) * 32), (ushort)(State.Battle!.Enemies[enemy ? index : targetIndex].FormationSlot * 32));
        battle.RepeatedSide = repeated.Side; battle.RepeatedTarget = repeated.TargetRecordOffset; battle.RepeatedCount = repeated.Count;
        void BodySwitchObserved(PcNativeBodySwitchTransition transition, BattleResultState observed)
        {
            if (nativeSelection is null) return;
            var beforePlayers = nativeSelection.Party.Select(row => row.Record.ToRecord()).ToArray();
            var beforeEnemies = nativeSelection.Enemies.Select(row => row.Record.ToRecord()).ToArray();
            var captured = CaptureNativeSelectedSkill(beforePlayers, beforeEnemies, index, enemy, targetIndex,
                observed, observed.HitCount == 0 ? 1 : 0, latch, staged, repeated.Count,
                false, false, skillRandom);
            if (captured is null) return;
            // The real47 has already cleared the live party's charges.
            // Keep the earlier source1EE flag until private47 reaches its own boundary.
            captured = captured with { Environment = captured.Environment with
                { PreviousKaioken = nativeSelection.PreviousKaioken } };
            captured = BindNativeSelectionHeader(captured, nativeSelection) with { BodySwitch = transition };
            (battle.NativeSkills ??= []).Add(battle.Events.Count, captured);
        }
        if(action.ActionId==46&&InGinyuSolo)
        {ApplyGinyuBodySwitch(players,enemies,index,enemy,targetIndex,BodySwitchObserved);return;}
        int hit,modifier;BattleResultState result;
        if(retainedResult is{} retained)
        {
            hit=retained.HitCount;modifier=retainedModifier??battle.RetainedAttackModifier;result=retained;
        }
        else
        {
            hit = followUpCount??BattleResultAccumulator.Calculate(actor, target, power, targetPower, action.Metadata, latch, 0, staged, repeated.Count);
            modifier = retainedModifier??AttackScaleSetup.Evaluate(action.ActionId, (CardBattlePowerAttribute(target.CardId) & 128) != 0, staged, latch, 0).Modifier;
            var damage = DamageFormula.Calculate(new() { AttackerEffectiveBattlePower = power, DefenderEffectiveBattlePower = targetPower,
                AttackCardValue = actor.CardAttack, DefenseCardValue = target.CardDefense, DefenseRepeatCounter = repeated.Count,
                AttackScale = action.Scale, AttackScaleModifier = hit == 0 ? 1 : modifier, DefenseScale = target.DefenseScale,
                DoubleAttackScale = PcGohanReactions.DoublesScale(actor, enemy, battle.GohanState),
                TargetMaxHp = target.MaxHp, Entry = followUpCount.HasValue?DamageFormulaEntry.ShiftBy4:DamageFormulaEntry.ShiftBy3 });
            var rank = pursuit?Math.Max(1,damage.Rank):damage.Rank;
            if (battle.Encounter == 5 && !enemy) rank = staged < 2 ? rank & 1 : staged == 2 ? rank < 2 ? 1 : 3 : rank;
            // Original8B78 applies the continuation rank floor after scenario rules.
            if(followUpCount.HasValue)rank=Math.Max(1,rank);
            var scaledDamage = modDamagePercent == 100 ? damage.Damage : (int)Math.Min(0xFFFFFF, (long)damage.Damage * modDamagePercent / 100);
            result = BattleResultState.FromDamage(scaledDamage, hit, rank);
            if(action.ActionId==46){ApplyPartyBodySwitch(players,enemies,index,enemy,targetIndex,result,BodySwitchObserved);return;}
            if(!followUpCount.HasValue)
            {
                if (action.ActionId == 9) result = DemonWavePrepass.Apply(result, staged);
                result=PcGinyuControlSkills.Prepare(action.ActionId,result);
                var flags = ActionPropertyFlagConsumer.Apply(Data.Actions.Single(a => a.Id == action.ActionId).Flags, result.HitCount, result.Rank);
                result = new(flags.HitCount, flags.Rank, result.Damage24);
            }
        }
        battle.RetainedAttackModifier=(byte)modifier;
        nativeSkill = CaptureNativeSelectedSkill(players, enemies, index, enemy, targetIndex, result,
            hit == 0 ? 1 : modifier, latch, staged, repeated.Count, grouped, pursuit || followUpCount.HasValue || projectile, skillRandom, groupOrdinal, groupCount);
        if (pursuit)
            nativeSkill=CaptureNativePursuit(players,enemies,index,targetIndex,result,
                checked((byte)modifier),repeated.Count,skillRandom);
        if (action.ActionId == 0 && followUpCount.HasValue && !pursuit && !projectile && !grouped)
            nativeSkill = CaptureNativePhysicalContinuation(players, enemies, index, enemy, targetIndex, result,
                checked((byte)(hit == 0 ? 1 : modifier)), latch, staged, repeated.Count, skillRandom,
                physicalParentEvent, DbzLotss.RemakeCore.Content.Effects.EffectPhysicalContinuationKind.FollowUp);
        if (projectile && followUpCount.HasValue && !pursuit && !grouped)
            nativeSkill = CaptureNativeProjectileReturn(players, enemies, index, enemy, targetIndex, result,
                checked((byte)(hit == 0 ? 1 : modifier)), latch, staged, repeated.Count, skillRandom,
                physicalParentEvent, projectileEntry);
        if (nativeSkill is not null && nativeSelection is not null)
            nativeSkill = BindNativeSelectionHeader(nativeSkill,nativeSelection);
        if(action.ActionId==64)
        {
            if(actor.CardId!=5)throw new InvalidOperationException("Copy requires its original Imite caster.");
            // D330 always scans physical PLAYER rows, on either casting side.
            var source=PcEnemyCopy.Apply(actor,players);
            (enemy?battle.Enemies:State.Party)[index].CopyOrigin=5;
            if (nativeSkill is not null) nativeSkill = nativeSkill with
                { Copy = new(source, BattleRecordSnapshot.FromRecord(actor)) };
            AppendAttackEvent(new(index,enemy,enemy?source:targetIndex,64,0,false,false,PcBattleEventKind.Copy));RecordCopyVisual(5,actor.CardId,targetIndex,enemy);return;
        }
        if(!enemy&&action.ActionId is 53 or 54&&!ApplySpiritBomb(index,actor,action))
        {
            AppendAttackEvent(new(index,false,index,action.ActionId,0,false,false,PcBattleEventKind.SpiritCharge));
            RecordSpiritBombVisual(actor,target,result,true);return;
        }
        if(action.ActionId==0x33)
        {AppendAttackEvent(new(index,enemy,index,0x33,0,false,false,PcBattleEventKind.PowerBoost));RecordSkillVisual(actor,target,new(1,0,0),enemy,displayIdentity);SkillFollowUp();return;}
        if(action.ActionId==30)
        {
            PcGiantForms.Transform(actor);
            AppendAttackEvent(new(index,enemy,index,30,0,false,false,PcBattleEventKind.Transformation));return;
        }
        var giantOriginIdentity=target.CardId;
        // Effect58 shares effect51's giant reaction stream. A missed first
        // disc can restore the target on its retained return before HP damage.
        if((retainedResult is null||projectile&&action.ActionId==50)&&action.ActionId is 19 or 50 or 55&&PcGiantForms.CutTail(target,result.HitCount))
        {
            AppendAttackEvent(new(index,enemy,targetIndex,action.ActionId,0,false,false,PcBattleEventKind.TailCut));
            if(!grouped&&action.ActionId==50)
            {
                if(projectile&&projectileOrigin is not null)RecordGiantDiscReturn(actor,target,result,projectileOrigin,enemy);
                else RecordGiantDiscEntry(actor,giantOriginIdentity,result,enemy);
            }
            SkillFollowUp(restored:true);return;
        }
        if (action.ActionId is 4 or 31)
        {
            var amount = StatusCounterMechanics.ResolveSharedAmount(power, targetPower, latch);
            if (amount != 0) StatusCounterMechanics.Apply(target, 1, amount);
            result=new(amount==0?0:2,amount==0?0:2,result.Damage24);NativePreparedResult(result);
            AppendAttackEvent(new(index, enemy, targetIndex, action.ActionId, 0, amount == 0, false, action.ActionId==4?PcBattleEventKind.SolarFlare:PcBattleEventKind.Paralysis));
            if(action.ActionId==4)RecordSolarFlareVisual(actor,target,result,enemy,grouped);
            SkillFollowUp();return;
        }
        if(action.ActionId==26)
        {
            var amount=StatusCounterMechanics.ResolveSharedAmount(power,targetPower,latch);result=new(amount==0?0:2,amount==0?0:2,result.Damage24);NativePreparedResult(result);
            if(amount!=0)StatusCounterMechanics.Apply(target,2,1);
            AppendAttackEvent(new(index,enemy,targetIndex,26,0,amount==0,false,PcBattleEventKind.Paralysis));SkillFollowUp();return;
        }
        if(action.ActionId==37)
        {
            if(skillRandom is null)throw new InvalidOperationException("Defense boost needs the active RNG stream.");
            var selectedEnemy=enemy?index:targetIndex;
            var workingDefense=enemies[selectedEnemy].Defense;var workingScale=enemies[selectedEnemy].DefenseScale;
            var recipient=PcGuardSkills.BoostDefense(enemies,skillRandom,battle.Enemies.Select(e=>e.FormationSlot).ToArray());latch=skillRandom.AttackByte;
            if (nativeSkill is not null) nativeSkill = nativeSkill with
            {
                DefenseBoost = new(recipient, battle.Enemies[recipient].FormationSlot,
                    enemies[recipient].CardId, checked((byte)nativeSkill.Enemies.Single(row => row.Index == recipient).Record.DefenseScale),
                    checked((byte)enemies[recipient].DefenseScale), skillRandom.Attack)
            };
            // A34A changes only the long E17. The selected working row stays old;
            // 9D6F later copies all32 bytes back over this particular increment.
            if(recipient==selectedEnemy){enemies[recipient].Defense=workingDefense;enemies[recipient].DefenseScale=workingScale;}
            AppendAttackEvent(new(index,enemy,recipient,37,0,false,false,PcBattleEventKind.DefenseBoost));SkillFollowUp();return;
        }
        if(action.ActionId==44)
        {
            // 05:A700 keys shared1529 by physical enemy14C5 on both sides;
            // a manual player cast uses the chosen enemy slot, not its caster.
            var formation=battle.Enemies[enemy?index:targetIndex].FormationSlot;
            var beforeMask=(byte)(battle.EnemyPowerBoosted??[]).Aggregate(0,(mask,slot)=>mask|(1<<slot));var beforePower=actor.BaseBattlePower;
            if((battle.EnemyPowerBoosted??=[]).Add(formation))PcGuardSkills.BoostPower(actor);
            if(nativeSkill is not null)nativeSkill=nativeSkill with{PowerBoost=new(formation,beforeMask,(byte)(beforeMask|(1<<formation)),beforePower,actor.BaseBattlePower)};
            AppendAttackEvent(new(index,enemy,enemy?index:targetIndex,44,0,false,false,PcBattleEventKind.PowerBoost));RecordSkillVisual(actor,target,new(1,0,0),enemy);return;
        }
        if(action.ActionId==47)
        {
            if((target.CurrentHp>>2)==0)result=new(result.HitCount,1,result.Damage24);NativePreparedResult(result);
            var amount=PcGuardSkills.DrainHp(actor,target,result);result=new(result.HitCount,result.Rank,amount);
            AppendAttackEvent(new(index,enemy,targetIndex,47,amount,result.HitCount==0,false,PcBattleEventKind.HpDrain));SkillFollowUp();return;
        }
        if(action.ActionId==45)
        {
            var drained=PcOrdinaryEnemySkills.DrainKi(target,result,latch,repeated.Count);result=drained.Result;
            if(drained.Handled)
            {
                AppendAttackEvent(new(index,enemy,targetIndex,45,drained.Amount,false,false,PcBattleEventKind.KiDrain));SkillFollowUp();return;
            }
        }
        if(action.ActionId==49)
        {
            var psychoObserved = CapturePsychoBeamContact(players, enemies, index, enemy,
                targetIndex, result, modifier, latch, staged, repeated.Count, grouped);
            var psychoRawResult = result;
            var psychoPaletteKinds = CapturePsychoBeamPaletteKinds(actor, target, enemy, grouped);
            result=PcPsychoBeam.Apply(target,result,latch);
            AppendAttackEvent(new(index,enemy,targetIndex,49,0,result.HitCount==0,false,PcBattleEventKind.PsychoBeam));
            RecordPsychoBeamVisual(actor, target, psychoRawResult, enemy, grouped, modifier, staged,
                psychoPaletteKinds);
            CompletePsychoBeamContact(psychoObserved, target);
            SkillFollowUp();return;
        }
        if(action.ActionId==34)
        {
            var timeFreezeObserved=CaptureTimeFreezeContact(players,enemies,index,enemy,targetIndex,result,modifier,latch,staged,grouped);
            PcGinyuControlSkills.Apply(34,latch,target,players.Concat(enemies));
            AppendAttackEvent(new(index,enemy,targetIndex,34,0,false,false,PcBattleEventKind.TimeFreeze));
            RecordTimeFreezeVisual(actor,target,enemy,grouped);
            CompleteTimeFreezeContact(timeFreezeObserved,target);SkillFollowUp();return;
        }
        if(action.ActionId==33)PcGinyuControlSkills.Apply(33,latch,target,players.Concat(enemies));
        if (!DamageAction(action.ActionId)) throw new NotSupportedException("This action still needs its independent result rules.");
        if(action.ActionId==12&&battle.AcidTargets.Add(enemy?targetIndex:index))
        {var half=target.Defense>>1;target.Defense=target.DefenseScale=half+(half>>1);}
        var before = target.CurrentHp;
        var observeKi=kiContactTrace is not null&&!enemy&&action.ActionId is 1 or 3 or 7&&!pursuit&&!followUpCount.HasValue&&!grouped;
        var observedKiPlayers=observeKi?JsonSerializer.Serialize(players):null;
        var observedKiEnemies=observeKi?JsonSerializer.Serialize(enemies):null;
        // Jump selection reads persistent enemy0 before this contact, including
        // previous contacts in this round; the attacked body is not always enemy0.
        var jumpEnemyHp=JumpTrainingOwner(State)||GravityTrainingPresentationOwner(State)?enemies[0].CurrentHp:(int?)null;
        var jumpEnemyMaxHp=jumpEnemyHp.HasValue?(int?)enemies[0].MaxHp:null;
        byte playerPalettePulse=0;byte enemyPalettePulse=0;
        if(!enemy&&action.ActionId is 1 or 3 or 7)
        {
            // SelectionFinish precedes result flags and target charge cleanup.
            var previousKaioken=State.Party.Any(fighter=>fighter.Kaioken is{PreviousActive:true});
            playerPalettePulse=PcActorPalettePulse.Kind(actor.SlotFlags,CardBattlePowerAttribute(actor.CardId),previousKaioken);
            enemyPalettePulse=PcActorPalettePulse.Kind(target.SlotFlags,CardBattlePowerAttribute(target.CardId),previousKaioken);
        }
        var groupedExplosionObserved = CaptureGroupedExplosionContact(players, enemies, index, enemy, targetIndex, action, result, modifier, latch, staged, grouped, groupOrdinal, groupCount);
        var groupedExplosionPaletteKinds = CaptureGroupedExplosionPaletteKinds(actor, target, enemy, grouped, action.ActionId);
        var modifierRule=technique==null ? null : Content.ModStory?.Skills.GetValueOrDefault(technique.Source.Id);
        bool absorbed=!enemy && action.KiCost>0 && OpponentAt(targetIndex) is {} defender &&
            Tactics(defender)?.Absorb==true && result.HitCount>0;
        bool blocked=Content.ModStory?.Saga.Abilities.Length>0 && Passive(enemy?State.Party[targetIndex]:battle.Enemies[targetIndex])?.Guard==(action.KiCost>0?"KI":"Physical");
        if(blocked)absorbed=false;
        if(blocked || absorbed || modifierRule?.Effect=="Heal")
        {
            if(absorbed)
            {
                target.CurrentHp=Math.Min(target.MaxHp,target.CurrentHp+(int)result.Damage24);
                before=target.CurrentHp;
            }
            result=BattleResultState.FromDamage(0,result.HitCount,result.Rank);
        }
        if(!enemy && result.HitCount!=0 && result.Damage24>=target.CurrentHp && HoldFatal(battle,targetIndex))
            result=BattleResultState.FromDamage(Math.Max(0,target.CurrentHp-1),result.HitCount,result.Rank);
        PostDamageController.Apply(target, result, enemy ? BattleSide.Player : BattleSide.Opponent, scenarioId: battle.Encounter,bodySwitchState:State.Story?.GinyuSolo?.BodyState??0);
        if(!enemy)PcFriezaThreshold.Apply(target,result);
        if(enemy && technique!=null && result.HitCount>0 && !blocked)Inflict(targetIndex,technique.Source.Id);
        if(modifierRule!=null && !absorbed && !blocked)
            ApplyTechnique(modifierRule,actor,target,before-target.CurrentHp,result.HitCount!=0);
        AppendAttackEvent(new(index, enemy, targetIndex, action.ActionId, before - target.CurrentHp, result.HitCount == 0, target.CurrentHp == 0,action.ActionId is 53 or 54?PcBattleEventKind.SpiritThrow:pursuit?PcBattleEventKind.Pursuit:followUpCount.HasValue?PcBattleEventKind.FollowUp:PcBattleEventKind.Damage));
        CompleteGroupedExplosionContact(groupedExplosionObserved, target);
        if(!enemy&&action.ActionId is 1 or 3 or 7&&!pursuit&&!followUpCount.HasValue&&!grouped)RecordKiContactTrace(actor,target,result,hit==0?1:modifier,latch,staged,observedKiPlayers,observedKiEnemies);
        if(action.ActionId==0&&!pursuit&&!followUpCount.HasValue)RecordPhysicalVisual(actor,target,result,latch,power,targetPower,enemy,jumpEnemyHp,jumpEnemyMaxHp);
        else if(action.ActionId==0&&!projectile&&(pursuit||followUpCount.HasValue))RecordContinuationVisual(actor,target,result,enemy,pursuit?240:followUpCount!.Value);
        if(projectile&&projectileOrigin is not null)RecordProjectileVisual(actor,target,result,projectileOrigin,enemy);
        if(action.ActionId!=0&&!pursuit&&!followUpCount.HasValue&&!grouped)RecordSkillVisual(actor,target,result,enemy,playerPalettePulse:playerPalettePulse,enemyPalettePulse:enemyPalettePulse);
        else if(grouped&&!enemy&&actor.CardId==58&&action.ActionId is 53 or 54)RecordSpiritBombVisual(actor,target,result,false);
        if(grouped&&action.ActionId==18&&!pursuit&&!followUpCount.HasValue)RecordGroupedKiVisual(actor,target,result,enemy,hit==0?1:modifier,groupOrdinal,groupCount,targetIndex);
        if(grouped&&action.ActionId==28&&!pursuit&&!followUpCount.HasValue)RecordGroupedExplosionVisual(actor,target,result,enemy,hit==0?1:modifier,groupOrdinal,groupCount,targetIndex,groupedExplosionPaletteKinds);
        if (enemy && battle.RaditzStage == PcRaditzStage.GrabQueued && battle.Holder == targetIndex && target.CurrentHp == 0)
        { battle.RaditzStage = PcRaditzStage.Released; battle.Holder = null; }
        if (!enemy && battle.RaditzStage == PcRaditzStage.Held && battle.Holder is {} holder && before > target.CurrentHp)
        {
            if (target.CurrentHp == 0)
            {
                var goku = players[holder]; var hp = goku.CurrentHp; goku.CurrentHp = 0; goku.SlotFlags &= 0xBF;
                AppendAttackEvent(new(index, false, holder, action.ActionId, hp, false, true, PcBattleEventKind.Sacrifice));
            }
            else HurtHolder(players, enemies, Math.Max(1, result.Damage24 >> 1) & 65535, index, false, PcBattleEventKind.HoldDamage);
        }
        if (blocked || absorbed || modifierRule?.Effect is "Heal" or "Self-destruct") return;
        SkillFollowUp();
        void SkillFollowUp(bool restored=false)
        {
            // Source8B22 completes special-training turns; their70..7B effects
            // also fail the BC1D counter gate. Do not add ordinary extra hits.
            if(InKingKaiTraining||InGravityTraining||InPiccoloTraining)return;
            if(retainedResult is not null||projectile||pursuit)return;
            var retainedScale=(byte)(hit==0?1:modifier);
            var gateEffect=action.ActionId==0?PcCounterattacks.PhysicalGateEffect(actor,target,enemy):(byte)(action.ActionId+31);
            if(!followUpCount.HasValue&&gateEffect==0x6B)return;
            if(followUpCount.HasValue)
            {
                if(!grouped)ApplyCounterattack(players,enemies,index,enemy,targetIndex,result,0x12,latch,retainedScale,true,skillRandom,nativeEventIndex);
                return;
            }
            var plan=PcAttackContinuations.Select(actor,target,action.ActionId,result,latch,staged,enemy,grouped,restored);
            if(plan.Kind==PcContinuationKind.None)
            {
                if(!grouped)ApplyCounterattack(players,enemies,index,enemy,targetIndex,result,gateEffect,latch,retainedScale,false,skillRandom,nativeEventIndex);
                return;
            }
            if(plan.Kind==PcContinuationKind.RetainedProjectile)
                ApplyAttack(players,enemies,index,enemy,targetIndex,new(action.SelectorKey,action.ActionId,0,action.Metadata,action.Scale),latch,plan.Count,retainedScale,skillRandom:skillRandom,projectile:true,retainedResult:new(plan.Count,result.Rank,result.Damage24),projectileOrigin:result,physicalParentEvent:nativeEventIndex,projectileEntry:plan);
            else
            {
                var keepSkill=plan.Kind==PcContinuationKind.Projectile;
                ApplyAttack(players,enemies,index,enemy,targetIndex,new(action.SelectorKey,keepSkill?action.ActionId:(byte)0,0,action.Metadata,keepSkill?action.Scale:Data.ResolveAction(actor.CardId,0,actor.CardAttack).Scale),latch,plan.Count,retainedScale,skillRandom:skillRandom,projectile:keepSkill,projectileOrigin:keepSkill?result:null,physicalParentEvent:nativeEventIndex,projectileEntry:keepSkill?plan:null);
            }
        }
    }

    private void HurtHolder(BattleRecord[] players, BattleRecord[] enemies, long damage, int actor, bool enemy, PcBattleEventKind kind)
    {
        var battle = State.Battle!; var holder = battle.Holder!.Value; var goku = players[holder]; var before = goku.CurrentHp;
        goku.CurrentHp = (int)Math.Max(0, before - damage);
        battle.AppendEvent(new(actor, enemy, holder, 0, before - goku.CurrentHp, false, goku.CurrentHp == 0, kind));
        if (goku.CurrentHp == 0) { goku.SlotFlags &= 0xBF; battle.RaditzStage = PcRaditzStage.Released; battle.Holder = null; }
    }
    private static void ValidateCombatSave(PcGameData data, PcSave state)
    {
        if (state.EnemyCardIdentities.Length != 5 || state.EnemyCardIdentities.Any(id => !data.Actors.Any(a => a.Id == id)))
            throw new InvalidDataException("Invalid saved enemy card slots.");
        var battle=state.Battle??state.Story?.Saiyan?.SuspendedBattle??state.Story?.Frieza?.Combat?.SuspendedBattle??state.Story?.ThirdFrieza?.SuspendedBattle; ValidateEnemyCopies(state,battle);if (battle is null) return;
        ValidateSpiritBomb(state,battle);
        ValidateGohanSupport(battle);ValidateYajirobe(battle);ValidateGeneralBodyChange(state,data,battle);
        if(state.Party.Concat(state.StoredParty).Concat(battle.Enemies).Any(p=>!data.Actions.Any(a=>a.Id==p.QueuedAction)))
            throw new InvalidDataException("Invalid saved queued action.");
        if(!PcCardTransfer.ValidLatch(battle.CardTransferState))throw new InvalidDataException("Invalid saved card-transfer latch.");
        if (!PcGohanReactions.ValidState(battle.GohanState)) throw new InvalidDataException("Invalid saved Gohan fear/rage flags.");
        if((battle.EnemyAdaptiveFlags&15)!=0||battle.EnemyAdaptiveFlags!=0&&battle.Encounter!=111&&state.Story?.GinyuSolo is null&&!battle.AutomaticActionsUsed)throw new InvalidDataException("Invalid retained adaptive skill flags.");
        if((battle.EnemyOnceFlags&1)!=0&&!battle.AutomaticActionsUsed||battle.EnemyPowerBoosted?.Any(slot=>slot is <0 or >4||!battle.Enemies.Any(e=>e.FormationSlot==slot))==true)throw new InvalidDataException("Invalid retained enemy skill flags.");
        if (battle.Enemies.Any(e => e.FormationSlot is < 0 or > 4 || PcGiantForms.NormalIdentity(state.EnemyCardIdentities[e.FormationSlot]) != PcGiantForms.NormalIdentity(e.Id)&&!(state.Story?.GinyuSolo is{BodyState:2}&&e.FormationSlot==0&&e.Id is 0 or 49 or 57 or 58 or 74)&&state.Story?.GinyuParty is null&&!(state.Story?.Frieza?.Combat is{Victories:1}&&battle.Encounter==84&&e.FormationSlot==0&&e.Id==54&&state.EnemyCardIdentities[0]==53)&&e.CopyOrigin is null&&e.BodyChangeOrigin is null) ||
            battle.Enemies.Select(e => e.FormationSlot).Distinct().Count() != battle.Enemies.Count)
            throw new InvalidDataException("Invalid saved enemy formation.");
        if(battle.AcidTargets.Any(i=>(uint)i>=state.Party.Count))throw new InvalidDataException("Invalid acid target history.");
        if (!Enum.IsDefined(battle.RaditzStage) || battle.RaditzStage != PcRaditzStage.Free && battle.Encounter != 5)
            throw new InvalidDataException("Invalid saved Raditz stage.");
        var locked = battle.RaditzStage is PcRaditzStage.GrabQueued or PcRaditzStage.Held;
        if (locked != battle.Holder.HasValue || battle.Holder is {} holder && ((uint)holder >= state.Party.Count || state.Party[holder].Curve != 0 ||
            state.Party[holder].Hp == 0 && state.Phase != PcPhase.Victory)) throw new InvalidDataException("Invalid saved Raditz hold.");
    }
}
