using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

internal sealed class OriginalBattleResultMessage(OriginalEffectData data, EffectVmMemory memory)
{
    // 05:A3C8 preserves Y outside the special scene mode.
    public int Select(int message)
    {
        if (memory.ReadByte(0x1D6) < 0x80) return message;
        var index = message is 4 or 7 ? 0 : message == 3 ? 1 : message == 1 ? (memory.ReadByte(0x14CD) == 4 ? 3 : 2) : -1;
        var enemy = (memory.ReadByte(0x14C2) & 1) != 0;
        if (index >= 0) return data.ReadByte(0x05A410 + index + (enemy ? 3 : 0));
        if (!enemy) return 65535;
        var value = (memory.ReadByte(0x1441) - 0x55) & 255; if (value == 0) value = 1;
        var doubled = (value * 2) & 255;
        new OriginalBattleResultNumber(memory).FormatValue(((doubled * 4) + doubled) & 255);
        return 0xA7;
    }
}
