namespace DbzLotss.RemakeCore.Content;

public static class ContentPackReadinessChecker
{
    public static ContentPackReadinessReport Check(ContentPack pack, int maxRounds = 16)
    {
        ArgumentNullException.ThrowIfNull(pack);
        if (maxRounds <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(maxRounds), "Max rounds must be positive.");
        }

        ContentPackLoader.Validate(pack);
        var warnings = ContentPackLinter.Lint(pack);
        var encounters = new List<ContentPackEncounterReadiness>();

        foreach (var encounter in pack.Encounters)
        {
            var session = ContentBattleSession.FromEncounter(pack, encounter.Id);
            var loop = ContentBattleLoopRunner.Run(session, maxRounds);
            encounters.Add(new ContentPackEncounterReadiness(
                encounter.Id,
                loop.Rounds.Count,
                loop.MaxRounds,
                loop.IsComplete,
                loop.ReachedRoundLimit,
                loop.Winner,
                ContentEncounterRewardResolver.Resolve(encounter)));
        }

        return new ContentPackReadinessReport(pack, maxRounds, warnings, encounters);
    }
}
