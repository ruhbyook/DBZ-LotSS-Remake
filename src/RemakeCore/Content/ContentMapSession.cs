using DbzLotss.RemakeCore.Battle;

namespace DbzLotss.RemakeCore.Content;

public sealed class ContentMapSession
{
    private readonly HashSet<string> visitedNodeRefs = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> flags = new(StringComparer.OrdinalIgnoreCase);

    private ContentMapSession(
        ContentPack pack,
        ContentPackRuntimeCatalog runtime,
        MapDefinition map,
        string currentNodeRef,
        IEnumerable<string>? initialFlags)
    {
        Pack = pack ?? throw new ArgumentNullException(nameof(pack));
        Runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        Map = map ?? throw new ArgumentNullException(nameof(map));
        CurrentNodeRef = currentNodeRef ?? throw new ArgumentNullException(nameof(currentNodeRef));
        AddInitialFlags(initialFlags);
        _ = GetCurrentNode();
        visitedNodeRefs.Add(CurrentNodeRef);
    }

    public ContentPack Pack { get; }

    public ContentPackRuntimeCatalog Runtime { get; }

    public MapDefinition Map { get; }

    public string CurrentNodeRef { get; private set; }

    public IReadOnlySet<string> VisitedNodeRefs => visitedNodeRefs;

    public IReadOnlySet<string> Flags => flags;

    public static ContentMapSession LoadFromFile(
        string path,
        string? mapRef = null,
        string? startNodeRef = null,
        IEnumerable<string>? flags = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var pack = ContentPackLoader.LoadFromFile(path);
        return FromPack(pack, mapRef, startNodeRef, flags);
    }

    public static ContentMapSession FromPack(
        ContentPack pack,
        string? mapRef = null,
        string? startNodeRef = null,
        IEnumerable<string>? flags = null)
    {
        ArgumentNullException.ThrowIfNull(pack);
        var runtime = ContentPackRuntimeBuilder.Build(pack);
        var map = ResolveMap(pack, runtime, mapRef);
        var nodeRef = ResolveStartNode(map, startNodeRef);
        return new ContentMapSession(pack, runtime, map, nodeRef, flags);
    }

    public static ContentMapSession FromSaveState(ContentPack pack, ContentMapSaveState saveState)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentNullException.ThrowIfNull(saveState);
        if (!string.IsNullOrWhiteSpace(saveState.PackId) &&
            !string.Equals(saveState.PackId, pack.Metadata.PackId, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Map save state is for pack '{saveState.PackId}', not '{pack.Metadata.PackId}'.");
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(saveState.MapId);
        ArgumentException.ThrowIfNullOrWhiteSpace(saveState.CurrentNodeRef);

        var session = FromPack(pack, saveState.MapId, saveState.CurrentNodeRef, saveState.Flags);
        session.visitedNodeRefs.Clear();
        session.AddVisitedNodes(saveState.VisitedNodeRefs);
        session.visitedNodeRefs.Add(session.CurrentNodeRef);
        return session;
    }

    public MapNodeDefinition GetCurrentNode()
    {
        return Map.Nodes.FirstOrDefault(node =>
            string.Equals(node.Id, CurrentNodeRef, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"Map '{Map.Id}' has no node '{CurrentNodeRef}'.");
    }

    public IReadOnlyList<ContentMapRouteOption> GetAvailableRoutes()
    {
        var routes = new List<ContentMapRouteOption>();
        foreach (var route in Map.Routes)
        {
            if (!IsRouteRequirementMet(route))
            {
                continue;
            }

            if (string.Equals(route.FromNodeRef, CurrentNodeRef, StringComparison.OrdinalIgnoreCase))
            {
                routes.Add(new ContentMapRouteOption(route, route.FromNodeRef, route.ToNodeRef, isReverse: false));
                continue;
            }

            if (!route.OneWay && string.Equals(route.ToNodeRef, CurrentNodeRef, StringComparison.OrdinalIgnoreCase))
            {
                routes.Add(new ContentMapRouteOption(route, route.ToNodeRef, route.FromNodeRef, isReverse: true));
            }
        }

        return routes;
    }

    public bool CanMoveTo(string nodeRef)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nodeRef);
        return GetAvailableRoutes().Any(route =>
            string.Equals(route.ToNodeRef, nodeRef, StringComparison.OrdinalIgnoreCase));
    }

    public bool HasFlag(string flag)
    {
        RequireFlagId(flag);
        return flags.Contains(flag);
    }

    public void SetFlag(string flag)
    {
        RequireFlagId(flag);
        flags.Add(flag);
    }

    public bool ClearFlag(string flag)
    {
        RequireFlagId(flag);
        return flags.Remove(flag);
    }

    public ContentMapSnapshot MoveTo(string nodeRef)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(nodeRef);
        var route = GetAvailableRoutes().FirstOrDefault(candidate =>
            string.Equals(candidate.ToNodeRef, nodeRef, StringComparison.OrdinalIgnoreCase));
        if (route is null)
        {
            throw new InvalidOperationException($"Node '{nodeRef}' is not reachable from '{CurrentNodeRef}'.");
        }

