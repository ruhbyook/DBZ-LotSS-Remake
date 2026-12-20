using System.IO.Compression;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal enum ProjectTemplate { Campaign, Island, Example, Copy, Relay }

internal sealed partial class PcModLibrary
{
    // Stage only files used by the runtime. Never ship saves, temporary files,
    // unrelated project notes or linked files from a mod directory.
    private static IEnumerable<string> Resources(string dir, PcModManifest m)
    {
        yield return "mod.json";
        yield return m.Stats;
        yield return m.Sprites;
        yield return m.Dialogue;
        foreach (var sprite in PcModFiles.Read<PcModSprites>(dir, m.Sprites).Replacements) yield return sprite.File;
        if (m.Story != null)
        {
            yield return m.Story;
            foreach (var sample in PcModFiles.Read<PcModStory>(dir, m.Story).Samples ?? [])
                yield return sample.File;
        }
        if (m.Characters == null) yield break;
        yield return m.Characters;
        yield return m.Animations!;
        foreach (var c in PcModFiles.Read<PcModCharacter[]>(dir, m.Characters))
        {
            yield return c.Sheet;
            if (c.Portrait != null) yield return c.Portrait;
        }
    }

    private static IEnumerable<string> Paths(string dir, PcModManifest manifest) =>
        Resources(dir, manifest).Select(f => Path.GetRelativePath(dir, PcModFiles.FileIn(dir, f))).Distinct(StringComparer.OrdinalIgnoreCase);

