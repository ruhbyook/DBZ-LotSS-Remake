namespace DbzLotss.RemakeCore.Content.Effects;

/// <summary>Actor graphics loader at $85:BEAB-C0F3, separate from field flying sprites.</summary>
public sealed class EffectActorGraphics
{
    private const int FamilyTable = 0x158060;
    private const int IdentityTable = 0x1ECB06;
    private const int GraphicsTableEnd = 0x1C8BBE;
    private readonly IEffectGraphicsData data;
    private readonly (int Graphics, int Layout, int Count)[] families;

    public EffectActorGraphics(IEffectGraphicsData data)
    {
        this.data = data ?? throw new ArgumentNullException(nameof(data));
        // The supported engine has 33 six-byte families. Several share tables, and their order is not sorted.
        var pointers = Enumerable.Range(0, 33).Select(i => Pointer(FamilyTable + i * 6)).ToArray();
        families = pointers.Select((pointer, i) =>
        {
            var end = pointers.Where(p => p > pointer).DefaultIfEmpty(GraphicsTableEnd).Min();
            var count = (end - pointer) / 3;
            if (pointer < 0x1C81D1 || end > GraphicsTableEnd || (end - pointer) % 3 != 0 || count is < 1 or > 128)
                throw new InvalidDataException("Invalid actor pose pointer table.");
            return (pointer, Pointer(FamilyTable + i * 6 + 3), count);
        }).ToArray();
    }

    public int PoseCount(int identity) => families[Family(identity)].Count;
    public bool HasIdentity(int identity) => identity is >= 0 and < 106 && Pointer(IdentityTable + identity * 4) != 0;

    public EffectActorPoseLoad Load(int identity, int pose, EffectActorGraphicsMemory? memory = null, EffectVmMemory? state = null)
    {
        var family = Family(identity);
        var tables = families[family];
        // Dende is a noncombatant with one drawable pose. Queued older PC
        // battles can still request a generic hurt/attack pose for him.
        // Retain his own artwork so those saves can continue; ordinary actor
        // pose errors stay strict. This is a safe fallback, not new choreography.
        if (identity == 97 && tables.Count == 1 && pose is > 0 and < 128) pose = 0;
        if (pose < 0 || pose >= tables.Count)
            throw new ArgumentOutOfRangeException(nameof(pose), pose, $"Actor {identity} has {tables.Count} original poses.");
        var graphicsAddress = Pointer(tables.Graphics + pose * 3);
        var layoutAddress = (tables.Layout & 0xFF0000) | Word(tables.Layout + pose * 2);
        var scratch = memory is null ? new byte[8192] : (byte[])memory.Scratch.Clone();
        var initialized = memory?.KnownScratch is { } knownScratch ? (bool[])knownScratch.Clone()
            : Enumerable.Repeat(memory is not null, 8192).ToArray();
        var knownTiles = memory?.KnownTiles is { } previousKnown ? (bool[])previousKnown.Clone()
            : Enumerable.Repeat(memory is not null, 256).ToArray();
        if (initialized.Length != 8192 || knownTiles.Length != 256) throw new ArgumentException("Invalid graphics memory validity map.", nameof(memory));
        if (scratch.Length != 8192) throw new ArgumentException("Invalid decompression memory size.", nameof(memory));
        var blockSizes = new List<int>();
        var graphics = ReadGraphics(graphicsAddress, scratch, initialized, blockSizes, state);
        var uploadedBytes = graphics.Length;
        Array.Fill(knownTiles, true, 0, uploadedBytes / 32);
        if (memory is not null)
        {
            if (memory.Tiles.Length != 8192) throw new ArgumentException("Actor tile memory must contain 8192 bytes.", nameof(memory));
            var retained = (byte[])memory.Tiles.Clone();
            graphics.CopyTo(retained, 0);
            graphics = retained;
        }
        var pieces = ReadLayout(layoutAddress);
        var tileMemory = new byte[8192];
        graphics.CopyTo(tileMemory, 0);
        var after = new EffectActorGraphicsMemory(tileMemory, scratch, knownTiles, initialized);
        return new(family, after, uploadedBytes, blockSizes.AsReadOnly(), pieces);
    }

    private int Family(int identity)
    {
        if (identity is < 0 or >= 106) throw new ArgumentOutOfRangeException(nameof(identity));
        if (!HasIdentity(identity)) throw new ArgumentOutOfRangeException(nameof(identity), "This actor identity slot is unused.");
        var family = data.ReadByte(IdentityTable + identity * 4 + 3);
        if (family >= families.Length) throw new InvalidDataException("Invalid actor graphics family.");
        return family;
    }

