using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeRuntime;

public sealed record PcNativeBodySwitchTransition(byte Outcome, bool Repeated,
    PcNativeSelectedSkillRow[] PreparedParty, BattleRecordSnapshot WorkingPlayer,
    BattleRecordSnapshot WorkingEnemy, BattleRecordSnapshot PlayerAfter,
    BattleRecordSnapshot EnemyAfter)
{
    // Absent on older saved attacks; their finite replay remains unchanged.
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public byte TimingVersion { get; init; }

    private static BattleRecordSnapshot Copy(BattleRecordSnapshot value)
        => BattleRecordSnapshot.FromRecord(value.ToRecord());

    internal PcNativeBodySwitchTransition OwnedCopy() => this with
    {
        PreparedParty = PreparedParty.Select(row => row with { Record = Copy(row.Record) }).ToArray(),
        WorkingPlayer = Copy(WorkingPlayer), WorkingEnemy = Copy(WorkingEnemy),
        PlayerAfter = Copy(PlayerAfter), EnemyAfter = Copy(EnemyAfter)
    };

    internal EffectBodySwitchGraphicsState Input(int player, int enemy, int formation)
    {
        if (PreparedParty is null || WorkingPlayer is null || WorkingEnemy is null ||
            PlayerAfter is null || EnemyAfter is null || Outcome is not (0 or 1 or 128))
            throw new InvalidDataException("Invalid captured Body Switch prepass.");
        if (PreparedParty.Any(row => row is null || row.Record is null || (uint)row.Index >= 9 ||
            row.Record.CurrentHp is < 0 or > 65535 || row.Record.MaxHp is < 0 or > 65535 ||
            row.Record.CurrentKi is < 0 or > 65535 || row.Record.MaxKi is < 0 or > 65535 ||
            row.Record.BaseBattlePower is < 0 or > 0xFFFFFF))
            throw new InvalidDataException("Invalid Body Switch prepared physical record.");
        return new(Outcome, Repeated,
            PreparedParty.Select(row => new EffectSelectedSkillRecord(row.Index,row.Formation,row.Record)),
            new(player,player,WorkingPlayer), new(enemy,formation,WorkingEnemy),
            legacyTiming: TimingVersion == 0);
    }

    internal void Validate(PcNativeSelectedSkillRequest request)
    {
        if (TimingVersion > 1 || request.Action != 46 || request.Effect != 0x4D || request.Header is null ||
            request.Group is not null || request.Copy is not null || request.PhysicalEntry is not null ||
            request.ProjectileReturn is not null || request.Header.SuperSaiyan ||
            PreparedParty is null || PreparedParty.Length != request.Party.Length ||
            !PreparedParty.Select(row => row.Index).Order().SequenceEqual(request.Party.Select(row => row.Index).Order()) ||
            WorkingPlayer is null || WorkingEnemy is null || PlayerAfter is null || EnemyAfter is null ||
            Outcome is not (0 or 1 or 128) ||
            Outcome == 1 && (request.Result.Hits == 0 || request.Result.Rank < 2) ||
            Outcome == 0 && request.Result.Hits != 0 && request.Result.Rank >= 2 ||
            Outcome == 128 && request.Result.Hits != 0)
            throw new InvalidDataException("Invalid observed Body Switch graphical transition.");
        var beforePlayer = request.Party.Single(row => row.Index == request.Player).Record;
        if (WorkingPlayer.CardId != beforePlayer.CardId || WorkingPlayer.CurrentHp != beforePlayer.CurrentHp ||
            WorkingPlayer.MaxHp != beforePlayer.MaxHp || WorkingPlayer.BaseBattlePower != beforePlayer.BaseBattlePower)
            throw new InvalidDataException("Body Switch changed its retained selected working player during prepass.");
        _ = Input(request.Player,request.Enemy,request.Enemies.Single(row => row.Index == request.Enemy).Formation);
    }

    // The existing native47 handler owns the private swap. This comparison
    // observes it against real pre-copyback gameplay rows; no stats are replayed.
    internal void ValidatePrivateFinal(EffectVmMemory memory)
    {
        if (memory.ReadByte(0x15F1) != (Outcome == 1 ? 2 : Outcome))
            throw new InvalidDataException("Body Switch's private stage differs from its actual result.");
        if (Outcome != 1) return;
        static bool Matches(EffectVmMemory memory,int at,BattleRecordSnapshot expected)
            => memory.ReadByte(at + 1) == expected.CardId && memory.ReadByte(at + 2) == expected.Level &&
               memory.ReadWord(at + 3) == expected.CurrentHp && memory.ReadWord(at + 5) == expected.CurrentKi &&
               memory.ReadWord(at + 10) == expected.MaxHp && memory.ReadWord(at + 12) == expected.MaxKi &&
               memory.ReadLong(at + 7) == expected.BaseBattlePower && memory.ReadByte(at + 27) == expected.FavoriteCardStyle;
        if (!Matches(memory,0x1400,PlayerAfter) || !Matches(memory,0x1440,EnemyAfter))
            throw new InvalidDataException("Private47 body prefixes differ from the actual staged pair.");
    }
}

