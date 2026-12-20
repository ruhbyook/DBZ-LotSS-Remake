namespace DbzLotss.RemakeCore.Content;

/// <summary>
/// Stateful interpreter for a single <see cref="StoryDefinition" /> script. Mirrors the public
/// shape of <see cref="ContentCampaignSession" /> (Start factory, immutable Pack reference,
/// observable progression state, IsComplete flag) but executes the lower-level
/// <see cref="StoryInstructionDefinition" /> opcodes one at a time.
/// </summary>
/// <remarks>
/// <para>The session is a deterministic step machine. Each call to <see cref="Step" /> runs
/// instructions starting at the current program counter, applies side effects (flag writes,
/// jumps), and returns the next observable event — a dialogue line, a wait, a flag change, a
/// script jump, or a completion marker. Internal-only ops such as <c>label</c> and the
/// branch/goto family run silently inside the same call.</para>
///
/// <para>The interpreter intentionally has no concept of asynchronous IO: hosts decide when to
/// call <see cref="Step" /> again after rendering a dialogue line or after a wait elapses. The
/// session also has no built-in jump-cycle protection beyond a per-Step instruction budget that
/// guards against authored infinite loops between branches.</para>
/// </remarks>
public sealed class ContentStorySession
{
    private const int InstructionBudgetPerStep = 1024;

    private readonly StoryDefinition story;

    private ContentStorySession(
        ContentPack pack,
        StoryDefinition story,
        ContentProgressionState progression,
        string scriptRef)
    {
        Pack = pack;
        this.story = story;
        Progression = progression;
        CurrentScriptRef = scriptRef;
    }

    public ContentPack Pack { get; }

    public string StoryId => story.Id;

    public ContentProgressionState Progression { get; }

    public string CurrentScriptRef { get; private set; }

    public int InstructionIndex { get; private set; }

    public bool IsComplete { get; private set; }

    public static ContentStorySession Start(
        ContentPack pack,
        string storyId,
        ContentProgressionState? progression = null)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentException.ThrowIfNullOrWhiteSpace(storyId);
        ContentPackLoader.Validate(pack);

        var story = pack.Stories.FirstOrDefault(candidate =>
            string.Equals(candidate.Id, storyId, StringComparison.OrdinalIgnoreCase))
            ?? throw new KeyNotFoundException($"Unknown story id '{storyId}'.");

        if (string.IsNullOrWhiteSpace(story.StartScriptRef))
        {
            throw new InvalidOperationException($"Story '{story.Id}' has no startScriptRef.");
        }

