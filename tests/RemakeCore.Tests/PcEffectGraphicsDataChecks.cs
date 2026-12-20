using DbzLotss.RemakeCore.Content.Effects;

internal static class PcEffectGraphicsDataChecks
{
    internal static object Run()
    {
        var checks = 0;
        var refusals = 0;
        void Check(bool value, string reason)
        {
            checks++;
            if (!value) throw new InvalidDataException(reason);
        }
        void Reject<T>(Action action, string reason) where T : Exception
        {
            var rejected = false;
            try { action(); }
            catch (T) { rejected = true; }
            Check(rejected, reason);
            refusals++;
        }
        for (var bank = 0; bank < 256; bank++)
            foreach (var offset in new[] { 0, 0x7FFF, 0x8000, 0xFFFF })
            {
                var address = bank * 65536 + offset;
                Check(EffectGraphicsData.Normalize(address) == (address & 0x7FFFFF) &&
                    EffectGraphicsData.Normalize(address ^ 0x800000) == EffectGraphicsData.Normalize(address),
                    "High-bank source alias normalization differs.");
            }
        Reject<ArgumentOutOfRangeException>(() => EffectGraphicsData.Normalize(-1), "Negative resource identifier was accepted.");
        Reject<ArgumentOutOfRangeException>(() => EffectGraphicsData.Normalize(0x1000000), "Resource identifier above24bits was accepted.");

        byte[] first = [0x11, 0x22];
        byte[] second = [0x33, 0x44];
        EffectGraphicsResource[] input = [new(0x801002, EffectGraphicsResourceKind.Palette, second),
            new(0x1000, EffectGraphicsResourceKind.LookupTable, first), new(0x1005, EffectGraphicsResourceKind.TileGraphics, [0x55])];
        var data = new EffectGraphicsData(input);
        first[0] = second[0] = 0x99;
        input[0] = new(0x1002, EffectGraphicsResourceKind.Palette, [0x77]);
        Check(data.ReadByte(0x1000) == 0x11 && data.ReadByte(0x801002) == 0x33,
            "Graphics resources retained caller-owned arrays or records.");
        Check(data.ReadWord(0x1000) == 0x2211 && data.ReadWord(0x801000) == 0x2211 &&
            data.ReadWord(0x1001) == 0x3322 && data.ReadWord(0x801001) == 0x3322,
            "Little-endian word reads or adjacent resource boundaries differ.");
        Reject<InvalidDataException>(() => data.ReadByte(0xFFF), "Read before first resource was accepted.");
        Reject<InvalidDataException>(() => data.ReadByte(0x1004), "Read in a resource gap was accepted.");
        Reject<InvalidDataException>(() => data.ReadByte(0x1006), "Read past final resource was accepted.");
        Reject<InvalidDataException>(() => data.ReadWord(0x1003), "Word crossing a missing byte was accepted.");
        Reject<ArgumentOutOfRangeException>(() => data.ReadByte(-1), "Negative read identifier was accepted.");
        Reject<ArgumentOutOfRangeException>(() => data.ReadByte(0x1000000), "Read identifier above24bits was accepted.");
        var edge = new EffectGraphicsData([new(0, EffectGraphicsResourceKind.LookupTable, [0x12]),
            new(0xFFFFFF, EffectGraphicsResourceKind.LookupTable, [0x34])]);
        Check(edge.ReadByte(0x7FFFFF) == 0x34 && edge.ReadWord(0x7FFFFF) == 0x1234,
            "Normalized upper resource boundary or high-bank word alias differs.");
        Reject<ArgumentOutOfRangeException>(() => edge.ReadWord(0xFFFFFF), "Word read outside24bit input range was accepted.");
        var empty = new EffectGraphicsData([]);
        Reject<InvalidDataException>(() => empty.ReadByte(0), "Empty graphics catalogue accepted a read.");
        Check(empty.PlanarReplacement(0) is null, "Absent planar replacement changed its optional contract.");

