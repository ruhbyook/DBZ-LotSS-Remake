using System.Text.Json.Serialization;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Events;
using DbzLotss.RemakeCore.Content;

namespace DbzLotss.RemakeRuntime;

public enum PcModuleQuestStage { Available, Accepted, Won, Completed }
public sealed class PcModuleSave
{
    public Dictionary<string, PcModuleQuestStage> Quests { get; set; } = new(StringComparer.Ordinal);
    public PcModuleInteraction? Interaction { get; set; }
}
public sealed class PcModuleInteraction
{
    public string Quest { get; set; } = "";
    public string[] Pages { get; set; } = [];
    public int Page { get; set; }
    public bool StartBattleAfterPages { get; set; }
    public ContentBattleSaveState? Battle { get; set; }
    public int AnimationFrame { get; set; }
    public bool Projectile { get; set; }
    public string LastMove { get; set; } = "";
    public int SelectedAction { get; set; }
}
public sealed partial class PcSave
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcModuleSave? ContentModule { get; set; }
}

public sealed partial class PcSession
{
    private static readonly BattleActorRef ModulePlayer = new(BattleSide.Player, 0);
    private static readonly BattleActorRef ModuleEnemy = new(BattleSide.Opponent, 0);
    public bool ContentModuleActive => State.ContentModule?.Interaction is not null;
    public PcModuleInteraction? ModuleInteraction => State.ContentModule?.Interaction;
    private PcContentModule Module => Content.Module ?? throw new InvalidOperationException("No content module loaded.");
    public PcModuleQuestStage ModuleQuestStage(string quest) => State.ContentModule?.Quests.GetValueOrDefault(quest) ?? PcModuleQuestStage.Available;
    private bool ContentModuleSafeArea => Content.Module is { SafeRadius: > 0 } module &&
        State.Map == module.Map && State.RoomDoor is null &&
        Math.Abs(State.X - Data.InitialSpawn.X) <= module.SafeRadius &&
        Math.Abs(State.Y - Data.InitialSpawn.Y) <= module.SafeRadius;
    private IEnumerable<PcNpcPlacement> ModuleNpcs => Content.Module is {} module && State.Map == module.Map && State.RoomDoor is null
        ? module.Npcs.Select(n => n.Placement) : [];

    private bool TryTalkContentNpc(PcNpcPlacement placement)
    {
        var npc = Content.Module?.Npcs.FirstOrDefault(n => n.Placement.Id == placement.Id);
        if (npc is null) return false;
        if (ContentModuleActive) return true;
        var quest = Module.Quests[npc.Quest];
        State.ContentModule ??= new();
        var stage = ModuleQuestStage(quest.Id);
        if (npc.IsEnemy)
        {
            if (stage == PcModuleQuestStage.Accepted)
                ModulePages(quest.Id, ["Choose with Left/Right. H uses the move. G retreats."], battle: true);
            else ModulePages(quest.Id, [stage == PcModuleQuestStage.Available
                ? "Talk to the beacon first. It has a trial for you."
                : "Trial recorded. Return to the beacon for your reward."]);
        }
        else if (stage == PcModuleQuestStage.Available)
        {
            State.ContentModule.Quests[quest.Id] = PcModuleQuestStage.Accepted;
            ModulePages(quest.Id, quest.Introduction);
        }
        else if (stage == PcModuleQuestStage.Accepted) ModulePages(quest.Id, [quest.Reminder]);
        else if (stage == PcModuleQuestStage.Won)
        {
            // Commit the flag and reward together, before showing the receipt.
            // Saving on the receipt cannot grant the reward a second time.
            var granted = Math.Min(quest.RewardZeni, Math.Max(0, 999 - State.Zeni));
            State.Zeni += granted;
            State.ContentModule.Quests[quest.Id] = PcModuleQuestStage.Completed;
            ModulePages(quest.Id, [quest.Victory, $"Received {granted} Zeni. Trial reward claimed!"]);
        }
        else ModulePages(quest.Id, [quest.Completed]);
        return true;
    }
    private void ModulePages(string quest, string[] pages, bool battle = false)
    {
        State.ContentModule ??= new();
        State.ContentModule.Interaction = new() { Quest = quest, Pages = pages.Select(PcModFiles.FitPage).ToArray(), StartBattleAfterPages = battle };
    }
    private ContentBattleSession ModuleBattle() => ContentBattleSession.FromSaveState(Module.BattlePack,
        ModuleInteraction?.Battle ?? throw new InvalidOperationException("No module battle active."));
    public ContentBattleSnapshot? ModuleBattleSnapshot => ModuleInteraction?.Battle is null ? null : ModuleBattle().CreateSnapshot();
    public IReadOnlyList<ContentActionChoice> ModuleActionChoices => ModuleInteraction?.Battle is null ? [] : ModuleBattle().GetActionChoices(ModulePlayer);

