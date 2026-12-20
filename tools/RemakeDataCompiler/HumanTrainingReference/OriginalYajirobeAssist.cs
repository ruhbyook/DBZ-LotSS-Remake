using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeCore.Random;

namespace DbzLotss.RemakeGame;

internal sealed record OriginalYajirobeExchange(int Target, int Damage, OriginalBattleAnimationRequest Animation);

internal sealed partial class OriginalBodySwitchExchangeState
{
    internal void QueueYajirobeRound(OriginalRandomState random)
    {
        var rng = random.Snapshot(); Memory.WriteWord(0x2F, rng.Attack); Memory.WriteWord(0x31, rng.Defense);
        // 1D:8B46 is already part of the native battle-entry port. This
        // preserves token order and the actor53 card's shared RNG advances.
        new OriginalBattleEntry(data, Memory).PrepareSupportItems();
        random.RestoreSnapshot(new((ushort)Memory.ReadWord(0x2F), (ushort)Memory.ReadWord(0x31)));
    }

    internal OriginalYajirobeExchange? TryYajirobe(OriginalRandomState random, RepeatedTargetState repeated)
    {
        if (Memory.ReadByte(0x14D8) == 0) return null;
        var staged = new EffectVmMemory(Memory.Bytes.Span);
        for (var i = 0; i < players.Count; i++) OriginalCampaignRecords.WriteRecord(staged, 0xB00 + i * 32, BattleRecordSnapshot.FromRecord(players[i]));
        for (var i = 0; i < enemies.Count; i++) OriginalCampaignRecords.WriteRecord(staged, 0xE00 + i * 32, BattleRecordSnapshot.FromRecord(enemies[i]));
        var rng = random.Snapshot(); staged.WriteWord(0x2F, rng.Attack); staged.WriteWord(0x31, rng.Defense);
        staged.WriteByte(0x14DC, repeated.Side); staged.WriteWord(0x14DD, repeated.TargetRecordOffset); staged.WriteByte(0x14DF, repeated.Count);
        // Project the actual original selector. An ordinary winner leaves
        // this projection untouched by the live battle and follows its old API.
        var selection = new OriginalBattleSelection(data, staged).Execute();
        if (staged.ReadByte(0x14D8) != 0 || staged.ReadByte(0x1401) != 0x53) return null;
        if (selection.Status != OriginalBattleStateStatus.Advanced)
            throw new InvalidDataException("Yajirobe did not reach an original selected-action boundary.");
        var target = staged.ReadWord(0x14C5) / 32;
        if ((uint)target >= enemies.Count || staged.ReadWord(0x14C5) % 32 != 0)
            throw new InvalidDataException("Yajirobe selected an enemy outside the battle roster.");
        new OriginalBattleSelectionPresentation(data, staged).Start();
        if (staged.ReadByte(0xB7) != 0x6B)
            throw new NotSupportedException("The selected Yajirobe action requires its original effect6B setup.");
        new OriginalBattleSkillSetup(data, staged).CalculateImmediateResult();
        var result = new DbzLotss.RemakeCore.Battle.Damage.BattleResultState(staged.ReadByte(0x14CC), staged.ReadByte(0x14CD),
            staged.ReadLong(0x14CF), staged.ReadByte(0x14CE));
        var animation = new OriginalBattleAnimationRequest(0x53, (byte)staged.ReadByte(0x1441), false, 0x6B, result,
            (byte)staged.ReadByte(0x2F), (byte)staged.ReadByte(0x14C7), (byte)staged.ReadByte(0x14C2), (byte)staged.ReadByte(0x17D2));
        var hp = enemies[target].CurrentHp;
        new OriginalBattleResultApplication(data, staged).Apply();
        // Actor53 deliberately skips player copy-back and turn progression.
        new OriginalBattleCompletion(data, staged).CompleteTurn();
        for (var address = 0; address < 0x20000; address++) Memory.WriteByte(address, staged.ReadByte(address));
        SyncLongBodies();
        random.RestoreSnapshot(new((ushort)Memory.ReadWord(0x2F), (ushort)Memory.ReadWord(0x31)));
        return new(target, hp - enemies[target].CurrentHp, animation);
    }
}
