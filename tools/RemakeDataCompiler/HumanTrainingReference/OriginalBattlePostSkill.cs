using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

internal sealed class OriginalBattlePostSkill(OriginalEffectData data, EffectVmMemory memory)
{
    // 8A4C onward, after actor readiness, timer arming and the message wait.
    public OriginalBattleStateStatus ExecuteReady()
    {
        if (memory.ReadByte(0x14E8) == 2)
        {
            var messages = new OriginalBattleVisualScript(data, memory);
            switch (memory.ReadWord(0x14E4))
            {
                case 1:
                    messages.StartSelected(0x48);
                    var damage = Math.Max(1, memory.ReadLong(0x14CF) >> 1);
                    memory.WriteWord(0x14CF, damage); memory.WriteByte(0x14D1, damage >> 16);
                    new OriginalBattleResultNumber(memory).FormatPendingDamage();
                    return OriginalBattleStateStatus.SubphaseAdvanced;
                case 0x48:
                    var roster = new OriginalBattleGokuRoster(data, memory); var target = roster.Find();
                    // This subtraction uses only the damage low word, unlike ordinary result application.
                    var hp = Math.Max(0, memory.ReadWord(target + 3) - memory.ReadWord(0x14CF));
                    memory.WriteWord(target + 3, hp);
                    if (hp != 0) break;
                    roster.Remove(); memory.WriteByte(0x1489, 0x8F); memory.WriteByte(0x14E8, memory.ReadByte(0x14E8) + 1);
                    messages.StartSelected(0x49); return OriginalBattleStateStatus.SubphaseAdvanced;
                case 0x4A:
                    messages.StartSelected(0x4B); return OriginalBattleStateStatus.SubphaseAdvanced;
                case 0x4B:
                    if (memory.ReadByte(0x1420) != 0)
                    {
                        memory.WriteByte(0x1420, 0); new OriginalBattlePortrait(data, memory).RefreshLeft();
                    }
                    else { memory.WriteByte(0xB6, 3); messages.StartSelected(0x4C); }
                    return OriginalBattleStateStatus.SubphaseAdvanced;
                case 0x4C:
                    if (memory.ReadByte(0x1420) == 0)
                    {
                        memory.WriteByte(0x1420, 1); new OriginalBattlePortrait(data, memory).RefreshLeft();
                        return OriginalBattleStateStatus.SubphaseAdvanced;
                    }
                    new OriginalBattleCompletion(data, memory).CompleteTurn(); return OriginalBattleStateStatus.Advanced;
            }
        }
        memory.WriteByte(0xAC, 0); memory.WriteByte(0xAB, memory.ReadByte(0xAB) + 1);
        return OriginalBattleStateStatus.Advanced;
    }
}
