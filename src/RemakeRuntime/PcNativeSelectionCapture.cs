using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Actions;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeCore.Random;

namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private sealed record NativeSelectionBefore(ushort AttackSeed, ushort DefenseSeed,
        byte Modifier, byte Factor, PcNativeSelectedSkillRow[] Party, PcNativeSelectedSkillRow[] Enemies,
        bool KaiokenActiveBefore, bool PreviousKaioken);

    private NativeSelectionBefore? CaptureNativeSelectionBefore(BattleRecord[] players,
        BattleRecord[] enemies, int actorIndex, bool enemy, int targetIndex,
        ActionListEntry action, byte latch, OriginalRandomState random)
    {
        if (Content.NativeBattleGraphics is null) return null;
        var actor = (enemy ? enemies : players)[actorIndex];
        var target = (enemy ? players : enemies)[targetIndex];
        var modifier = AttackScaleSetup.Evaluate(action.ActionId,
            (CardBattlePowerAttribute(target.CardId) & 128) != 0,
            (byte)State.Battle!.RaditzStage, latch, 0).Modifier;
        var kaioken = (enemy ? State.Battle.Enemies : State.Party)[actorIndex].Kaioken;
        var factor = kaioken?.Factor ?? 0;
        var activeBefore = action.ActionId == 51 && kaioken?.Active == true;
        if (action.ActionId == 0x33)
            factor = Data.Combat.KaiokenFactors[Math.Max(0, actor.Level - 11) * 8 + actor.CardAttack - 1];
        PcNativeSelectedSkillRow Row(BattleRecord record, int index, int formation)
        {
            var owned = BattleRecordSnapshot.FromRecord(record).ToRecord();
            if (ReferenceEquals(record, actor))
            {
                owned.ActionId = action.ActionId;
                owned.ActionMetadata = action.Metadata;
                owned.ActionScale = action.Scale;
            }
            return new(index, formation, BattleRecordSnapshot.FromRecord(owned));
        }
        return new(random.Attack, random.Defense, checked((byte)modifier), factor,
            players.Select((record, index) => Row(record, index, index)).ToArray(),
            enemies.Select((record, index) => Row(record, index, State.Battle.Enemies[index].FormationSlot)).ToArray(),
            activeBefore, State.Party.Any(fighter => fighter.Kaioken is { PreviousActive: true }));
    }

    private PcNativeSelectionHeader CompleteNativeSelectionHeader(PcNativeSelectedSkillRequest request,
        NativeSelectionBefore before)
    {
        var selection = request with { Party = before.Party, Enemies = before.Enemies };
        var visual = EffectBattleSelectionName.Resolve(Content.NativeBattleGraphics!.Data,
            selection.Input(request.Environment.Clock4F, request.Environment.Clock51));
        byte[] formatted = [];
        if (visual is 0x0E or 0x0F)
        {
            var scratch = new EffectVmMemory(new byte[0x20000]);
            new EffectBattleResultNumber(scratch).FormatValue(before.Factor);
            var length = 0;
            while (length < 32 && scratch.ReadByte(0x1610 + length++) != 255) { }
            formatted = scratch.Bytes.Slice(0x1610, length).ToArray();
        }
        return new(before.AttackSeed, before.DefenseSeed, before.Modifier, visual, formatted)
        {
            Party = before.Party, Enemies = before.Enemies
        };
    }
}
