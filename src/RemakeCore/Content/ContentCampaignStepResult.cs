namespace DbzLotss.RemakeCore.Content;

public sealed record ContentCampaignStepResult(
    string CampaignId,
    string ScriptId,
    int StepIndex,
    string StepId,
    string Kind,
    string SpeakerRef,
    string Text,
    string EncounterRef,
    string ShopRef,
    string MapRef,
    string NodeRef,
    string ItemRef,
    int Quantity,
    int Currency,
    bool ScriptComplete,
    IReadOnlyList<CampaignChoiceDefinition> Choices);
