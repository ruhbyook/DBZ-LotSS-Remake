namespace DbzLotss.RemakeRuntime;

public sealed record PcModDropItem(int Item, int Chance);
public sealed record PcModDropRule(int? Actor, string? Fighter, PcModDropItem[] Items)
{
    public const int Limit = 6;

    // Normal inventory cards. Exclude progress flags, quest objects and unused actions.
    public static bool CanDrop(int id) => id is >= 0 and <= 22 or 25 or 28 or 29 || PcModCard.Custom(id);

    public static IEnumerable<PcActor> Enemies(PcGameData data)
    {
        var regular = PcModStoryBook.AvailableEncounters(data).SelectMany(g => g.Slots.OfType<int>()).ToHashSet();
        // These bosses also settle through CompleteVictory's ordinary reward path.
        return data.Actors.Where(a => regular.Contains(a.Id) ||
            a.Id is 2 or 14 or 15 or 24 or 27 or 30 or 31 or 37 or 40 or 43 or 46 or 49 or 96 or 98 or 99 or 103);
    }

    public int? Pick(int roll)
    {
        foreach (var item in Items)
            if ((roll -= item.Chance) < 0) return item.Item;
        return null;
    }
}

public sealed partial class PcModStoryBook
{
    private PcModDropRule[] dropRules = [];

    internal void IndexDrops(PcGameData data,PcModDropRule[]? rules)
    {
        if (rules == null) return;
        ValidateDrops(data,rules);
        dropRules = rules;
    }

    internal void ValidateDrops(PcGameData data,PcModDropRule[] rules)
    {
        var seen = new HashSet<(int?,string?)>();
        var actors = PcModDropRule.Enemies(data).Select(a => a.Id).ToHashSet();
        foreach (var rule in rules)
        {
            if (rule == null || !(rule.Actor is int actor && rule.Fighter == null && actors.Contains(actor) ||
                rule.Actor == null && rule.Fighter is {} id && Cast.ContainsKey(id)) ||
                !seen.Add((rule.Actor,rule.Fighter)))
                throw new InvalidDataException("Choose a valid enemy only once in Item drops.");
            if (rule.Items is not { Length: <= PcModDropRule.Limit } ||
                rule.Items.Any(i => i == null || !PcModDropRule.CanDrop(i.Item) ||
                    !data.Items.Any(item => item.Id == i.Item) || i.Chance is < 1 or > 100) ||
                rule.Items.DistinctBy(i => i.Item).Count() != rule.Items.Length || rule.Items.Sum(i => i.Chance) > 100)
                throw new InvalidDataException("Use different item cards with chances that add up to 100% or less.");
        }
    }

    internal PcModDropRule[]? RulesFor(PcSave state,PcBattleState battle)
    {
        if (dropRules.Length == 0) return null;
        var keys = battle.Enemies.Select(enemy => DropKey(state,enemy)).ToHashSet();
        var rules = dropRules.Where(r => keys.Contains((r.Actor,r.Fighter))).ToArray();
        return rules.Length == 0 ? null : rules;
    }

    private (int? Actor,string? Fighter) DropKey(PcSave state,PcFighter enemy)
    {
        string? scripted = state.ModEvent is { Id: {} key, ChangedRoster:false } e && Definitions.TryGetValue(key,out var steps) &&
            (uint)e.Step < steps.Length ? steps[e.Step].Opponent : null;
        var fighter = enemy.ZoneEnemy ?? scripted;
        return fighter == null ? (enemy.BodyChangeOrigin ?? enemy.Id,null) : (null,fighter);
    }

    internal int[] RollDrops(PcSave state,PcBattleState battle,PcModDropRule[] rules)
    {
        var cards = new List<int>();
        foreach (var enemy in battle.Enemies)
        {
            var key = DropKey(state,enemy);
            var rule = rules.FirstOrDefault(r => (r.Actor,r.Fighter) == key);
            if (rule == null) continue;
            if (enemy.Unavailable || enemy.Hp > 0) continue;
            // Each physical slot has a distinct roll, reproducible during receipt
            // validation without consuming or changing the combat RNG.
            uint value = unchecked(((uint)state.AttackRandom << 16 | state.DefenseRandom) +
                0x9E3779B9u * (uint)(enemy.FormationSlot+1));
            value = unchecked((value ^ (value >> 16)) * 0x85EBCA6Bu);
            value = unchecked((value ^ (value >> 13)) * 0xC2B2AE35u);
            value ^= value >> 16;
            if (rule.Pick((int)((ulong)value*100 >> 32)) is int item) cards.Add(item);
        }
        return cards.ToArray();
    }
}