        CurrentNodeRef = route.ToNodeRef;
        visitedNodeRefs.Add(CurrentNodeRef);
        ApplyRouteMutation(route.Route);
        return CreateSnapshot();
    }

    public ContentBattleSession StartEncounter(ContentBattleSessionOptions? options = null)
    {
        var node = GetCurrentNode();
        if (string.IsNullOrWhiteSpace(node.EncounterRef))
        {
            throw new InvalidOperationException($"Map node '{node.Id}' does not declare an encounter.");
        }

        return ContentBattleSession.FromEncounter(Pack, node.EncounterRef, options);
    }

    public ContentMapSnapshot CompleteEncounter(
        ContentBattleSession battleSession,
        bool requirePlayerVictory = true,
        ContentProgressionState? progression = null)
    {
        ArgumentNullException.ThrowIfNull(battleSession);
        var node = GetCurrentNode();
        if (string.IsNullOrWhiteSpace(node.EncounterRef))
        {
            throw new InvalidOperationException($"Map node '{node.Id}' does not declare an encounter.");
        }

        if (!string.IsNullOrWhiteSpace(battleSession.EncounterRef) &&
            !string.Equals(battleSession.EncounterRef, node.EncounterRef, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException(
                $"Battle encounter '{battleSession.EncounterRef}' does not match map node encounter '{node.EncounterRef}'.");
        }

        if (!battleSession.IsComplete)
        {
            throw new InvalidOperationException("Cannot complete a map encounter before the battle is complete.");
        }

        if (requirePlayerVictory && battleSession.Winner != BattleSide.Player)
        {
            throw new InvalidOperationException("Cannot complete a map encounter without a player victory.");
        }

        if (!string.IsNullOrWhiteSpace(node.SetFlagOnEncounterComplete))
        {
            SetFlag(node.SetFlagOnEncounterComplete);
        }

        var rewards = progression is null
            ? ContentEncounterRewardResolver.Resolve(Pack, node.EncounterRef)
            : progression.ApplyEncounterRewards(Pack, node.EncounterRef).Rewards;
        foreach (var flag in rewards.FlagRefs)
        {
            SetFlag(flag);
        }

        return CreateSnapshot();
    }

    public ContentMapSnapshot CreateSnapshot()
    {
        var node = GetCurrentNode();
        return new ContentMapSnapshot(
            Map.Id,
            Map.Name,
            node.Id,
            node.Name,
            node.Kind,
            node.EncounterRef,
            GetAvailableRoutes(),
            new HashSet<string>(visitedNodeRefs, StringComparer.OrdinalIgnoreCase),
            new HashSet<string>(flags, StringComparer.OrdinalIgnoreCase));
    }

    public ContentMapSaveState CreateSaveState()
    {
        return new ContentMapSaveState
        {
            PackId = Pack.Metadata.PackId,
            MapId = Map.Id,
            CurrentNodeRef = CurrentNodeRef,
            VisitedNodeRefs = visitedNodeRefs
                .OrderBy(nodeRef => nodeRef, StringComparer.OrdinalIgnoreCase)
                .ToList(),
            Flags = flags
                .OrderBy(flag => flag, StringComparer.OrdinalIgnoreCase)
                .ToList()
        };
    }

    private void AddInitialFlags(IEnumerable<string>? initialFlags)
    {
        if (initialFlags is null)
        {
            return;
        }

        foreach (var flag in initialFlags)
        {
            SetFlag(flag);
        }
    }

    private void AddVisitedNodes(IEnumerable<string>? nodeRefs)
    {
        if (nodeRefs is null)
        {
            return;
        }

        foreach (var nodeRef in nodeRefs)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(nodeRef, nameof(nodeRefs));
            visitedNodeRefs.Add(EnsureNodeExists(Map, nodeRef));
        }
    }

    private bool IsRouteRequirementMet(MapRouteDefinition route)
    {
        return string.IsNullOrWhiteSpace(route.RequirementFlag) || flags.Contains(route.RequirementFlag);
    }

    private void ApplyRouteMutation(MapRouteDefinition route)
    {
        if (!string.IsNullOrWhiteSpace(route.SetFlag))
        {
            SetFlag(route.SetFlag);
        }
    }

    private static MapDefinition ResolveMap(
        ContentPack pack,
        ContentPackRuntimeCatalog runtime,
        string? mapRef)
    {
        if (!string.IsNullOrWhiteSpace(mapRef))
        {
            return runtime.GetMap(mapRef);
        }

        return pack.Maps.FirstOrDefault()
            ?? throw new InvalidOperationException("Pack has no maps.");
    }

    private static string ResolveStartNode(MapDefinition map, string? startNodeRef)
    {
        if (!string.IsNullOrWhiteSpace(startNodeRef))
        {
            return EnsureNodeExists(map, startNodeRef);
        }

        if (!string.IsNullOrWhiteSpace(map.StartNodeRef))
        {
            return EnsureNodeExists(map, map.StartNodeRef);
        }

        return map.Nodes.FirstOrDefault()?.Id
            ?? throw new InvalidOperationException($"Map '{map.Id}' has no nodes.");
    }

    private static string EnsureNodeExists(MapDefinition map, string nodeRef)
    {
        return map.Nodes.Any(node => string.Equals(node.Id, nodeRef, StringComparison.OrdinalIgnoreCase))
            ? nodeRef
            : throw new InvalidOperationException($"Map '{map.Id}' has no node '{nodeRef}'.");
    }

    private static void RequireFlagId(string flag)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(flag);
        if (!IsValidFlagId(flag))
        {
            throw new ArgumentException(
                "Flag ids must be 3-96 lowercase letters, digits, '.', '_' or '-', and start with a letter or digit.",
                nameof(flag));
        }
    }

    private static bool IsValidFlagId(string flag)
    {
        if (flag.Length is < 3 or > 96)
        {
            return false;
        }

        if (!IsLowercaseIdStart(flag[0]))
        {
            return false;
        }

        for (var index = 1; index < flag.Length; index++)
        {
            if (!IsLowercaseIdPart(flag[index]))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsLowercaseIdStart(char value)
    {
        return value is >= 'a' and <= 'z' or >= '0' and <= '9';
    }

    private static bool IsLowercaseIdPart(char value)
    {
        return IsLowercaseIdStart(value) || value is '.' or '_' or '-';
    }
}
