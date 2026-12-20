using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

internal enum OriginalSpiritBombChoiceResult { InsufficientKi, ChargingQueued, ChooseTarget }

// Manual planning leaves at01:9F13/A036/9DCC. Drawing, input and hand-card
// consumption are caller-owned. In particular, continuing an existing charge
// does not run9D17's compact-hand installation/consumption.
internal sealed class OriginalSpiritBombPlanning(EffectVmMemory memory)
{
    internal void BeginCharge(int offset)
    {
        RequireOffset(offset);
        memory.WriteByte(0xC37, 0x80); memory.WriteByte(0xD68, 2);
        memory.WriteByte(0xC3A, memory.ReadByte(0xC3A) + 1);
        memory.WriteByte(0xB18 + offset, memory.ReadByte(0xB18 + offset) | 0x80);
    }

    // Through the leaf's first external drawing/message call. An unavailable
    // choice clears bit6 and opens the original insufficient-Ki message.
    internal OriginalSpiritBombChoiceResult ContinueCharge(int offset, bool release)
    {
        RequireOffset(offset);
        memory.WriteByte(0xC37, memory.ReadByte(0xC37) & 0xBF);
        if (memory.ReadWord(0xB05 + offset) < 30)
        {
            memory.WriteByte(0xD68, 0x0D);
            return OriginalSpiritBombChoiceResult.InsufficientKi;
        }
        memory.WriteByte(0xB12 + offset, 0x35);
        if (release)
        {
            memory.WriteByte(0xC37, memory.ReadByte(0xC37) | 0x40);
            memory.WriteByte(0xB1F + offset, 6);
            memory.WriteByte(0xD68, 2);
            return OriginalSpiritBombChoiceResult.ChooseTarget;
        }
        memory.WriteByte(0xD68, 2); memory.WriteByte(0xB18 + offset, 0x80);
        AdvanceCardPanel(); Queue(offset);
        return OriginalSpiritBombChoiceResult.ChargingQueued;
    }

    internal void ConfirmReleaseTarget(int offset, int target)
    {
        RequireOffset(offset);
        if ((uint)target >= 5) throw new ArgumentOutOfRangeException(nameof(target));
        memory.WriteByte(0, target);
        memory.WriteByte(0xB18 + offset, 0x80 | target);
        AdvanceCardPanel(); Queue(offset);
    }

    private void AdvanceCardPanel() => memory.WriteByte(0xD7D, memory.ReadByte(0xD7D) + 0x10);
    private void Queue(int offset)
    {
        memory.WriteByte(0xD68, memory.ReadByte(0xD68) + 1);
        memory.WriteWord(0xC24 + memory.ReadByte(0x74B) * 2, offset);
        memory.WriteByte(0x74B, memory.ReadByte(0x74B) + 1);
    }
    private static void RequireOffset(int offset)
    {
        if ((uint)offset > 0x100 || offset % 32 != 0) throw new ArgumentOutOfRangeException(nameof(offset));
    }
}