    internal void Export(string dir, string zip, bool overwrite = false)
    {
        var manifest = Validate(dir).Manifest;
        var files = Paths(dir, manifest).ToArray();
        long bytes = 0;
        foreach (var name in files)
        {
            long length = new FileInfo(Path.Combine(dir, name)).Length;
            if (length > 192 * 1024 * 1024 || (bytes += length) > 512L * 1024 * 1024 || files.Length > 4096 ||
                Path.GetExtension(name).ToLowerInvariant() is not (".json" or ".png" or ".wav" or ".cs" or ".txt"))
                throw new InvalidDataException("This project exceeds the ZIP install limits.");
        }
        var tmp = zip + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var output = ZipFile.Open(tmp, ZipArchiveMode.Create))
                foreach (var name in files) output.CreateEntryFromFile(Path.Combine(dir, name), name.Replace('\\', '/'));
            File.Move(tmp, zip, overwrite);
        }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }

    internal static bool ReservedFolder(string id) =>
        System.Text.RegularExpressions.Regex.IsMatch(id, @"^(CON|PRN|AUX|NUL|COM\d|LPT\d)$",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase);

    internal string Create(PcContent game, string name, string id, ProjectTemplate template, string? copy = null)
    {
        if (!PcModFiles.ValidId(id) || ReservedFolder(id) || string.IsNullOrWhiteSpace(name) || name.Length > 80)
            throw new InvalidDataException("Enter a name and a project ID of up to 64 letters, digits, dashes or underscores.");
        if (Path.Exists(DirectoryFor(id)) || List().Any(m => m.Id.Equals(id, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidDataException("That project ID is taken. Choose a new one to keep your saves separate.");
        var temp = Path.Combine(root, ".create-" + Guid.NewGuid().ToString("N"));
        try
        {
            if (template == ProjectTemplate.Copy)
            {
                ArgumentNullException.ThrowIfNull(copy);
                foreach (var path in Paths(copy, Validate(copy).Manifest))
                {
                    var dest = Path.Combine(temp, path);
                    Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                    File.Copy(Path.Combine(copy, path), dest);
                }
            }
            else if (template is ProjectTemplate.Example or ProjectTemplate.Relay)
            {
                PcModTools.CreateContentExample(game,temp);
                if(template==ProjectTemplate.Relay)
                {
                    using var editor=new PcMapEditor(temp,this,Validate(temp),game);
                    editor.BuildRelay();
                }
            }
            else
            {
                Directory.CreateDirectory(temp);
                Write(Path.Combine(temp, "mod.json"), new PcModManifest
                {
                    Name = name, Id = id, Story = "story.json", SkipOpening = template == ProjectTemplate.Island
                });
                Write(Path.Combine(temp, "stats.json"), new PcModStats());
                Write(Path.Combine(temp, "dialogue.json"), new PcModDialogue());
                Write(Path.Combine(temp, "sprites.json"), new PcModSprites());
                var story = template == ProjectTemplate.Island ? StarterIsland() : new PcModStory([], []);
                Write(Path.Combine(temp, "story.json"), story);
            }
            var manifest = PcModFiles.Read<PcModManifest>(temp, "mod.json");
            manifest.Id = id; manifest.Name = name;
            Write(Path.Combine(temp, "mod.json"), manifest);
            Validate(temp);
            Directory.Move(temp, DirectoryFor(id));
            return id;
        }
        finally { if (Directory.Exists(temp)) Directory.Delete(temp, true); }
    }

    internal PcModStory StarterIsland()
    {
        // A reachable first room, with a working entrance and exit.
        var spawn = campaign.InitialSpawn;
        // The fixed Kame House crop has no house overlay. Leave its clearing
        // open and block the sea and palms in the editable collision layer.
        string[] island = [
            "#######....#####",
            "######..#.....##",
            "########......##",
            "#######......###",
            "#######.#..#####",
            "#######....#####"
        ];
        var area = PcModMap.Create("first-map", campaign.Map(spawn.Map), false, spawn.X, spawn.Y)
            with { StartX = 152, StartY = 136 };
        Array.Fill(area.Blocked, true);
        for (int row = 0; row < island.Length; row++)
            for (int col = 0; col < area.Width; col++)
                area.Blocked[(row + 4) * area.Width + col] = island[row][col] == '#';
        var entry = new PcModFieldEvent("entrance", spawn.Map, spawn.X, spawn.Y + 16, "story/departure/pod",
            [new(["Visit the island?"]) { Yes = "go", No = "end" }, new(["Here we are!"]) { Label = "go", Travel = area.Id }])
        { Repeat = true };
        var back = new PcModFieldEvent("exit", spawn.Map, area.StartX, area.StartY + 16, entry.Image,
            [new(["Heading home."]) { Travel = "return" }])
        { Location = area.Id, Repeat = true };
        return new PcModStory([entry, back], []) { Maps = [area] };
    }

    // Publish the manifest last. The original project stays usable if validation fails.
    internal void AddFighters(PcContent game, string dir)
    {
        var manifest = Validate(dir).Manifest;
        if (manifest.Story == null || manifest.Characters != null)
            throw new InvalidOperationException("Reopen the project to refresh its fighters.");
        var folder = "fighters";
        for (int i = 2; Path.Exists(Path.Combine(dir, folder)); i++) folder = "fighters-" + i;
        var temp = Path.Combine(root, ".fighters-" + Guid.NewGuid().ToString("N"));
        var assets = Path.Combine(temp, folder);
        Directory.CreateDirectory(assets);
        try
        {
            foreach (var path in Paths(dir, manifest))
            {
                var staged = Path.Combine(temp, path);
                Directory.CreateDirectory(Path.GetDirectoryName(staged)!);
                File.Copy(Path.Combine(dir, path), staged);
            }
            PcModTools.WriteFighters(game, assets, folder + "/");
            manifest.Characters = folder + "/characters.json";
            manifest.Animations = folder + "/animations.json";
            Write(Path.Combine(temp, "mod.json"), manifest);
            Validate(temp);
            Directory.Move(assets, Path.Combine(dir, folder));
            Write(Path.Combine(dir, "mod.json"), manifest);
        }
        finally { if (Directory.Exists(temp)) Directory.Delete(temp, true); }
    }

    // Validate the replacement against the rest of the project before writing.
    internal void SaveFile<T>(string dir, string file, T value, bool validateOnly = false)
    {
        var manifest = PcModFiles.Read<PcModManifest>(dir, "mod.json");
        var dest = PcModFiles.FileIn(dir, file);
        var temp = Path.Combine(root, ".check-" + Guid.NewGuid().ToString("N"));
        try
        {
            foreach (var path in Paths(dir, manifest))
            {
                var staged = Path.Combine(temp, path);
                Directory.CreateDirectory(Path.GetDirectoryName(staged)!);
                File.Copy(Path.Combine(dir, path), staged);
            }
            Write(PcModFiles.FileIn(temp, file), value);
            // Imported sheets have new paths in the staged character file.
            foreach (var path in Resources(temp, manifest))
            {
                var source = PcModFiles.FileIn(dir, path);
                string destPath = Path.Combine(temp, Path.GetRelativePath(dir, source));
                if (File.Exists(destPath)) continue;
                Directory.CreateDirectory(Path.GetDirectoryName(destPath)!);
                File.Copy(source, destPath);
            }
            Validate(temp);
            StoreEdit(dir,file,value,validateOnly);
        }
        finally { if (Directory.Exists(temp)) Directory.Delete(temp, true); }
    }
}
