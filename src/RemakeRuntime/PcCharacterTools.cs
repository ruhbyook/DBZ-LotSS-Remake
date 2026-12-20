namespace DbzLotss.RemakeRuntime;

public sealed record PcCharacterEdit(int PartyIndex, int Hp, int Ki, int Experience);
public sealed record PcCharacterTestInfo(int PartyIndex, string Name, int Level,
    int Hp, int MaxHp, int Ki, int MaxKi, int Experience, int? NextLevelExperience, bool Editable);

public sealed partial class PcSession
{
    // Test controls are explicit PC commands at stable input boundaries. They
    // never run healing items, award levels, advance RNG/time or alter a scene.
    public bool CanOpenCharacterTools => CanOpenFieldItems || CanOpenBattleItems || CanRunBounty || CanEditGravityCharacter;
    // Gravity disallows items but still has stable, paused command/card menus.
    // Pending events and their captions/movies must finish before manual edits.
    private bool CanEditGravityCharacter => InGravityTraining && State.Phase == PcPhase.Battle && State.Dialogue is null &&
        State.Battle is { Presentation: null, ScouterScan: null } battle && battle.EventCursor == battle.Events.Count;
    private static bool CanEditCharacter(PcFighter p) => p.CanReceiveOrders && p.BattlePresent && p.Hp > 0 && p.Curve is >= 0 and < 12 or >= 128;
    public IReadOnlyList<PcCharacterTestInfo> CharacterTestInfo => State.Party.Select((p, i) =>
    {
        var curve = p.Curve is {} id ? Data.Curves.SingleOrDefault(c => c.Id == id) : null;
        var next = curve is not null && p.Level < Data.Combat.LevelCaps[curve.Id]
            ? curve.Levels.SingleOrDefault(l => l.Level == p.Level + 1)?.Experience : null;
        return new PcCharacterTestInfo(i, CharacterDisplayName(p), p.Level, p.Hp, p.MaxHp,
            p.Ki, p.MaxKi, p.Experience, next, CanEditCharacter(p));
    }).ToArray();

    public void EditCharactersForTesting(IReadOnlyList<PcCharacterEdit> edits)
    {
        if (!CanOpenCharacterTools) throw new InvalidOperationException("Open Characters while walking, choosing battle orders or waiting at the spaceship training menu.");
        ArgumentNullException.ThrowIfNull(edits);
        if (edits.Count == 0 || edits.Any(e => e is null) || edits.Select(e => e.PartyIndex).Distinct().Count() != edits.Count)
            throw new ArgumentException("Choose each character once.");
        foreach (var edit in edits)
        {
            if ((uint)edit.PartyIndex >= State.Party.Count || !CanEditCharacter(State.Party[edit.PartyIndex]))
                throw new ArgumentException("That character is not active. KO, guest and unavailable characters cannot be edited here.");
            var p = State.Party[edit.PartyIndex];
            if (edit.Hp < 1 || edit.Hp > p.MaxHp || edit.Ki < 0 || edit.Ki > p.MaxKi || edit.Experience is < 0 or > 0xFFFFFF)
                throw new ArgumentOutOfRangeException(nameof(edits), "HP, Ki or XP is outside this character's range.");
        }
        // Validate both sides of the edit. A chapter-specific state constraint
        // must reject the whole batch, never leave a partly edited save.
        var candidate = Restore(Content, Save());
        foreach (var edit in edits)
        {
            var p = candidate.State.Party[edit.PartyIndex];
            p.Hp = edit.Hp; p.Ki = edit.Ki; p.Experience = edit.Experience;
        }
        candidate.State.TestAssisted = true;
        State = Restore(Content, candidate.Save()).State;
    }
}
