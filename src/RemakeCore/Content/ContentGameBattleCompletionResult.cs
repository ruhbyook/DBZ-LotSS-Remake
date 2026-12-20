using DbzLotss.RemakeCore.Battle;

namespace DbzLotss.RemakeCore.Content;

public sealed record ContentGameBattleCompletionResult(
    ContentBattleSnapshot Battle,
    BattleSide? Winner,
    ContentRewardApplicationResult? Rewards,
    ContentMapSnapshot? Map);
