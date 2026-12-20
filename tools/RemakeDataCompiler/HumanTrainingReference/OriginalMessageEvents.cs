using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

/// <summary>Verified handlers in the message-event table at 01:D43B.</summary>
internal sealed class OriginalMessageEvents(OriginalEffectData data, EffectVmMemory memory)
{
    public void Execute()
    {
        var command = memory.ReadByte(0x72E) & 127;
        if (command is 4 or 9 or 11) return; // Native choices, not an implicit affirmative on confirm.
        if (command is not (0 or 2 or 8 or 12 or 13 or 15 or 17 or 18 or 19 or 20 or 0x17 or 0x18 or 0x24))
            throw new NotSupportedException($"Message event command ${command:X2} is not implemented yet.");
        if (command == 13 && memory.ReadByte(0x72F) > 4)
            throw new NotSupportedException("This healing service stage is not mapped.");
        memory.WriteWord(0x2A, 0xD43A); memory.WriteByte(0x2C, 1);
        memory.WriteWord(0x2D, data.ReadWord(0x01D43B + command * 2));
        if (command is 0 or 2)
        {
            // 01:D4A3 and 01:D4D1 both enter 01:CE37 before their distinct
            // opponent/reselection continuations.
            var windows = new OriginalMessageWindows(data, memory);
            windows.Redraw(); windows.RestorePortrait();
            new OriginalBattleMessageTiles(data, memory).QueueHud();
            memory.WriteByte(0x71B, memory.ReadByte(0x71B) & 0xF0);
            if (command == 0)
            {
                memory.WriteByte(0xEA1, 0x80); memory.WriteByte(0xD74, 0x80);
            }
            else if ((memory.ReadByte(0xEA2) & 0x20) == 0)
            {
                var flags = memory.ReadByte(0xEA2);
                var script = flags >= 128 ? 11 : (flags & 0x40) != 0 ? 12 : -1;
                if (script >= 0)
                {
                    memory.WriteWord(0x72C, script); memory.WriteWord(0x72A, 0);
                    memory.WriteByte(0x71B, 0x80);
                }
            }
            memory.WriteByte(0x72E, 0); return;
        }
        if (command == 8)
        {
            // 01:D5D1: native shop UI draws the balance instead of the SNES numeric tile helper.
            memory.WriteByte(0xC3F, 0); memory.WriteByte(0x72E, 0); memory.WriteByte(0x71B, 128); return;
        }
        if (command == 13) { new OriginalHealingService(memory).Tick(); return; }
        if (command == 15)
        {
            // 01:D7B5 hands the Raditz script back to battle display mode.
            memory.WriteByte(0x25, 2); memory.WriteByte(0x24, 0x84);
            memory.WriteByte(0x72E, 0); memory.WriteByte(0x71B, 0); return;
        }
        if (command == 18)
        {
            // 01:D7E0 clears three battle display latches before the shared
            // 01:D574 event completion. Script $60 reaches this after message $70.
            memory.WriteByte(0xD08, 0); memory.WriteByte(0xD04, 0); memory.WriteByte(0xD0C, 0);
            memory.WriteByte(0x72E, 0); memory.WriteByte(0x71B, 0); return;
        }
        if (command == 17)
        {
            // 01:D7CF subtracts in eight-bit mode: messages6C..6F start recruitment scripts6..9.
            memory.WriteByte(0x1D8, memory.ReadByte(0x72C) - 0x66); memory.WriteByte(0x1648, 128);
            memory.WriteByte(0x72E, 0); memory.WriteByte(0x71B, 0); return;
        }
        if (command == 19)
        {
            // 01:D7EC: Piccolo's affirmative dialogue starts field script four.
            memory.WriteByte(0x1D8, 4); memory.WriteByte(0x1648, 128);
            memory.WriteByte(0x72E, 0); memory.WriteByte(0x71B, 0); return;
        }
        if (command is 0x17 or 0x18)
        {
            // 01:D845/D84A enter D7EE with script14/15 respectively.
            // Preserve the command cursor until the field interpreter fetches.
            memory.WriteByte(0x1D8, command == 0x17 ? 0x14 : 0x15); memory.WriteByte(0x1648, 128);
            memory.WriteByte(0x72E, 0); memory.WriteByte(0x71B, 0); return;
        }
        if (command == 20)
        {
            // 01:D7F9 adds in 16-bit mode before applying the unsigned 999 cap.
            var total = (memory.ReadWord(0x1B4) + memory.ReadWord(0xD53)) & 65535;
            memory.WriteWord(0x1B4, Math.Min(total, 999));
            memory.WriteByte(0x71B, 0); memory.WriteByte(0x72E, 0); return;
        }
        if (command == 0x24)
        {
            // 01:D982 grants Goku's Kaio-Ken identity, then D56B resumes the message.
            memory.WriteByte(0xB01, 0x39); memory.WriteByte(0xB1B, 0);
            memory.WriteByte(0x72E, 0); memory.WriteByte(0x71B, 0x80); return;
        }
        // 01:D6D5: full inventory transfers to the discard controller; it must not lose the gift.
        var count = memory.ReadByte(0x1B2);
        if (count >= 24) { memory.WriteByte(0x7AF, 0x82); memory.WriteByte(0xD67, 0x82); }
        else OriginalInventory.AppendGift(data, memory);
        memory.WriteByte(0x71B, 0); memory.WriteByte(0x72E, 0);
    }
}
