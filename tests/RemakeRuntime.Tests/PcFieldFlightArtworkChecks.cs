using System.Security.Cryptography;
using DbzLotss.RemakeGame;
using DbzLotss.RemakeRuntime;

internal static class PcFieldFlightArtworkChecks
{
    internal static object Run(PcContent content, byte[] rom)
    {
        var checks = 0;
        void Check(bool value, string reason)
        {
            checks++;
            if (!value) throw new InvalidDataException(reason);
        }
        var data = content.Data;
        var source = new OriginalEffectData(rom);
        var poses = Enumerable.Range(0, 4).Select(direction => source.ReadByte(0x0183BD + direction * 3))
            .SelectMany(pose => new[] { (int)pose, pose + 2 }).Distinct().Order().ToArray();
        Check(poses.SequenceEqual(new[] { 10, 12, 13, 15, 16, 18 }), "The original stopped/landing pose table is preserved.");
        Check(Enumerable.Range(0, 4).All(direction =>
            data.Zarbon.Return.TransitionPoses[direction] == source.ReadByte(0x0183BD + direction * 3)),
            "The ordinary flight owner uses the original transition poses.");
        var groups = data.Maps.Where(map => !map.Interior).Select(map => map.ObjectGroup).ToHashSet();
        var contexts = data.Maps.Where(map => !map.Interior)
            .Select(map => (Family: map.PlayerGroup, Group: map.ObjectGroup)).ToHashSet();
        foreach (var image in data.Images)
        {
            var pieces = image.Id.Split('/');
            if (pieces.Length == 5 && pieces[0] == "field" && pieces[1] == "player" &&
                int.TryParse(pieces[2], out var family) && int.TryParse(pieces[3], out var group) && groups.Contains(group))
                contexts.Add((family, group));
        }
        var art = data.FieldFlightArtwork ?? throw new InvalidDataException("Missing field flight artwork.");
        Check(contexts.Contains((0, 17)), "The restored Goku exterior graphics context is covered.");
        foreach (var (family, group) in contexts)
        foreach (var pose in poses)
        {
            var id = $"field/player/{family}/{group}/{pose}";
            var global=data.Images.FirstOrDefault(candidate=>candidate.Id==id);
            var extra=art.Images.GetValueOrDefault(id);
            Check(global is not null||extra is not null,"Missing stopped-flight or landing artwork "+id);
            var image=global??extra!.Image;
            var selected=global is not null?content.Pixels(id):extra!.Pixels;
            Check(selected.Length==image.Width*image.Height*4&&
                (image.Priority is null&&global is not null||image.Priority?.Length==image.Width*image.Height)&&
                Convert.ToHexString(SHA256.HashData(selected))==image.Sha256,
                "Selected flight artwork retains its dimensions, priority and checksum "+id);
            Check(Enumerable.Range(0, selected.Length / 4).Any(pixel => selected[pixel * 4 + 3] != 0),
                "The selected ordinary flight image has visible body pixels " + id);
        }
        return new { Passed = true, Checks = checks, ExteriorContexts = contexts.Count,
            TransitionPoses = poses, Images = art.Images.Count, SourceFilms = 0,
            ExistingGlobalImageCataloguePreserved = true, RestoredGokuContextCovered = true };
    }
}