        progression ??= new ContentProgressionState(pack.Metadata.PackId);
        EnsurePackMatch(pack.Metadata.PackId, progression.PackId, "progression");
        return new ContentStorySession(pack, story, progression, story.StartScriptRef);
    }

    /// <summary>
    /// Runs instructions starting at the current PC and returns the next observable event.
    /// Internal-only ops (label, goto, branchIfFlag, branchIfNotFlag, jumpScript) execute
    /// silently inside the same call. Returns <see cref="ContentStoryEventKind.Complete" />
    /// when the session has finished, and <see cref="ContentStoryEventKind.None" /> only if
    /// the per-step instruction budget is exhausted (defensive guard against authored loops).
    /// </summary>
    public ContentStoryEvent Step()
    {
        if (IsComplete)
        {
            return CreateComplete();
        }

        for (var budget = 0; budget < InstructionBudgetPerStep; budget++)
        {
            var script = GetScript(CurrentScriptRef);
            if (InstructionIndex >= script.Instructions.Count)
            {
                IsComplete = true;
                return CreateComplete();
            }

            var instruction = script.Instructions[InstructionIndex];
            var capturedScriptRef = CurrentScriptRef;
            var capturedIndex = InstructionIndex;
            var op = instruction.Op?.Trim() ?? "";

            switch (op.ToLowerInvariant())
            {
                case "say":
                    InstructionIndex++;
                    return new ContentStoryEvent(
                        ContentStoryEventKind.Dialogue,
                        story.Id,
                        capturedScriptRef,
                        capturedIndex,
                        speakerRef: instruction.SpeakerRef,
                        text: instruction.Text);

                case "wait":
                    InstructionIndex++;
                    return new ContentStoryEvent(
                        ContentStoryEventKind.Wait,
                        story.Id,
                        capturedScriptRef,
                        capturedIndex,
                        waitMs: instruction.WaitMs);

                case "setflag":
                    RequireFlagId(instruction);
                    Progression.SetFlag(instruction.FlagId);
                    InstructionIndex++;
                    return new ContentStoryEvent(
                        ContentStoryEventKind.FlagSet,
                        story.Id,
                        capturedScriptRef,
                        capturedIndex,
                        flagId: instruction.FlagId);

                case "clearflag":
                    RequireFlagId(instruction);
                    Progression.ClearFlag(instruction.FlagId);
                    InstructionIndex++;
                    return new ContentStoryEvent(
                        ContentStoryEventKind.FlagCleared,
                        story.Id,
                        capturedScriptRef,
                        capturedIndex,
                        flagId: instruction.FlagId);

                case "label":
                    InstructionIndex++;
                    continue;

                case "goto":
                    JumpToLabel(script, instruction);
                    continue;

                case "branchifflag":
                    RequireFlagId(instruction);
                    if (Progression.HasFlag(instruction.FlagId))
                    {
                        JumpToLabel(script, instruction);
                    }
                    else
                    {
                        InstructionIndex++;
                    }

                    continue;

                case "branchifnotflag":
                    RequireFlagId(instruction);
                    if (!Progression.HasFlag(instruction.FlagId))
                    {
                        JumpToLabel(script, instruction);
                    }
                    else
                    {
                        InstructionIndex++;
                    }

                    continue;

                case "jumpscript":
                    if (string.IsNullOrWhiteSpace(instruction.ScriptRef))
                    {
                        throw new InvalidOperationException(
                            $"Story '{story.Id}' script '{capturedScriptRef}' instruction {capturedIndex}: 'jumpScript' requires scriptRef.");
                    }

                    var targetScript = instruction.ScriptRef;
                    JumpToScript(targetScript);
                    return new ContentStoryEvent(
                        ContentStoryEventKind.ScriptJumped,
                        story.Id,
                        capturedScriptRef,
                        capturedIndex,
                        targetScriptRef: targetScript);

                case "end":
                    IsComplete = true;
                    return CreateComplete();

                case "":
                default:
                    // Unknown ops are skipped silently so a pack authored against future
                    // RemakeCore versions stays loadable on older runtimes.
                    InstructionIndex++;
                    continue;
            }
        }

        // Defensive: a runaway branch loop has consumed the per-step budget. Emit None so the
        // host can decide whether to retry, abort, or surface a diagnostic.
        return new ContentStoryEvent(
            ContentStoryEventKind.None,
            story.Id,
            CurrentScriptRef,
            InstructionIndex);
    }

    private void JumpToLabel(StoryScriptDefinition script, StoryInstructionDefinition instruction)
    {
        if (string.IsNullOrWhiteSpace(instruction.Label))
        {
            throw new InvalidOperationException(
                $"Story '{story.Id}' script '{script.Id}' instruction {InstructionIndex}: '{instruction.Op}' requires a label.");
        }

        for (var i = 0; i < script.Instructions.Count; i++)
        {
            var candidate = script.Instructions[i];
            if (string.Equals(candidate.Op, "label", StringComparison.OrdinalIgnoreCase) &&
                string.Equals(candidate.Label, instruction.Label, StringComparison.Ordinal))
            {
                InstructionIndex = i + 1;
                return;
            }
        }

        throw new KeyNotFoundException(
            $"Story '{story.Id}' script '{script.Id}' has no label '{instruction.Label}' (referenced at instruction {InstructionIndex}).");
    }

    private void JumpToScript(string scriptRef)
    {
        _ = GetScript(scriptRef);
        CurrentScriptRef = scriptRef;
        InstructionIndex = 0;
    }

    private StoryScriptDefinition GetScript(string scriptRef)
    {
        return story.Scripts.FirstOrDefault(script =>
            string.Equals(script.Id, scriptRef, StringComparison.OrdinalIgnoreCase))
            ?? throw new KeyNotFoundException($"Story '{story.Id}' has no script '{scriptRef}'.");
    }

    private ContentStoryEvent CreateComplete()
    {
        IsComplete = true;
        return new ContentStoryEvent(
            ContentStoryEventKind.Complete,
            story.Id,
            CurrentScriptRef,
            InstructionIndex);
    }

    private void RequireFlagId(StoryInstructionDefinition instruction)
    {
        if (string.IsNullOrWhiteSpace(instruction.FlagId))
        {
            throw new InvalidOperationException(
                $"Story '{story.Id}' script '{CurrentScriptRef}' instruction {InstructionIndex}: '{instruction.Op}' requires flagId.");
        }
    }

    private static void EnsurePackMatch(string expectedPackId, string actualPackId, string label)
    {
        if (string.IsNullOrWhiteSpace(actualPackId) ||
            string.Equals(expectedPackId, actualPackId, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        throw new InvalidOperationException($"{label} is for pack '{actualPackId}', not '{expectedPackId}'.");
    }
}
