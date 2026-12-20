using System.Collections;

namespace DbzLotss.RemakeCore.Content.Effects;

public sealed class EffectVmMemory
{
    private readonly byte[] bytes;

    public EffectVmMemory() => bytes = new byte[0x2000];

    public EffectVmMemory(ReadOnlySpan<byte> initial)
    {
        if (initial.Length < 0x1800) throw new ArgumentException("Animation state requires at least the first 6 KiB of WRAM.", nameof(initial));
        bytes = initial.ToArray();
    }

    // Transient caller hook, never part of a captured graphics checkpoint.
    [System.Text.Json.Serialization.JsonIgnore]
    public Action<EffectGraphicsWork>? GraphicsWorkRequested { get; set; }

    public ReadOnlyMemory<byte> Bytes => bytes;
    public int ReadByte(int address) => bytes[address];
    public int ReadWord(int address) => bytes[address] | (bytes[address + 1] << 8);
    public int ReadLong(int address) => ReadWord(address) | (bytes[address + 2] << 16);
    public void WriteByte(int address, int value) => bytes[address] = (byte)value;
    public void WriteWord(int address, int value)
    {
        if ((uint)address >= bytes.Length - 1) throw new ArgumentOutOfRangeException(nameof(address));
        bytes[address] = (byte)value; bytes[address + 1] = (byte)(value >> 8);
    }
}

public sealed class EffectVmMemoryArray : IReadOnlyList<int>
{
    private readonly EffectVmMemory? memory;
    private readonly int[] standalone;
    private readonly int address, stride, width;

    internal EffectVmMemoryArray(EffectVmMemory? memory, int address, int stride, int width, int count)
    {
        this.memory = memory; this.address = address; this.stride = stride; this.width = width;
        standalone = new int[count];
    }

    public int Count => standalone.Length;
    public int Length => Count;
    public int this[int index]
    {
        get
        {
            if ((uint)index >= Count) throw new ArgumentOutOfRangeException(nameof(index));
            return memory is null ? standalone[index] : width == 1 ? memory.ReadByte(address + index * stride) : memory.ReadWord(address + index * stride);
        }
        set
        {
            if ((uint)index >= Count) throw new ArgumentOutOfRangeException(nameof(index));
            if (memory is null) standalone[index] = value;
            else if (width == 1) memory.WriteByte(address + index * stride, value);
            else memory.WriteWord(address + index * stride, value);
        }
    }
    public IEnumerator<int> GetEnumerator() { for (var i = 0; i < Count; i++) yield return this[i]; }
    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
}