    public void SelectModuleAction(int delta)
    {
        if (ModuleInteraction is not { Battle: not null, AnimationFrame: 0 } interaction) return;
        var count = ModuleActionChoices.Count;
        interaction.SelectedAction = (interaction.SelectedAction + delta + count) % count;
    }
    public void ConfirmContentModule()
    {
        if (ModuleInteraction is not {} interaction) throw new InvalidOperationException("No module interaction active.");
        if (interaction.AnimationFrame > 0) return;
        if (interaction.Battle is not null) { PerformModuleTurn(); return; }
        if (++interaction.Page < interaction.Pages.Length) return;
        if (interaction.StartBattleAfterPages)
        {
            var quest = Module.Quests[interaction.Quest];
            var battle = ContentBattleSession.FromPack(Module.BattlePack, [Module.Player.Id], [quest.Enemy]);
            interaction.Pages = []; interaction.Page = 0; interaction.StartBattleAfterPages = false;
            interaction.Battle = battle.CreateSaveState();
        }
        else State.ContentModule!.Interaction = null;
    }
    private void PerformModuleTurn()
    {
        var interaction = ModuleInteraction!;
        var battle = ModuleBattle();
        var choice = battle.GetActionChoices(ModulePlayer)[interaction.SelectedAction];
        if (!choice.IsAffordable) { interaction.LastMove = "Not enough KI."; return; }
        var move = Module.Attacks[choice.ActionRef];
        battle.SubmitActionChoice(ModulePlayer, choice.ActionRef, ModuleEnemy);
        var log = $"{move.Name} {move.Damage} damage.";
        if (!battle.IsComplete)
        {
            var response = battle.GetActionChoices(ModuleEnemy).First(c => c.IsAffordable);
            battle.SubmitActionChoice(ModuleEnemy, response.ActionRef, ModulePlayer);
            var enemyMove = Module.Attacks[response.ActionRef];
            log += $"\n{enemyMove.Name} {enemyMove.Damage} damage.";
        }
        interaction.LastMove = log;
        interaction.Projectile = move.Projectile;
        interaction.AnimationFrame = 1;
        interaction.Battle = battle.CreateSaveState();
    }
    public void TickContentModule()
    {
        if (ModuleInteraction is not { AnimationFrame: > 0 } interaction) return;
        if (++interaction.AnimationFrame <= 36) return;
        interaction.AnimationFrame = 0;
        var battle = ModuleBattle();
        if (!battle.IsComplete) return;
        if (battle.Winner == BattleSide.Player)
        {
            State.ContentModule!.Quests[interaction.Quest] = PcModuleQuestStage.Won;
            ModulePages(interaction.Quest, [$"{Module.Enemies[Module.Quests[interaction.Quest].Enemy].Name} defeated! Return to the beacon for your reward."]);
        }
        else ModulePages(interaction.Quest, ["Training ended. Your party is safe. Talk to the scout to try again."]);
    }
    public void RetreatContentModule()
    {
        if (ModuleInteraction is not { Battle: not null, AnimationFrame: 0 } interaction) return;
        ModulePages(interaction.Quest, ["Training paused. Your party is safe. Talk to the scout to try again."]);
    }
    private void ValidateContentModuleSave()
    {
        if (State.ContentModule is not {} save) return;
        if (Content.Module is null || save.Quests is null || save.Quests.Any(q => !Module.Quests.ContainsKey(q.Key) || !Enum.IsDefined(q.Value)))
            throw new InvalidDataException("Invalid module quest save. Load it with its original mod.");
        if (save.Interaction is not {} interaction) return;
        if (!Module.Quests.ContainsKey(interaction.Quest) || State.Map != Module.Map || State.RoomDoor is not null ||
            State.Phase != PcPhase.Field || State.Dialogue is not null || State.Story is not null ||
            interaction.Pages is null || interaction.Pages.Length > 10 || interaction.Page < 0 ||
            interaction.AnimationFrame is < 0 or > 36 || interaction.LastMove is null || interaction.LastMove.Length > 200)
            throw new InvalidDataException("Invalid module interaction save.");
        if (interaction.Battle is null)
        {
            if (interaction.Pages.Length == 0 || interaction.Page >= interaction.Pages.Length || interaction.AnimationFrame != 0)
                throw new InvalidDataException("Invalid module dialogue cursor.");
            foreach (var page in interaction.Pages) PcModFiles.FitPage(page);
        }
        else
        {
            var battle = ModuleBattle(); // Core validates records and actor references.
            var quest = Module.Quests[interaction.Quest];
            if (ModuleQuestStage(quest.Id) != PcModuleQuestStage.Accepted || interaction.Pages.Length != 0 || interaction.StartBattleAfterPages ||
                !battle.PlayerCharacterRefs.SequenceEqual([Module.Player.Id]) || !battle.OpponentCharacterRefs.SequenceEqual([quest.Enemy]) ||
                interaction.SelectedAction < 0 || interaction.SelectedAction >= battle.GetActionChoices(ModulePlayer).Count ||
                battle.IsComplete && interaction.AnimationFrame == 0)
                throw new InvalidDataException("Invalid module battle continuation.");
        }
    }
}
