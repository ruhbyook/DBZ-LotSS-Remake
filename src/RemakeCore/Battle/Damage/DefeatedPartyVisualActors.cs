namespace DbzLotss.RemakeCore.Battle.Damage;

public readonly record struct DefeatedPartyVisualActors(
    byte FirstActorId,
    byte SecondActorId,
    int RemainingBits);
