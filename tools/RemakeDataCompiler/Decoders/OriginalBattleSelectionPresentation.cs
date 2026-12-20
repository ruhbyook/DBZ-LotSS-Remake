using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

internal sealed class OriginalBattleSelectionPresentation(OriginalEffectData data, EffectVmMemory memory, Action<byte, byte>? multiplication = null, Action<int, byte>? division = null)
{
    // 05:8887, shared by selected-action setup and the EF-message return from phase 12.
    public IReadOnlyList<OriginalPpuWrite> Start()
    {
        var writes = new List<OriginalPpuWrite>(); var effects = new OriginalBattleEffectSetup(memory);
        var presentation = new OriginalCounterattackPresentation(data, memory, multiplication, division);
        var forced = data.ReadByte(0x058205);
        if (forced != 255) writes.AddRange(effects.Start(forced));
        else
        {
            writes.AddRange(presentation.SelectEffect());
            var effect = memory.ReadByte(0xB7);
            if (effect is not (0x5A or 0x6B) && effect < 0x70)
            {
                var actor = (memory.ReadByte(0x14C2) & 1) == 0 ? 0x1400 : 0x1440;
                var action = memory.ReadByte(actor + 0x12);
                if (action != 0)
                {
                    effect = (action + 0x1F) & 255;
                    if (effect == 0x54 && (memory.ReadByte(0xC37) & 0x40) == 0) effect = 0x59;
                    writes.AddRange(effects.Start(effect));
                }
            }
        }
        memory.WriteByte(0xB6, 2); new OriginalBattleVisualScript(data, memory).StartSelected(memory.ReadWord(0x14E0));
        memory.WriteByte(0xAC, 0); memory.WriteByte(0xAB, (memory.ReadByte(0xAB) & 127) + 1);
        var selected = memory.ReadByte(0xB7);
        if ((memory.ReadByte(0x14C7) & 0x44) == 0x44 || selected is 0x44 or 0x4B or 0x52 or 0x5F or 0x5A)
        {
            new OriginalBattleSkillSetup(data, memory, multiplication, division).CalculateImmediateResult();
            presentation.ResetScroll(); memory.WriteByte(0xB0, 0x10); presentation.InitializeActors();
            memory.WriteByte(0x1429, 0); memory.WriteByte(0x1469, 0); RaiseActors(); memory.WriteWord(0x726, 65535);
            memory.WriteByte(0xB6, (memory.ReadByte(0x14C2) & 1) + 3); memory.WriteByte(0xAB, memory.ReadByte(0xAB) + 1);
            return writes;
        }
        if (selected == 0x6B)
        {
            RaiseActors(); memory.WriteByte(0x1421, 0x80); memory.WriteWord(0x726, 65535);
            memory.WriteByte(0x71B, 0); memory.WriteByte(0xB0, 0);
        }
        if (memory.ReadByte(0x14E8) == 2)
        {
            memory.WriteByte(0x1467, 1); memory.WriteByte(0x1487, 1);
            if (memory.ReadByte(0xB7) < 0x20) writes.AddRange(effects.Start(0x18));
        }
        return writes;
    }
    private void RaiseActors() { memory.WriteByte(0x1427, 2); memory.WriteByte(0x1467, 2); }
}
