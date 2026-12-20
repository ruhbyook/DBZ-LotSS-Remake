using DbzLotss.RemakeCore.Content.Effects;
namespace DbzLotss.RemakeGame;

// Development-only exact extraction of05:9C57..9D97 from OriginalBattleCompletion.
// No CPU, video, audio, battle scheduler or old runtime is linked here.
internal sealed class PcReferenceResourceCompletion(OriginalEffectData data,EffectVmMemory memory)
{
    public OriginalCompletionCopyBack ApplyResourcesAndCopyBack()
    {
        foreach (var a in new[] { 0x1420, 0x1460, 0x1421, 0x1461 }) memory.WriteByte(a, 0x80);
        memory.WriteByte(0x1570, 0); memory.WriteByte(0xB7, 0);
        var side = memory.ReadByte(0x14C2);
        side = (side ^ ((side & 2) >> 1)) & 1; memory.WriteByte(0x14C2, side);
        var player = memory.ReadWord(0x14C3); var opponent = memory.ReadWord(0x14C5);
        if ((memory.ReadByte(0x14C7) & 4) != 0)
        {
            var offset = side == 0 ? opponent : player; var start = side == 0 ? 0xE00 : 0xB00;
            memory.WriteWord(0, offset); memory.WriteByte(2, 0);
            var remaining = new OriginalBattleRoster(data, memory).CountEligible(offset, start, skipFirst: true);
            if (remaining == 0) memory.WriteByte(0x14C7, memory.ReadByte(0x14C7) & 0xFB);
        }
        var active = side == 0 ? 0x1400 : 0x1440; int? cost = null; var restored = false;
        if ((memory.ReadByte(0x14C7) & 0x0D) == 0)
        {
            memory.WriteWord(8, 0);
            var action = memory.ReadByte((side == 0 ? 0xB12 + player : 0xE12 + opponent) & 65535);
            var playerGoku = side == 0 && BaseIdentity(memory.ReadByte(active + 1)) == 0;
            if (!playerGoku || action != 0x3C)
            {
                if (playerGoku)
                {
                    var previous = memory.ReadByte(0x1EE); memory.WriteByte(0x1EE, memory.ReadByte(0xC36));
                    if (previous >= 0x80) memory.WriteByte(8, 10);
                }
                // 03:87B7 clears its word scratch and loads the raw action's byte cost.
                memory.WriteWord(0x10, action); memory.WriteWord(0, data.ReadByte(0x03884B + action));
                memory.WriteWord(2, 0); memory.WriteWord(4, 0);
                cost = (memory.ReadWord(0) + memory.ReadWord(8)) & 65535; memory.WriteWord(0, cost.Value);
                var ki = memory.ReadWord(active + 5);
                if (ki <= cost.Value)
                {
                    if (BaseIdentity(memory.ReadByte(active + 1)) == 0 && memory.ReadByte(8) != 0)
                    {
                        memory.WriteByte(0xC36, 0); memory.WriteByte(0x1EE, 0); memory.WriteByte(0xC37, 0);
                        memory.WriteByte(active + 1, 0x39); memory.WriteWord(active + 7, memory.ReadWord(0x1EB));
                        memory.WriteByte(active + 9, memory.ReadByte(0x1ED)); restored = true;
                    }
                    memory.WriteWord(active + 5, 0);
                }
                else memory.WriteWord(active + 5, ki - cost.Value);
            }
        }
        var playerCopied = memory.ReadByte(0x1401) != 0x53;
        if (playerCopied) CopyBack(0x1400, (0xB00 + player) & 65535);
        CopyBack(0x1440, (0xE00 + opponent) & 65535);
        return new(playerCopied ? 0x059D97 : 0x059FA8, active, cost, restored, playerCopied);
    }

    private int BaseIdentity(int id)=>data.ReadByte(0x0D8200+(id&0x7F))&0x7F;
    private void CopyBack(int working, int record)
    {
        var action = memory.ReadByte((record + 0x12) & 65535);
        for (var i = 0; i < 0x20; i++) memory.WriteByte((record + i) & 65535, memory.ReadByte(working + i));
        memory.WriteByte((record + 0x12) & 65535, action);
    }
}
// OriginalCompletionCopyBack is supplied by the linked original completion oracle.
