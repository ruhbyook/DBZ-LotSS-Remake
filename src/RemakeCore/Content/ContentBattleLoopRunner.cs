namespace DbzLotss.RemakeCore.Content;

public static class ContentBattleLoopRunner
{
    public static ContentBattleLoopResult Run(ContentBattleSession session, int maxRounds = 16)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (maxRounds <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxRounds), "Max rounds must be positive.");
        }

        var initial = session.CreateSnapshot();
        var rounds = new List<ContentBattleRoundResult>();

        while (!session.IsComplete && rounds.Count < maxRounds)
        {
            var round = ContentBattleRoundRunner.Run(session, rounds.Count + 1);
            rounds.Add(round);
            if (round.Actions.Count == 0)
            {
                break;
            }
        }

        var final = session.CreateSnapshot();
        return new ContentBattleLoopResult(
            initial,
            final,
            rounds,
            maxRounds,
            reachedRoundLimit: !final.IsComplete && rounds.Count >= maxRounds);
    }
}
