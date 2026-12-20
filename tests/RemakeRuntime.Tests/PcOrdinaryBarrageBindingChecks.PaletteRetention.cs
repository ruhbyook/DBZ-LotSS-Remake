using System.Buffers.Binary;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeRuntime;

internal static partial class PcOrdinaryBarrageBindingChecks
{
    internal static object RunSuperSaiyanPaletteRetention(PcContent content, string parentContent, string currentContent)
    {
        var checks = 0;
        void Check(bool condition, string message)
        {
            checks++;
            if (!condition) throw new InvalidDataException(message);
        }
        static byte[] Entry(ZipArchive archive, string name)
        {
            using var input = (archive.GetEntry(name) ?? throw new InvalidDataException("Missing retained entry " + name)).Open();
            using var output = new MemoryStream();
            input.CopyTo(output);
            return output.ToArray();
        }
        static string EntryHash(ZipArchive archive, string name)
        {
            using var input = (archive.GetEntry(name) ?? throw new InvalidDataException("Missing retained entry " + name)).Open();
            return Convert.ToHexString(SHA256.HashData(input));
        }
        static bool Same(byte[]? left, byte[]? right) => left is null ? right is null : right is not null && left.AsSpan().SequenceEqual(right);
        using var previous = ZipFile.OpenRead(parentContent);
        using var current = ZipFile.OpenRead(currentContent);
        var oldJson = Entry(previous, "game.json");
        var newJson = Entry(current, "game.json");
        const string ancestor = "A2EDE100A079B88D6905950C597A8DD8B824014617A048EB4C8A8EBDE901B4E1";
        Check(Sha(oldJson) == ancestor && Sha(newJson) == content.Identity && content.Data.PreviousContentIdentities.Contains(ancestor),
            "The upgraded archive and loaded data preserve the exact14533 native ancestor.");
        var oldData = JsonSerializer.Deserialize<PcGameData>(oldJson) ?? throw new InvalidDataException("Missing parent metadata.");
        var oldSkills = oldData.BattleArtwork!.Skills!;
        var newSkills = content.Data.BattleArtwork!.Skills!;
        var oldBank = oldSkills.BinaryBank!;
        var newBank = newSkills.BinaryBank!;
        Check(oldSkills.Tracks.SequenceEqual(newSkills.Tracks) && oldBank.ClipCount == newBank.ClipCount &&
              JsonSerializer.Serialize(oldBank.Audio) == JsonSerializer.Serialize(newBank.Audio),
            "Every original selector and finite sound clock retains its exact clip index and cues.");
        var oldAnimation = Entry(previous, oldBank.Entry);
        var newAnimation = Entry(current, newBank.Entry);
        Check(Sha(oldAnimation) == oldBank.Sha256 && Sha(newAnimation) == newBank.Sha256 &&
              oldAnimation.Length == newAnimation.Length && oldAnimation.Length >= 18 &&
              oldAnimation.AsSpan(0, 10).SequenceEqual("LOTSSPCSK1"u8) &&
              oldAnimation.AsSpan(0, 14).SequenceEqual(newAnimation.AsSpan(0, 14)) &&
              BinaryPrimitives.ReadInt32LittleEndian(oldAnimation.AsSpan(14, 4)) == oldData.Images.Count &&
              BinaryPrimitives.ReadInt32LittleEndian(newAnimation.AsSpan(14, 4)) == content.Data.Images.Count &&
              oldAnimation.AsSpan(18).SequenceEqual(newAnimation.AsSpan(18)),
            "All original motion, effects, shadows and visual references remain byte-exact across the image-count header update.");
        var masks = oldData.ImageMasks ?? throw new InvalidDataException("Missing retained image masks.");
        var images = PcImageMaskCodec.Read(Entry(previous, masks.Entry), masks, oldData.Images);
        Check(content.Data.Images.Count >= images.Count, "The complete original image prefix remains present.");
        foreach (var pair in images.Select((image, index) => (image, index)))
        {
            var oldImage = pair.image;
            var newImage = content.Data.Images[pair.index];
            Check(oldImage.Id == newImage.Id && oldImage.Entry == newImage.Entry && oldImage.Width == newImage.Width &&
                  oldImage.Height == newImage.Height && oldImage.OriginX == newImage.OriginX && oldImage.OriginY == newImage.OriginY &&
                  oldImage.Sha256 == newImage.Sha256 && Same(oldImage.Priority, newImage.Priority) && Same(oldImage.Columns, newImage.Columns),
                "Original image geometry, priority and column masks remain exact for " + oldImage.Id);
            Check(EntryHash(previous, oldImage.Entry) == oldImage.Sha256 && EntryHash(current, newImage.Entry) == oldImage.Sha256,
                "Original RGBA entry remains byte-exact for " + oldImage.Id);
        }
        static JsonObject Domain(byte[] json)
        {
            var node = JsonNode.Parse(json) as JsonObject ?? throw new InvalidDataException("Missing content object.");
            foreach (var name in new[] { "PreviousContentIdentities", "Images", "ImageMasks" }) node.Remove(name);
            var skills = node["BattleArtwork"]?["Skills"] as JsonObject ?? throw new InvalidDataException("Missing native skill metadata.");
            skills.Remove("PaletteAnimations");
            var binary = skills["BinaryBank"] as JsonObject ?? throw new InvalidDataException("Missing native clip descriptor.");
            binary.Remove("Sha256");
            return node;
        }
        Check(JsonNode.DeepEquals(Domain(oldJson), Domain(newJson)),
            "Gameplay tables and all other artwork/audio metadata remain unchanged outside indexed-palette additions.");
        Check(oldData.PreviousContentIdentities.All(content.Data.PreviousContentIdentities.Contains),
            "All earlier native save ancestors remain admitted.");
        using var oldStream = File.OpenRead(parentContent);
        using var newStream = File.OpenRead(currentContent);
        return new { Passed = true, Checks = checks, ParentIdentity = ancestor,
            ParentSha256 = Convert.ToHexString(SHA256.HashData(oldStream)), ContentSha256 = Convert.ToHexString(SHA256.HashData(newStream)),
            OriginalTracks = oldSkills.Tracks.Length, OriginalClips = oldBank.ClipCount, OriginalImages = images.Count,
            NewImages = content.Data.Images.Count - images.Count, TracksUnchanged = true, OriginalAnimationPayloadUnchanged = true,
            OriginalImageRgbaPriorityColumnsUnchanged = true, OriginalFiniteCueClocksUnchanged = true,
            GameplayTablesUnchanged = true, NewAudio = 0, ExtraDecodedPcContents = 0, RasterFramesRerendered = 0 };
    }
}