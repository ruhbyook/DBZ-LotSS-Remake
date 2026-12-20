namespace DbzLotss.RemakeCore.Battle;

/// <summary>$14DC..$14DF, updated by $85:B760 before normal and follow-up formulas.</summary>
public readonly record struct RepeatedTargetState(byte Side, ushort TargetRecordOffset, byte Count)
{
    public RepeatedTargetState Select(byte modeFlags, ushort playerRecordOffset, ushort enemyRecordOffset)
    {
        var side = (byte)(modeFlags & 1);
        var target = side == 0 ? enemyRecordOffset : playerRecordOffset;
        var count = side == Side && target == TargetRecordOffset ? unchecked((byte)(Count + 1)) : (byte)1;
        return new(side, target, count);
    }
}
