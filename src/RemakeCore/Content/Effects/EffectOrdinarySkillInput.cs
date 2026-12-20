using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;

namespace DbzLotss.RemakeCore.Content.Effects;

// Physical slots are retained independently of identity and logical ordering.
public sealed class EffectSelectedSkillRecord
{
    private readonly BattleRecord record;

    public EffectSelectedSkillRecord(int index, int formation, BattleRecordSnapshot snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if ((uint)index >= 9 || formation is < -1 or >= 9) throw new ArgumentOutOfRangeException(nameof(index));
        Index = index;
        Formation = formation;
        record = snapshot.ToRecord();
    }

    public int Index { get; }
    public int Formation { get; }
    public BattleRecordSnapshot Snapshot => BattleRecordSnapshot.FromRecord(record);

    internal void Write(EffectVmMemory memory, int address)
    {
        memory.WriteByte(address, record.SlotFlags);
        memory.WriteByte(address + 1, record.CardId);
        memory.WriteByte(address + 2, record.Level);
        memory.WriteWord(address + 3, record.CurrentHp);
        memory.WriteWord(address + 5, record.CurrentKi);
        memory.WriteWord(address + 7, (int)record.BaseBattlePower);
        memory.WriteByte(address + 9, (int)(record.BaseBattlePower >> 16));
        memory.WriteWord(address + 10, record.MaxHp);
        memory.WriteWord(address + 12, record.MaxKi);
        memory.WriteByte(address + 14, record.PriorityValue);
        memory.WriteByte(address + 18, record.ActionId);
        memory.WriteByte(address + 19, record.ActionCursor);
        memory.WriteByte(address + 20, record.CardAttack);
        memory.WriteByte(address + 21, record.CardDefense);
        memory.WriteByte(address + 22, record.Mode);
        memory.WriteByte(address + 23, record.DefenseScale);
        memory.WriteByte(address + 24, record.Control);
        memory.WriteByte(address + 25, record.StatusCounter);
        memory.WriteByte(address + 27, record.FavoriteCardStyle);
        memory.WriteByte(address + 28, record.OriginalRosterIndex);
        memory.WriteByte(address + 29, record.ActionMetadata);
        memory.WriteByte(address + 30, record.ActionScale);
    }

    internal byte StatusGate => record.OriginalStatusGate;
    internal byte Control => record.Control;
}

public sealed record EffectOrdinarySkillEnvironment(byte Map, byte Flags, byte Encounter,
    int ArenaIndex, byte Terrain, bool Air, ushort Clock4F, ushort Clock51, bool PreviousKaioken)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool BountyCourse { get; init; }
}

public sealed record EffectSelectedSkillResult(BattleResultState Result, byte Modifier, byte Latch,
    byte Staged, byte FlowFlags, byte RepeatCount, byte BranchSelector14C1 = 0,
    ushort? AttackSeed = null, ushort? DefenseSeed = null);

public sealed class EffectOrdinarySkillInput
{
    public EffectOrdinarySkillInput(IEnumerable<EffectSelectedSkillRecord> party,
        IEnumerable<EffectSelectedSkillRecord> enemies, int selectedPlayerIndex, int selectedEnemyIndex,
        bool enemyAttacks, byte action, byte effect, EffectSelectedSkillResult result,
        EffectOrdinarySkillEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(enemies);
        Result = result ?? throw new ArgumentNullException(nameof(result));
        ArgumentNullException.ThrowIfNull(result.Result);
        Environment = environment ?? throw new ArgumentNullException(nameof(environment));
        var players = party.ToArray();
        var foes = enemies.ToArray();
        if (players.Any(row => row is null) || foes.Any(row => row is null || row.Formation < 0) ||
            players.Select(row => row.Index).Distinct().Count() != players.Length ||
            foes.Select(row => row.Index).Distinct().Count() != foes.Length ||
            foes.Select(row => row.Formation).Distinct().Count() != foes.Length)
            throw new ArgumentException("Selected graphics roster has duplicate or missing physical records.");
        if (!players.Any(row => row.Index == selectedPlayerIndex) || !foes.Any(row => row.Index == selectedEnemyIndex))
            throw new ArgumentException("Selected graphics slots are absent from the captured roster.");
        Party = Array.AsReadOnly(players);
        Enemies = Array.AsReadOnly(foes);
        SelectedPlayerIndex = selectedPlayerIndex;
        SelectedEnemyIndex = selectedEnemyIndex;
        EnemyAttacks = enemyAttacks;
        Action = action;
        Effect = effect;
    }

    public IReadOnlyList<EffectSelectedSkillRecord> Party { get; }
    public IReadOnlyList<EffectSelectedSkillRecord> Enemies { get; }
    public int SelectedPlayerIndex { get; }
    public int SelectedEnemyIndex { get; }
    public bool EnemyAttacks { get; }
    public byte Action { get; }
    public byte Effect { get; }
    public EffectSelectedSkillResult Result { get; }
    public EffectOrdinarySkillEnvironment Environment { get; }
    public EffectBodySwitchGraphicsState? BodySwitch { get; init; }
    public EffectDefenseBoostGraphicsState? DefenseBoost { get; init; }
    public EffectPowerBoostGraphicsState? PowerBoost { get; init; }
    public EffectMoonSupport? MoonSupport { get; init; }
    public byte? SpiritBombCharge { get; init; }
    public bool EscapeAttempt { get; init; }
    public bool StatusSkipped { get; init; }
    public EffectGohanReaction? GohanReaction { get; init; }
    public EffectHelperSupport? HelperSupport { get; init; }
}
