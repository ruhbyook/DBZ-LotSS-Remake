using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

internal sealed class OriginalEffectMessage(OriginalEffectData data, EffectVmMemory memory, Action<byte, byte> multiplication)
{
    // Effect command 4F at 05:D13E. The stream resumes immediately after these message/result writes.
    public void Start(int message)
    {
        new OriginalBattleVisualScript(data, memory).StartSelected(message);
        if (memory.ReadByte(0xB7) is 0x62 or 0x67) memory.WriteWord(0x726, 65535);
        if (message is not (0xBD or 0xCA)) return;
        var hits = memory.ReadByte(0x14CC);
        var index = hits < 9 ? 0 : hits < 21 ? 1 : hits < 35 ? 2 : hits < 49 ? 3 : 4;
        if (message == 0xBD) memory.WriteWord(0, data.ReadByte(0x059366 + index));
        else
        {
            memory.WriteWord(0x17ED, memory.ReadWord(0xB0C));
            memory.WriteWord(0x17EA, data.ReadByte(0x05936B + index)); memory.WriteByte(0x17EC, 0);
            var arithmetic = new OriginalBattleArithmetic(memory, multiplication);
            arithmetic.Multiply24By16();
            arithmetic.Write40(0x17EA, arithmetic.Read40(0x17EF));
            arithmetic.Write40(0x17EF, 100); arithmetic.Divide40();
            memory.WriteWord(0xB05, memory.ReadWord(0xB05) - memory.ReadWord(0x17EA));
            memory.WriteWord(0, memory.ReadWord(0x17EA));
        }
        memory.WriteByte(2, 0);
        new OriginalBattleResultNumber(memory).FormatValue(memory.ReadLong(0));
    }
}
