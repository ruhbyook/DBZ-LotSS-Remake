// Offline request DTO retained from OriginalBattleAnimationClip.cs; the unrelated builder is excluded.
using System.Security.Cryptography;
using System.IO.Compression;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

public sealed record OriginalBattleAnimationRequest(byte PlayerIdentity, byte EnemyIdentity, bool EnemyAttacks,
    byte Effect, BattleResultState Result, byte Random, byte FlowFlags = 0, byte ModeFlags = 0, byte SideState = 0, byte StatusAmount = 0)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public byte BodySwitchState { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public byte SpiritBombState { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public byte? DefenseBoostRecipient { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool DefenseBoostIsSelectedEnemy { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public OriginalBattleAnimationRequest? ProjectileOrigin { get; init; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public OriginalCopyAnimationSource? CopySource { get; init; }
}
