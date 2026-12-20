namespace DbzLotss.RemakeCore.Content.Effects;

// Read-only graphics assets and lookup tables. Implementations supply explicit
// converted resources. Actor records and mutable visual buffers live separately.
public interface IEffectGraphicsData
{
    byte ReadByte(int resourceAddress);
    int ReadWord(int resourceAddress);
    int ImpactResourcePointer(byte tier);
    ReadOnlyMemory<byte>? PlanarReplacement(int resourceAddress) => null;
}

public enum EffectGraphicsResourceKind
{
    LookupTable,
    Palette,
    TileGraphics,
    TileMap,
    SpriteLayout
}

public sealed record EffectGraphicsResource(int Address, EffectGraphicsResourceKind Kind, byte[] Data);
public sealed record EffectGraphicsReplacement(int Address, byte[] Data);

public sealed class EffectGraphicsData : IEffectGraphicsData
{
    public EffectCameraRasterData? CameraRasters { get; init; }
    private sealed record Resource(int Address, byte[] Data);
    private readonly Resource[] resources;
    private readonly int[] addresses;
    private readonly Dictionary<int, byte[]> replacements;

    public EffectGraphicsData(IEnumerable<EffectGraphicsResource> resources,
        IEnumerable<EffectGraphicsReplacement>? replacements = null)
    {
        ArgumentNullException.ThrowIfNull(resources);
        var converted = new List<Resource>();
        foreach (var resource in resources)
        {
            if (resource is null || resource.Data is null || resource.Data.Length == 0 ||
                !Enum.IsDefined(resource.Kind))
                throw new InvalidDataException("Invalid native graphics resource.");
            var address = Normalize(resource.Address);
            if ((long)address + resource.Data.Length > 0x800000)
                throw new InvalidDataException("A graphics lookup resource crosses its identifier range.");
            converted.Add(new(address, resource.Data.ToArray()));
        }
        this.resources = converted.OrderBy(resource => resource.Address).ToArray();
        for (var index = 1; index < this.resources.Length; index++)
        {
            var previous = this.resources[index - 1];
            if (previous.Address + previous.Data.Length > this.resources[index].Address)
                throw new InvalidDataException("Native graphics lookup resources overlap.");
        }
        addresses = this.resources.Select(resource => resource.Address).ToArray();
        this.replacements = new();
        foreach (var replacement in replacements ?? [])
        {
            if (replacement is null || replacement.Data is null || replacement.Data.Length == 0 ||
                !this.replacements.TryAdd(Normalize(replacement.Address), replacement.Data.ToArray()))
                throw new InvalidDataException("Invalid or duplicate native graphics replacement.");
        }
    }

    // The high source-bank bit aliases the same converted resource identifier.
    public static int Normalize(int address)
    {
        if ((uint)address > 0xFFFFFF) throw new ArgumentOutOfRangeException(nameof(address));
        return address & 0x7FFFFF;
    }

    public byte ReadByte(int resourceAddress)
    {
        if (TryReadByte(resourceAddress, out var value)) return value;
        throw new InvalidDataException($"Missing native graphics resource {Normalize(resourceAddress):X6}.");
    }

    public bool TryReadByte(int resourceAddress, out byte value)
    {
        var address = Normalize(resourceAddress);
        var index = Array.BinarySearch(addresses, address);
        if (index < 0) index = ~index - 1;
        value = 0;
        if (index < 0 || address - resources[index].Address >= resources[index].Data.Length) return false;
        value = resources[index].Data[address - resources[index].Address];
        return true;
    }

    public int ReadWord(int resourceAddress) => ReadByte(resourceAddress) | ReadByte(resourceAddress + 1) << 8;

    public int ImpactResourcePointer(byte tier)
    {
        var resource = ReadByte(0x1D92B2 + tier);
        var pointer = 0x05E0B1 + resource * 3;
        return ReadWord(pointer) | ReadByte(pointer + 2) << 16;
    }

    public ReadOnlyMemory<byte>? PlanarReplacement(int resourceAddress)
    {
        if (replacements.TryGetValue(Normalize(resourceAddress), out var bytes))
            return new ReadOnlyMemory<byte>(bytes);
        return null;
    }
}
