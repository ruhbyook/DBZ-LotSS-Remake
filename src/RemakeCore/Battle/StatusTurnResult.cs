namespace DbzLotss.RemakeCore.Battle;

public readonly record struct StatusTurnResult(
    bool SkippedAction,
    byte? VisualId,
    byte PreviousStatusCounter,
    byte CurrentStatusCounter);
