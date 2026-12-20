using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Nodes;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakeDataCompiler;

public static class PcContinuationUpperConverter
{
    public static object Upgrade(string reference, string previous, string destination)
    {
        if (File.Exists(destination) || File.Exists(destination + ".partial"))
            throw new IOException("Choose a fresh continuation output.");
        using var parent = new PcContent(previous, validateImagePixels: false, deferAnimations: true);
        var art = parent.Data.BattleArtwork!;
        var bank = art.Skills!;
        var colors = bank.ContinuationPalettes!;
        if (colors.UpperBackgrounds is not null) throw new InvalidDataException("Upper backgrounds already exist.");
        var rom = File.ReadAllBytes(reference);
        var source = new OriginalEffectData(rom);
        var graphics = new OriginalBattleGraphics(rom);
        var representatives = parent.Data.Actors.Where(actor => (art.LargeActors[actor.Id] & 128) == 0)
            .GroupBy(actor => colors.Styles[actor.Id]).ToDictionary(group => group.Key, group => group.First().Id);
        var known = parent.Data.Images.Select(image => image.Id).ToHashSet();
        var bands = new Dictionary<string, byte[]>();
        var frames = 0;
        var cases = 0;
        foreach (var binding in colors.Tracks.GroupBy(track => track.Colors).Select(group => group.First()))
        {
            var track = bank.Tracks.First(track => track.Scene == 7 && track.Clip == binding.Clip);
            var caster = representatives[checked((byte)binding.Style)];
            var player = track.Enemy ? 0 : caster;
            var enemy = track.Enemy ? caster : 21;
            var upper = new List<byte[]>();
            string Texture(byte[] pixels, int size, byte[]? depth)
            {
                using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                hash.AppendData(pixels);
                if (depth is not null) hash.AppendData(depth);
                var id = "battle/continuations/" + Convert.ToHexString(hash.GetHashAndReset());
                if (!known.Contains(id)) throw new InvalidDataException("Existing continuation image differs from source.");
                return id;
            }
            var resolved = PcContinuationConverter.Resolve(source, graphics, player, enemy, track.Enemy,
                track.Air, track.Flags, track.Result, PcContinuationVisualContext.Kind(track.Context), Texture,
                upperBackground: (frame, pixels) => upper.Add(pixels));
            var retained = colors.Clips[binding.Colors];
            if (retained.Length != upper.Count) throw new InvalidDataException("Source upper frame count differs.");
            for (var frame = 0; frame < retained.Length; frame++)
            {
                var original = resolved.Visuals.Frames[frame];
                if (retained[frame].Image != original.Overlays[0] || retained[frame].Fill != original.Fills[0])
                    throw new InvalidDataException("Existing color frame differs from the source context.");
                var pixels = upper[frame];
                var key = Convert.ToHexString(SHA256.HashData(pixels));
                bands.TryAdd(key, pixels);
                retained[frame] = retained[frame] with { UpperBackground = key };
                frames++;
            }
            cases++;
        }
        colors.UpperBackgrounds = bands;
        using var archive = ZipFile.OpenRead(previous);
        using var input = archive.GetEntry("game.json")!.Open();
        var document = JsonNode.Parse(input)!.AsObject();
        document["BattleArtwork"]!["Skills"]!["ContinuationPalettes"] = JsonSerializer.SerializeToNode(colors);
        foreach (var ancestry in new[] { document["PreviousContentIdentities"]!.AsArray(),
            document["Opening"]!["CompatibleParentIdentities"]!.AsArray() })
            if (!ancestry.Any(value => value!.GetValue<string>() == parent.Identity)) ancestry.Add(parent.Identity);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        File.Copy(previous, destination + ".partial");
        using (var updated = ZipFile.Open(destination + ".partial", ZipArchiveMode.Update))
        {
            updated.GetEntry("game.json")!.Delete();
            using var output = updated.CreateEntry("game.json", CompressionLevel.Fastest).Open();
            JsonSerializer.Serialize(output, document);
        }
        using (var loaded = new PcContent(destination + ".partial", validateImagePixels: false, deferAnimations: true))
            if (loaded.Data.BattleArtwork!.Skills!.ContinuationPalettes!.UpperBackgrounds!.Count != bands.Count)
                throw new InvalidDataException("Upper background loader round trip failed.");
        File.Move(destination + ".partial", destination);
        return new { Passed = true, ColorCases = cases, SourceFrames = frames, UpperBands = bands.Count,
            ParentIdentity = parent.Identity, ExistingImagesAndAnimationPayloadsRetained = true,
            SourceCpuExecuted = false, NewGlobalImages = 0, UpperRows = 40 };
    }
}
