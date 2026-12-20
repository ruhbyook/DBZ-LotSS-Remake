using DbzLotss.RemakeCore.Battle.Damage;

namespace DbzLotss.RemakeRuntime;

// Coordinates of the existing public group transaction, shared by its contacts.
public sealed record PcNativeSelectedSkillGroup(int HeaderEvent, int Ordinal, int Count)
{
    // Existing raw28 callers and saved requests retain their original flow.
    public byte SourceFlow(byte repeatCount) => SourceFlow(28, repeatCount);

    public byte SourceFlow(byte action, byte repeatCount)
        => (byte)((action == 0 ? 4 : 0x44) | (AttackScaleSetup.AppliesTo(action) ? 2 : 0) |
                  (Ordinal == 0 ? 0 : 0x10) | (repeatCount > 1 ? 0x80 : 0));
}

public sealed partial class PcSession
{
    private static void ValidateNativeSelectedGroup(PcBattleState battle, int index,
        PcNativeSelectedSkillRequest request)
    {
        if (request.Group is not { } group) return;
        if (request.Action == 0 && request.Header is null)
            throw new InvalidDataException("Captured physical group lost its source selection header.");
        if (group.HeaderEvent < 0 || group.HeaderEvent >= index || group.HeaderEvent >= battle.Events.Count ||
            index != group.HeaderEvent + 1 + group.Ordinal ||
            battle.Events[group.HeaderEvent] is not { Kind: PcBattleEventKind.GroupAttack } header ||
            header.Action != request.Action || header.EnemyActor != request.EnemyAttacks ||
            header.Actor != (request.EnemyAttacks ? request.Enemy : request.Player))
            throw new InvalidDataException("Captured native group lost its original header or ordinal.");

        var first = group.Ordinal == 0 ? request : battle.NativeSkills?.GetValueOrDefault(group.HeaderEvent + 1);
        if (first?.Group is not { Ordinal: 0 } firstGroup ||
            firstGroup.HeaderEvent != group.HeaderEvent || firstGroup.Count != group.Count ||
            first.Action != request.Action || first.EnemyAttacks != request.EnemyAttacks ||
            first.Player != (request.EnemyAttacks ? header.Target : header.Actor) ||
            first.Enemy != (request.EnemyAttacks ? header.Actor : header.Target))
            throw new InvalidDataException("Captured native group lost its original first contact.");

        // Later snapshots may already contain earlier target KOs. Select the
        // original eligible set from the first precontact rows, using the same
        // physical-order filter as the public resolver.
        var targets = (request.EnemyAttacks ? first.Party : first.Enemies).OrderBy(row => row.Index).ToArray();
        var eligible = PcAttackGroups.Eligible(targets.Select(row => row.Record.ToRecord()).ToArray(),
            request.EnemyAttacks, request.EnemyAttacks ? null : targets.Select(row => row.Formation).ToArray());
        if (eligible.Length != group.Count)
            throw new InvalidDataException("Captured native group changed its original eligible count.");
        for (var ordinal = 0; ordinal <= group.Ordinal; ordinal++)
        {
            var contact = battle.Events[group.HeaderEvent + 1 + ordinal];
            var captured = battle.NativeSkills?.GetValueOrDefault(group.HeaderEvent + 1 + ordinal);
            var gathering = contact.Kind == PcBattleEventKind.SpiritCharge;
            var target = targets[eligible[ordinal]].Index;
            if (!NativeGroupContact(contact) || contact.Action != header.Action ||
                contact.Actor != header.Actor || contact.EnemyActor != header.EnemyActor ||
                contact.Target != (gathering ? header.Actor : target) ||
                gathering && (captured is not { SpiritBombCharge: not null, Effect: 0x59 } || captured.Enemy != target) ||
                ordinal == 0 && !gathering && contact.Target != header.Target)
                throw new InvalidDataException("Captured native group differs from its original eligible contacts.");
        }
        // Required-survivor KO can truncate the public loop. Count remains the
        // original eligible count, so only the observed prefix is required.
    }
}
