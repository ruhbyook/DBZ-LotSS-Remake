using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeRuntime.Tests;

public static class PcNativePhysicalImpactChecks
{
    public static object Run()
    {
        var checks = 0;
        void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidDataException(message);
            checks++;
        }
        var rawMap = new byte[0x580];
        for (var index = 0; index < rawMap.Length / 2; index++)
        {
            var tile = 0xA000 | index;
            rawMap[index * 2] = (byte)tile;
            rawMap[index * 2 + 1] = (byte)(tile >> 8);
        }
        var encoded = new List<byte> { 0x80, 5 };
        for (var index = 0; index < rawMap.Length; index += 8)
        {
            encoded.Add(255);
            encoded.AddRange(rawMap.AsSpan(index, 8).ToArray());
        }
        var data = new EffectGraphicsData(new[]
        {
            new EffectGraphicsResource(0x05E117, EffectGraphicsResourceKind.LookupTable, [0xAA, 0xF3]),
            new EffectGraphicsResource(0x1D8759, EffectGraphicsResourceKind.LookupTable, [0, 0x80, 0x10]),
            new EffectGraphicsResource(0x108000, EffectGraphicsResourceKind.TileMap, encoded.ToArray())
        });
        foreach (var side in new[] { 0, 1 })
        {
            var memory = new EffectVmMemory(new byte[0x20000]);
            memory.WriteByte(0x14C2, side);
            memory.WriteByte(0x1540, 0);
            memory.WriteByte(0x1546, 0x80);
            memory.WriteByte(0xB0, 0x1E);
            memory.WriteWord(0x17DD, 0x4567);
            for (var index = 0; index < 0x1000; index++)
                memory.WriteByte(0x10000 + index, 0xAC);
            for (var index = 0; index < 64; index++)
                memory.WriteByte(0x280 + index, 37 + index);
            var impact = new EffectImpactAnimation(data, memory);
            var first = impact.ExecuteTick();
            Check(first.Handler == 0xF3AA && first.PpuWrites.Count == 0,
                "The physical tier0 setup performs no immediate PPU register write.");
            Check(memory.ReadByte(0xB0) == 0x1C && memory.ReadWord(0x17DD) == 0 &&
                memory.ReadWord(0x17DB) == (side == 0 ? 0xFFB0 : 0x50) &&
                memory.ReadWord(0x10) == 0x165 && memory.ReadByte(0x1546) == 0x81,
                "The first impact tick preserves source side, table cursor and phase writes.");
            if (side == 0)
                Check(memory.ReadWord(0) == 0x55E && memory.ReadWord(4) == 0xFFFF,
                    "The source mirror retains its shared direct-page cursors.");
            for (var row = 0; row < 22; row++)
            for (var column = 0; column < 32; column++)
            {
                var expected = side == 0 ? 0xE000 | row * 32 + 31 - column : 0xA000 | row * 32 + column;
                Check(memory.ReadWord(0x10000 + row * 64 + column * 2) == expected,
                    "The raw physical map is mirrored and horizontally flipped only for the left caster.");
            }
            Check(memory.Bytes.Slice(0x10800, 0x800).Span.IndexOfAnyExcept((byte)0) < 0 &&
                memory.ReadWord(0x801) == 0x6000 && memory.ReadWord(0x803) == 0 &&
                memory.ReadWord(0x806) == 0x580 && memory.ReadByte(0x805) == 0x7F &&
                memory.ReadByte(0x800) == 0x80 && memory.ReadByte(0x808) == 0,
                "The source setup queues the raw map from the cleared owned graphics buffer.");
            var second = impact.ExecuteTick();
            Check(second.Handler == 0xF3AA && second.PpuWrites.SequenceEqual(new[]
                { new EffectVideoWrite(0x210B, 0x42), new EffectVideoWrite(0x2108, 0x61) }),
                "The next impact tick restores the exact source PPU registers in order.");
            Check(memory.Bytes.Slice(0x10000, 0x1000).Span.IndexOfAnyExcept((byte)0) < 0 &&
                memory.ReadWord(0x801) == 0x6400 && memory.ReadWord(0x803) == 0x800 &&
                memory.ReadWord(0x806) == 0x580 && memory.ReadByte(0x1546) == 0 &&
                memory.ReadByte(0x715) == 1,
                "The final impact tick clears both maps, queues the second page and retires once.");
            Check(memory.Bytes.Slice(0x240, 64).Span.SequenceEqual(memory.Bytes.Slice(0x280, 64).Span),
                "The source64-byte palette copy retains every word.");
        }
        return new
        {
            Passed = true, Checks = checks, Handler = 0xF3AA, Sides = 2, Ticks = 4,
            SyntheticGraphicsResource = true, OriginalCpuExecuted = false, NativeLibraryCalls = 0
        };
    }
}
