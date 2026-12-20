namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    // Status is an ability display, not battle-action eligibility. Original
    // roster0B exposes Dende's selector00 Heal in physical slot0 even below
    // his battle healing level. Other fighters keep their Physical slot hidden.
    public IReadOnlyList<PcSkill> StatusSkills(int player)
    {
        if((uint)player>=State.Party.Count)throw new ArgumentOutOfRangeException(nameof(player));
        var member=State.Party[player];
        if (ModHero(player) is {} hero)
            return hero.Moves.Skip(1).Select((_, i) => new PcSkill(i + 1, 0, 0, 0, 0)).ToArray();
        var dende=(member.RosterIdentity??member.Curve)==11;
        return Data.Actor(member.Id).Skills.Where(skill=>skill.Selector!=255&&
            (skill.Slot>0||dende&&skill.Slot==0&&skill.Selector==0)).ToArray();
    }
}
