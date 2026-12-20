using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DbzLotss.RemakeRuntime;

// The public authoring format. A level describes a complete encounter, not
// a delta against the previous level. Set Template to -1 for custom move selection.
public sealed record PcModCharacter(string Id, string Name, int Template, string Sheet,
    string[] Poses, PcModRank[] Levels, string? Portrait = null, string Ai = "cycle", int Favorite = 3);
public sealed record PcModRank(int Level, int Hp, int Ki, long Bp, int Defense, int Experience, string Attack, string[]? OtherAttacks = null);
public sealed record PcModAnimation(string Id, PcModKey[] Keys,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Name = null, int DamagePercent = 100, int KiCost = 0);
public sealed record PcModKey(string Pose, int Frames, int X, int Y,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int Shake = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Sound = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] PcModShot? Projectile = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool Impact = false);
public sealed record PcModShot(string Pose, int X, int Y, int ToX, int ToY)
{
    // Optional repeating segment between the attacker's hand and the moving tip.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Trail { get; init; }
}

internal sealed record PcModOpponent(Lazy<PcGameData> View, PcActor Actor, int Encounter,
    PcModSheet Sheet, PcModMove[] Moves, string Ai, byte[]? Portrait, bool Independent, bool CampaignReactions, string FighterId)
{
    internal PcModMove Pick(int turn, int ki, int hp)
    {
        var usable = Moves.Where(m => m.Source.KiCost <= ki);
        return Ai switch
        {
            "strongest" => usable.MaxBy(m => m.Source.DamagePercent)!,
            "desperate" when hp * 3 <= Actor.Hp => usable.MaxBy(m => m.Source.DamagePercent)!,
            "desperate" => usable.MinBy(m => m.Source.KiCost)!,
            _ => Enumerable.Range(0, Moves.Length).Select(i => Moves[(turn + i) % Moves.Length])
                .First(m => m.Source.KiCost <= ki)
        };
    }
}
internal sealed record PcModMove(PcModAnimation Source, PcSkillClip Clip);
internal sealed record PcModSheet(PcImage[] Images, Lazy<byte[]>[] Pixels)
{
    internal const int Size = 64;
    internal int Index(string name)
    {
        int i = Array.FindIndex(Images, image => image.Id == name);
        return i >= 0 ? i : throw new InvalidDataException("Unknown sheet pose: " + name);
    }
}

