using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Events;
using DbzLotss.RemakeCore.Rendering;

namespace DbzLotss.RemakeCore.Content;

public sealed class ContentGameSession
{
    private readonly ContentBattleSessionOptions? battleOptions;

    private ContentGameSession(
        ContentPack pack,
        ContentProgressionState progression,
        ContentInventoryState inventory,
        ContentMapSession? map,
        ContentBattleSession? battle,
        ContentBattleSessionOptions? battleOptions,
        ContentAssetResolver? assets = null,
        InstalledContentPack? installedPack = null)
    {
        Pack = pack ?? throw new ArgumentNullException(nameof(pack));
        Progression = progression ?? throw new ArgumentNullException(nameof(progression));
        Inventory = inventory ?? throw new ArgumentNullException(nameof(inventory));
        Map = map;
        Battle = battle;
        this.battleOptions = battleOptions;
        Assets = assets;
        InstalledPack = installedPack;
    }

    public ContentPack Pack { get; }

    public ContentProgressionState Progression { get; }

    public ContentInventoryState Inventory { get; }

    public ContentMapSession? Map { get; private set; }

    public ContentBattleSession? Battle { get; private set; }

    public ContentAssetResolver? Assets { get; }

    public InstalledContentPack? InstalledPack { get; }

    public bool HasActiveBattle => Battle is not null && !Battle.IsComplete;