// Captured before the resolver restores its separate selected working record.
internal sealed record PcNativeBodySwitchBefore(PcNativeSelectedSkillRow[] Party,
    BattleRecordSnapshot Player, BattleRecordSnapshot Enemy, bool Repeated)
{
    internal static PcNativeBodySwitchBefore Capture(BattleRecord[] party,
        BattleRecord player,BattleRecord enemy,bool repeated)
        => new(party.Select((row,index)=>new PcNativeSelectedSkillRow(index,index,
            BattleRecordSnapshot.FromRecord(row))).ToArray(),BattleRecordSnapshot.FromRecord(player),
            BattleRecordSnapshot.FromRecord(enemy),repeated);

    internal PcNativeBodySwitchTransition Complete(byte outcome,BattleRecord player,BattleRecord enemy)
        => new(outcome,Repeated,Party,Player,Enemy,BattleRecordSnapshot.FromRecord(player),
            BattleRecordSnapshot.FromRecord(enemy)) { TimingVersion = 1 };
}

internal sealed record PcNativeBodySwitchDisplay(PcBattleHudFighter Player,PcBattleHudFighter Enemy,bool ChargesCleared)
{
    internal static PcNativeBodySwitchDisplay Capture(EffectVmMemory memory)
    {
        static PcBattleHudFighter Row(EffectVmMemory memory,int at) => new(memory.ReadByte(at+1),
            memory.ReadWord(at+3),memory.ReadWord(at+10),memory.ReadWord(at+5),memory.ReadWord(at+12),
            memory.ReadLong(at+7),false,false);
        return new(Row(memory,0x1400),Row(memory,0x1440),memory.ReadByte(0x15F1)==2);
    }
}

public sealed partial class PcSession
{
    private static void ValidateNativeBodySwitch(PcBattleState battle,int index,
        PcNativeSelectedSkillRequest request)
    {
        if (request.BodySwitch is not { } transition)
        {
            if (request.Action == 46) throw new InvalidDataException("Captured Body Switch lost its graphical prepass.");
            return;
        }
        transition.Validate(request);
        var value = battle.Events[index];
        if (value.Kind != (transition.Outcome == 128 ? PcBattleEventKind.Frog : PcBattleEventKind.BodySwitch) ||
            value.Ko != (transition.Outcome == 128) || value.Missed != (transition.Outcome == 0) ||
            transition.Outcome != 128 && value.Damage != 0 ||
            transition.Outcome == 128 && value.Damage !=
                (value.EnemyActor ? transition.WorkingEnemy.CurrentHp : transition.WorkingPlayer.CurrentHp) ||
            request.ActionStartEvent is not { } first || battle.NativeActionCompletions is null ||
            !battle.NativeActionCompletions.Values.Any(row => row.FirstEvent == first &&
                row.Actor == value.Actor && row.EnemyActor == value.EnemyActor && index <= row.LastEvent))
            throw new InvalidDataException("Body Switch differs from its real event and action journal.");
        if (battle.SkillVisuals?.GetValueOrDefault(index) is { Scene: 5 } visual &&
            (PcBodySwitchVisualContext.State(visual.Context) != transition.Outcome ||
             visual.PlayerIdentity != transition.WorkingPlayer.CardId || visual.EnemyIdentity != transition.WorkingEnemy.CardId))
            throw new InvalidDataException("The retained Body Switch owner differs from the actual prepared working pair.");
    }

    private PcBattleHudFrame NativeBodySwitchPresentationHud(PcBattleHudFrame before)
    {
        if (State.Battle is not { Presentation.NativeSkill: not null } battle ||
            battle.NativeSkills?.GetValueOrDefault(battle.EventCursor) is not { BodySwitch: not null } request ||
            ActiveNativeSelectedSkill()?.BodySwitchDisplay(battle.Presentation.Frame) is not { } display)
            return before;
        var party = before.Party.ToArray();
        var enemies = before.Enemies.ToArray();
        party[request.Player] = display.Player with
        { Kaioken = !display.ChargesCleared && before.Party[request.Player].Kaioken, Unavailable = before.Party[request.Player].Unavailable };
        enemies[request.Enemy] = display.Enemy with { Unavailable = before.Enemies[request.Enemy].Unavailable };
        return before with { Party = party, Enemies = enemies };
    }
}
