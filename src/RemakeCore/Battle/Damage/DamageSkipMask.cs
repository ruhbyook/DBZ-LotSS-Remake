namespace DbzLotss.RemakeCore.Battle.Damage;

[Flags]
public enum DamageSkipMask
{
    None = 0,
    Slot1400 = 1,
    Slot1440 = 2,
    Both = Slot1400 | Slot1440
}
