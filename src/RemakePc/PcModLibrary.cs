using System.IO.Compression;
using System.Text.Json;
using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

// Install only data files into a new directory. Neither an archive nor an
// editor save is allowed to replace a working mod before validation.
internal sealed partial class PcModLibrary(string root, PcGameData campaign)
{
    internal sealed record Entry(string Folder, string Name, string Id)
    {
        internal string? Version { get; init; }
        internal string? Author { get; init; }
        internal string? Description { get; init; }
        // "v1.2   /   by Ana" for lists, or empty.
        internal string Credits => string.Join("   /   ", new[]
        {
            Version is null ? null : Version.StartsWith('v') || Version.StartsWith('V') ? Version : "v" + Version,
            Author is null ? null : "by " + Author
        }.OfType<string>());
        public override string ToString() => Name;
    }
    internal IEnumerable<Entry> List()
    {
        Directory.CreateDirectory(root);
        return Installed(root);
    }

    // The launcher needs only manifests. Defer the content pack until a game is chosen.
    internal static IEnumerable<Entry> Installed(string directory)
    {
        if (!Directory.Exists(directory)) yield break;
        foreach (var dir in Directory.EnumerateDirectories(directory).Order())
        {
            var name = Path.GetFileName(dir);
            if (!PcModFiles.ValidId(name) || !File.Exists(Path.Combine(dir,"mod.json"))) continue;
            PcModManifest? manifest;
            try { manifest = PcModFiles.Read<PcModManifest>(dir,"mod.json"); }
            catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { manifest = null; }
            yield return new(name, manifest?.Name ?? "Invalid mod.json", manifest?.Id ?? "")
                { Version = manifest?.Version, Author = manifest?.Author, Description = manifest?.Description };
        }
    }

    internal string? DefaultFolder => Path.GetFileName(PcModFiles.Select(root));
    internal string DirectoryFor(string folder) => PcModFiles.Select(root, folder)!;
    internal PcModPackage Validate(string dir) => PcModFiles.Prepare(campaign, dir, PcModTools.ReadPng);

    internal void SaveMoves(string dir, string file, PcModAnimation[] moves, bool validateOnly = false)
    {
        var plan = PcModFiles.Prepare(campaign, dir, PcModTools.ReadPng, editedMoves: moves);
        if (plan.Manifest.Animations != file) throw new InvalidDataException("Reopen the mod after changing its manifest.");
        StoreEdit(dir,file,moves,validateOnly);
    }

    internal void SaveStory(string dir, string file, PcModStory story, bool validateOnly = false)
    {
        var plan = PcModFiles.Prepare(campaign, dir, PcModTools.ReadPng, editedStory: story);
        if (plan.Manifest.Story != file) throw new InvalidDataException("Reopen the mod after changing its manifest.");
        StoreEdit(dir,file,story,validateOnly);
    }

    internal void Activate(string? folder)
    {
        if (folder != null) Validate(DirectoryFor(folder));
        Directory.CreateDirectory(root);
        Write(Path.Combine(root,"active.json"), new PcModFiles.Selection { Mod = folder });
    }

