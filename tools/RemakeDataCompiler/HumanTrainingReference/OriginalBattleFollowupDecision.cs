using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

internal sealed class OriginalBattleFollowupDecision(OriginalEffectData data, EffectVmMemory memory)
{
    public IReadOnlyList<OriginalPpuWrite> Execute()
    {
        if ((data.ReadByte(0x0D8200 + (memory.ReadByte(0x1401) & 127)) & 127) == 0 && memory.ReadByte(0xC36) >= 128)
            memory.WriteByte(0x153B, 0x81);
        var active = (memory.ReadByte(0x14C2) & 1) == 0 ? 0x1400 : 0x1440; var target = active ^ 0x40;
        var effect = memory.ReadByte(0xB7); var messages = new OriginalBattleVisualScript(data, memory);
        if (effect == 0x2C)
        {
            new OriginalBattleResultApplication(data, memory).KnockOut(active);
            messages.StartSelected(0x29); memory.WriteByte(0xAB, 0x14); return [];
        }
        bool Alive(int actor) => (memory.ReadByte(actor) & 0x40) != 0 && memory.ReadWord(actor + 3) != 0;
        if (effect == 0x6B || memory.ReadByte(0x1D6) >= 128 || !Alive(active) || !Alive(target) || (memory.ReadByte(0x14C7) & 4) != 0)
        {
            new OriginalBattleCompletion(data, memory).CompleteTurn(); return [];
        }
        var hits = new OriginalBattleHitCalculation(data, memory); var count = hits.CalculateFollowUp();
        if (count == 0) { memory.WriteByte(0xAB, 9); return []; }
        memory.WriteByte(0x14CC, count);
        var message = 0x3B;
        if (memory.ReadWord(0x1527) != 0x20) { memory.WriteByte(active + 0x12, 0); message = 5; }
        messages.StartSelected(message); memory.WriteByte(0xB6, 2);
        if (effect == 0x51) effect = 0x58;
        else
        {
            hits.AdvanceRepeatedTarget(); new OriginalBattleDamageCalculation(data, memory).Calculate(followUp: true);
            if (memory.ReadByte(0x14CD) == 0) memory.WriteByte(0x14CD, 1);
            if (effect == 0x36) effect = 0x57;
            else if (effect == 0x37) effect = 0x5D;
            else
            {
                var presentation = new OriginalCounterattackPresentation(data, memory);
                presentation.ResetScroll(); presentation.InitializeActors();
                memory.WriteByte(0x1427, 2); memory.WriteByte(0x1467, 2);
                new OriginalBattleFollowup(data, memory).StartAuxiliaryRequest(0x82); effect = 0x12;
            }
        }
        var writes = new OriginalBattleEffectSetup(memory).Start(effect);
        memory.WriteByte(0xAC, 0); memory.WriteByte(0xAB, memory.ReadByte(0xAB) + 1); return writes;
    }
}
