namespace DbzLotss.RemakeRuntime;

public sealed class PcFieldWaterData
{
    public Dictionary<int, PcFieldWaterMap> Maps { get; set; } = [];

    internal static void Validate(PcGameData data)
    {
        if (data.FieldWater is not { } water) return;
        if (water.Maps is null) throw new InvalidDataException("Missing field water maps.");
        foreach (var (id, animation) in water.Maps)
        {
            var map = data.Maps.SingleOrDefault(map => map.Id == id);
            var atlas = map is null ? null : data.Images.SingleOrDefault(image => image.Id == map.Atlas);
            if (map is null || map.Interior || atlas is null || animation is null ||
                animation.Indices is null || animation.Indices.Length != atlas.Width * atlas.Height ||
                animation.Indices.Any(index => index > 15) || !animation.Indices.Any(index => index != 0) ||
                animation.Frames is not { Length: 4 } ||
                animation.Frames.Any(frame => frame is not { Length: 16 } || frame.Any(color => color > 32767)) ||
                animation.AtlasSubtractions is null || !animation.AtlasSubtractions.TryGetValue(map.Atlas, out var subtraction) || subtraction != 0)
                throw new InvalidDataException("Invalid field water palette animation.");
            foreach (var (imageId, amount) in animation.AtlasSubtractions)
            {
                var image = data.Images.SingleOrDefault(image => image.Id == imageId);
                if (amount is < 0 or > 31 || image is null || image.Width != atlas.Width || image.Height != atlas.Height)
                    throw new InvalidDataException("Invalid field water atlas color transform.");
            }
        }
    }
}

public sealed class PcFieldWaterMap
{
    // Zero represents backdrop/non-water. The remaining values are original
    // 4bpp indices in field BG palette four, after tile flips have been applied.
    public byte[] Indices { get; set; } = [];
    public ushort[][] Frames { get; set; } = [];
    public Dictionary<string, int> AtlasSubtractions { get; set; } = [];

    public void CopyColor(int atlasPixel, long clock4F, int subtraction, Span<byte> target)
    {
        var index = Indices[atlasPixel];
        if (index == 0) return;
        var color = Frames[(int)((clock4F >> 3) & 3)][index];
        for (var channel = 0; channel < 3; channel++)
        {
            var value = Math.Max(0, ((color >> (channel * 5)) & 31) - subtraction);
            target[channel] = (byte)((value << 3) | (value >> 2));
        }
    }
}
