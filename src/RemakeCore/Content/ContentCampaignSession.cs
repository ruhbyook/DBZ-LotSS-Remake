namespace DbzLotss.RemakeCore.Content;

public sealed class ContentCampaignSession
{
    private readonly CampaignDefinition campaign;

    private ContentCampaignSession(
        ContentPack pack,
        CampaignDefinition campaign,
        ContentProgressionState progression,
        ContentInventoryState inventory,
        string scriptRef)
    {
        Pack = pack;
        this.campaign = campaign;
        Progression = progression;
        Inventory = inventory;
        CurrentScriptRef = scriptRef;
    }

    public ContentPack Pack { get; }

    public string CampaignId => campaign.Id;

    public ContentProgressionState Progression { get; }

    public ContentInventoryState Inventory { get; }

    public string CurrentScriptRef { get; private set; }

    public int StepIndex { get; private set; }

    public bool IsComplete { get; private set; }

    public static ContentCampaignSession Start(
        ContentPack pack,
        string campaignId,
        ContentProgressionState? progression = null,
        ContentInventoryState? inventory = null)
    {
        ArgumentNullException.ThrowIfNull(pack);
        ArgumentException.ThrowIfNullOrWhiteSpace(campaignId);
        ContentPackLoader.Validate(pack);

        var campaign = pack.Campaigns.FirstOrDefault(candidate =>
            string.Equals(candidate.Id, campaignId, StringComparison.OrdinalIgnoreCase))
            ?? throw new KeyNotFoundException($"Unknown campaign id '{campaignId}'.");

        progression ??= new ContentProgressionState(pack.Metadata.PackId);
        inventory ??= new ContentInventoryState(pack.Metadata.PackId);
        EnsurePackMatch(pack.Metadata.PackId, progression.PackId, "progression");
        EnsurePackMatch(pack.Metadata.PackId, inventory.PackId, "inventory");
        return new ContentCampaignSession(pack, campaign, progression, inventory, campaign.StartScriptRef);
    }

    public CampaignStepDefinition? CurrentStep()
    {
        if (IsComplete)
        {
            return null;
        }

        var script = GetScript(CurrentScriptRef);
        return StepIndex < script.Steps.Count ? script.Steps[StepIndex] : null;
    }

    public ContentCampaignStepResult Advance(int? choiceIndex = null)
    {
        if (IsComplete)
        {
            return CreateCompleteResult();
        }

        var script = GetScript(CurrentScriptRef);
        if (StepIndex >= script.Steps.Count)
        {
            IsComplete = true;
            return CreateCompleteResult();
        }

        var currentScriptRef = CurrentScriptRef;
        var currentStepIndex = StepIndex;
        var step = script.Steps[currentStepIndex];
        var availableChoices = step.Choices
            .Where(choice => string.IsNullOrWhiteSpace(choice.RequirementFlag) ||
                Progression.HasFlag(choice.RequirementFlag))
            .ToArray();

        ApplyStep(step, availableChoices, choiceIndex);

        return new ContentCampaignStepResult(
            campaign.Id,
            currentScriptRef,
            currentStepIndex,
            step.Id,
            step.Kind,
            step.SpeakerRef,
            step.Text,
            step.EncounterRef,
            step.ShopRef,
            step.MapRef,
            step.NodeRef,
            step.ItemRef,
            step.Quantity,
            step.Currency,
            IsComplete,
            availableChoices);
    }

    private void ApplyStep(
        CampaignStepDefinition step,
        IReadOnlyList<CampaignChoiceDefinition> availableChoices,
        int? choiceIndex)
    {
        if (!string.IsNullOrWhiteSpace(step.RequirementFlag) &&
            !Progression.HasFlag(step.RequirementFlag))
        {
            StepIndex++;
            return;
        }

        ApplyCommonStepSideEffects(step);

        switch (step.Kind)
        {
            case "choice":
                if (choiceIndex is null)
                {
                    return;
                }

                if (choiceIndex.Value < 0 || choiceIndex.Value >= availableChoices.Count)
                {
                    throw new ArgumentOutOfRangeException(nameof(choiceIndex), "Choice index is outside the available choice list.");
                }

                var choice = availableChoices[choiceIndex.Value];
                if (!string.IsNullOrWhiteSpace(choice.SetFlag))
                {
                    Progression.SetFlag(choice.SetFlag);
                }

                JumpTo(choice.ScriptRef);
                return;
            case "jump":
                JumpTo(step.ScriptRef);
                return;
            case "end":
                IsComplete = true;
                return;
            default:
                StepIndex++;
                if (StepIndex >= GetScript(CurrentScriptRef).Steps.Count)
                {
                    IsComplete = true;
                }

                return;
        }
    }

    private void ApplyCommonStepSideEffects(CampaignStepDefinition step)
    {
        if (!string.IsNullOrWhiteSpace(step.SetFlag))
        {
            Progression.SetFlag(step.SetFlag);
        }

        if (!string.IsNullOrWhiteSpace(step.ClearFlag))
        {
            Progression.ClearFlag(step.ClearFlag);
        }

        if (!string.IsNullOrWhiteSpace(step.ItemRef) && step.Quantity > 0)
        {
            var item = Pack.Items.First(item => string.Equals(item.Id, step.ItemRef, StringComparison.OrdinalIgnoreCase));
            Inventory.AddItem(step.ItemRef, step.Quantity, item.MaxStack);
        }

        if (step.Currency > 0)
        {
            Inventory.AddCurrency(step.Currency);
        }
    }

    private CampaignScriptDefinition GetScript(string scriptRef)
    {
        return campaign.Scripts.FirstOrDefault(script =>
            string.Equals(script.Id, scriptRef, StringComparison.OrdinalIgnoreCase))
            ?? throw new KeyNotFoundException($"Unknown campaign script id '{scriptRef}'.");
    }

    private void JumpTo(string scriptRef)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(scriptRef);
        _ = GetScript(scriptRef);
        CurrentScriptRef = scriptRef;
        StepIndex = 0;
        IsComplete = false;
    }

    private ContentCampaignStepResult CreateCompleteResult()
    {
        IsComplete = true;
        return new ContentCampaignStepResult(
            campaign.Id,
            CurrentScriptRef,
            StepIndex,
            "",
            "complete",
            "",
            "",
            "",
            "",
            "",
            "",
            "",
            0,
            0,
            true,
            Array.Empty<CampaignChoiceDefinition>());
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