internal static class PcModAuthoring
{
    internal static void Compile(PcGameData data, string root, PcModManifest manifest, PcModStory story,
        PcModStoryBook book, Func<string, int, int, byte[]> loadPng, IncrementalHash revision, PcModAnimation[]? editedMoves = null)
    {
        var characters = PcModFiles.Read<PcModCharacter[]>(root, manifest.Characters!);
        var animations = editedMoves ?? PcModFiles.Read<PcModAnimation[]>(root, manifest.Animations!);
        if (characters.Length is < 1 or > 256 || animations.Length is < 1 or > 512)
            throw new InvalidDataException("Use 1..256 characters and 1..512 animations.");
        revision.AppendData(JsonSerializer.SerializeToUtf8Bytes(characters));
        revision.AppendData(JsonSerializer.SerializeToUtf8Bytes(animations));
        var moves = new Dictionary<string, PcModAnimation>();
        foreach (var move in animations)
            if (move == null || !PcModFiles.ValidId(move.Id) || !moves.TryAdd(move.Id, move) ||
                move.Name != null && (string.IsNullOrWhiteSpace(move.Name) || move.Name.Length > 16 ||
                    move.Name.Any(c => !char.IsAsciiLetterOrDigit(c) && c != ' ')) ||
                move.DamagePercent is < 1 or > 500 || move.KiCost is < 0 or > 999 ||
                move.Keys is not { Length: >= 1 and <= 128 })
                throw new InvalidDataException("Animations need damage 1..500%, KI 0..999, unique IDs, 1..128 keys and optional names of up to 16 letters/digits/spaces.");
        var cast = new Dictionary<string, Dictionary<int, PcModOpponent>>();
        var groups = PcModStoryBook.AvailableEncounters(data).ToDictionary(e => e.Id);
        int totalFrames = 0;
        foreach (var actor in characters)
        {
            var ranks = new Dictionary<int, PcModOpponent>();
            if (actor == null || !PcModFiles.ValidId(actor.Id) || !cast.TryAdd(actor.Id, ranks) ||
                string.IsNullOrWhiteSpace(actor.Name) || actor.Name.Length > 7 ||
                actor.Name.Any(c => !char.IsAsciiLetterOrDigit(c) && c != ' ') ||
                actor.Levels is not { Length: >= 1 and <= 99 })
                throw new InvalidDataException("Use unique character IDs, names of 1..7 letters/digits/spaces and 1..99 levels.");
            bool independent = actor.Template == -1;
            if (actor.Ai is not ("cycle" or "strongest" or "desperate") || actor.Favorite is < 0 or > 7)
                throw new InvalidDataException("Choose cycle, strongest or desperate AI and a favorite card 0..7.");
            // The generic field battle supplies a valid card/graphics slot only.
            // Never add a raw character ID to the fixed campaign arrays.
            if (!groups.TryGetValue(independent ? 0 : actor.Template, out var group) || group.Slots.Count(id => id.HasValue) != 1)
                throw new InvalidDataException(actor.Id + " needs a single-enemy field encounter as its template.");
            var model = data.Actor(group.Slots.Single(id => id.HasValue)!.Value);
            var sheet = ReadSheet(actor, root, loadPng, revision);
            // A stock body can use the full set of hit, launch and recovery
            // poses in the battle movies. Editing idle opts into sheet reactions.
            bool campaignReactions = independent && MatchesBody(data, model.Id, sheet);
            byte[]? portrait = null;
            if (actor.Portrait != null)
            {
                string file = PcModFiles.FileIn(root, actor.Portrait);
                if (!file.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || new FileInfo(file).Length > 16777216)
                    throw new InvalidDataException("Use a 32 x 32 PNG portrait.");
                portrait = loadPng(file, 32, 32);
                if (portrait.Length != 4096) throw new InvalidDataException("Expected 32 x 32 portrait.");
                revision.AppendData(portrait);
            }
            if (independent && portrait == null) throw new InvalidDataException("Independent fighters need a portrait.");
            var clips = new Dictionary<string, PcModMove>();
            foreach (var row in actor.Levels)
            {
                if (row == null || row.Level is < 1 or > 99 || ranks.ContainsKey(row.Level) ||
                    row.Attack == null || !moves.TryGetValue(row.Attack, out var move))
                    throw new InvalidDataException("Check level number and attack in " + actor.Id);
                if(row.Bp>999999999)throw new InvalidDataException("Maximum fighter BP is 999999999.");
                PcModFiles.ValidateStats(row.Hp, row.Ki, Math.Min(row.Bp,0xFFFFFF), row.Experience, row.Defense);
                string[] ids = [row.Attack, .. row.OtherAttacks ?? []];
                if (ids.Length > 16 || ids.Distinct().Count() != ids.Length)
                    throw new InvalidDataException("Use 1..16 distinct attacks.");
                foreach (var id in ids)
                {
                    if (id == null || !moves.TryGetValue(id, out var source))
                        throw new InvalidDataException("Missing move for " + actor.Id);
                    if (!clips.ContainsKey(id)) clips.Add(id, new(source, PcModMotion.Build(sheet, source, ref totalFrames)));
                }
                var actions = ids.Select(id => clips[id]).ToArray();
                if (actions.All(m => m.Source.KiCost > 0))
                    throw new InvalidDataException($"{actor.Id} needs one free attack for when KI runs out.");
                var enemy = model with { Name = actor.Name, Level = row.Level, Hp = row.Hp, Ki = row.Ki,
                    Favorite = independent ? actor.Favorite : model.Favorite,
                    Bp = row.Bp, Defense = row.Defense, Experience = row.Experience };
                ranks.Add(row.Level, new(new(() => data.WithOpponent(enemy)), enemy, group.Id, sheet, actions,
                    actor.Ai, portrait, independent, campaignReactions, actor.Id));
            }
        }
        book.Cast = cast;
        foreach (var (id, steps) in book.Definitions) Bind(id, steps);

        void Bind(string id, PcModStoryStep[] steps)
        {
            for (int i = 0; i < steps.Length; i++)
            {
                if (steps[i].Boss?.Opening!=null)continue;
                if (steps[i].Opponent is not {} name) continue;
                if (!cast.TryGetValue(name, out var ranks) ||
                    !ranks.TryGetValue(steps[i].Level ?? ranks.Keys.Min(), out var opponent))
                    throw new InvalidDataException($"Unknown opponent or level for {name} in {id}, step {i + 1}.");
                book.Opponents.Add((id, i), opponent);
                book.Events[id][i].Encounter = opponent.Encounter;
            }
        }
    }