    public static ContentGameSession LoadFromFile(
        string packPath,
        ContentGameSessionOptions? options = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packPath);
        var pack = ContentPackLoader.LoadFromFile(packPath);
        var assets = ContentAssetResolver.FromPackPath(ContentPackRuntimeBuilder.Build(pack), packPath);
        return FromPack(pack, options, assets);
    }

    public static ContentGameSession LoadFromSaveFile(
        string packPath,
        string savePath,
        ContentBattleSessionOptions? battleOptions = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packPath);
        ArgumentException.ThrowIfNullOrWhiteSpace(savePath);
        var pack = ContentPackLoader.LoadFromFile(packPath);
        var assets = ContentAssetResolver.FromPackPath(ContentPackRuntimeBuilder.Build(pack), packPath);
        return FromSaveState(
            pack,
            ContentGameSaveStore.LoadFromFile(savePath),
            battleOptions,
            assets);
    }

    public static ContentGameSession LoadFromInstallRoot(
        string installRoot,
        string? packId = null,
        ContentGameSessionOptions? options = null,
        bool checkAssets = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(installRoot);
        var catalog = ContentPackInstallScanner.Scan(installRoot, checkAssets);
        var installed = SelectInstalledPack(catalog, packId, checkAssets);
        return FromInstalledPack(installed, options);
    }

    public static ContentGameSession LoadFromInstallRootAssetFree(
        string installRoot,
        string? packId = null,
        ContentGameSessionOptions? options = null)
    {
        return LoadFromInstallRoot(installRoot, packId, options, checkAssets: false);
    }

    public static ContentGameSession LoadFromInstallRootSaveFile(
        string installRoot,
        string savePath,
        ContentBattleSessionOptions? battleOptions = null,
        bool checkAssets = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(savePath);
        return FromInstallRootSaveState(
            installRoot,
            ContentGameSaveStore.LoadFromFile(savePath),
            battleOptions,
            checkAssets);
    }

    public static ContentGameSession LoadFromInstallRootSaveFileAssetFree(
        string installRoot,
        string savePath,
        ContentBattleSessionOptions? battleOptions = null)
    {
        return LoadFromInstallRootSaveFile(installRoot, savePath, battleOptions, checkAssets: false);
    }

    public static ContentGameSession FromInstallRootSaveState(
        string installRoot,
        ContentGameSaveState saveState,
        ContentBattleSessionOptions? battleOptions = null,
        bool checkAssets = true)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(installRoot);
        ArgumentNullException.ThrowIfNull(saveState);
        if (string.IsNullOrWhiteSpace(saveState.PackId))
        {
            throw new InvalidDataException("Game save state is missing a pack id.");
        }

        var catalog = ContentPackInstallScanner.Scan(installRoot, checkAssets);
        var installed = SelectInstalledPack(catalog, saveState.PackId, checkAssets);
        return FromInstalledSaveState(installed, saveState, battleOptions);
    }

    public static ContentGameSession FromInstalledPack(
        InstalledContentPack installedPack,
        ContentGameSessionOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(installedPack);
        return FromPack(
            installedPack.Pack,
            options,
            installedPack.CreateAssetResolver(),
            installedPack);
    }

    public static ContentGameSession LoadFromInstalledSaveFile(
        InstalledContentPack installedPack,
        string savePath,
        ContentBattleSessionOptions? battleOptions = null)
    {
        ArgumentNullException.ThrowIfNull(installedPack);
        ArgumentException.ThrowIfNullOrWhiteSpace(savePath);
        return FromInstalledSaveState(
            installedPack,
            ContentGameSaveStore.LoadFromFile(savePath),
            battleOptions);
    }

    public static ContentGameSession FromInstalledSaveState(
        InstalledContentPack installedPack,
        ContentGameSaveState saveState,
        ContentBattleSessionOptions? battleOptions = null)
    {
        ArgumentNullException.ThrowIfNull(installedPack);
        return FromSaveState(
            installedPack.Pack,
            saveState,
            battleOptions,
            installedPack.CreateAssetResolver(),
            installedPack);
    }

    public static ContentGameSession FromPack(
        ContentPack pack,
        ContentGameSessionOptions? options = null)
    {
        return FromPack(pack, options, assets: null, installedPack: null);
    }

    private static ContentGameSession FromPack(
        ContentPack pack,
        ContentGameSessionOptions? options,
        ContentAssetResolver? assets,
        InstalledContentPack? installedPack = null)
    {
        ArgumentNullException.ThrowIfNull(pack);
        options ??= new ContentGameSessionOptions();

        var progression = new ContentProgressionState(pack.Metadata.PackId);
        var inventory = new ContentInventoryState(pack.Metadata.PackId);
        ContentMapSession? map = null;
        if (pack.Maps.Count > 0)
        {
            map = ContentMapSession.FromPack(
                pack,
                options.MapRef,
                options.StartNodeRef,
                progression.Flags);
        }

        ContentBattleSession? battle = null;
        if (!string.IsNullOrWhiteSpace(options.EncounterRef))
        {
            battle = ContentBattleSession.FromEncounter(pack, options.EncounterRef, options.BattleOptions);
        }
        else if (map is not null && options.StartBattleAtCurrentMapNode)
        {
            var snapshot = map.CreateSnapshot();
            if (!string.IsNullOrWhiteSpace(snapshot.CurrentEncounterId))
            {
                battle = map.StartEncounter(options.BattleOptions);
            }
        }
        else if (map is null && pack.Encounters.Count > 0)
        {
            battle = ContentBattleSession.FromEncounter(pack, pack.Encounters[0].Id, options.BattleOptions);
        }

        return new ContentGameSession(
            pack,
            progression,
            inventory,
            map,
            battle,
            options.BattleOptions,
            assets,
            installedPack);
    }

    public static ContentGameSession FromSaveState(
        ContentPack pack,
        ContentGameSaveState saveState,
        ContentBattleSessionOptions? battleOptions = null)
    {
        return FromSaveState(pack, saveState, battleOptions, assets: null, installedPack: null);
    }

    private static ContentGameSession FromSaveState(
        ContentPack pack,
        ContentGameSaveState saveState,
        ContentBattleSessionOptions? battleOptions,
        ContentAssetResolver? assets,
        InstalledContentPack? installedPack = null)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentNullException.ThrowIfNull(saveState);

        var issues = ContentGameSaveStore.Validate(saveState, pack);
        if (issues.Count > 0)
        {
            throw new InvalidDataException(
                "Game save state is invalid: " +
                string.Join("; ", issues.Select(issue => $"{issue.Path}: {issue.Message}")));
        }

        var progression = ContentGameSaveStore.RestoreProgression(pack, saveState);
        var inventory = ContentGameSaveStore.RestoreInventory(pack, saveState) ??
            new ContentInventoryState(pack.Metadata.PackId);
        var map = ContentGameSaveStore.RestoreMap(pack, saveState);
        if (map is not null)
        {
            foreach (var flag in progression.Flags)
            {
                map.SetFlag(flag);
            }
        }

        var battle = ContentGameSaveStore.RestoreBattle(pack, saveState, battleOptions);
        return new ContentGameSession(
            pack,
            progression,
            inventory,
            map,
            battle,
            battleOptions,
            assets,
            installedPack);
    }

    public ContentGameSaveState CreateSaveState(DateTimeOffset? savedAtUtc = null)
    {
        return ContentGameSaveStore.Create(Pack, Progression, Map, savedAtUtc, Battle, Inventory);
    }

    public void SaveToFile(string path, DateTimeOffset? savedAtUtc = null)
    {
        ContentGameSaveStore.SaveToFile(path, CreateSaveState(savedAtUtc));
    }

    public ContentMapSnapshot MoveTo(string nodeRef, bool startEncounter = true)
    {
        if (HasActiveBattle)
        {
            throw new InvalidOperationException("Cannot move on the map while a battle is active.");
        }

        var map = RequireMap();
        var snapshot = map.MoveTo(nodeRef);
        if (startEncounter && !string.IsNullOrWhiteSpace(snapshot.CurrentEncounterId))
        {
            Battle = map.StartEncounter(battleOptions);
        }

        return snapshot;
    }

    public ContentMapSnapshot CreateMapSnapshot()
    {
        return RequireMap().CreateSnapshot();
    }

    public IReadOnlyList<ContentMapRouteOption> GetMapRouteOptions()
    {
        return RequireMap().GetAvailableRoutes();
    }

    public IReadOnlyList<ShopEntryDefinition> GetAvailableShopEntries(string shopId)
    {
        return ContentShopService.GetAvailableEntries(Pack, shopId, Progression);
    }

    public ContentShopTransactionResult BuyFromShop(string shopId, string itemRef, int quantity = 1)
    {
        return ContentShopService.Buy(Pack, shopId, itemRef, Inventory, Progression, quantity);
    }

    public ContentShopTransactionResult SellToShop(string shopId, string itemRef, int quantity = 1)
    {
        return ContentShopService.Sell(Pack, shopId, itemRef, Inventory, quantity);
    }

    public bool CanMoveTo(string nodeRef)
    {
        return RequireMap().CanMoveTo(nodeRef);
    }

    public ContentMapPresentationAssets ResolveMapPresentationAssets()
    {
        var assets = Assets ??
            throw new InvalidOperationException("Game session has no asset resolver; load from a pack path or installed pack.");
        return assets.ResolveMapPresentationAssets(RequireMap().Map);
    }

    public ContentBattleSession StartCurrentMapEncounter()
    {
        if (HasActiveBattle)
        {
            throw new InvalidOperationException("A battle is already active.");
        }

        Battle = RequireMap().StartEncounter(battleOptions);
        return Battle;
    }

    public ContentBattleSnapshot CreateBattleSnapshot()
    {
        return RequireBattle().CreateSnapshot();
    }

    public IReadOnlyList<BattleActorRef> GetBattleActorRefs(BattleSide? side = null)
    {
        return RequireBattle().GetActorRefs(side);
    }

    public IReadOnlyList<BattleActorRef> GetLivingBattleActorRefs(BattleSide? side = null)
    {
        return RequireBattle().GetLivingActorRefs(side);
    }

    public bool IsBattleActorLiving(BattleActorRef actor)
    {
        return RequireBattle().IsActorLiving(actor);
    }

    public IReadOnlyList<ContentActionChoice> GetBattleActionChoices(BattleActorRef source)
    {
        return RequireBattle().GetActionChoices(source);
    }

    public IReadOnlyList<ContentTargetChoice> GetBattleTargetChoices(BattleActorRef source, string actionRef)
    {
        return RequireBattle().GetTargetChoices(source, actionRef);
    }

    public ContentActionExecutionResult SubmitBattleAction(
        BattleActorRef source,
        BattleActorRef? target = null)
    {
        return RequireBattle().SubmitAction(source, target);
    }

    public ContentActionExecutionResult SubmitBattleActionChoice(
        BattleActorRef source,
        string actionRef,
        BattleActorRef? target = null)
    {
        return RequireBattle().SubmitActionChoice(source, actionRef, target);
    }

    public IReadOnlyList<ContentRenderCommand> BuildRenderCommands(ContentActionExecutionResult result)
    {
        return ContentRenderCommandBuilder.FromActionResult(result, Assets);
    }

    public IReadOnlyList<ContentRenderCommand> BuildRenderCommands(ContentBattleRoundResult result)
    {
        return ContentRenderCommandBuilder.FromRoundResult(result, Assets);
    }

    public IReadOnlyList<ContentRenderCommand> BuildRenderCommands(ContentBattleLoopResult result)
    {
        return ContentRenderCommandBuilder.FromLoopResult(result, Assets);
    }

    public void PlayRenderCommands(
        ContentActionExecutionResult result,
        IContentRenderCommandSink sink)
    {
        ArgumentNullException.ThrowIfNull(sink);
        foreach (var command in BuildRenderCommands(result))
        {
            sink.Handle(command);
        }
    }

    public void PlayRenderCommands(
        ContentBattleRoundResult result,
        IContentRenderCommandSink sink)
    {
        ArgumentNullException.ThrowIfNull(sink);
        foreach (var command in BuildRenderCommands(result))
        {
            sink.Handle(command);
        }
    }

    public void PlayRenderCommands(
        ContentBattleLoopResult result,
        IContentRenderCommandSink sink)
    {
        ArgumentNullException.ThrowIfNull(sink);
        foreach (var command in BuildRenderCommands(result))
        {
            sink.Handle(command);
        }
    }

    public ContentBattleRoundResult RunBattleRound(int roundIndex = 0)
    {
        return ContentBattleRoundRunner.Run(RequireBattle(), roundIndex);
    }

    public ContentBattleRoundResult RunBattleRound(
        IEnumerable<ContentBattleActionRequest> actionRequests,
        int roundIndex = 0)
    {
        return ContentBattleRoundRunner.Run(RequireBattle(), actionRequests, roundIndex);
    }

    public ContentBattleLoopResult RunBattleLoop(int maxRounds = 16)
    {
        return ContentBattleLoopRunner.Run(RequireBattle(), maxRounds);
    }

    public ContentGameBattleCompletionResult CompleteBattle(bool clearBattle = true)
    {
        var battle = RequireBattle();
        if (!battle.IsComplete)
        {
            throw new InvalidOperationException("Cannot complete game battle flow before the battle is complete.");
        }

        var battleSnapshot = battle.CreateSnapshot();
        ContentRewardApplicationResult? rewards = null;
        ContentMapSnapshot? mapSnapshot = Map?.CreateSnapshot();
        if (battle.Winner == BattleSide.Player && !string.IsNullOrWhiteSpace(battle.EncounterRef))
        {
            rewards = Progression.ApplyEncounterRewards(Pack, battle.EncounterRef);
            mapSnapshot = CompleteMatchingMapEncounter(battle) ?? mapSnapshot;
        }

        if (clearBattle)
        {
            Battle = null;
        }

        return new ContentGameBattleCompletionResult(
            battleSnapshot,
            battle.Winner,
            rewards,
            mapSnapshot);
    }

    private ContentMapSnapshot? CompleteMatchingMapEncounter(ContentBattleSession battle)
    {
        if (Map is null)
        {
            return null;
        }

        var snapshot = Map.CreateSnapshot();
        if (string.IsNullOrWhiteSpace(snapshot.CurrentEncounterId) ||
            !string.Equals(snapshot.CurrentEncounterId, battle.EncounterRef, StringComparison.OrdinalIgnoreCase))
        {
            return snapshot;
        }

        return Map.CompleteEncounter(battle, progression: null);
    }

    private ContentMapSession RequireMap()
    {
        return Map ?? throw new InvalidOperationException("Game session has no map.");
    }

    private ContentBattleSession RequireBattle()
    {
        return Battle ?? throw new InvalidOperationException("Game session has no battle.");
    }

    private static InstalledContentPack SelectInstalledPack(
        ContentPackInstallCatalog catalog,
        string? packId,
        bool checkAssets)
    {
        var packs = (string.IsNullOrWhiteSpace(packId)
            ? catalog.Packs
            : catalog.Packs
                .Where(pack => string.Equals(
                    pack.Pack.Metadata.PackId,
                    packId,
                    StringComparison.OrdinalIgnoreCase)))
            .ToArray();

        if (packs.Length == 0)
        {
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(packId)
                ? "No installed content packs were found."
                : $"Installed content pack '{packId}' was not found.");
        }

        if (packs.Length > 1)
        {
            throw new InvalidOperationException("More than one installed content pack is available; specify a pack id.");
        }

        var installed = packs[0];
        var issues = catalog.Issues
            .Where(issue =>
                string.Equals(issue.Directory, installed.Directory, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(issue.ManifestPath, installed.ManifestPath, StringComparison.OrdinalIgnoreCase))
            .Select(issue => issue.Message)
            .ToArray();
        if (issues.Length > 0)
        {
            throw new InvalidOperationException(
                $"Installed content pack '{installed.Pack.Metadata.PackId}' has install issues: " +
                string.Join("; ", issues));
        }

        if (checkAssets && !installed.HasAllAssets)
        {
            throw new InvalidOperationException(
                $"Installed content pack '{installed.Pack.Metadata.PackId}' is missing {installed.MissingAssets.Count} asset(s).");
        }

        return installed;
    }
}
