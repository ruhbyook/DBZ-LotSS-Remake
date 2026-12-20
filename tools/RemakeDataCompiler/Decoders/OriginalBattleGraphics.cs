using System.Buffers.Binary;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeGame;

/// <summary>Actor graphics loader at $85:BEAB-C0F3, separate from field flying sprites.</summary>
public sealed class OriginalBattleGraphics
{
    private const int FamilyTable = 0x158060;
    private const int IdentityTable = 0x1ECB06;
    private const int GraphicsTableEnd = 0x1C8BBE;
    private readonly byte[] rom;
    private readonly int header;
    private readonly (int Graphics, int Layout, int Count)[] families;

    public OriginalBattleGraphics(byte[] bytes)
    {
        ArgumentNullException.ThrowIfNull(bytes);
        header = bytes.Length % 0x8000 == 512 ? 512 : 0;
        if (bytes.Length - header != 0x100000) throw new InvalidDataException("Unsupported actor graphics ROM size.");
        rom = (byte[])bytes.Clone();
        if (!Read(0x85C029, 6).SequenceEqual(new byte[] { 0xBF, 0x62, 0x80, 0x15, 0x85, 0x02 }))
            throw new InvalidDataException("Unsupported actor graphics loader.");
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

    public OriginalActorPoseLoad Load(int identity, int pose, OriginalActorGraphicsMemory? memory = null, EffectVmMemory? state = null)
    {
        var family = Family(identity);
        var tables = families[family];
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
        var after = new OriginalActorGraphicsMemory(tileMemory, scratch, knownTiles, initialized);
        return new(family, after, uploadedBytes, blockSizes.AsReadOnly(), pieces);
    }

    public OriginalActorPose Decode(int identity, int pose, int? effect = null, OriginalActorGraphicsMemory? memory = null)
    {
        var loaded = Load(identity, pose, memory);
        var family = loaded.Family;
        var graphics = loaded.Memory.Tiles;
        var knownTiles = loaded.Memory.KnownTiles!;
        var pieces = loaded.Pieces;
        var after = loaded.Memory;
        var uploadedBytes = loaded.UploadedBytes;
        var paletteAddress = identity == 9 && (pose == 0x1E || effect == 0x5C)
            ? 0x1ECE4E : Pointer(IdentityTable + identity * 4);
        var palette = Read(paletteAddress, 32);
        if (pieces.Count == 0) return new(identity, family, pose, 1, 1, 0, 0, [0, 0, 0, 0], after, uploadedBytes, pieces);
        var left = pieces.Min(p => p.X);
        var top = pieces.Min(p => p.Y);
        var width = pieces.Max(p => p.X + 8) - left;
        var height = pieces.Max(p => p.Y + 8) - top;
        var rgba = new byte[checked(width * height * 4)];
        // Lower OAM indices win overlapping opaque pixels. Compose back to front.
        foreach (var piece in pieces.Reverse())
        {
            var tile = piece.Tile | ((piece.Attributes & 1) << 8);
            if ((tile + 1) * 32 > graphics.Length || !knownTiles[tile])
                throw new InvalidDataException($"Pose {identity}/{pose} references unknown actor tile {tile}; supply prior tile memory.");
            for (var y = 0; y < 8; y++)
            for (var x = 0; x < 8; x++)
            {
                var tx = (piece.Attributes & 0x40) == 0 ? x : 7 - x;
                var ty = (piece.Attributes & 0x80) == 0 ? y : 7 - y;
                var offset = tile * 32 + ty * 2;
                var bit = 7 - tx;
                var color = ((graphics[offset] >> bit) & 1) | (((graphics[offset + 1] >> bit) & 1) << 1)
                    | (((graphics[offset + 16] >> bit) & 1) << 2) | (((graphics[offset + 17] >> bit) & 1) << 3);
                if (color == 0) continue;
                var bgr = BinaryPrimitives.ReadUInt16LittleEndian(palette.Slice(color * 2, 2));
                var dest = ((piece.Y - top + y) * width + piece.X - left + x) * 4;
                rgba[dest] = Expand(bgr & 31);
                rgba[dest + 1] = Expand((bgr >> 5) & 31);
                rgba[dest + 2] = Expand((bgr >> 10) & 31);
                rgba[dest + 3] = 255;
            }
        }
        return new(identity, family, pose, width, height, -left, -top, rgba, after, uploadedBytes, pieces);
    }

    private static byte Expand(int color) => (byte)((color << 3) | (color >> 2));

    private int Family(int identity)
    {
        if (identity is < 0 or >= 106) throw new ArgumentOutOfRangeException(nameof(identity));
        if (!HasIdentity(identity)) throw new ArgumentOutOfRangeException(nameof(identity), "This actor identity slot is unused.");
        var family = Read(IdentityTable + identity * 4 + 3, 1)[0];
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
        return OriginalGraphicsDecompressor.Decode(position => Read(position, 1)[0], address, scratch, initialized, state);
    }

    internal void LoadStoryLayout(int identity, int pose, EffectVmMemory memory)
    {
        var family = Family(identity); var tables = families[family];
        if (pose < 0 || pose >= tables.Count || memory.Bytes.Length != 0x20000)
            throw new ArgumentOutOfRangeException(nameof(pose));
        var address = (tables.Layout & 0xFF0000) | Word(tables.Layout + pose * 2);
        memory.WriteWord(0x12, identity * 4); memory.WriteWord(4, tables.Layout);
        memory.WriteByte(6, tables.Layout >> 16); memory.WriteByte(2, tables.Layout >> 16);
        memory.WriteByte(0x1428, pose); memory.WriteWord(0, address);
        var pieces = ReadLayout(address, memory); var destination = 0x16000;
        memory.WriteByte(destination++, 0);
        foreach (var piece in pieces)
        {
            memory.WriteByte(destination++, piece.Y); memory.WriteByte(destination++, piece.Tile);
            memory.WriteByte(destination++, piece.Attributes); memory.WriteByte(destination++, piece.X);
        }
        memory.WriteByte(destination, 128);
    }

    private IReadOnlyList<OriginalActorPiece> ReadLayout(int address, EffectVmMemory? state = null)
    {
        var result = new List<OriginalActorPiece>();
        var cursor = address;
        byte attributes = 0x30;
        state?.WriteByte(0x10, attributes);
        byte Next()
        {
            if (cursor - address >= 4096) throw new InvalidDataException("Unterminated actor pose layout.");
            return Read(cursor++, 1)[0];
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

    private int Word(int address) => BinaryPrimitives.ReadUInt16LittleEndian(Read(address, 2));
    private int Pointer(int address)
    {
        var bytes = Read(address, 3);
        return bytes[0] | (bytes[1] << 8) | (bytes[2] << 16);
    }
    private ReadOnlySpan<byte> Read(int address, int count)
    {
        var bank = (address >> 16) & 0x7F;
        var word = address & 0xFFFF;
        if (bank >= 0x20 || word < 0x8000 || count < 0 || (long)word + count > 0x10000)
            throw new InvalidDataException($"Actor graphics pointer {address:X6} is outside the supported ROM bank.");
        return rom.AsSpan(header + bank * 0x8000 + word - 0x8000, count);
    }
}

public sealed record OriginalActorPiece(int X, int Y, byte Tile, byte Attributes);
public sealed record OriginalActorPoseLoad(int Family, OriginalActorGraphicsMemory Memory, int UploadedBytes,
    IReadOnlyList<int> BlockSizes, IReadOnlyList<OriginalActorPiece> Pieces);
public sealed record OriginalActorGraphicsMemory(byte[] Tiles, byte[] Scratch, bool[]? KnownTiles = null, bool[]? KnownScratch = null)
{
    public static OriginalActorGraphicsMemory Cleared() => new(new byte[8192], new byte[8192]);
}
public sealed record OriginalActorPose(int Identity, int Family, int Pose, int Width, int Height,
    int OriginX, int OriginY, byte[] Rgba, OriginalActorGraphicsMemory Memory, int UploadedBytes, IReadOnlyList<OriginalActorPiece> Pieces);