    internal static void Write<T>(string file, T document)
    {
        var temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(document, PcModFiles.Json) + "\n");
            int limit = document is PcModStory ? 192 : 4;
            if (new FileInfo(temp).Length > limit * 1024 * 1024)
                throw new InvalidDataException($"This mod file exceeds the {limit} MB limit. Reduce the edits before saving.");
            File.Move(temp, file, overwrite: true);
        }
        finally { File.Delete(temp); }
    }

    internal string Install(string archive) => Install(archive, null)!;

    // A ZIP whose ID is installed replaces that mod only when replace agrees.
    // The folder and ID stay, so its saves and default choice carry over.
    // With update, the ZIP must hold that installed folder's mod.
    internal string? Install(string archive, Func<Entry, PcModManifest, bool>? replace, string? update = null)
    {
        Directory.CreateDirectory(root);
        string staging = Path.Combine(root, ".install-" + Guid.NewGuid().ToString("N"));
        using var zip = ZipFile.OpenRead(archive);
        if (zip.Entries.Count is 0 or > 4096) throw new InvalidDataException("Expected 1 to 4096 files.");
        var files = zip.Entries.Where(e => !e.FullName.EndsWith('/')).ToArray();
        var roots = files.Where(e => e.FullName.Split('/').Last() == "mod.json").ToArray();
        if (roots.Length != 1) throw new InvalidDataException("Choose a ZIP containing one mod.json.");
        var prefix = roots[0].FullName[..^8];
        Directory.CreateDirectory(staging);
        try
        {
            long remaining = 512L * 1024 * 1024;
            foreach (var entry in files)
            {
                string name = entry.FullName;
                if (!name.StartsWith(prefix, StringComparison.Ordinal) || name.Split('/').Any(s =>
                    s is "" or "." or ".." || s.EndsWith('.') || s.EndsWith(' ') ||
                    s.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                    System.Text.RegularExpressions.Regex.IsMatch(s, @"^(CON|PRN|AUX|NUL|COM\d|LPT\d)(\.|$)",
                        System.Text.RegularExpressions.RegexOptions.IgnoreCase)))
                    throw new InvalidDataException("Invalid package path: " + name);
                if (Path.GetExtension(name).ToLowerInvariant() is not (".json" or ".png" or ".wav" or ".txt" or ".cs"))
                    throw new InvalidDataException("Only JSON, PNG, WAV, TXT and C# source files are allowed.");
                if (entry.Length > 192 * 1024 * 1024 || (remaining -= entry.Length) < 0)
                    throw new InvalidDataException("Use files up to 192 MB and packages up to 512 MB unpacked.");
                var target = Path.GetFullPath(Path.Combine(staging, name[prefix.Length..]));
                if (!target.StartsWith(staging + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Invalid mod folder.");
                Directory.CreateDirectory(Path.GetDirectoryName(target)!);
                using var input = entry.Open();
                using var output = new FileStream(target, FileMode.CreateNew);
                var bytes = new byte[(int)entry.Length];
                input.ReadExactly(bytes);
                if (input.ReadByte() != -1) throw new InvalidDataException("Incorrect file length.");
                output.Write(bytes);
            }
            var manifest = Validate(staging).Manifest;
            var id = manifest.Id;
            var entries = List().ToArray();
            var installed = entries.FirstOrDefault(e => e.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
            if (update != null && installed?.Folder != update)
                throw new InvalidDataException($"This ZIP holds {manifest.Name} (ID {id}), not " +
                    (entries.FirstOrDefault(e => e.Folder == update) is { } chosen ? $"{chosen.Name} (ID {chosen.Id})." : "this project.") +
                    " Use Install ZIP to add it as another mod.");
            if (installed != null)
            {
                if (replace == null)
                    throw new InvalidDataException("This mod ID is already installed. Choose a unique ID to keep saves separate.");
                // Saves are keyed by the exact ID, so a change of case would orphan them.
                if (installed.Id != id)
                    throw new InvalidDataException($"This ZIP uses the ID {id}, but the installed mod uses {installed.Id}. Saves need the exact ID.");
                if (!replace(installed, manifest)) return null;
                Replace(installed.Folder, staging);
                return installed.Folder;
            }
            // The folder is a launch option. The manifest ID owns the saves.
            // QA262's Beacon used the folder now occupied by The Signal.
            string folder = id;
            for (int n = 2; Path.Exists(DirectoryFor(folder)); n++)
            {
                string suffix = "-" + n;
                folder = id[..Math.Min(id.Length, 64 - suffix.Length)] + suffix;
            }
            Directory.Move(staging, DirectoryFor(folder));
            return folder;
        }
        finally
        {
            if (Directory.Exists(staging)) Directory.Delete(staging, true);
        }
    }

    // Studio checks replace both so they never touch the Recycle Bin or real saves.
    // The shell asks before deleting anything that cannot go to the Recycle Bin.
    internal Action<string> Discard { get; set; } = path => Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(path,
        Microsoft.VisualBasic.FileIO.UIOption.AllDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
    internal string SavesRoot { get; set; } = PcPlayerSaveStore.DefaultDirectory;

    private void Replace(string folder, string staging)
    {
        var dir = DirectoryFor(folder);
        // Not a valid ID, so a copy restored from the Recycle Bin stays out of mod lists.
        var old = Path.Combine(root, $"{folder} (before update {DateTime.Now:yyyy-MM-dd HHmmss})");
        Directory.Move(dir, old);
        try { Directory.Move(staging, dir); }
        catch { Directory.Move(old, dir); throw; }
        Forget(dir, keepBackups: true);
        try { Discard(old); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or OperationCanceledException) { }
    }

    // The folder goes to the Recycle Bin. Saves stay unless asked, so
    // reinstalling the same ID continues them.
    internal void Delete(string folder, bool saves)
    {
        var dir = DirectoryFor(folder);
        string? id = null;
        try { id = PcModFiles.Read<PcModManifest>(dir, "mod.json").Id; }
        catch (Exception ex) when (ex is IOException or InvalidDataException or UnauthorizedAccessException) { }
        string? active = null;
        try { active = DefaultFolder; }
        catch (InvalidDataException) { }
        Discard(dir);
        // Startup would otherwise look for the missing folder.
        if (string.Equals(active, folder, StringComparison.OrdinalIgnoreCase)) Activate(null);
        Forget(dir, keepBackups: false);
        if (!saves || id == null || !PcModFiles.ValidId(id) || List().Any(e => e.Id.Equals(id, StringComparison.OrdinalIgnoreCase))) return;
        foreach (var path in new[] { PcModTools.SaveDirectory(id, false, SavesRoot), PcModTools.SaveDirectory(id, true, SavesRoot) })
            if (Directory.Exists(path)) Discard(path);
    }

    // The ID stays, because it owns the saves.
    internal void Describe(string dir, string name, string? version, string? author, string? description)
    {
        static string? Blank(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
        var manifest = PcModFiles.Read<PcModManifest>(dir, "mod.json");
        manifest.Name = name.Trim();
        if (manifest.Name.Length is 0 or > 80) throw new InvalidDataException("Enter a project name of up to 80 characters.");
        manifest.Version = Blank(version);
        manifest.Author = Blank(author);
        manifest.Description = Blank(description)?.ReplaceLineEndings("\n");
        PcModFiles.CheckDetails(manifest);
        Write(Path.Combine(dir, "mod.json"), manifest);
    }
}
