using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

// Original wide arithmetic uses shared operands/results at 17EA..17FD.
internal sealed class OriginalBattleArithmetic(EffectVmMemory memory, Action<byte, byte>? multiplication = null)
{
    private const ulong Mask = 0xFFFFFFFFFF;

    // 01:C129: software 24/16 division retains quotient, remainder and final subtraction scratch.
    public void Divide24By16()
    {
        var quotient = memory.ReadLong(0); var divisor = memory.ReadWord(3); var remainder = 0;
        memory.WriteWord(5, 0); memory.WriteWord(7, 0);
        for (var bit = 0; bit < 24; bit++)
        {
            remainder = ((remainder << 1) | (quotient >> 23)) & 0xFFFFFF; quotient = (quotient << 1) & 0xFFFFFF;
            var candidate = remainder - divisor;
            memory.WriteWord(8, candidate);
            if (candidate >= 0) { remainder = candidate; quotient++; }
        }
        memory.WriteWord(0, quotient); memory.WriteByte(2, quotient >> 16);
        memory.WriteWord(5, remainder); memory.WriteByte(7, remainder >> 16);
    }
    public ulong Read40(int address) => (uint)memory.ReadLong(address) | ((ulong)memory.ReadWord(address + 3) << 24);
    public void Write40(int address, ulong value)
    {
        memory.WriteWord(address, (int)value); memory.WriteByte(address + 2, (int)(value >> 16));
        memory.WriteWord(address + 3, (int)(value >> 24));
    }

    // 1C:806C: six 8x8 hardware products accumulate one exact 24x16 product.
    public void Multiply24By16()
    {
        foreach (var (left, right) in new[] { (0x17EA, 0x17ED), (0x17EB, 0x17EE), (0x17EC, 0x17EE),
            (0x17EB, 0x17ED), (0x17EA, 0x17EE), (0x17EC, 0x17ED) })
            multiplication?.Invoke((byte)memory.ReadByte(left), (byte)memory.ReadByte(right));
        Write40(0x17EF, (uint)memory.ReadLong(0x17EA) * (ulong)memory.ReadWord(0x17ED));
    }

    // 1C:8136: restoring division, including divide-by-zero and final failed-subtraction scratch.
    public void Divide40()
    {
        var dividend = Read40(0x17EA); var divisor = Read40(0x17EF); ulong remainder = 0;
        memory.WriteByte(0x17F9, 0);
        for (var bit = 0; bit < 40; bit++)
        {
            var carry = dividend >> 39; dividend = (dividend << 1) & Mask; remainder = ((remainder << 1) | carry) & Mask;
            var candidate = (remainder - divisor) & Mask;
            memory.WriteWord(0x17FA, (int)candidate); memory.WriteWord(0x17FC, (int)(candidate >> 16));
            if (remainder >= divisor) { remainder = candidate; dividend |= 1; }
        }
        Write40(0x17EA, dividend); Write40(0x17F4, remainder);
    }
}
