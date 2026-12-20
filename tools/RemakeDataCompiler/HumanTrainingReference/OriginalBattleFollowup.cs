using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

internal sealed class OriginalBattleFollowup(OriginalEffectData data, EffectVmMemory memory)
{
    // 05:8CCC, after the actor pair and the nonlocal readiness wait.
    public IReadOnlyList<OriginalPpuWrite> ExecuteReady()
    {
        var active = (memory.ReadByte(0x14C2) & 1) == 0 ? 0x1400 : 0x1440;
        if (memory.ReadByte(0xEA3) == 0x4E)
        {
            memory.WriteByte(0x14C1, 0x18);
            return RemoveAndComplete(active ^ 0x40);
        }
        memory.WriteByte(0, 0x0F);
        var selected = -1;
        for (var offset = 0; offset < 0x120; offset += 0x20)
        {
            if ((memory.ReadByte(0xB00 + offset) & 0x40) != 0 &&
                (data.ReadByte(0x0D8200 + (memory.ReadByte(0xB01 + offset) & 0x7F)) & 0x7F) == 0x0F)
            { selected = offset; break; }
        }
        if (selected < 0 || (data.ReadByte(0x0D8200 + (memory.ReadByte(0xB01 + selected) & 0x7F)) & 0x80) != 0 || memory.ReadByte(0x2F) >= 0x80)
            return RemoveAndComplete(active);

        memory.WriteWord(0x14C3, selected);
        for (var i = 0; i < 32; i++) memory.WriteByte(0x1400 + i, memory.ReadByte(0xB00 + selected + i));
        memory.WriteByte(0x14C7, memory.ReadByte(0x14C7) & 0xBF);
        memory.WriteByte(0x14C2, 0); memory.WriteByte(0x1412, 0);
        memory.WriteByte(0x1458, 0xF0); memory.WriteByte(0x14CC, 0xF0);
        new OriginalBattleDamageCalculation(data, memory).Calculate(followUp: true);
        if (memory.ReadByte(0x14CD) == 0) memory.WriteByte(0x14CD, 1);
        var presentation = new OriginalCounterattackPresentation(data, memory);
        presentation.ResetScroll(); presentation.InitializeActors();
        memory.WriteByte(0x1427, 2); memory.WriteByte(0x1467, 2);
        var writes = new OriginalBattleEffectSetup(memory).Start(0x12);
        StartAuxiliaryRequest(0x82);
        memory.WriteByte(0xAB, memory.ReadByte(0xAB) + 1);
        return writes;
    }

    private IReadOnlyList<OriginalPpuWrite> RemoveAndComplete(int actor)
    {
        memory.WriteByte(actor, memory.ReadByte(actor) & 0xBF);
        new OriginalBattleCompletion(data, memory).CompleteTurn();
        return [];
    }

    // 05:95C9 retains the previous request bus when the display identity maps to FF.
    internal void StartAuxiliaryRequest(int requestClass)
    {
        memory.WriteByte(0, requestClass);
        var actor = (memory.ReadByte(0x14C2) & 1) == 0 ? 0x1400 : 0x1440;
        var request = data.ReadByte(0x1D8C67 + (memory.ReadByte(actor + 0x20) & 0x7F));
        if (request == 255) return;
        memory.WriteByte(0x121B, request); memory.WriteByte(0x121C, requestClass);
        memory.WriteByte(0x15E8, 1); memory.WriteByte(0x121E, 4); memory.WriteByte(0x24, 0x8C);
    }
}
