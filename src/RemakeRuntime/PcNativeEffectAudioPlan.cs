namespace DbzLotss.RemakeRuntime;

public sealed record PcNativeEffectAudioRequest(long Frame, int Command, int Owner)
{
    public bool EmitParts { get; init; } = true;
}
public sealed record PcNativeEffectAudioDispatch(long Frame, int Command, int Owner)
{
    public bool EmitParts { get; init; } = true;
}
public sealed record PcNativeEffectAudioSegment(int Voice, int Command, int Owner,
    PcNativeEffectAudioPart Part, long StartSample, long? EndSample)
{
    public long? Music6OwnershipEnd { get; init; }
    public long? Music7OwnershipEnd { get; init; }
}

// A software PCM schedule. Frame timestamps and the source eight-slot/retrigger
// protocol are resolved once. Seeking reuses the same immutable component spans.
public sealed class PcNativeEffectAudioPlan
{
    private sealed record Operation(long Sample, int Order, bool Start, int Voice,
        int Batch, int Owner, int Command, PcNativeEffectAudioStop? Stop, PcNativeEffectAudioPart? Part);

    private PcNativeEffectAudioPlan(PcNativeEffectAudioDispatch[] dispatches,
        PcNativeEffectAudioSegment[] segments, int[] missingCommands, int dropped)
    {
        Dispatches = Array.AsReadOnly(dispatches);
        Segments = Array.AsReadOnly(segments);
        MissingCommands = Array.AsReadOnly(missingCommands);
        DroppedRequests = dropped;
    }

    internal PcNativeEffectAudioPart[] RetriggerParts { get; private init; } = [];
    public IReadOnlyList<PcNativeEffectAudioDispatch> Dispatches { get; }
    public IReadOnlyList<PcNativeEffectAudioSegment> Segments { get; }
    public IReadOnlyList<int> MissingCommands { get; }
    public int DroppedRequests { get; }
    public long? EndSample => Segments.Any(segment => segment.EndSample is null)
        ? null : Segments.Count == 0 ? 0 : Segments.Max(segment => segment.EndSample!.Value);

    // Retain channel ownership controls after a finite phrase's PCM has ended.
    public long? RoutingEndSample => EndSample is not { } end ? null : Math.Max(end,
        Math.Max(Segments.Select(segment => Math.Max(segment.Music6OwnershipEnd ?? 0, segment.Music7OwnershipEnd ?? 0)).DefaultIfEmpty(0).Max(),
            Dispatches.Where(dispatch => dispatch.Command == 15)
                .Select(dispatch => checked(SampleAt(dispatch.Frame) + PcMusicChannelData.MaximumOwnershipSamples))
                .DefaultIfEmpty(0).Max()));

    public long? EndForOwner(int owner)
    {
        var owned = Segments.Where(segment => segment.Owner == owner).ToArray();
        return owned.Any(segment => segment.EndSample is null) ? null :
            owned.Length == 0 ? 0 : owned.Max(segment => segment.EndSample!.Value);
    }

    public static long SampleAt(long frame)
    {
        var product = checked(frame * PcAudioBank.SampleRate);
        var quotient = product / 60;
        return product < 0 && product % 60 != 0 ? quotient - 1 : quotient;
    }

    public static PcNativeEffectAudioPlan Build(PcNativeEffectAudioData data,
        IReadOnlyList<PcNativeEffectAudioRequest> requests)
        => Build(data, requests, null);

