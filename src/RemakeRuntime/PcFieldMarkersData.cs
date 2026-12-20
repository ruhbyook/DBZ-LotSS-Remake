using System.Security.Cryptography;
namespace DbzLotss.RemakeRuntime;

// Original03:99B3/994C entrance sprites are distinct from collidable objects.
// Separate artwork preserves every existing image-bank index and saved identity.
public sealed class PcFieldMarkersData
{
    public Dictionary<int, PcFieldMarker[]> Maps { get; set; } = [];
    public Dictionary<string, PcFieldFlightImage> Images { get; set; } = [];
    internal static void Validate(PcFieldMarkersData? data, PcGameData game)
    {
        if (data is null) return; // Earlier packages retain their existing presentation.
        if (data.Maps is null || data.Images is null || data.Maps.Count != game.Maps.Count ||
            game.Maps.Any(map => !data.Maps.ContainsKey(map.Id)))
            throw new InvalidDataException("Incomplete field entrance catalogue.");
        foreach (var (id, entry) in data.Images)
        {
            if (entry is null || entry.Image is not {} image || id != image.Id ||
                !id.StartsWith("field/marker/", StringComparison.Ordinal) ||
                image.Width is < 1 or > 256 || image.Height is < 1 or > 256 ||
                image.OriginX is < -256 or > 256 || image.OriginY is < -256 or > 256 ||
                entry.Pixels is null || entry.Pixels.Length != image.Width * image.Height * 4 ||
                image.Priority is null || image.Priority.Length != image.Width * image.Height ||
                image.Priority.Any(value => value > 12) ||
                image.Sha256 != Convert.ToHexString(SHA256.HashData(entry.Pixels)))
                throw new InvalidDataException("Invalid field entrance artwork.");
        }
        foreach (var map in game.Maps)
        {
            var rows = data.Maps[map.Id];
            if (rows is null || rows.Length > 8 || map.Id >= 32 && rows.Length != 0 ||
                rows.Any(row => row is null || row.Kind is < 0 or > 1 || row.X < 0 || row.X >= map.Width ||
                    row.Y < 0 || row.Y >= map.Height || !data.Images.ContainsKey(row.Image)))
                throw new InvalidDataException("Invalid field entrance placement.");
        }
    }
}
public sealed record PcFieldMarker(int Id, int Kind, int X, int Y, string Image);
