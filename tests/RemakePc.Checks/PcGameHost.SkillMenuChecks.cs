using DbzLotss.RemakeRuntime;

namespace DbzLotss.RemakePc;

internal sealed partial class PcGameHost
{
    private static object VerifyManualSkillMenus(PcContent content, string output)
    {
        var checks = 0;
        void Check(bool condition, string message)
        { checks++; if (!condition) throw new InvalidDataException(message); }
        var matrix = PcSession.New(content, skipOpening: true);
        matrix.State.TestAssisted = true;
        matrix.BeginBattle(0);
        var fighter = matrix.State.Party[0];
        fighter.Curve = 0; fighter.RosterIdentity = 0;
        fighter.Hp = fighter.MaxHp = 100;
        fighter.MaxKi = 255; fighter.BodyFlags = 0xC0;
        foreach (var actor in content.Data.Actors)
        foreach (var attack in Enumerable.Range(0, 10).Select(value => (byte)value))
        foreach (var ki in new[] { 0, 2, 4, 8, 12, 20, 60, 255 })
        {
            fighter.Id = actor.Id; fighter.Ki = ki;
            matrix.State.Hand[0] = new(attack, 1, 5);
            var choices = matrix.ManualSkills(0, 0);
            var possible = actor.Skills.Where(skill => skill.Slot > 0 && PcSession.SupportsSkillSelector(skill.Selector))
                .Where(skill => actor.Id != 58 || skill.Slot != 6 || (fighter.RosterIdentity ?? fighter.Curve) == 0).ToArray();
            var expected = !matrix.PlanningPlayers.Contains(0) ? [] :
                possible.Any(skill => content.Data.ResolveAction(actor.Id, skill.Slot, attack).KiCost <= ki)
                    ? possible.Select(skill => skill.Slot).ToArray() : matrix.AvailableSkills(0, 0).ToArray();
            Check(choices.SequenceEqual(expected), "Source list displays every supported special when any is payable, otherwise the ordinary fallback.");
            Check(choices.Where(slot => slot > 0).All(slot => actor.Skills.Single(skill => skill.Slot == slot).Selector != 0),
                "Special list never invents Heal from the physical slot.");
            matrix.State.Hand[0] = new(attack, 1, 1);
            Check(matrix.ManualSkills(0, 0).SequenceEqual(matrix.AvailableSkills(0, 0)),
                "Ordinary cards retain their physical selection and existing eligibility.");
        }
        using var host = new PcGameHost(content, string.Empty, saveDirectory:Path.Combine(output,"manual-skill-profile"));
        host.title = false; host.session = PcSession.New(content, skipOpening: true);
        var game = host.session; game.State.TestAssisted = true; game.BeginBattle(0);
        game.State.Hand[0] = new(8, 8, 5);
        host.ResetOrders();
        for (var press = 0; press < 4; press++) host.UpdateOriginalBattlePlanning(new(Confirm: true));
        Check(host.originalBattleMode == PcBattleUiMode.Skills && host.selectedSkill == 1,
            "Actual Goku Ki-card input starts on Ki Blast, never the physical/Heal entry.");
        Check(game.ManualSkills(0, 0).SequenceEqual(new[] { 1, 2, 4, 5 }),
            "Early Goku has exactly Ki Blast, Energy Wave, Solar Flare and Kamehameha at twelve Ki.");
        var saved = game.Save();
        File.WriteAllBytes(Path.Combine(output, "goku-ki-menu.rgba"),
            PcBattleUiRenderer.Render(game, host.OriginalBattleSelection()));
        Check(saved == game.Save(), "Rendering the corrected skill list changes no gameplay state.");
        host.UpdateOriginalBattlePlanning(new(Confirm: true));
        Check(host.originalBattleMode == PcBattleUiMode.Targets && host.selectedSkill == 1,
            "Confirming the first displayed entry selects Ki Blast for the real target chooser.");
        game.State.Party[0].Ki = 0;
        Check(game.ManualSkills(0, 0).SequenceEqual(new[] { 0 }),
            "A depleted Ki card follows the original physical Attack path, without the Heal label.");
        return new { Passed = true, Checks = checks, ActorForms = content.Data.Actors.Count,
            CardStrengths = 10, KiBudgets = 8, ActualHostKiSelection = true,
            AssistedMatrix = true, NoWindow = true, NoAudioDevice = true };
    }
}
