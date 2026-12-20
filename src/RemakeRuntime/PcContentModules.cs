using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Content;

namespace DbzLotss.RemakeRuntime;

// Register compiled C# modules here. Folder mods select one by its string id.
// This is an additive bridge to RemakeCore.Content, not a rewrite of SNES ids.
public static class PcContentModules
{
    public static PcContentModule Build(string id, PcGameData data)
    {
        IPcContentModule author = id switch
        {
            "training-beacon" => new Examples.TrainingBeacon(),
            _ => throw new InvalidDataException("Unknown compiled content module: " + id)
        };
        var builder = new PcContentModuleBuilder(id);
        author.Register(builder);
        return builder.Build(data);
    }
}

public interface IPcContentModule
{
    void Register(PcContentModuleBuilder content);
}

public sealed record PcModuleAttack(string Id, string Name, int KiCost, int Damage,
    int KiDrain = 0, bool Projectile = false);
public sealed record PcModuleCharacter(string Id, string Name, int Hp, int Ki,
    string Sprite, string[] Attacks);
public sealed record PcModuleQuest(string Id, string Name, string Enemy, string BeaconSprite,
    int RewardZeni, string[] Introduction, string Reminder, string Victory, string Completed);
public sealed record PcModuleSprite(string Id, int Width, int Height, byte[] Pixels);
public sealed record PcModuleNpc(PcNpcPlacement Placement, string Quest, bool IsEnemy);

public sealed class PcContentModule
{
    public required string Id { get; init; }
    public required ContentPack BattlePack { get; init; }
    public required PcModuleCharacter Player { get; init; }
    public required IReadOnlyDictionary<string, PcModuleAttack> Attacks { get; init; }
    public required IReadOnlyDictionary<string, PcModuleCharacter> Enemies { get; init; }
    public required IReadOnlyDictionary<string, PcModuleQuest> Quests { get; init; }
    public required PcModuleSprite[] Sprites { get; init; }
    public required PcModuleNpc[] Npcs { get; init; }
    public required int Map { get; init; }
    public int SafeRadius { get; init; }
    public string Revision => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(new { Id, BattlePack, Player, Attacks, Enemies, Quests, Sprites, Npcs, Map, SafeRadius })));
}

// The author-facing API keeps numeric campaign ids and save plumbing out of modules.
// Stats are for repeatable training duels; they never overwrite earned party stats.
public sealed class PcContentModuleBuilder(string id)
{
    private readonly Dictionary<string, PcModuleAttack> attacks = new(StringComparer.Ordinal);
    private readonly Dictionary<string, PcModuleCharacter> enemies = new(StringComparer.Ordinal);
    private readonly Dictionary<string, PcModuleQuest> quests = new(StringComparer.Ordinal);
    private readonly Dictionary<string, PcModuleSprite> sprites = new(StringComparer.Ordinal);
    private PcModuleCharacter? player;
    private int safeRadius;

    public void KeepStartingAreaSafe(int radius)
    {
        if (radius is < 0 or > 256) throw new ArgumentOutOfRangeException(nameof(radius));
        safeRadius = radius;
    }

    public void AddAttack(PcModuleAttack attack) => Add(attacks, attack.Id, attack);
    public void AddEnemy(PcModuleCharacter enemy) => Add(enemies, enemy.Id, enemy);
    public void AddQuest(PcModuleQuest quest) => Add(quests, quest.Id, quest);
    public void SetTrainingPlayer(PcModuleCharacter character)
    {
        if (player is not null) throw new InvalidDataException("Set the training player once.");
        player = character;
    }
    public void AddSprite(string imageId, string[] rows, IReadOnlyDictionary<char, uint> palette)
    {
        if (rows.Length is < 1 or > 64 || rows[0].Length is < 1 or > 64 || rows.Any(r => r.Length != rows[0].Length))
            throw new InvalidDataException("Module sprite rows must have equal width, up to 64 x 64.");
        var rgba = new byte[rows.Length * rows[0].Length * 4];
        for (var y = 0; y < rows.Length; y++)
        for (var x = 0; x < rows[0].Length; x++)
        {
            if (!palette.TryGetValue(rows[y][x], out var color)) throw new InvalidDataException("Unknown sprite palette character.");
            var at = (y * rows[0].Length + x) * 4;
            rgba[at] = (byte)(color >> 24); rgba[at + 1] = (byte)(color >> 16);
            rgba[at + 2] = (byte)(color >> 8); rgba[at + 3] = (byte)color;
        }
        Add(sprites, imageId, new(imageId, rows[0].Length, rows.Length, rgba));
    }
    private static void Add<T>(Dictionary<string, T> entries, string key, T value)
    {
        if (string.IsNullOrWhiteSpace(key) || key.Length > 80 || !entries.TryAdd(key, value))
            throw new InvalidDataException("Missing or duplicate module id: " + key);
    }

