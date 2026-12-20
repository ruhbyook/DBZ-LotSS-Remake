namespace DbzLotss.RemakeCore.Content;

public enum ContentStoryEventKind
{
    /// <summary>The session has no further observable events for this <c>Step()</c> call.</summary>
    None,
    Dialogue,
    Wait,
    FlagSet,
    FlagCleared,
    ScriptJumped,
    Complete,
}

public sealed class ContentStoryEvent
{
    public ContentStoryEvent(
        ContentStoryEventKind kind,
        string storyId = "",
        string scriptRef = "",
        int instructionIndex = 0,
        string speakerRef = "",
        string text = "",
        string flagId = "",
        string targetScriptRef = "",
        string targetLabel = "",
        int waitMs = 0)
    {
        Kind = kind;
        StoryId = storyId;
        ScriptRef = scriptRef;
        InstructionIndex = instructionIndex;
        SpeakerRef = speakerRef;
        Text = text;
        FlagId = flagId;
        TargetScriptRef = targetScriptRef;
        TargetLabel = targetLabel;
        WaitMs = waitMs;
    }

    public ContentStoryEventKind Kind { get; }

    public string StoryId { get; }

    public string ScriptRef { get; }

    public int InstructionIndex { get; }

    public string SpeakerRef { get; }

    public string Text { get; }

    public string FlagId { get; }

    public string TargetScriptRef { get; }

    public string TargetLabel { get; }

    public int WaitMs { get; }
}
