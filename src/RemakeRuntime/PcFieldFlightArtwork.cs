using System.Security.Cryptography;

namespace DbzLotss.RemakeRuntime;

// Additional field poses have their own catalogue so existing native banks
// retain their original global image indices and catalogue counts.
public sealed class PcFieldFlightArtwork
{
    public Dictionary<string, PcFieldFlightImage> Images { get; set; } = [];
    public Dictionary<string,string[]>? EscapePieces { get; set; }

    public static bool Available(PcGameData data, string id) =>
        data.Images.Any(image => image.Id == id) || data.FieldFlightArtwork?.Images.ContainsKey(id) == true || data.LateGoku?.FieldArtwork?.Images.ContainsKey(id) == true;

    internal static void ValidateEscapePieces(PcGameData data)
    {
        if(data.FieldFlightArtwork?.EscapePieces is not{} rows)return;
        foreach(var (id,values) in rows)
        {
            var image=data.Images.FirstOrDefault(i=>i.Id==id)??data.FieldFlightArtwork.Images.GetValueOrDefault(id)?.Image;
            if(image is null||!id.StartsWith("field/player/",StringComparison.Ordinal)||values is not{Length:>0 and <=32}||values.Distinct().Count()!=values.Length||
                values.Any(part=>!data.FieldFlightArtwork.Images.TryGetValue(part,out var piece)||piece.Image.Width!=8||piece.Image.Height!=8))
                throw new InvalidDataException("Invalid Escape sprite piece metadata.");
        }
    }

    internal static void Validate(PcFieldFlightArtwork? artwork)
    {
        if (artwork is null) return;
        if (artwork.Images is null || artwork.Images.Count == 0)
            throw new InvalidDataException("Missing field flight artwork.");
        foreach (var (id, entry) in artwork.Images)
        {
            if (entry is null || entry.Image is not { } image || id != image.Id ||
                !id.StartsWith("field/player/", StringComparison.Ordinal) ||
                image.Width is < 1 or > 256 || image.Height is < 1 or > 256 ||
                image.OriginX is < -8192 or > 8192 || image.OriginY is < -8192 or > 8192 ||
                entry.Pixels is null || entry.Pixels.Length != image.Width * image.Height * 4 ||
                image.Priority is null || image.Priority.Length != image.Width * image.Height ||
                image.Priority.Any(value => value > 12) ||
                image.Columns is not null && (image.Columns.Length != image.Width * image.Height ||
                    image.Columns.Any(value => value > 7)) ||
                image.Sha256 != Convert.ToHexString(SHA256.HashData(entry.Pixels)))
                throw new InvalidDataException("Invalid field flight artwork image " + id);
            var opaque = false;
            for (var pixel = 3; pixel < entry.Pixels.Length; pixel += 4)
                opaque |= entry.Pixels[pixel] != 0;
            if (!opaque) throw new InvalidDataException("Empty field flight artwork image " + id);
        }
    }
}

public sealed record PcFieldFlightImage(PcImage Image, byte[] Pixels);
