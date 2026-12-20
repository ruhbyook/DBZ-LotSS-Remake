namespace DbzLotss.RemakeGame;

// Legacy Libsnes compatibility PPU's scanline sprite path. Times are master clocks, not CPU H dots.
public sealed class OriginalSpritePipeline
{
    private readonly OriginalVideoMemory video;
    private byte objectSelection, cachedObjectSelection, screenMode, display = 0x8F;
    private int line, clock = -1, firstTileX;
    private bool oddField, rangeOver, timeOver;

    internal OriginalSpritePipeline(OriginalVideoMemory video) => this.video = video;
    public OriginalSpritePipelineState State => new(line, clock, oddField, objectSelection,
        cachedObjectSelection, screenMode, display, firstTileX, rangeOver, timeOver);
    public OriginalSpriteLine? LastLine { get; private set; }
    public bool ActiveDisplay => (display & 128) == 0 && line < VblankStart;
    public int VblankStart => (screenMode & 4) == 0 ? 225 : 240;

    public void Restore(OriginalSpritePipelineState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.Line is < 0 or > 311 || state.MasterClock is < -1 or > 1364 ||
            state.FirstTileX is < 0 or > 511) throw new ArgumentOutOfRangeException(nameof(state));
        line = state.Line; clock = state.MasterClock; oddField = state.Field;
        objectSelection = state.ObjectSelection; cachedObjectSelection = state.CachedObjectSelection;
        screenMode = state.ScreenMode; display = state.Display; firstTileX = state.FirstTileX;
        rangeOver = state.RangeOver; timeOver = state.TimeOver; LastLine = null;
    }

    // The machine scheduler supplies the scanline/field, including region and interlace wrap rules.
    public void BeginScanline(int scanline, bool oddField = false)
    {
        if (scanline is < 0 or > 311) throw new ArgumentOutOfRangeException(nameof(scanline));
        if (clock >= 0 && clock < 1152) throw new InvalidOperationException("Finish the previous sprite scanline before advancing.");
        line = scanline; this.oddField = oddField; clock = -1; LastLine = null;
        AdvanceTo(0);
    }

    public void AdvanceTo(int masterClock) => AdvanceTo(masterClock, trackEvaluationAddress: true);

    // Untimed composition has no CPU OAM-port reads or writes. Internal address
    // side effects (including the pinned native build's overflow alias) cannot
    // affect its sprite/tile selection and must not gate snapshot pixels.
    internal void AdvanceSnapshotTo(int masterClock) => AdvanceTo(masterClock, trackEvaluationAddress: false);

    // The untimed renderer consumes each row immediately. Let it reuse a
    // bounded value buffer instead of allocating retained public line objects.
    internal int AdvanceSnapshotTilesTo(int masterClock, Span<OriginalSpriteTileValue> tiles)
    {
        if (tiles.Length < 34) throw new ArgumentException("A sprite row needs room for34 tiles.", nameof(tiles));
        return AdvanceTo(masterClock, trackEvaluationAddress: false, tiles);
    }

    private int AdvanceTo(int masterClock, bool trackEvaluationAddress, Span<OriginalSpriteTileValue> tiles = default)
    {
        var written = 0;
        if (masterClock < clock || masterClock is < 0 or > 1364)
            throw new ArgumentOutOfRangeException(nameof(masterClock));
        if (clock < 0 && line == 0) { rangeOver = false; timeOver = false; }
        if (clock < 10 && masterClock >= 10 && line == VblankStart && (display & 128) == 0)
            video.OamPorts.ResetAddress();
        if (clock < 512 && masterClock >= 512 && line >= 1 && line < VblankStart)
        {
            if (tiles.IsEmpty) LastLine = Evaluate(trackEvaluationAddress);
            else written = EvaluateCore(trackEvaluationAddress, default, tiles).WrittenTiles;
        }
        if (clock < 1152 && masterClock >= 1152) cachedObjectSelection = objectSelection;
        clock = masterClock;
        return written;
    }

    // Caller advances to the port's bus-write time first. Other video registers belong to other units.
    public bool WritePort(ushort port, byte value)
    {
        switch (port)
        {
            case 0x2100:
                if ((display & 128) != 0 && line == VblankStart) video.OamPorts.ResetAddress();
                display = value; return true;
            case 0x2101: objectSelection = value; return true;
            case 0x2102: video.OamPorts.WriteAddressLow(value); return true;
            case 0x2103: video.OamPorts.WriteAddressHigh(value); return true;
            case 0x2104: video.OamPorts.WriteData(value, ActiveDisplay); return true;
            case 0x2133: screenMode = value; return true;
            default: return false;
        }
    }

    public byte ReadData() => video.OamPorts.ReadData(ActiveDisplay);
    public byte OverflowFlags => (byte)((rangeOver ? 0x40 : 0) | (timeOver ? 0x80 : 0));

    private OriginalSpriteLine Evaluate(bool trackEvaluationAddress)
    {
        Span<int> indices = stackalloc int[32];
        Span<OriginalSpriteTileValue> values = stackalloc OriginalSpriteTileValue[34];
        var result = EvaluateCore(trackEvaluationAddress, indices, values);
        var tiles = new OriginalSpriteTile[result.WrittenTiles];
        for (var i = 0; i < tiles.Length; i++)
        {
            var tile = values[i];
            tiles[i] = new(tile.Sprite, tile.X, tile.Y, tile.Tile, tile.Priority, tile.Palette, tile.HorizontalFlip);
        }
        var selected = new int[result.SpriteCount];
        indices[..result.SpriteCount].CopyTo(selected);
        return new(line, selected, new System.Collections.ObjectModel.ReadOnlyCollection<OriginalSpriteTile>(tiles), result.ItemCount,
            result.TileCount, video.OamPorts.State.InternalAddress, OverflowFlags);
    }

    private (int SpriteCount, int ItemCount, int TileCount, int WrittenTiles) EvaluateCore(
        bool trackEvaluationAddress, Span<int> indices, Span<OriginalSpriteTileValue> tiles)
    {
        var oam = video.Oam.Span;
        // Evaluation accepts at most32 sprites. Keep those temporary values
        // on this call's stack; only the published line owns retained arrays.
        Span<Sprite> sprites = stackalloc Sprite[32];
        var spriteCount = 0;
        var itemCount = 0;
        var interlace = (screenMode & 2) != 0;
        for (var n = 0; n < 128; n++)
        {
            var index = (video.OamPorts.FirstSprite + n) & 127;
            var high = oam[512 + index / 4] >> ((index % 4) * 2);
            var x = oam[index * 4] | ((high & 1) << 8);
            var y = (oam[index * 4 + 1] + 1) & 255;
            var (width, height) = Dimensions(cachedObjectSelection >> 5, (high & 2) != 0, interlace);
            if (x > 256 && x + width - 1 < 512) continue;
            var visibleHeight = interlace ? height / 2 : height;
            if (!(line >= y && line < y + visibleHeight) &&
                !(y + visibleHeight >= 256 && line < ((y + visibleHeight) & 255))) continue;
            if (++itemCount > 32) break;
            sprites[spriteCount++] = new(index, x, y, width, height, oam[index * 4 + 2], oam[index * 4 + 3]);
        }

        // The pinned native build reads itemlist[32] on overflow, aliasing the old first tile's X low byte.
        // Preserve that build-specific behavior explicitly; do not emulate an out-of-bounds array access.
        var last = itemCount > 32 ? firstTileX & 255 : spriteCount == 0 ? 255 : sprites[spriteCount - 1].Index;
        if (trackEvaluationAddress && last != 255)
        {
            var address = 512 + (last >> 2);
            if (address >= 544) throw new NotSupportedException("The legacy PPU overflow alias targets memory outside OAM; adjacent native storage is not modeled.");
            video.OamPorts.SetEvaluationAddress(address);
        }
        var written = 0;
        var tileCount = 0;
        for (var n = spriteCount - 1; n >= 0; n--)
        {
            var sprite = sprites[n];
            var y = (line - sprite.Y) & 255;
            if (interlace) y *= 2;
            var vflip = (sprite.Attributes & 128) != 0;
            var hflip = (sprite.Attributes & 64) != 0;
            if (vflip)
                y = sprite.Width == sprite.Height ? sprite.Height - 1 - y :
                    y < sprite.Width ? sprite.Width - 1 - y : sprite.Width * 3 - 1 - y;
            if (interlace) y += (vflip ? -1 : 1) * (oddField ? 1 : 0);
            y &= 255;
            var baseAddress = (cachedObjectSelection & 3) << 14;
            if ((sprite.Attributes & 1) != 0) baseAddress += 8192 + (((cachedObjectSelection >> 3) & 3) << 13);
            var row = (((sprite.Character >> 4) + (y >> 3)) & 15) << 4;
            var columns = sprite.Width / 8;
            for (var column = 0; column < columns; column++)
            {
                var x = (sprite.X + column * 8) & 511;
                if (sprite.X != 256 && x >= 256 && x + 7 < 512) continue;
                if (++tileCount > 34) break;
                var tileColumn = hflip ? columns - 1 - column : column;
                var tile = ((baseAddress >> 5) + row + ((sprite.Character + tileColumn) & 15)) & 2047;
                tiles[written++] = new(sprite.Index, x, y, tile, (sprite.Attributes >> 4) & 3,
                    128 + (((sprite.Attributes >> 1) & 7) << 4), hflip);
            }
        }
        if (written > 0) firstTileX = tiles[0].X;
        rangeOver |= itemCount > 32; timeOver |= tileCount > 34;
        if (!indices.IsEmpty)
            for (var n = 0; n < spriteCount; n++) indices[n] = sprites[n].Index;
        return (spriteCount, itemCount, tileCount, written);
    }

    private static (int Width, int Height) Dimensions(int mode, bool large, bool interlace) => mode switch
    {
        0 => large ? (16, 16) : (8, 8),
        1 => large ? (32, 32) : (8, 8),
        2 => large ? (64, 64) : (8, 8),
        3 => large ? (32, 32) : (16, 16),
        4 => large ? (64, 64) : (16, 16),
        5 => large ? (64, 64) : (32, 32),
        6 => large ? (32, 64) : (16, interlace ? 16 : 32),
        7 => large ? (32, 32) : (16, interlace ? 16 : 32),
        _ => throw new ArgumentOutOfRangeException(nameof(mode))
    };
    private readonly record struct Sprite(int Index, int X, int Y, int Width, int Height, byte Character, byte Attributes);
}

public sealed record OriginalSpritePipelineState(int Line, int MasterClock, bool Field, byte ObjectSelection,
    byte CachedObjectSelection, byte ScreenMode, byte Display, int FirstTileX, bool RangeOver, bool TimeOver);
public sealed record OriginalSpriteLine(int Line, IReadOnlyList<int> Sprites, IReadOnlyList<OriginalSpriteTile> Tiles,
    int ItemCount, int TileCount, int EvaluationAddress, byte OverflowFlags);
public sealed record OriginalSpriteTile(int Sprite, int X, int Y, int Tile, int Priority, int Palette, bool HorizontalFlip);
internal readonly record struct OriginalSpriteTileValue(int Sprite, int X, int Y, int Tile, int Priority, int Palette, bool HorizontalFlip);
