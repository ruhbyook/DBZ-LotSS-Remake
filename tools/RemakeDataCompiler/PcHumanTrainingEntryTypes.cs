// Offline entry DTO only; playable host/session implementations are excluded.
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Power;
using DbzLotss.RemakeCore.Random;
using DbzLotss.RemakeCore.Content.Effects;
using System.Text.Json.Serialization;

namespace DbzLotss.RemakeGame;

public sealed record PlayableBattleEntry(BattleRecordSnapshot[] Party, CompactCardEntry[] Cards, OriginalRandomSnapshot Random)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public byte[]? PiccoloTrainingRecord { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public byte[]? PiccoloActiveRecord { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool SourceTimedActions { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool SourceReturnRefill { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool SourceSecondReturnRefill { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool SourceThirdReturnRefill { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public byte ScenarioStage { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public byte GrandpaCount { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public byte KamiCount { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public byte RoshiCount { get; init; }

    public static PlayableBattleEntry FromParty(IEnumerable<BattleRecord> party, OriginalRandomSnapshot random,
        IEnumerable<CompactCardEntry>? cards = null) => new(
            party.Select(BattleRecordSnapshot.FromRecord).ToArray(),
            cards?.Select(c => c.Clone()).ToArray() ?? Enumerable.Range(0, 5).Select(_ => new CompactCardEntry { Flags = 128 }).ToArray(), random);
}

/// <summary>Completed combat state, before original reward, transformation-cleanup and story-return processing.</summary>
