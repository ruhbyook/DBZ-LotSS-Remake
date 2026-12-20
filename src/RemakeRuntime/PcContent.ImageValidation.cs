using System.Security.Cryptography;

namespace DbzLotss.RemakeRuntime;

public sealed partial class PcContent
{
    // Keep the same original-id bytes that the former eager cache owned,
    // including when an offline converter later changes catalogue metadata.
    private readonly Dictionary<string, PcImage> validatedImageEntries = new(StringComparer.Ordinal);

    private bool imagePixelsValidated;

    private static void ValidateImageMetadata(PcImage image,
        ISet<byte[]>? priorityMasks = null, ISet<byte[]>? columnMasks = null)
    {
        if (image.Width is < 1 or > 8192 || image.Height is < 1 or > 8192)
            throw new InvalidDataException("Invalid PC image dimensions.");
        if (image.Priority is { } mask &&
            (mask.Length != checked(image.Width * image.Height) ||
             (priorityMasks is null || priorityMasks.Add(mask)) && mask.AsSpan().ContainsAnyExceptInRange((byte)0, (byte)12)))
            throw new InvalidDataException("Invalid image occlusion mask: " + image.Id);
        if (image.Columns is { } columns &&
            (columns.Length != checked(image.Width * image.Height) ||
             (columnMasks is null || columnMasks.Add(columns)) && columns.AsSpan().ContainsAnyExceptInRange((byte)0, (byte)7)))
            throw new InvalidDataException("Invalid sprite column groups: " + image.Id);
    }

    private void ValidateImageCatalogue(bool validatePixels)
    {
        // Reuse one bounded IO buffer. Image dimensions and allowed content
        // remain exactly the existing image contract above.
        var buffer = new byte[64 * 1024];
        // The packed mask bank intentionally shares arrays across catalogue
        // entries. Keep these validation caches local to this catalogue walk.
        var priorityMasks = new HashSet<byte[]>(ReferenceEqualityComparer.Instance);
        var columnMasks = new HashSet<byte[]>(ReferenceEqualityComparer.Instance);
        foreach (var image in Data.Images)
        {
            ValidateImageMetadata(image, priorityMasks, columnMasks);
            if (compact != null)
            {
                validatedImageEntries.Add(image.Id, image);
                if (validatePixels) ValidateImagePixels(image, Read(image.Entry));
                continue;
            }
            var asset = archive.GetEntry(image.Entry)
                ?? throw new InvalidDataException("Missing PC content: " + image.Entry);
            if (asset.Length != checked(image.Width * image.Height * 4))
                throw new InvalidDataException("PC image checksum or dimensions differ: " + image.Id);
            validatedImageEntries.Add(image.Id, image);
            if (!validatePixels) continue;
            using var input = asset.Open();
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            long length = 0;
            int count;
            while ((count = input.Read(buffer, 0, buffer.Length)) != 0)
            {
                length += count;
                hash.AppendData(buffer, 0, count);
            }
            if (length != checked(image.Width * image.Height * 4) ||
                !Convert.ToHexString(hash.GetHashAndReset()).Equals(image.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("PC image checksum or dimensions differ: " + image.Id);

        }
        imagePixelsValidated = validatePixels;
    }

    private static void ValidateImagePixels(PcImage image, byte[] bytes)
    {
        if (bytes.Length != checked(image.Width * image.Height * 4) ||
            !Convert.ToHexString(SHA256.HashData(bytes)).Equals(image.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("PC image checksum or dimensions differ: " + image.Id);
    }
}