    internal static PcNativeEffectAudioPlan Build(PcNativeEffectAudioData data,
        IReadOnlyList<PcNativeEffectAudioRequest> requests,
        IReadOnlyDictionary<int, PcNativeEffectAudioData>? ownerCatalogues)
    {
        data.Validate();
        if (ownerCatalogues is not null)
            foreach (var (owner, catalogue) in ownerCatalogues)
            {
                if (owner < 0 || catalogue.Bank != data.Bank) throw new InvalidDataException("Invalid sound-context owner.");
                catalogue.Validate();
            }
        if (requests.Any(request => request is null || request.Command is < 0 or > 255) ||
            !requests.Select(request => request.Frame).SequenceEqual(requests.Select(request => request.Frame).Order()))
            throw new InvalidDataException("Invalid native effect request order.");
        var definitions = data.Commands.ToDictionary(command => command.Command);
        PcNativeEffectAudioCommand? Definition(int owner, int command)
            => ownerCatalogues?.GetValueOrDefault(owner)?.Commands.FirstOrDefault(value => value.Command == command)
                ?? definitions.GetValueOrDefault(command);
        var queue = new Queue<PcNativeEffectAudioRequest>();
        var dispatches = new List<PcNativeEffectAudioDispatch>();
        var index = 0;
        var dropped = 0;
        var last = 0;
        var pending = 0;
        var echo = 0;
        var echoAt = long.MaxValue;
        var echoValue = 0;
        var frame = requests.Count == 0 ? 0 : Math.Min(0, requests[0].Frame);
        while (index < requests.Count || queue.Count != 0 || pending != 0 || last != 0)
        {
            if (pending == 0 && last == 0 && queue.Count == 0 && index < requests.Count)
                frame = Math.Max(frame, requests[index].Frame);
            if (frame >= echoAt) { echo = echoValue; echoAt = long.MaxValue; }
            while (index < requests.Count && requests[index].Frame == frame)
            {
                var request = requests[index++];
                // OriginalEnqueue writes zero into an already empty slot.
                if (request.Command == 0) continue;
                if (queue.Count == 8) { dropped++; continue; }
                if (request.Command == 128) { queue.Clear(); pending = 0; }
                queue.Enqueue(request);
            }
            var waiting = false;
            if (pending != 0)
            {
                if (echo != last && ++pending < 3) waiting = true;
                if (!waiting) pending = 0;
            }
            if (!waiting)
            {
                var command = queue.Count == 0 ? 0 : queue.Peek().Command;
                var owner = queue.Count == 0 ? -1 : queue.Peek().Owner;
                var requestParts = queue.Count != 0 && queue.Peek().EmitParts;
                if (command == last)
                {
                    if (command != 0) Send(0, -1, false);
                }
                else
                {
                    if (queue.Count != 0) queue.Dequeue();
                    Send(command, owner, command != 0 && requestParts);
                }
            }
            frame = checked(frame + 1);
        }
        void Send(int command, int owner, bool emitParts)
        {
            last = command;
            pending = 1;
            var delay = Definition(owner, command)?.AcknowledgeFrames ?? 1;
            echoValue = command;
            echoAt = checked(frame + delay);
            dispatches.Add(new(frame, command, owner) { EmitParts = emitParts });
        }
        var missing = new HashSet<int>();
        var operations = new List<Operation>();
        var order = 0;
        for (var batch = 0; batch < dispatches.Count; batch++)
        {
            var dispatch = dispatches[batch];
            if (dispatch.Command == 0) continue; // Port reset/retrigger handshake, not a sound request.
            if (Definition(dispatch.Owner, dispatch.Command) is not { } definition)
            { missing.Add(dispatch.Command); continue; }
            var at = SampleAt(dispatch.Frame);
            var stops = definition.Reset
                ? Enumerable.Range(0, 8).Select(voice => new PcNativeEffectAudioStop(voice, 0)).ToArray()
                : definition.Stops;
            foreach (var stop in stops)
                operations.Add(new(checked(at + stop.DelaySamples), order++, false, stop.Voice,
                    batch, dispatch.Owner, dispatch.Command, stop, null));
            foreach (var part in dispatch.EmitParts ? definition.Parts : [])
                operations.Add(new(checked(at + part.DelaySamples), order++, true, part.Voice,
                    batch, dispatch.Owner, dispatch.Command, null, part));
        }
        var segments = new List<PcNativeEffectAudioSegment>();
        var active = Enumerable.Repeat(-1, 8).ToArray();
        var reserved = Enumerable.Repeat(-1, 8).ToArray();
        foreach (var operation in operations.OrderBy(operation => operation.Sample).ThenBy(operation => operation.Order))
        {
            var previous = active[operation.Voice];
            if (previous >= 0 && segments[previous].EndSample is { } naturalEnd &&
                Math.Max(naturalEnd, Math.Max(segments[previous].Music6OwnershipEnd ?? 0, segments[previous].Music7OwnershipEnd ?? 0)) <= operation.Sample)
            {
                active[operation.Voice] = previous = -1;
            }
            if (!operation.Start)
            {
                if (operation.Stop!.RequiredCommand is { } required &&
                    (previous < 0 || segments[previous].Command != required)) continue;
                if (previous >= 0)
                {
                    var segment = segments[previous];
                    segments[previous] = segment with
                    {
                        EndSample = Math.Min(segment.EndSample ?? long.MaxValue, operation.Sample),
                        Music6OwnershipEnd = segment.Music6OwnershipEnd is { } ownedEnd
                            ? Math.Min(ownedEnd, operation.Sample)
                            : segment.Part.Music6OwnershipUntilStop ? operation.Sample : null,
                        Music7OwnershipEnd = segment.Music7OwnershipEnd is { } ownedEnd7
                            ? Math.Min(ownedEnd7, operation.Sample)
                            : segment.Part.Music7OwnershipUntilStop ? operation.Sample : null
                    };
                }
                active[operation.Voice] = -1;
                reserved[operation.Voice] = operation.Batch;
            }
            else if (reserved[operation.Voice] == operation.Batch)
            {
                var part = operation.Part!;
                long? end = part.LoopEnd.HasValue ? null : checked(operation.Sample + part.PcmFrames);
                segments.Add(new(operation.Voice, operation.Command, operation.Owner, part, operation.Sample, end)
                { Music6OwnershipEnd = part.Music6OwnershipSamples is { } duration
                    ? checked(operation.Sample + duration) : null,
                  Music7OwnershipEnd = part.Music7OwnershipSamples is { } duration7
                    ? checked(operation.Sample + duration7) : null });
                active[operation.Voice] = segments.Count - 1;
            }
        }
        return new(dispatches.ToArray(), segments.ToArray(), missing.Order().ToArray(), dropped)
        {
            RetriggerParts = definitions.TryGetValue(15, out var repeated)
                ? repeated.Parts.Where(part => part.Voice is >= 5 and <= 7).ToArray() : []
        };
    }
}
