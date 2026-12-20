namespace DbzLotss.RemakeCore.Random;

public sealed class SequenceRandomSource : IRandomSource
{
    private readonly IReadOnlyList<byte> values;
    private int index;

    public SequenceRandomSource(params byte[] values)
    {
        if (values.Length == 0)
        {
            throw new ArgumentException("At least one RNG byte is required.", nameof(values));
        }

        this.values = values;
    }

    public byte NextByte()
    {
        var value = values[index];
        index = (index + 1) % values.Count;
        return value;
    }
}
