using DbzLotss.RemakeCore.Battle.Power;

namespace DbzLotss.RemakeCore.Battle.Damage;

public static class DefeatedPartyScenarioTransition
{
    public const int Scenario56 = 0x56;
    public const int Scenario6E = 0x6E;
    public const byte EffectId = 0x68;
    public const byte BattleControllerPhase = 0x1A;
    public const byte MinimumActiveSlotLevel = 0x2F;
    public const byte BlockedFavoriteCardStyle = 0x06;

    public static bool ShouldTrigger(int scenarioId, BattleRecord activeRecord, int defeatedPartyBits)
    {
        ArgumentNullException.ThrowIfNull(activeRecord);

        return IsSupportedScenario(scenarioId) &&
            defeatedPartyBits != 0 &&
            CardBattlePower.GetOriginalCardClass(activeRecord.CardId) == 0 &&
            activeRecord.FavoriteCardStyle != BlockedFavoriteCardStyle &&
            activeRecord.Level >= MinimumActiveSlotLevel;
    }

    public static bool IsSupportedScenario(int scenarioId)
    {
        return scenarioId is Scenario56 or Scenario6E;
    }
}
