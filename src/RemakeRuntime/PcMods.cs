using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DbzLotss.RemakeRuntime;

public sealed class PcModManifest
{
    public int FormatVersion { get; set; } = 1;
    public required string Id { get; set; }
    public required string Name { get; set; }
    // Shown in mod lists only. Saves follow the ID, so an update keeps them.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Version { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Author { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Description { get; set; }
    public string Stats { get; set; } = "stats.json";
    public string Dialogue { get; set; } = "dialogue.json";
    public string Sprites { get; set; } = "sprites.json";
    public bool SkipOpening { get; set; }
    public string? Module { get; set; }
    public string? Story { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Characters { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Animations { get; set; }
}
public sealed class PcModStat
{
    public required int Id { get; set; }
    public int? Hp { get; set; }
    public int? Ki { get; set; }
    public long? Bp { get; set; }
    public int? Defense { get; set; }
    public int? Experience { get; set; }
}
public sealed class PcModLevel
{
    public required int Curve { get; set; }
    public required int Level { get; set; }
    public int? Hp { get; set; }
    public int? Ki { get; set; }
    public long? Bp { get; set; }
    public int? Experience { get; set; }
}
public sealed class PcModStats
{
    public PcModStat[] Actors { get; set; } = [];
    public PcModLevel[] Levels { get; set; } = [];
}
public sealed class PcModText
{
    public required int Script { get; set; }
    public required int Operation { get; set; }
    public required int Page { get; set; }
    public required string Text { get; set; }
}
public sealed class PcModDialogue
{
    public string[] Intro { get; set; } = [];
    public PcModText[] Replacements { get; set; } = [];
}
public sealed class PcModSprite
{
    public required string Image { get; set; }
    public required string File { get; set; }
}
public sealed class PcModSprites
{
    public PcModSprite[] Replacements { get; set; } = [];
}
public sealed record PcLoadedMod(string Id, string Name, string Revision, bool SkipOpening, int? IntroScript);

// A validated, detached set of edits. Nothing in the original pack is written.
public sealed class PcModPackage
{
    public required PcModManifest Manifest { get; init; }
    public required string Revision { get; init; }
    public Dictionary<int, PcActor> Actors { get; } = [];
    public Dictionary<int, PcCurve> Curves { get; } = [];
    public Dictionary<int, PcMessageScript> Messages { get; } = [];
    public Dictionary<string, byte[]> Images { get; } = new(StringComparer.Ordinal);
    public int? IntroScript { get; internal set; }
    public PcContentModule? Module { get; internal set; }
    public PcModStoryBook? Story { get; internal set; }

    public void ApplyTo(PcGameData data)
    {
        for (var i = 0; i < data.Actors.Count; i++)
            if (Actors.TryGetValue(data.Actors[i].Id, out var actor)) data.Actors[i] = actor;
        for (var i = 0; i < data.Curves.Count; i++)
            if (Curves.TryGetValue(data.Curves[i].Id, out var curve)) data.Curves[i] = curve;
        for (var i = 0; i < data.Messages.Count; i++)
            if (Messages.TryGetValue(data.Messages[i].Id, out var message)) data.Messages[i] = message;
        if (IntroScript is {} intro) data.Messages.Add(Messages[intro]);
        if (Story is not null)
        {
            data.ModAreas = Story.Maps;
            data.ZoneCast = Story.Cast;
            Story.InstallPatches(data);
            Story.InstallResidents(data);
            Story.InstallHeroes(data);
            Story.InstallGrowth(data);
            PcModCard.Install(data,Story.Cards);
            data.Messages.AddRange(Story.Scripts);
        }
    }
}

public static class PcModFiles
{
    public static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        WriteIndented = true
    };
    public static bool ValidId(string? id) => id is { Length: >= 1 and <= 64 } &&
        id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    public static string FileIn(string root, string relative)
    {
        root = Path.GetFullPath(root);
        if (string.IsNullOrWhiteSpace(relative) || Path.IsPathRooted(relative))
            throw new InvalidDataException("Mod files must use a relative path inside their mod folder.");
        var file = Path.GetFullPath(Path.Combine(root, relative));
        if (!file.StartsWith(root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Mod file leaves its folder: " + relative);
        for (var current = file; current is not null; current = Path.GetDirectoryName(current))
        {
            if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidDataException("Linked mod files/folders are not supported: " + relative);
            if (string.Equals(current, root, StringComparison.OrdinalIgnoreCase)) break;
        }
        return file;
    }

    public static T Read<T>(string root, string file)
    {
        var path = FileIn(root, file);
        if (new FileInfo(path).Length > (typeof(T)==typeof(PcModStory) ? 192 : 4) * 1024 * 1024) throw new InvalidDataException("Mod JSON is too large: " + file);
        try
        {
            return JsonSerializer.Deserialize<T>(File.ReadAllText(path), Json)
                ?? throw new InvalidDataException("Empty mod file: " + file);
        }
        catch (JsonException ex) { throw new InvalidDataException($"Fix {file}: {ex.Message}", ex); }
    }

    public static string? Select(string modsDirectory, string? selected = null, bool disabled = false)
    {
        if (disabled) return null;
        if (selected is null)
        {
            if (!File.Exists(Path.Combine(modsDirectory, "active.json"))) return null;
            selected = Read<Selection>(modsDirectory, "active.json").Mod;
        }
        if (selected is null) return null;
        if (!ValidId(selected)) throw new InvalidDataException("Use a mod folder name containing letters, numbers, - or _.");
        return Path.Combine(modsDirectory, selected);
    }
    public sealed class Selection { public string? Mod { get; set; } }

    public static void CheckDetails(PcModManifest manifest)
    {
        if (manifest.Version is { } version && !System.Text.RegularExpressions.Regex.IsMatch(version, "^[0-9A-Za-z][0-9A-Za-z.+-]{0,31}$"))
            throw new InvalidDataException("Use up to 32 letters, digits, dots, dashes or plus signs for the mod version, such as 1.2.");
        if (manifest.Author is { } author && (author.Length > 80 || author.Any(char.IsControl)))
            throw new InvalidDataException("Use up to 80 characters on one line for the mod author.");
        if (manifest.Description is { } about && (about.Length > 500 || about.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t'))))
            throw new InvalidDataException("Use up to 500 characters for the mod description.");
    }

    public static PcModPackage Prepare(PcGameData data, string directory, Func<string, int, int, byte[]> loadPng,
        PcModAnimation[]? editedMoves = null, PcModStory? editedStory = null, bool loadSamples = false)
    {
        var manifest = Read<PcModManifest>(directory, "mod.json");
        if (manifest.FormatVersion != 1 || !ValidId(manifest.Id) || string.IsNullOrWhiteSpace(manifest.Name) || manifest.Name.Length > 80)
            throw new InvalidDataException("mod.json needs formatVersion 1, a simple id and a name (up to 80 characters).");
        CheckDetails(manifest);
        var stats = Read<PcModStats>(directory, manifest.Stats);
        var dialogue = Read<PcModDialogue>(directory, manifest.Dialogue);
        var sprites = Read<PcModSprites>(directory, manifest.Sprites);
        if (stats.Actors is null || stats.Levels is null || dialogue.Intro is null || dialogue.Replacements is null || sprites.Replacements is null ||
            stats.Actors.Length + stats.Levels.Length > 4096 || dialogue.Replacements.Length > 4096 || dialogue.Intro.Length > 16 || sprites.Replacements.Length > 4096)
            throw new InvalidDataException("Invalid or oversized mod edit list.");
        using var revision = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var file in new[] { "mod.json", manifest.Stats, manifest.Dialogue, manifest.Sprites })
            revision.AppendData(File.ReadAllBytes(FileIn(directory, file)));
        var plan = new PcModPackage { Manifest = manifest, Revision = "",
            Module = manifest.Module is {} module ? PcContentModules.Build(module, data) : null };
        if ((manifest.Characters != null || manifest.Animations != null) &&
            (manifest.Story == null || manifest.Characters == null || manifest.Animations == null))
            throw new InvalidDataException("Story characters need story, characters and animations in mod.json.");
        if (manifest.Story is {} fileName)
        {
            var story = editedStory ?? Read<PcModStory>(directory, fileName);
            plan.Story = PcModStoryBook.Compile(data, story);
            plan.Story.ReadSamples(directory, story.Samples, loadSamples);
            if (manifest.Characters == null && plan.Story.Definitions.Values.SelectMany(steps => steps).Any(step => step.Opponent != null))
                throw new InvalidDataException("Declare characters and animations in mod.json before using opponent.");
            revision.AppendData(JsonSerializer.SerializeToUtf8Bytes(story));
            if (manifest.Characters != null)
                PcModAuthoring.Compile(data, directory, manifest, story, plan.Story, loadPng, revision, editedMoves);
            plan.Story.ValidateCast();
            plan.Story.IndexCombat();
            plan.Story.ValidatePhases(data);
            plan.Story.IndexEncounters(data,story.Encounters);
            plan.Story.IndexDrops(PcModCard.Catalog(data,story.Cards),story.Drops);
        }
        if (plan.Module is {} compiled) revision.AppendData(Encoding.UTF8.GetBytes(compiled.Revision));
        foreach (var edit in stats.Actors)
        {
            if (edit is null || !plan.Actors.TryAdd(edit.Id, data.Actors.SingleOrDefault(a => a.Id == edit.Id)
                    ?? throw new InvalidDataException("Unknown actor id in stats.json: " + edit.Id)))
                throw new InvalidDataException("Duplicate or empty actor edit in stats.json.");
            ValidateStats(edit.Hp, edit.Ki, edit.Bp, edit.Experience, edit.Defense);
            var actor = plan.Actors[edit.Id];
            plan.Actors[edit.Id] = actor with { Hp = edit.Hp ?? actor.Hp, Ki = edit.Ki ?? actor.Ki,
                Bp = edit.Bp ?? actor.Bp, Experience = edit.Experience ?? actor.Experience, Defense = edit.Defense ?? actor.Defense };
        }
        var levelKeys = new HashSet<(int, int)>();
        foreach (var edit in stats.Levels)
        {
            if (edit is null || !levelKeys.Add((edit.Curve, edit.Level))) throw new InvalidDataException("Duplicate or empty level edit in stats.json.");
            ValidateStats(edit.Hp, edit.Ki, edit.Bp, edit.Experience, null);
            if (!plan.Curves.TryGetValue(edit.Curve, out var curve))
            {
                var original = data.Curves.SingleOrDefault(c => c.Id == edit.Curve)
                    ?? throw new InvalidDataException("Unknown curve in stats.json: " + edit.Curve);
                plan.Curves.Add(edit.Curve, curve = original with { Levels = original.Levels.ToArray() });
            }
            var at = Array.FindIndex(curve.Levels, l => l.Level == edit.Level);
            if (at < 0) throw new InvalidDataException($"Unknown level {edit.Level} in curve {edit.Curve}.");
            var level = curve.Levels[at];
            curve.Levels[at] = level with { Hp = edit.Hp ?? level.Hp, Ki = edit.Ki ?? level.Ki,
                Bp = edit.Bp ?? level.Bp, Experience = edit.Experience ?? level.Experience };
        }
        // The campaign already has a dip at curve 6, level 8. Only reject a
        // descending pair when the mod changed one of its XP thresholds.
        foreach (var curve in plan.Curves.Values)
        {
            var original = data.Curves.Single(c => c.Id == curve.Id).Levels;
            for (int i = 1; i < curve.Levels.Length; i++)
            {
                var before = curve.Levels[i - 1]; var after = curve.Levels[i];
                if (before.Experience > after.Experience &&
                    (before.Experience != original[i - 1].Experience || after.Experience != original[i].Experience))
                    throw new InvalidDataException($"Check total XP for curve {curve.Id}, levels {before.Level} and {after.Level}.");
            }
        }
        var pageKeys = new HashSet<(int, int, int)>();
        foreach (var edit in dialogue.Replacements)
        {
            if (edit is null || !pageKeys.Add((edit.Script, edit.Operation, edit.Page)))
                throw new InvalidDataException("Duplicate or empty dialogue replacement.");
            if (!plan.Messages.TryGetValue(edit.Script, out var message))
            {
                var original = data.Messages.SingleOrDefault(m => m.Id == edit.Script)
                    ?? throw new InvalidDataException("Unknown dialogue script: " + edit.Script);
                plan.Messages.Add(edit.Script, message = original with { Operations = original.Operations.ToArray() });
            }
            if ((uint)edit.Operation >= message.Operations.Length || message.Operations[edit.Operation] is not { Kind: "text", Pages: {} pages } ||
                (uint)edit.Page >= pages.Length) throw new InvalidDataException("Dialogue replacement must address an existing text page.");
            var replacements = pages.ToArray();
            replacements[edit.Page] = pages[edit.Page] with { Text = FitPage(edit.Text) };
            message.Operations[edit.Operation] = message.Operations[edit.Operation] with { Pages = replacements };
        }
        if (dialogue.Intro.Length > 0)
        {
            if (!manifest.SkipOpening) throw new InvalidDataException("Intro pages require skipOpening: true in mod.json.");
            var intro = data.Messages.Select(m => m.Id).DefaultIfEmpty(0).Max() + 1;
            plan.IntroScript = intro;
            plan.Messages.Add(intro, new(intro, [new("text", Pages: dialogue.Intro.Select(t => new PcDialoguePage(null, FitPage(t), Family: 3)).ToArray())]));
        }
        foreach (var edit in sprites.Replacements)
        {
            if (edit is null || plan.Images.ContainsKey(edit.Image)) throw new InvalidDataException("Duplicate or empty sprite replacement.");
            var image = data.Images.Concat(plan.Module?.Sprites.Select(s => new PcImage(s.Id, "", s.Width, s.Height, 0, 0, "")) ?? []).SingleOrDefault(i => i.Id == edit.Image)
                ?? throw new InvalidDataException("Unknown image id: " + edit.Image);
            var file = FileIn(directory, edit.File);
            if (!file.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || new FileInfo(file).Length > 16 * 1024 * 1024 ||
                image.Width > 2048 || image.Height > 2048) throw new InvalidDataException("Use a PNG sprite up to 2048 pixels per side and 16 MB.");
            var rgba = loadPng(file, image.Width, image.Height);
            if (rgba.Length != checked(image.Width * image.Height * 4)) throw new InvalidDataException("Incorrect sprite dimensions: " + edit.Image);
            plan.Images.Add(edit.Image, rgba);
            revision.AppendData(Encoding.UTF8.GetBytes(edit.Image));
            revision.AppendData(rgba);
        }
        return CopyRevision(plan, Convert.ToHexString(revision.GetHashAndReset()));
    }
    private static PcModPackage CopyRevision(PcModPackage source, string revision)
    {
        var result = new PcModPackage { Manifest = source.Manifest, Revision = revision, IntroScript = source.IntroScript, Module = source.Module, Story = source.Story };
        foreach (var p in source.Actors) result.Actors.Add(p.Key, p.Value);
        foreach (var p in source.Curves) result.Curves.Add(p.Key, p.Value);
        foreach (var p in source.Messages) result.Messages.Add(p.Key, p.Value);
        foreach (var p in source.Images) result.Images.Add(p.Key, p.Value);
        return result;
    }
    internal static void ValidateStats(int? hp, int? ki, long? bp, int? xp, int? defense)
    {
        if (hp is < 1 or > 65535 || ki is < 0 or > 65535 || bp is < 1 or > 16777215 || xp is < 0 or > 16777215 || defense is < 0 or > 255)
            throw new InvalidDataException("Stats: HP 1..65535, KI 0..65535, BP 1..16777215, XP 0..16777215, defense 0..255.");
        if (hp is null && ki is null && bp is null && xp is null && defense is null) throw new InvalidDataException("A stat edit needs at least one changed value.");
    }
    public static string FitPage(string text)
    {
        if (string.IsNullOrWhiteSpace(text) || text.Length > 200 || text.Any(c => char.IsControl(c) && c is not ('\n' or '\r' or '\t')))
            throw new InvalidDataException("Dialogue pages need readable text (up to 3 lines of 24 characters).");
        // The game font has opening and closing double quotes but no ASCII
        // double quote. Resolve them before wrapping so a partial reveal
        // always uses the same glyph. Keep the project's source text intact.
        if (text.Contains('"'))
        {
            var glyphs = text.ToCharArray();
            for (int i = 0; i < glyphs.Length; i++)
                if (glyphs[i] == '"')
                    glyphs[i] = i == 0 || char.IsWhiteSpace(text[i-1]) || text[i-1] == '-'
                        ? '\u201c' : '\u201d';
            text = new string(glyphs);
        }
        var lines = new List<string>();
        foreach (var paragraph in text.Replace("\r", "").Split('\n'))
        {
            var line = "";
            foreach (var word in paragraph.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
            {
                if (word.Length > 24) throw new InvalidDataException("A dialogue word is longer than 24 characters.");
                if (line.Length + (line.Length > 0 ? 1 : 0) + word.Length > 24) { lines.Add(line); line = ""; }
                line += (line.Length > 0 ? " " : "") + word;
            }
            lines.Add(line);
        }
        if (lines.Count > 3) throw new InvalidDataException("Dialogue does not fit: shorten this page to 3 lines of 24 characters, or add another intro page.");
        return string.Join('\n', lines);
    }
}

public sealed partial class PcContent
{
    private PcGameData? campaignData;
    public PcGameData CampaignData => campaignData ?? Data;
    public PcLoadedMod? Mod { get; private set; }
    public PcModStoryBook? ModStory { get; private set; }
    internal string? BaseStoryIdentity { get; private set; }
    private readonly Dictionary<string, byte[]> modPixels = new(StringComparer.Ordinal);
    public void ApplyMod(string directory, Func<string, int, int, byte[]> loadPng)
    {
        if (Mod is not null) throw new InvalidOperationException("One mod can be loaded at a time. Restart the game to change mods.");
        var plan = PcModFiles.Prepare(Data, directory, loadPng, loadSamples: true);
        campaignData = Data.SnapshotForMods();
        plan.ApplyTo(Data);
        ModStory = plan.Story;
        if (ModStory is not null) BaseStoryIdentity = Identity;
        InstallModule(plan.Module);
        foreach (var pair in plan.Images) modPixels[pair.Key] = pair.Value;
        // Stable across edits to the same mod; different mods cannot load each other's saves.
        Identity = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes("lotss-mod-1:" + Identity + ":" + plan.Manifest.Id)));
        Mod = new(plan.Manifest.Id, plan.Manifest.Name, plan.Revision, plan.Manifest.SkipOpening, plan.IntroScript);
    }
}

public sealed partial class PcSave
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ModRevision { get; set; }
}
