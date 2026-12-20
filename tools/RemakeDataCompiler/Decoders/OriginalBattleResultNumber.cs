using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

public sealed class OriginalBattleResultNumber
{
    private readonly EffectVmMemory memory;

    public OriginalBattleResultNumber(EffectVmMemory memory)
    {
        this.memory = memory ?? throw new ArgumentNullException(nameof(memory));
        if (memory.Bytes.Length != 0x20000) throw new ArgumentException("Result number requires full WRAM.", nameof(memory));
    }

    // 05:A27E -> 1C:8044 -> 06:E969/EA27. Keep the original packed-digit overflow above 9,999,999.
    public void FormatPendingDamage()
        => FormatValue(memory.ReadLong(0x14CF));

    internal void FormatValue(int value)
    {
        FormatDigits(value);
        var digit = 7;
        while (digit > 0 && memory.ReadByte(0xD6C + digit) == 0x80) digit--;
        var output = 0x1610;
        for (; digit >= 0; digit--) memory.WriteByte(output++, memory.ReadByte(0xD6C + digit));
        memory.WriteByte(output, 255);
    }

    internal void FormatDigits(int value)
    {
        EncodePackedDecimal(value);
        for (var i = 0; i < 4; i++)
        {
            var packed = memory.ReadByte(3 + i);
            memory.WriteByte(0xD6C + i * 2, 0x80 | (packed & 15));
            memory.WriteByte(0xD6D + i * 2, 0x80 | (packed >> 4));
        }
    }

    // 06:E969 alone: encounter setup consumes these packed digits without producing text.
    internal void EncodePackedDecimal(int value)
    {
        memory.WriteByte(6, value / 1000000); value %= 1000000;
        var high = value / 100000; value %= 100000;
        memory.WriteByte(5, (high << 4) + value / 10000); value %= 10000;
        memory.WriteByte(8, (value - 10000) >> 8);
        high = value / 1000; value %= 1000;
        memory.WriteByte(4, (high << 4) + value / 100); value %= 100;
        memory.WriteByte(7, value - 100);
        memory.WriteByte(3, ((value / 10) << 4) | value % 10);
        memory.WriteByte(0, value % 10); memory.WriteByte(1, 0); memory.WriteByte(2, 0);
    }
}
