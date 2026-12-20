using DbzLotss.RemakeRuntime;

internal static class PcGroupedExplosionReuseChecks
{
    // Metadata qualification only. Public transaction checks remain a separate
    // bounded extension of PcGroupedExplosionPlaybackChecks.
    internal static object Run(PcContent content)
    {
        var checks = 0;
        var contacts = 0;
        var bodyPhases = 0;
        void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidDataException(message);
        }

        var data = content.Data;
        var bank = data.BattleArtwork!.Skills!;
        var palettes = bank.PaletteAnimations!;
        var recipients = new[] { 0, 1, 9, 10, 11, 12, 13 };
        var firstContext = PcGroupedExplosionContext.Create(3, 2, 0, 0, 2, 0);
        var restContext = PcGroupedExplosionContext.Create(3, 2, 0, 1, 2, 1);
        var first = bank.Find(14, 28, true, false, 0, 3, firstContext, 23, 9);
        var rest = bank.Find(14, 28, true, false, 0, 3, restContext, 23, 1);
        Check(first.HasValue && rest.HasValue && first != rest, "Retained first and later clips.");
        var originalTracks = bank.Tracks;
        var originalClips = bank.Clips;
        var originalImages = data.Images;
        var originalPaletteClips = palettes.Clips;

        foreach (var recipient in recipients)
        {
            Check(PcGroupedExplosionContext.Bodies(data, 14, recipient), "Source normal-recipient family.");
            foreach (var clipIndex in new[] { first!.Value, rest!.Value })
            {
                var clip = bank.Clips[clipIndex];
                Check(PcOrdinaryBarrageContext.BodyImages(data, clip, recipient, 14), "Existing atlas binds both bodies.");
                var indexed = palettes.Clips.Single(item => item.Clip == clipIndex);
                Check(indexed.Phases.Length == 8, "All source geometry phases retained.");
                foreach (var phase in indexed.Phases)
                {
                    var required = new HashSet<string>(StringComparer.Ordinal);
                    for (var frame = 0; frame < phase.Frames.Length; frame++)
                    {
                        var body = phase.Frames[frame].Body;
                        var visual = clip.Visuals.Frames[frame];
                        var motion = phase.Motion[frame];
                        if ((body?.LeftColumns ?? visual.LeftColumns) != 0)
                            required.Add($"actors/{recipient}/{motion.LeftPose}");
                        if ((body?.RightColumns ?? visual.RightColumns) != 0)
                            required.Add($"actors/14/{motion.RightPose}");
                    }
                    Check(required.All(id => data.Images.Any(image => image.Id == id)), "Indexed phase uses existing actor images.");
                    bodyPhases++;
                }
            }

            for (var count = 2; count <= 5; count++)
            for (var ordinal = 0; ordinal < count; ordinal++)
            for (var target = 0; target <= 8; target++)
            {
                var context = PcGroupedExplosionContext.Create(3, 2, 0, ordinal, count, target);
                var expected = ordinal == 0 ? first : rest;
                Check(PcGroupedExplosionContext.Valid(14, recipient, true, false, 0, 28, 3, context), "Shared selector domain.");
                Check(bank.Find(14, 28, true, false, 0, 3, context, 23, recipient) == expected, "Lookup uses first or later source components.");
                Check(PcGroupedExplosionContext.Count(context) == count &&
                    PcGroupedExplosionContext.Ordinal(context) == ordinal &&
                    PcGroupedExplosionContext.PhysicalTarget(context) == target,
                    "Raw transaction coordinates remain intact.");
                contacts++;
            }
        }

        void Reject(int actor, int? recipient, bool enemy, bool air, int flags, int action, int result, int context)
            => Check(PcGroupedExplosionContext.SharedLookup(actor, recipient, enemy, air, flags, action, result, context) is null,
                "Unsupported input cannot use the shared fallback.");

        Reject(13, 9, true, false, 0, 28, 3, firstContext);
        Reject(14, null, true, false, 0, 28, 3, firstContext);
        foreach (var recipient in new[] { 2, 8, 14, 16, 17, 74, 80, 105 })
            Reject(14, recipient, true, false, 0, 28, 3, firstContext);
        Reject(14, 9, false, false, 0, 28, 3, firstContext);
        Reject(14, 9, true, true, 0, 28, 3, firstContext);
        Reject(14, 9, true, false, 1, 28, 3, firstContext);
        Reject(14, 9, true, false, 0, 18, 3, firstContext);
        Reject(14, 9, true, false, 0, 28, 2, firstContext);
        foreach (var hits in new[] { 0, 1, 2, 4 })
            Reject(14, 9, true, false, 0, 28, 3,
                PcGroupedExplosionContext.Create(hits, 2, hits == 0 ? 1 : 0, 0, 2, 0));
        foreach (var rank in new[] { 0, 1, 3, 4 })
            Reject(14, 9, true, false, 0, 28, PcGroupedExplosionContext.Result(3, rank),
                PcGroupedExplosionContext.Create(3, rank, 0, 0, 2, 0));
        foreach (var context in new[]
        {
            -1, firstContext | (1 << 21), firstContext | (1 << 6),
            (firstContext & ~(15 << 13)) | (1 << 13),
            PcGroupedExplosionContext.Create(3, 2, 0, 0, 6, 0),
            firstContext | (2 << 9), firstContext | (9 << 17)
        }) Reject(14, 9, true, false, 0, 28, 3, context);

        // Exact published entries take priority if a future bank contains a
        // more specific selector. This tiny bank has no palette payload.
        var specificContext = PcGroupedExplosionContext.Create(3, 2, 0, 2, 3, 4);
        var exact = new PcSkillAnimationData
        {
            Tracks = [new(14, 28, true, false, 0, 3, 17) { Scene = 23, Context = specificContext, Target = 10 }]
        };
        Check(exact.Find(14, 28, true, false, 0, 3, specificContext, 23, 10) == 17, "Exact track priority.");
        Check(ReferenceEquals(originalTracks, bank.Tracks) && ReferenceEquals(originalClips, bank.Clips) &&
            ReferenceEquals(originalImages, data.Images) && ReferenceEquals(originalPaletteClips, palettes.Clips),
            "Reuse leaves all content arrays in place.");

        return new
        {
            Passed = true, Checks = checks, MetadataContacts = contacts, BodyPhaseBindings = bodyPhases,
            Recipients = recipients, GroupCountMinimum = 2, GroupCountMaximum = 5,
            FirstClip = first, RestClip = rest, NewImages = 0, NewClips = 0, NewTracks = 0,
            PublicRoundsExecuted = 0, NewSourceMovies = 0
        };
    }
}
