using DbzLotss.RemakeCore.Battle.Events;

namespace DbzLotss.RemakeCore.Content;

public static class ContentBattleRoundRunner
{
    public static ContentBattleRoundResult Run(ContentBattleSession session, int roundIndex = 0)
    {
        return Run(session, Array.Empty<ContentBattleActionRequest>(), roundIndex);
    }

    public static ContentBattleRoundResult Run(
        ContentBattleSession session,
        IEnumerable<ContentBattleActionRequest> actionRequests,
        int roundIndex = 0)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(actionRequests);

        var before = session.CreateSnapshot();
        var actions = new List<ContentActionExecutionResult>();
        var requestsByActor = CreateRequestMap(session, actionRequests);

        foreach (var actor in session.GetActorRefs())
        {
            if (session.IsComplete)
            {
                break;
            }

            if (!session.IsActorLiving(actor))
            {
                continue;
            }

            actions.Add(requestsByActor.TryGetValue(actor, out var request)
                ? SubmitRequestedAction(session, request)
                : session.SubmitAction(actor));
        }

        return new ContentBattleRoundResult(
            roundIndex,
            before,
            session.CreateSnapshot(),
            actions);
    }

    private static Dictionary<BattleActorRef, ContentBattleActionRequest> CreateRequestMap(
        ContentBattleSession session,
        IEnumerable<ContentBattleActionRequest> actionRequests)
    {
        var actors = session.GetActorRefs().ToHashSet();
        var requestsByActor = new Dictionary<BattleActorRef, ContentBattleActionRequest>();
        foreach (var request in actionRequests)
        {
            ArgumentNullException.ThrowIfNull(request);
            if (!actors.Contains(request.Source))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(actionRequests),
                    $"Actor {request.Source.Side}[{request.Source.Index}] is outside the battle state.");
            }

            if (!requestsByActor.TryAdd(request.Source, request))
            {
                throw new ArgumentException(
                    $"A round cannot contain more than one action request for actor {request.Source.Side}[{request.Source.Index}].",
                    nameof(actionRequests));
            }
        }

        return requestsByActor;
    }

    private static ContentActionExecutionResult SubmitRequestedAction(
        ContentBattleSession session,
        ContentBattleActionRequest request)
    {
        return string.IsNullOrWhiteSpace(request.ActionRef)
            ? session.SubmitAction(request.Source, request.Target)
            : session.SubmitActionChoice(request.Source, request.ActionRef, request.Target);
    }
}
