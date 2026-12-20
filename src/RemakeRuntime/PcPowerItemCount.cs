namespace DbzLotss.RemakeRuntime;

public static class PcPowerItemCount
{
    // 01:E735/E769 chooses a step from the target BP's byte thresholds.
    public static int Increment(long target)
    {
        if(target is <0 or >0xFFFFFF)throw new ArgumentOutOfRangeException(nameof(target));
        if(target>=0x4C0000)return 44444;
        if(target>=0x0F0000)return 33333;
        if(target>=0x080000)return 7777;
        if(target>=0x020000)return 3333;
        if(target>=0x00C300)return 777;
        if(target>=0x002700)return 333;
        if(target>=0x001400)return 88;
        if(target>=0x000400)return 22;
        return 5;
    }
    // 01:E547 adds with 24-bit wrapping, then clamps to the staged target.
    public static long Step(long current,long target)
    {
        if(current is <0 or >0xFFFFFF)throw new ArgumentOutOfRangeException(nameof(current));
        var next=(current+Increment(target))&0xFFFFFF;
        return next>=target?target:next;
    }
}