    private static bool MatchesBody(PcGameData data, int id, PcModSheet sheet)
    {
        if (data.BattleUi == null) return false;
        const int size = PcModSheet.Size;
        var body = data.BattleUi.PlanningActors[id];
        if (body.Width > size || body.Height > size) return false;
        var expected = new byte[size*size*4];
        int x = size/2 - body.Width/2, y = size/2 - body.Height/2;
        for (int row = 0; row < body.Height; row++)
            body.Pixels.AsSpan(row*body.Width*4,body.Width*4).CopyTo(expected.AsSpan(((y+row)*size+x)*4));
        return expected.AsSpan().SequenceEqual(sheet.Pixels[sheet.Index("idle")].Value);
    }

    internal static PcModSheet ReadSheet(PcModCharacter actor, string root,
        Func<string, int, int, byte[]> loadPng, IncrementalHash revision)
    {
        const int size = PcModSheet.Size;
        if (actor.Poses is not { Length: >= 1 and <= 32 } || actor.Poses.Any(p => !PcModFiles.ValidId(p)) ||
            actor.Poses.Distinct().Count() != actor.Poses.Length || !actor.Poses.Contains("idle"))
            throw new InvalidDataException(actor.Id + " needs 1..32 unique pose names including idle.");
        var file = PcModFiles.FileIn(root, actor.Sheet);
        if (!file.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || new FileInfo(file).Length > 16 * 1024 * 1024)
            throw new InvalidDataException("Use a PNG sheet up to 16 MB.");
        var width = actor.Poses.Length * size;
        var pixels = loadPng(file, width, size);
        if (pixels.Length != width * size * 4) throw new InvalidDataException("Incorrect sheet dimensions: " + actor.Sheet);
        revision.AppendData(pixels);
        var source = new Dictionary<string, byte[]>();
        var images = actor.Poses.Select((name, column) =>
        {
            var cell = new byte[size * size * 4];
            for (int y = 0; y < size; y++)
                Buffer.BlockCopy(pixels, (y * width + column * size) * 4, cell, y * size * 4, size * 4);
            var colors = new HashSet<uint>();
            foreach (uint color in System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(cell))
                colors.Add(color);
            if (colors.Count > 256)
                throw new InvalidDataException($"Use at most 256 colors including transparency in {actor.Sheet}, pose {name}.");
            source.Add(name, cell);
            return new PcImage(name, "", size, size, size / 2, size / 2, Convert.ToHexString(SHA256.HashData(cell)));
        }).ToArray();
        return new(images, PcContent.CompileSheet(images, source));
    }
}

public sealed partial class PcSession
{
    internal PcModOpponent? ModOpponent => State.ModEvent is { ChangedRoster:false } e && e.Id != null
        ? Content.ModStory?.Opponents.GetValueOrDefault((e.Id, e.Step)) : null;
}
