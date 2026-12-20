namespace DbzLotss.RemakeRuntime;

public sealed partial class PcModStoryBook
{
    // Resolve once at load time. Different heroes can share the same combat
    // slot without changing the stock actor, its skills or the other hero.
    private readonly Dictionary<int, PcModOpponent[]> fighters = new();

    internal void ValidateCast()
    {
        ValidateFilmSprites();
        var seen=new HashSet<(int,string)>();
        foreach(var lesson in Saga.Lessons)
        {
            if(lesson==null || !seen.Add((lesson.Curve,lesson.Move)) || lesson.Level is <1 or >99 ||
                Heroes.FirstOrDefault(h=>h.Curve==lesson.Curve)?.Fighter is not {} id ||
                !Cast.TryGetValue(id,out var ranks) ||
                !ranks.Values.Any(f=>f.Moves.Any(m=>m.Source.Id==lesson.Move && m.Source.KiCost>0)))
                throw new InvalidDataException("A lesson needs a unique special attack equipped by its hero.");
        }
        foreach (var hero in Heroes)
        {
            if (hero.Fighter is not {} id) continue;
            if (!Cast.TryGetValue(id, out var ranks) || !ranks.ContainsKey(1) ||
                ranks.Values.Any(rank => rank.Portrait == null || rank.Moves.Length > 7 ||
                    rank.Moves.All(m=>m.Source.KiCost!=0) || rank.Moves.Any(m => m.Source.KiCost > 99 || m.Source.Name?.Length > 12)))
                throw new InvalidDataException($"{hero.Name}: check fighter '{id}', portrait, level 1, a free move and up to six specials. Use names up to 12 characters and KI costs up to 99.");
            var rows=Saga.Growth.FirstOrDefault(g=>g.Curve==hero.Curve)?.Rows ?? hero.Levels;
            var unlocks=Saga.Lessons.Where(l=>l.Curve==hero.Curve).ToDictionary(l=>l.Move,l=>l.Level);
            var levels = new PcModOpponent[rows.Length];
            var current = ranks[1];
            foreach (var row in rows)
            {
                current = ranks.GetValueOrDefault(row.Level, current);
                // Only the party view needs a free basic attack in slot zero.
                // Keep the author's remaining order and the enemy AI untouched.
                var moves=current.Moves.Where(m=>m.Source.KiCost==0 || unlocks.GetValueOrDefault(m.Source.Id)<=row.Level).ToArray();
                int first=Array.FindIndex(moves,m=>m.Source.KiCost==0);
                levels[row.Level - 1] = first==0 ? current with {Moves=moves} : current with
                {
                    Moves=[moves[first],..moves.Where((_,i)=>i!=first)]
                };
            }
            fighters.Add(hero.Curve, levels);
        }
    }

    internal PcModOpponent? Fighter(PcFighter member) =>
        (member.ActiveForm?.SpriteCurve ?? member.Curve) is int curve && fighters.TryGetValue(curve, out var levels)
            ? levels[Math.Clamp(member.Level - 1, 0, levels.Length - 1)] : null;
}

public sealed partial class PcSession
{
    internal PcModOpponent? ModHero(int index) =>
        Content.ModStory is {} book && (uint)index < State.Party.Count
            ? book.Fighter(State.Party[index]) : null;

    internal bool CustomParty => Content.ModStory != null && State.Party.Any(
        member => member.Curve >= 128 || member.ActiveForm?.SpriteCurve >= 128);

    // The rules slot can be shared by several heroes, including within a
    // single team. Use the progression identity in saves and the party UI.
    public string FighterLabel(PcFighter fighter)
    {
        if (fighter.Curve is >= 128 and int curve &&
            Data.Curves.FirstOrDefault(c => c.Id == curve) is {} hero) return hero.Name;
        if (fighter.Curve == null && State.Battle is {} battle)
        {
            int index = battle.Enemies.IndexOf(fighter);
            if (index >= 0 && OpponentAt(index) is {} opponent) return opponent.Actor.Name;
        }
        return fighter.Kaioken is {Active:true} ? "Goku (Kaio-Ken)" : Data.Actor(fighter.Id).Name;
    }

    internal bool DrawModPortrait(byte[] output, int index, int left, int top)
    {
        if (ModHero(index)?.Portrait is not {} face) return false;
        for (int i = 0; i < 1024; i++)
        {
            int x = left + i % 32, y = top + i / 32;
            if ((uint)x >= 256 || (uint)y >= output.Length / 1024 || face[i * 4 + 3] == 0) continue;
            face.AsSpan(i * 4, 4).CopyTo(output.AsSpan((y * 256 + x) * 4));
        }
        return true;
    }
}
