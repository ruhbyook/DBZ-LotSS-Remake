namespace DbzLotss.RemakeCore.Battle.Damage;

public sealed class BattleResultState
{
    public BattleResultState(int hitCount, int rank, int damage24, int companion = 0)
    {
        HitCount = Math.Max(0, hitCount);
        Rank = Math.Max(0, rank);
        Damage24 = Math.Clamp(damage24, 0, 0xFFFFFF);
        Companion = (byte)(companion & 0xFF);
    }

    public int HitCount { get; }

    public int Rank { get; }

    public byte Companion { get; }

    public int Damage24 { get; }

    public byte DamageLow => (byte)(Damage24 & 0xFF);

    public byte DamageMid => (byte)((Damage24 >> 8) & 0xFF);

    public byte DamageHigh => (byte)((Damage24 >> 16) & 0xFF);

    public int DamageLowWord => Damage24 & 0xFFFF;

    public bool HasDamage => Damage24 != 0;

    public static BattleResultState FromDamage(long damage, int hitCount, int rank, int companion = 0)
    {
        return new BattleResultState(hitCount, rank, SaturateDamage24(damage), companion);
    }

    private static int SaturateDamage24(long damage)
    {
        if (damage <= 0)
        {
            return 0;
        }

        return damage > 0xFFFFFF ? 0xFFFFFF : (int)damage;
    }
}
