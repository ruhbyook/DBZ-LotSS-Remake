using System.Text.Json.Serialization;

namespace DbzLotss.RemakeCore.Content;

public sealed class ContentBattleSaveState
{
    [JsonPropertyName("$schema")]
    public string Schema { get; set; } = ContentBattleSaveStore.DefaultSchema;

    public string FormatVersion { get; set; } = ContentBattleSaveStore.CurrentFormatVersion;

    public string PackId { get; set; } = "";

    public string EncounterRef { get; set; } = "";

    public string ActiveSide { get; set; } = "player";

    public int ScenarioId { get; set; }

    public int BattleFlowFlags { get; set; }

    public int BattleModeFlags { get; set; }

    public int AttackScaleModifier { get; set; }

    public int Card9AttackScaleState { get; set; }

    public int BodySwitchState { get; set; }

    public int FirstSideKoMarker { get; set; }

    public int SecondSideKoMarker { get; set; }

    public int DefeatedPartyBits { get; set; }

    public int PowerUpOnceMask { get; set; }

    public int GalickGunOnceMask { get; set; }

    public int StagedGalickGunMask { get; set; }

    public int KaiokenState { get; set; }

    public int SpiritBombState { get; set; }

    public string BodySwitchSourceSide { get; set; } = "";

    public int BodySwitchSourceIndex { get; set; } = -1;

    public string BodySwitchTargetSide { get; set; } = "";

    public int BodySwitchTargetIndex { get; set; } = -1;

    public ContentBattleRecordSaveState? BodySwitchSourceSnapshot { get; set; }

    public ContentBattleRecordSaveState? BodySwitchTargetSnapshot { get; set; }

    public List<string> EventTokens { get; set; } = new();

    public List<string> GlobalFlags { get; set; } = new();

    public Dictionary<string, int> GlobalCounters { get; set; } = new(StringComparer.Ordinal);

    public List<string> PlayerCharacterRefs { get; set; } = new();

    public List<string> OpponentCharacterRefs { get; set; } = new();

    public List<ContentBattleRecordSaveState> PlayerRecords { get; set; } = new();

    public List<ContentBattleRecordSaveState> OpponentRecords { get; set; } = new();
}
