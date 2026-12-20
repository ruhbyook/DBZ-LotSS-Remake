using DbzLotss.RemakeCore.Content.Effects;

namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private static bool NativeGroupContact(PcBattleEvent value)
        => value.Kind is PcBattleEventKind.Damage or PcBattleEventKind.SpiritCharge or PcBattleEventKind.SpiritThrow ||
            value.Kind == PcBattleEventKind.SolarFlare && value.Action == 4 ||
            value.Kind == PcBattleEventKind.Paralysis && value.Action is 26 or 31 ||
            value.Kind == PcBattleEventKind.TimeFreeze && value.Action == 34 ||
            value.Kind == PcBattleEventKind.PsychoBeam && value.Action == 49;

    private static void ValidateNativeSpiritBomb(PcBattleState battle, int index,
        PcNativeSelectedSkillRequest request)
    {
        var value = battle.Events[index];
        if (request.SpiritBombCharge is null)
        {
            if (value.Kind is PcBattleEventKind.SpiritCharge or PcBattleEventKind.SpiritThrow)
                throw new InvalidDataException("Native Spirit Bomb lost its captured charge.");
            return;
        }
        var input = request.Input(request.Environment.Clock4F, request.Environment.Clock51);
        var gathering = request.Effect == 0x59;
        if (!EffectOrdinarySkillInitializer.SupportsSpiritBomb(input) ||
            value.Kind != (gathering ? PcBattleEventKind.SpiritCharge : PcBattleEventKind.SpiritThrow) ||
            gathering && (value.Damage != 0 || value.Missed || value.Ko))
            throw new InvalidDataException("Captured Spirit Bomb differs from its historical event.");
        if (battle.SkillVisuals?.GetValueOrDefault(index) is { Scene: 6 } visual &&
            (PcSpiritBombVisualContext.Effect(visual.Context) != request.Effect ||
             visual.PlayerIdentity != 58 || visual.EnemyIdentity != input.Enemies
                .Single(row => row.Index == input.SelectedEnemyIndex).Snapshot.CardId))
            throw new InvalidDataException("Retained Spirit Bomb differs from its native source request.");
    }
}
