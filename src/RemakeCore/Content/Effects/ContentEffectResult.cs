namespace DbzLotss.RemakeCore.Content.Effects;

public sealed class ContentEffectResult
{
    public ContentEffectResult(IEnumerable<ContentEffectEvent> events)
    {
        Events = events.ToArray();
    }

    public IReadOnlyList<ContentEffectEvent> Events { get; }
}