        Reject<ArgumentNullException>(() => new EffectGraphicsData(null!), "Null resource enumeration was accepted.");
        Reject<InvalidDataException>(() => new EffectGraphicsData([null!]), "Null resource record was accepted.");
        Reject<InvalidDataException>(() => new EffectGraphicsData([new(0, EffectGraphicsResourceKind.Palette, null!)]), "Null resource bytes were accepted.");
        Reject<InvalidDataException>(() => new EffectGraphicsData([new(0, EffectGraphicsResourceKind.Palette, [])]), "Empty resource bytes were accepted.");
        Reject<InvalidDataException>(() => new EffectGraphicsData([new(0, (EffectGraphicsResourceKind)(-1), [1])]), "Unknown resource kind was accepted.");
        Reject<ArgumentOutOfRangeException>(() => new EffectGraphicsData([new(-1, EffectGraphicsResourceKind.Palette, [1])]), "Negative resource base was accepted.");
        Reject<ArgumentOutOfRangeException>(() => new EffectGraphicsData([new(0x1000000, EffectGraphicsResourceKind.Palette, [1])]), "Resource base above24bits was accepted.");
        Reject<InvalidDataException>(() => new EffectGraphicsData([new(0x7FFFFF, EffectGraphicsResourceKind.Palette, [1, 2])]), "Resource crossed the normalized identifier range.");
        Reject<InvalidDataException>(() => new EffectGraphicsData([new(0x1000, EffectGraphicsResourceKind.Palette, [1, 2]),
            new(0x1001, EffectGraphicsResourceKind.LookupTable, [3])]), "Overlapping resource ranges were accepted.");
        Reject<InvalidDataException>(() => new EffectGraphicsData([new(0x1000, EffectGraphicsResourceKind.Palette, [1]),
            new(0x801000, EffectGraphicsResourceKind.LookupTable, [2])]), "Duplicate high-bank resource alias was accepted.");

        var selectors = new byte[256];
        selectors[7] = 2;
        selectors[255] = 255;
        var pointers = new byte[256 * 3];
        pointers[6] = 0x56; pointers[7] = 0x34; pointers[8] = 0x12;
        pointers[765] = 0xEF; pointers[766] = 0xCD; pointers[767] = 0xAB;
        var lookup = new EffectGraphicsData([new(0x1D92B2, EffectGraphicsResourceKind.LookupTable, selectors),
            new(0x05E0B1, EffectGraphicsResourceKind.LookupTable, pointers)]);
        Check(lookup.ImpactResourcePointer(7) == 0x123456 && lookup.ImpactResourcePointer(255) == 0xABCDEF,
            "Impact tier selector or three-byte pointer lookup differs.");
        Reject<InvalidDataException>(() => empty.ImpactResourcePointer(7), "Missing impact selector table was accepted.");
        var truncatedPointer = new EffectGraphicsData([new(0x1D92B2, EffectGraphicsResourceKind.LookupTable, [0]),
            new(0x05E0B1, EffectGraphicsResourceKind.LookupTable, [1, 2])]);
        Reject<InvalidDataException>(() => truncatedPointer.ImpactResourcePointer(0), "Missing high pointer byte was accepted.");

        byte[] replacementBytes = [1, 2, 3];
        EffectGraphicsReplacement[] replacements = [new(0x088000, replacementBytes)];
        var replaced = new EffectGraphicsData([], replacements);
        replacementBytes[0] = 99;
        replacements[0] = new(0x088000, [88]);
        var replacement = replaced.PlanarReplacement(0x888000);
        Check(replacement.HasValue && replacement.Value.Span.SequenceEqual(new byte[] { 1, 2, 3 }),
            "Planar replacement alias or caller-input ownership differs.");
        var callerCopy = replacement!.Value.ToArray();
        callerCopy[0] = 77;
        Check(replaced.PlanarReplacement(0x088000)!.Value.Span[0] == 1 && replaced.PlanarReplacement(0x088001) is null,
            "Copying a read-only replacement changed the stored replacement or identifier lookup.");
        Reject<InvalidDataException>(() => new EffectGraphicsData([], [null!]), "Null replacement was accepted.");
        Reject<InvalidDataException>(() => new EffectGraphicsData([], [new(0, null!)]), "Null replacement bytes were accepted.");
        Reject<InvalidDataException>(() => new EffectGraphicsData([], [new(0, [])]), "Empty replacement was accepted.");
        Reject<InvalidDataException>(() => new EffectGraphicsData([], [new(0x088000, [1]), new(0x888000, [2])]),
            "Duplicate high-bank planar replacement alias was accepted.");
        Reject<ArgumentOutOfRangeException>(() => replaced.PlanarReplacement(-1), "Negative planar replacement identifier was accepted.");
        Reject<ArgumentOutOfRangeException>(() => replaced.PlanarReplacement(0x1000000), "Planar replacement identifier above24bits was accepted.");
        Check(((IEffectGraphicsData)new ThreeMethodReader()).PlanarReplacement(0x088000) is null,
            "Existing three-method reader lost its default no-replacement behavior.");

        return new { Passed = true, Checks = checks, MalformedRefusals = refusals,
            AddressNormalizationCases = 1024, ConstructorInputArraysCloned = true,
            AdjacentResourceWordReads = true, HighBankAliases = true, PointerLookup = true,
            PlanarReplacementInputOwnership = true, ExistingThreeMethodAdapterCompatible = true,
            NativeRuntimeRomDependencyAdded = false, PlayerStateTouched = false };
    }

    private sealed class ThreeMethodReader : IEffectGraphicsData
    {
        public byte ReadByte(int resourceAddress) => 0;
        public int ReadWord(int resourceAddress) => 0;
        public int ImpactResourcePointer(byte tier) => 0;
    }
}
