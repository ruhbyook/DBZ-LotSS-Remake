namespace DbzLotss.RemakeGame;

// Retained dividend at quiescent division boundaries; this does not emulate in-flight ALU cycles.
public sealed class OriginalDivisionRegisters
{
    public OriginalDivisionRegisters(int dividend) : this(dividend, 0) { }

    public OriginalDivisionRegisters(int dividend, int quotient)
    {
        if ((uint)dividend > 65535) throw new ArgumentOutOfRangeException(nameof(dividend));
        if ((uint)quotient > 65535) throw new ArgumentOutOfRangeException(nameof(quotient));
        Dividend = dividend; Quotient = quotient;
    }
    public int Dividend { get; private set; }
    public int Quotient { get; private set; }
    public List<OriginalDivisionWrite> Writes { get; } = new();
    // A completed eight-cycle multiplication leaves WRMPYB in the shared RDDIV register.
    public void CompleteMultiplication(byte multiplier) => Quotient = multiplier;
    public void Write(int register, byte value)
    {
        switch (register)
        {
            case 0x4204: Dividend = (Dividend & 0xFF00) | value; break;
            case 0x4205: Dividend = (Dividend & 255) | value << 8; break;
            case 0x4206: Quotient = value == 0 ? 65535 : Dividend / value; break;
            default: throw new ArgumentOutOfRangeException(nameof(register));
        }
        Writes.Add(new(register, value));
    }
}
public sealed record OriginalDivisionWrite(int Register, byte Value);
public sealed record OriginalArithmeticRead(int Pc, int Value, bool Carry);
