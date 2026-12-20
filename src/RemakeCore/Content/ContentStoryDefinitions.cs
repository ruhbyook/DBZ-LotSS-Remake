namespace DbzLotss.RemakeCore.Content;

/// <summary>
/// Authored, asset-free story event script. Sits next to <see cref="CampaignDefinition" /> but
/// is intentionally lower-level: a story script is a flat list of small instructions executed
/// by <see cref="ContentStorySession" />, more suitable for cutscene-style sequencing
/// (dialogue lines, waits, flag-gated branches) than the higher-level campaign step model.
/// </summary>
public sealed class StoryDefinition
{
    public string Id { get; set; } = "";

    public string Name { get; set; } = "";

    public string StartScriptRef { get; set; } = "";

    public List<StoryScriptDefinition> Scripts { get; set; } = new();

    public List<string> Tags { get; set; } = new();
}

public sealed class StoryScriptDefinition
{
    public string Id { get; set; } = "";

    public List<StoryInstructionDefinition> Instructions { get; set; } = new();
}

/// <summary>
/// One instruction in a story script. Recognized <see cref="Op" /> values:
/// <list type="bullet">
///   <item><c>say</c> — emits a dialogue event (<see cref="SpeakerRef" /> + <see cref="Text" />); the session pauses on it.</item>
///   <item><c>wait</c> — emits a wait event (<see cref="WaitMs" />); the session pauses on it.</item>
///   <item><c>setFlag</c> — sets <see cref="FlagId" /> on the progression state.</item>
///   <item><c>clearFlag</c> — clears <see cref="FlagId" /> on the progression state.</item>
///   <item><c>label</c> — declares a branch target named by <see cref="Label" />; never observable on its own.</item>
///   <item><c>goto</c> — unconditional jump to <see cref="Label" /> within the current script.</item>
///   <item><c>branchIfFlag</c> — jumps to <see cref="Label" /> when <see cref="FlagId" /> is set on progression.</item>
///   <item><c>branchIfNotFlag</c> — jumps to <see cref="Label" /> when <see cref="FlagId" /> is not set on progression.</item>
///   <item><c>jumpScript</c> — switches execution to <see cref="ScriptRef" /> at instruction 0.</item>
///   <item><c>end</c> — marks the session complete.</item>
/// </list>
/// Unknown ops are skipped at runtime (treated as no-ops) so packs authored against future
/// instruction additions stay loadable on older RemakeCore versions.
/// </summary>
public sealed class StoryInstructionDefinition
{
    public string Op { get; set; } = "";

    public string SpeakerRef { get; set; } = "";

    public string Text { get; set; } = "";

    public string FlagId { get; set; } = "";

    public string Label { get; set; } = "";

    public string ScriptRef { get; set; } = "";

    public int WaitMs { get; set; }

    public List<string> Tags { get; set; } = new();
}
