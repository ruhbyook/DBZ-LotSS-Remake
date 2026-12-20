using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Power;

namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    private byte? SelectNativePhysicalEffect(BattleRecord actor, BattleRecord target, byte latch)
    {
        if (Data.BattleArtwork is not { Motion: { } motion } artwork ||
            (uint)State.Map >= artwork.MapFlags.Length)
            return null;
        var largeBodies = ((artwork.LargeActors[actor.CardId] & 128) != 0 ? 1 : 0) |
            ((artwork.LargeActors[target.CardId] & 128) != 0 ? 2 : 0);
        if (largeBodies != 0) return (byte)(0x6C + largeBodies);
        long Power(BattleRecord record) => CardBattlePower.CalculateEffectiveBattlePower(record,
            identity => (CardBattlePowerAttribute(identity) & 128) != 0) & 0xFFFFFF;
        // Match RecordPhysicalVisual before damage mutates the working rows.
        // This selector reads the retained latch without drawing randomness.
        var effect = motion.SelectEffect(actor.Level, actor.CardAttack, latch, State.Flying,
            BattleVisualFlags, checked((int)Power(actor)), checked((int)Power(target)));
        return effect < 0x20 ? checked((byte)effect) : null;
    }

    private static void ValidateNativePhysicalSelection(PcBattleState battle, int index,
        PcNativeSelectedSkillRequest request)
    {
        if (request.Header is { SuperSaiyan: true } || request.Action != 0 || request.PhysicalEntry?.Kind ==
            DbzLotss.RemakeCore.Content.Effects.EffectPhysicalContinuationKind.FollowUp) return;
        var player = request.Party.Single(row => row.Index == request.Player).Record;
        var enemy = request.Enemies.Single(row => row.Index == request.Enemy).Record;
        var visual = battle.PhysicalVisuals?.GetValueOrDefault(index);
        // The shared engine can own a physical entry without an older finite
        // normal-motion clip. Existing normal owners still cross-check exactly.
        if (visual is null && request.OwnsGraphicsEntry) return;
        if (visual is null ||
            visual.Effect != request.Effect || visual.PlayerIdentity != player.CardId ||
            visual.EnemyIdentity != enemy.CardId || visual.Flags != request.Environment.Flags ||
            visual.Air != request.Environment.Air ||
            visual.Result != (request.Result.Hits == 0 ? 0 : 1 + Math.Min(3, request.Result.Rank)))
            throw new InvalidDataException("Captured native physical input differs from its original physical owner.");
    }
}