    private byte[] ReadGraphics(int address, byte[] scratch, bool[] initialized, List<int> blockSizes, EffectVmMemory? state)
    {
        var sizeOrPointer = Word(address);
        state?.WriteWord(0x83, address); state?.WriteByte(0x85, address >> 16);
        if (sizeOrPointer == 0) return [];
        byte[] Block(int pointer)
        {
            state?.WriteWord(0x83, pointer); state?.WriteByte(0x85, pointer >> 16); state?.WriteWord(0x89, Word(pointer));
            var decoded = Decompress(pointer, scratch, initialized, state);
            blockSizes.Add(decoded.Length);
            return decoded;
        }
        if (sizeOrPointer < 0x8000)
        {
            var singleBlock = Block(address);
            // The single-block return at 05:C04D resets both words before queue sizing.
            state?.WriteWord(0x86, singleBlock.Length); state?.WriteWord(0x16, 0);
            return singleBlock;
        }
        var output = new List<byte>();
        // Negative words are same-bank compressed block pointers, terminated by zero.
        for (var i = 0; i < 256; i++)
        {
            var pointer = Word(address + i * 2);
            if (pointer == 0) return output.ToArray();
            if (pointer < 0x8000) throw new InvalidDataException("Invalid actor graphics block list.");
            output.AddRange(Block((address & 0xFF0000) | pointer));
            if (state is not null) state.WriteWord(0x86, state.ReadWord(0x86) + blockSizes[^1]);
            if (output.Count > 8192) throw new InvalidDataException("Actor graphics exceed the tile address space.");
        }
        throw new InvalidDataException("Unterminated actor graphics block list.");
    }

    private byte[] Decompress(int address, byte[] scratch, bool[] initialized, EffectVmMemory? state)
    {
        var length = Word(address);
        if (length > 8192 || length % 32 != 0) throw new InvalidDataException("Invalid actor graphics block size.");
        return EffectGraphicsDecompressor.Decode(data.ReadByte, address, scratch, initialized, state);
    }

    private IReadOnlyList<EffectActorPiece> ReadLayout(int address, EffectVmMemory? state = null)
    {
        var result = new List<EffectActorPiece>();
        var cursor = address;
        byte attributes = 0x30;
        state?.WriteByte(0x10, attributes);
        byte Next()
        {
            if (cursor - address >= 4096) throw new InvalidDataException("Unterminated actor pose layout.");
            return data.ReadByte(cursor++);
        }
        void Add(byte y, byte tile)
        {
            var attr = attributes == 0xFF ? Next() : attributes;
            var x = Next();
            if (result.Count >= 255) throw new InvalidDataException("Actor pose exceeds its layout buffer.");
            result.Add(new(unchecked((sbyte)x), unchecked((sbyte)y), tile, attr));
        }
        while (true)
        {
            var command = Next();
            switch (command)
            {
                case 0x80: return result.AsReadOnly();
                case 0x81: attributes = 0x70; state?.WriteByte(0x10, attributes); break;
                case 0x83: attributes = 0xFF; state?.WriteByte(0x10, attributes); break;
                case 0x84: attributes = 0x30; state?.WriteByte(0x10, attributes); break;
                case 0x82:
                    var tile = Next();
                    if (tile >= 0x80) throw new InvalidDataException("Invalid descending tile run.");
                    state?.WriteByte(0x11, tile);
                    for (var current = (int)tile; current >= 0; current--)
                    { Add(Next(), (byte)current); state?.WriteByte(0x11, current - 1); }
                    break;
                default: Add(command, Next()); break;
            }
        }
    }

    private int Word(int address) => data.ReadWord(address);
    private int Pointer(int address) => data.ReadWord(address) | data.ReadByte(address + 2) << 16;

}

public sealed record EffectActorPiece(int X, int Y, byte Tile, byte Attributes);
public sealed record EffectActorPoseLoad(int Family, EffectActorGraphicsMemory Memory, int UploadedBytes,
    IReadOnlyList<int> BlockSizes, IReadOnlyList<EffectActorPiece> Pieces);
public sealed record EffectActorGraphicsMemory(byte[] Tiles, byte[] Scratch, bool[]? KnownTiles = null, bool[]? KnownScratch = null)
{
    public static EffectActorGraphicsMemory Cleared() => new(new byte[8192], new byte[8192]);
}
