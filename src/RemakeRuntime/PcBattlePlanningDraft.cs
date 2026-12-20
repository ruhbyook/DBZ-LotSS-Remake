using System.Text.Json.Serialization;

namespace DbzLotss.RemakeRuntime;

// Optional file-level UI snapshot. It is not a committed command and does not
// enter PcSave or gameplay transaction clones. The desktop consumes it once.
public sealed record PcBattlePlanningDraft(
    [property: JsonRequired] int Round,
    [property: JsonRequired] PcBattleUiMode Mode,
    [property: JsonRequired] int Cursor,
    [property: JsonRequired] int Player,
    [property: JsonRequired] int Card,
    [property: JsonRequired] int Skill,
    [property: JsonRequired] int Target,
    [property: JsonRequired] PcOrder[] Orders)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public int SkillMenuVersion { get; init; }
    public PcRaditzSpReservation[] SpReservations { get; init; } = [];
    public PcRaditzSpCaption? SupportCaption { get; init; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingDefault)]
    public bool RaditzSpRoot { get; init; }
    internal const string SaveProperty = "BattlePlanningDraft";

    public static bool CanCapture(PcSession game) => !game.FinalPlanningActive&&!game.RaditzDialogueActive && !game.SaiyanAmbushActive && !game.EncounterIntroductionActive && game.State.Phase == PcPhase.Battle &&
        game.State.Battle is { Presentation: null, ScouterScan: null, Events: not null, Enemies: { Count: > 0 } } battle &&
        game.State.Party is { Count: > 0 } && game.State.Party.All(player => player is not null) &&
        game.State.Hand is { Count: 5 } && game.State.Hand.All(card => card is not null) &&
        battle.Enemies.All(enemy => enemy is not null) &&
        game.State.Dialogue is null && battle.EventCursor == battle.Events.Count && game.PlanningPlayers.Count > 0 &&
        !game.InKingKaiTraining && !game.InGravityTraining && !game.InPiccoloTraining &&
        !game.HandChangeActive && !game.CardUtilityActive && !game.DendeRecoveryActive && game.State.RunResult is null;

    // Old desktop drafts numbered only affordable skills. Preserve their
    // exact slot choice, never an arbitrary stale cursor, during file loading.
    public PcBattlePlanningDraft NormalizeLegacySkillMenu(PcSession game)
    {
        if (SkillMenuVersion != 0 || Mode is not (PcBattleUiMode.Skills or PcBattleUiMode.RaditzCardSkills) ||
            (uint)Player >= game.State.Party.Count || (uint)Card >= game.State.Hand.Count ||
            game.State.Hand[Card].Style != 5 || game.IsChargingSpiritBomb(Player)) return this;
        var old = game.AvailableSkills(Player, Card).Where(skill => skill != 0 &&
            (Mode != PcBattleUiMode.RaditzCardSkills || skill != PcSession.GrabSkill)).ToArray();
        if ((uint)Cursor >= old.Length || old[Cursor] != Skill)
            throw new InvalidDataException("Invalid legacy skill-menu position.");
        var current = Mode == PcBattleUiMode.RaditzCardSkills ? game.OrdinaryCardSkills(Player, Card) : game.ManualSkills(Player, Card);
        var mapped = current.ToList().IndexOf(Skill);
        if (mapped < 0) throw new InvalidDataException("Legacy skill is unavailable.");
        return this with { Cursor = mapped, SkillMenuVersion = 1 };
    }

    // Older saves can contain an uncommitted early SP chosen before Gohan.
    // Check the old owner first, then return to ordinary planning without
    // losing spent-card bindings, inventory or already committed history.
    internal PcBattlePlanningDraft NormalizePendingGohan(PcSession game)
    {
        if(!game.RaditzInterventionPending)return this;
        ValidateCore(game,allowPendingSupport:true);
        var removed=Orders.Where(o=>o.Skill==PcSession.GrabSkill).ToArray();
        var reservations=SpReservations.ToList();
        foreach(var order in removed.Where(o=>o.Card>=0))
            reservations.Add(new(Round,order.Player,order.Card,game.State.Hand[order.Card],order.Target));
        var modal=Mode is PcBattleUiMode.RaditzSpRoster or PcBattleUiMode.RaditzSpConfirm;
        var selectedGrab=Skill==PcSession.GrabSkill&&Mode is PcBattleUiMode.Skills or PcBattleUiMode.RaditzCardSkills or PcBattleUiMode.Targets;
        if(modal||removed.Length!=0||selectedGrab)
            return this with{Mode=PcBattleUiMode.Commands,Cursor=0,Player=game.PlanningPlayers[0],Card=0,Skill=0,Target=0,
                Orders=Orders.Except(removed).ToArray(),SpReservations=reservations.ToArray(),SupportCaption=null,RaditzSpRoot=false};
        return this with{Mode=Mode==PcBattleUiMode.RaditzCardSkills?PcBattleUiMode.Skills:Mode,
            Cursor=Mode==PcBattleUiMode.Commands&&RaditzSpRoot?Math.Max(0,Cursor-1):Cursor,RaditzSpRoot=false};
    }
    // Earlier builds offered a single enemy even when a project fighter
    // matched a card. Upgrade only previously selectable, living targets.
    internal PcBattlePlanningDraft NormalizeProjectTargets(PcSession game)
    {
        if (!game.CustomParty || !CanCapture(game)) return this;
        bool WasSingle(int player, int card, int skill, int target) =>
            game.ModHero(player) != null && (uint)target < game.State.Battle!.Enemies.Count &&
            game.State.Battle.Enemies[target] is { Hp: > 0, Unavailable: false, BattlePresent: true } &&
            game.BattleOrderTargets(player, card, skill) is [PcSession.AllBattleTargets];
        var orders = Orders.Select(o => o != null && WasSingle(o.Player, o.Card, o.Skill, o.Target)
            ? o with { Target = PcSession.AllBattleTargets } : o!).ToArray();
        if (Mode == PcBattleUiMode.Targets && WasSingle(Player, Card, Skill, Target))
            return this with { Orders = orders, Mode = PcBattleUiMode.AllTargets, Target = PcSession.AllBattleTargets };
        return this with { Orders = orders };
    }

    public void Validate(PcSession game)=>ValidateCore(game,allowPendingSupport:false);
    private void ValidateCore(PcSession game,bool allowPendingSupport)
    {
        var spPlayers=allowPendingSupport?game.LegacyRaditzSpPlayers:game.RaditzSpPlayers;
        if (SkillMenuVersion is < 0 or > 1 || Mode == PcBattleUiMode.NeedKi && SkillMenuVersion != 1 ||
            !CanCapture(game) || Round != game.State.Battle!.Round || Orders is null ||
            Orders.Length > game.PlanningPlayers.Count || Orders.Any(order => order is null) ||
            Orders.Select(order => order.Player).Distinct().Count() != Orders.Length ||
            Orders.Where(order => PcSession.UsesBattleCard(order)).Select(order => order.Card).Distinct().Count() !=
                Orders.Count(order => PcSession.UsesBattleCard(order)))
            throw new InvalidDataException("Invalid saved battle planning owner.");
        foreach (var order in Orders)
            if (!game.PlanningPlayers.Contains(order.Player) ||
                PcSession.IsSpiritContinuation(order.Skill) && order.Card != -1 ||
                !game.AvailableSkills(order.Player, order.Card).Contains(order.Skill) ||
                !game.BattleOrderTargets(order.Player, order.Card, order.Skill).Contains(order.Target))
                throw new InvalidDataException("Invalid saved uncommitted battle order.");
        if(!allowPendingSupport&&game.RaditzInterventionPending&&
            (Orders.Any(o=>o.Skill==PcSession.GrabSkill)||Skill==PcSession.GrabSkill&&Mode is PcBattleUiMode.Skills or PcBattleUiMode.RaditzCardSkills or PcBattleUiMode.Targets))
            throw new InvalidDataException("Gohan must finish his intervention before selecting SP.");
        game.ValidateRaditzSpReservations(SpReservations);
        if(Orders.Any(order=>PcSession.UsesBattleCard(order)&&SpReservations.Any(row=>row.Card==order.Card)))
            throw new InvalidDataException("Saved order reuses a spent SP card.");
        if (Mode is PcBattleUiMode.RaditzSpRoster or PcBattleUiMode.RaditzSpConfirm or PcBattleUiMode.RaditzCardSkills &&
            (!game.RaditzSupportArtworkAvailable || spPlayers.Count == 0))
            throw new InvalidDataException("Unavailable saved Raditz SP owner.");
        if (Mode == PcBattleUiMode.RaditzCardSkills && !spPlayers.Contains(Player))
            throw new InvalidDataException("Raditz card-only skill mode requires Goku.");
        if (Mode == PcBattleUiMode.RaditzSpConfirm)
        {
            if (!spPlayers.Contains(Player) || SupportCaption is null)
                throw new InvalidDataException("Invalid saved SP confirmation.");
            SupportCaption.Validate(game.Data.BattleUi!.RaditzSupport!);
        }
        else if (SupportCaption is not null) throw new InvalidDataException("Orphaned SP caption.");
        if (RaditzSpRoot && (!game.RaditzSupportArtworkAvailable || spPlayers.Count == 0 || Orders.Any(order=>order.Skill==PcSession.GrabSkill)))
            throw new InvalidDataException("Unavailable saved SP root layout.");
        var cursorLimit = Mode switch
        {
            PcBattleUiMode.Commands => RaditzSpRoot ? 5 : 4,
            PcBattleUiMode.RaditzSpRoster or PcBattleUiMode.RaditzSpConfirm => 1,
            PcBattleUiMode.RaditzCardSkills when (uint)Player < game.State.Party.Count => game.OrdinaryCardSkills(Player,Card).Count,
            PcBattleUiMode.Attack or PcBattleUiMode.FightConfirmation => 2,
            PcBattleUiMode.GeneralMenu => 3,
            PcBattleUiMode.Skills or PcBattleUiMode.NeedKi when (uint)Player < game.State.Party.Count => game.ManualSkills(Player, Card).Count,
            PcBattleUiMode.Fighters or PcBattleUiMode.Cards or PcBattleUiMode.Targets or
                PcBattleUiMode.AllTargets or PcBattleUiMode.Status => 1,
            _ => 0
        };
        if (Cursor < 0 || Cursor >= cursorLimit || (uint)Player >= game.State.Party.Count ||
            Mode != PcBattleUiMode.Status && !game.PlanningPlayers.Contains(Player) ||
            Card < -1 || Card >= game.State.Hand.Count || Target < PcSession.AllBattleTargets ||
            Target >= game.State.Battle.Enemies.Count)
            throw new InvalidDataException("Invalid saved battle chooser position.");
        if(Mode==PcBattleUiMode.FightConfirmation&&Orders.Length==0)throw new InvalidDataException("Empty saved fight confirmation.");
        if (Mode is PcBattleUiMode.Cards or PcBattleUiMode.Skills or PcBattleUiMode.RaditzCardSkills or PcBattleUiMode.NeedKi or PcBattleUiMode.Targets or PcBattleUiMode.AllTargets)
        {
            if (Orders.Any(order => order.Player == Player) ||
                !game.IsChargingSpiritBomb(Player) && ((uint)Card >= game.State.Hand.Count || Orders.Any(order => order.Card == Card) || SpReservations.Any(row=>row.Card==Card)))
                throw new InvalidDataException("Saved battle chooser reuses an assigned card or fighter.");
        }
        if (Mode is PcBattleUiMode.Skills or PcBattleUiMode.RaditzCardSkills or PcBattleUiMode.NeedKi or PcBattleUiMode.Targets or PcBattleUiMode.AllTargets)
        {
            var skills = Mode == PcBattleUiMode.RaditzCardSkills ? game.OrdinaryCardSkills(Player,Card) : game.ManualSkills(Player, Card);
            if (!skills.Contains(Skill) || Mode is (PcBattleUiMode.Skills or PcBattleUiMode.RaditzCardSkills or PcBattleUiMode.NeedKi) && skills[Cursor] != Skill ||
                Mode == PcBattleUiMode.NeedKi && (Skill <= 0 || game.AvailableSkills(Player, Card).Contains(Skill)) ||
                Mode is PcBattleUiMode.Targets or PcBattleUiMode.AllTargets && !game.BattleOrderTargets(Player, Card, Skill).Contains(Target) ||
                Mode == PcBattleUiMode.AllTargets && Target != PcSession.AllBattleTargets)
                throw new InvalidDataException("Invalid saved battle skill or target.");
        }
    }
}

public sealed partial class PcSession
{
    // Read only through PcSaveFiles. Raw gameplay Save/Restore deliberately
    // excludes this desktop draft, keeping domain clones independent of UI.
    public PcBattlePlanningDraft? LoadedBattlePlanning { get; internal set; }
    public PcBattlePlanningDraft? TakeLoadedBattlePlanning()
    {
        var result = LoadedBattlePlanning;
        LoadedBattlePlanning = null;
        return result;
    }
}
