namespace DbzLotss.RemakeCore.Content.Effects;

// Observed A2C5 outcome. Gameplay has already selected/consumed any N.Frog,
// moved the real prefixes and staged or refused the swap. Only private graphic
// records are written here at894A/899C, after its ordinary action-name wait.
public sealed class EffectBodySwitchGraphicsState
{
    private readonly EffectSelectedSkillRecord[] preparedParty;
    private readonly EffectSelectedSkillRecord player;
    private readonly EffectSelectedSkillRecord enemy;

    public EffectBodySwitchGraphicsState(byte outcome, bool repeated,
        IEnumerable<EffectSelectedSkillRecord> preparedParty,
        EffectSelectedSkillRecord player, EffectSelectedSkillRecord enemy, bool legacyTiming = false)
    {
        ArgumentNullException.ThrowIfNull(preparedParty);
        ArgumentNullException.ThrowIfNull(player);
        ArgumentNullException.ThrowIfNull(enemy);
        if (outcome is not (0 or 1 or 128)) throw new ArgumentOutOfRangeException(nameof(outcome));
        this.preparedParty = preparedParty.Select(Owned).ToArray();
        if (this.preparedParty.Length is < 1 or > 9 ||
            this.preparedParty.Select(row => row.Index).Distinct().Count() != this.preparedParty.Length)
            throw new ArgumentException("Invalid captured Body Switch prepared roster.", nameof(preparedParty));
        this.player = Owned(player);
        this.enemy = Owned(enemy);
        Outcome = outcome;
        Repeated = repeated;
        LegacyTiming = legacyTiming;
    }

    public byte Outcome { get; }
    public bool Repeated { get; }
    public bool LegacyTiming { get; }

    public EffectBattleResultCaptionTail? CreateResultTail(IEffectGraphicsData data, EffectBattleFramePlayer player)
    {
        if (LegacyTiming || Outcome == 128) return null;
        return new(player, memory =>
        {
            // 05:A683..A6B7: regular Body Change returns X=1/Y=3A04.
            // In an ordinary battle this selects3A and its result text,
            // then05:8A25 draws through the sixty-tick message completion.
            if (Outcome == 1) memory.WriteByte(0xB6, 2);
            memory.WriteWord(0x1527, 1);
            new EffectBattleVisualScript(data, memory).StartSelected(0x3A);
        }, data);
    }

    private static EffectSelectedSkillRecord Owned(EffectSelectedSkillRecord row)
        => new(row.Index, row.Formation, row.Snapshot);

    internal void Apply(EffectVmMemory memory)
    {
        foreach (var row in preparedParty) row.Write(memory, 0xB00 + row.Index * 32);
        player.Write(memory, 0x1400);
        enemy.Write(memory, 0x1440);
        // The selected working player is retained while A2C5's previous LONG
        // player changes. Its separate saved source pair remains in residency.
        memory.WriteByte(0x15F1, Outcome);
        if (Repeated) memory.WriteByte(0x10, 0xFF);
    }
}
