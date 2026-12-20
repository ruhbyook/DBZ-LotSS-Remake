using DbzLotss.RemakeCore.Battle.Power;

namespace DbzLotss.RemakeCore.Random;

/// <summary>
/// Original $2F/$30 and $31/$32 streams. Reading a latch must not advance it.
/// Callers own the timing of advances; this is not a replacement for an audited scheduler.
/// </summary>
public sealed class OriginalRandomState
{
    public OriginalRandomState(ushort attack, ushort defense)
    {
        Attack = attack;
        Defense = defense;
    }

    public ushort Attack { get; private set; }
    public ushort Defense { get; private set; }
    public byte AttackByte => unchecked((byte)Attack);
    public byte DefenseByte => unchecked((byte)Defense);

    public byte AdvanceAttack()
    {
        Attack = CardSetupGenerator.AdvanceRng(Attack);
        return AttackByte;
    }

    public byte AdvanceDefense()
    {
        Defense = CardSetupGenerator.AdvanceRng(Defense);
        return DefenseByte;
    }

    public CompactCardEntry GenerateCompactCard(IReadOnlyList<byte> valueProfile, byte styleSeed = 0)
    {
        var result = CompactCardManager.GenerateEntry(valueProfile, Attack, Defense, styleSeed);
        Attack = result.AttackRng;
        Defense = result.DefenseRng;
        return result.Entry;
    }

    public CardSetupResult GenerateBattlerCard(
        CardSetupActorPolicy policy,
        IReadOnlyList<IReadOnlyList<byte>> profiles,
        IReadOnlyList<byte> styles)
    {
        var result = CardSetupGenerator.Generate(policy, profiles, styles, Attack, Defense);
        Attack = result.AttackRng;
        Defense = result.DefenseRng;
        return result;
    }

    public OriginalRandomSnapshot Snapshot() => new(Attack, Defense);
    public void RestoreSnapshot(OriginalRandomSnapshot snapshot)
    {
        Attack = snapshot.Attack;
        Defense = snapshot.Defense;
    }
    public static OriginalRandomState Restore(OriginalRandomSnapshot snapshot) =>
        new(snapshot.Attack, snapshot.Defense);
}

public readonly record struct OriginalRandomSnapshot(ushort Attack, ushort Defense);