    public PcContentModule Build(PcGameData data)
    {
        if (player is null || quests.Count is < 1 or > 8 || enemies.Count is < 1 or > 32 || attacks.Count is < 1 or > 32)
            throw new InvalidDataException("A module needs a player, attacks, enemies and 1..8 quests.");
        if (sprites.Keys.Any(key => data.Images.Any(image => image.Id == key)))
            throw new InvalidDataException("New module sprites must have new image ids.");
        foreach (var attack in attacks.Values)
        {
            Name(attack.Name, 14);
            if (attack.KiCost is < 0 or > 255 || attack.Damage is < 1 or > 999 || attack.KiDrain is < 0 or > 255)
                throw new InvalidDataException("Invalid attack cost, damage or KI drain: " + attack.Id);
        }
        foreach (var actor in enemies.Values.Append(player))
        {
            Name(actor.Name, 12);
            if (actor.Hp is < 1 or > 9999 || actor.Ki is < 0 or > 255 || actor.Attacks is not { Length: >= 1 and <= 6 } ||
                actor.Attacks.Distinct().Count() != actor.Attacks.Length || actor.Attacks.Any(a => !attacks.ContainsKey(a)) ||
                !actor.Attacks.Any(a => attacks[a].KiCost == 0) ||
                !sprites.ContainsKey(actor.Sprite) && !data.Images.Any(i => i.Id == actor.Sprite))
                throw new InvalidDataException("Invalid stats, sprite or attacks (include a free move): " + actor.Id);
        }
        if (enemies.ContainsKey(player.Id)) throw new InvalidDataException("Player and enemy ids must differ.");
        foreach (var quest in quests.Values)
        {
            Name(quest.Name, 24);
            if (!enemies.ContainsKey(quest.Enemy) || !sprites.ContainsKey(quest.BeaconSprite) || quest.RewardZeni is < 0 or > 999 ||
                quest.Introduction is not { Length: >= 1 and <= 8 }) throw new InvalidDataException("Invalid quest: " + quest.Id);
            foreach (var page in quest.Introduction.Concat([quest.Reminder, quest.Victory, quest.Completed])) PcModFiles.FitPage(page);
        }
        var pack = CreateBattlePack();
        // Force core reference/action validation now, before the loader mutates game data.
        foreach (var enemy in enemies.Values) _ = ContentBattleSession.FromPack(pack, [player.Id], [enemy.Id]);
        var map = data.Map(data.InitialSpawn.Map);
        var placements = PlaceNpcs(map, data.InitialSpawn);
        return new() { Id = id, Player = player, BattlePack = pack, Attacks = attacks,
            Enemies = enemies, Quests = quests, Sprites = sprites.Values.ToArray(), Npcs = placements, Map = map.Id, SafeRadius = safeRadius };
    }
    private static void Name(string name, int maximum)
    {
        if (string.IsNullOrWhiteSpace(name) || name.Length > maximum || name.Any(c => c < 32 || c > 126))
            throw new InvalidDataException("Use a short printable name for module content.");
    }
    private ContentPack CreateBattlePack()
    {
        var pack = new ContentPack { Metadata = new() { PackId = id, Name = id, Version = "1.0.0", License = "MIT" } };
        foreach (var move in attacks.Values)
        {
            var effect = move.Id + ".effect";
            pack.Actions.Add(new() { Id = move.Id, Type = move.Projectile ? "energy" : "physical", Target = "opponent",
                KiCost = move.KiCost, SelectorMetadata = 1, DamageScale = 1, EffectRefs = [effect] });
            var operations = new List<EffectOperation> { new() { Op = "modifyHp", Target = "target", Amount = -move.Damage } };
            if (move.KiCost > 0) operations.Insert(0, new() { Op = "modifyKi", Target = "self", Amount = -move.KiCost });
            if (move.KiDrain > 0) operations.Add(new() { Op = "modifyKi", Target = "target", Amount = -move.KiDrain });
            pack.Effects.Add(new() { Id = effect, Kind = "damage", Operations = operations });
        }
        foreach (var actor in enemies.Values.Append(player!))
        {
            var card = actor.Id + ".card";
            pack.Cards.Add(new() { Id = card, Rank = 1, Suit = "training", BattlePower = 100, ActionRefs = actor.Attacks.ToList() });
            pack.Characters.Add(new() { Id = actor.Id, Role = actor == player ? "playable" : "enemy",
                Stats = new() { Hp = actor.Hp, Ki = actor.Ki, Attack = 10, Defense = 10, Speed = 10 },
                CardRefs = [card], ActionRefs = actor.Attacks.ToList() });
        }
        return pack;
    }
    private PcModuleNpc[] PlaceNpcs(PcMap map, PcSpawn spawn)
    {
        // Use the same directional terrain probes as walking. A walkable tile
        // alone is insufficient: the player's body can still hit a tree/shore.
        var open = new Queue<(int X, int Y)>();
        var visited = new HashSet<(int X, int Y)> { (spawn.X, spawn.Y) };
        var candidates = new List<(int X, int Y)>();
        open.Enqueue((spawn.X, spawn.Y));
        while (open.TryDequeue(out var point))
        {
            if (Math.Abs(point.X - spawn.X) + Math.Abs(point.Y - spawn.Y) >= 24 &&
                point.X % 8 == spawn.X % 8 && point.Y % 8 == spawn.Y % 8) candidates.Add(point);
            foreach (var step in new[] { (X: -1, Y: 0, Direction: 2), (X: 1, Y: 0, Direction: 3), (X: 0, Y: -1, Direction: 1), (X: 0, Y: 1, Direction: 0) })
            {
                var next = (X: point.X + step.X, Y: point.Y + step.Y);
                var (x, y) = next;
                if (Math.Abs(x - spawn.X) > 96 || Math.Abs(y - spawn.Y) > 96 || x < 16 || y < 16 || x >= map.Width - 16 || y >= map.Height - 16 ||
                    !PcFieldTerrain.CanWalk(map, point.X, point.Y, step.Direction) ||
                    map.Warps.Any(w => Math.Abs(w.X - x) < 8 && Math.Abs(w.Y - y) < 8) || !visited.Add(next)) continue;
                open.Enqueue(next);
            }
        }
        var result = new List<PcModuleNpc>();
        foreach (var quest in quests.Values)
        foreach (var enemy in new[] { false, true })
        {
            var point = candidates.FirstOrDefault(p => visited.Contains((p.X, p.Y + 16)) &&
                result.All(n => Math.Abs(n.Placement.X - p.X) + Math.Abs(n.Placement.Y - p.Y) >= 32));
            if (point == default) throw new InvalidDataException($"No reachable clearing for module NPC {result.Count + 1}; {visited.Count} reachable positions, {candidates.Count} candidates.");
            var image = enemy ? enemies[quest.Enemy].Sprite : quest.BeaconSprite;
            result.Add(new(new(10000 + result.Count, 0, point.X, point.Y, 6, 8, null, null, null, image), quest.Id, enemy));
        }
        return result.ToArray();
    }

}

public sealed partial class PcContent
{
    public PcContentModule? Module { get; private set; }
    private readonly Dictionary<string, PcImage> moduleImages = new(StringComparer.Ordinal);
    public IEnumerable<PcImage> AllImages => Data.Images.Concat(moduleImages.Values);
    private void InstallModule(PcContentModule? module)
    {
        Module = module;
        if (module is null) return;
        foreach (var sprite in module.Sprites)
        {
            var hash = Convert.ToHexString(SHA256.HashData(sprite.Pixels));
            moduleImages.Add(sprite.Id, new(sprite.Id, "module/" + sprite.Id, sprite.Width, sprite.Height,
                sprite.Width / 2, sprite.Height - 1, hash));
            modPixels[sprite.Id] = sprite.Pixels;
        }
    }
}
