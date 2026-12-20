using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeCore.Random;

namespace DbzLotss.RemakeRuntime;

public sealed record PcNativeProjectileReturn(int ParentEvent, byte SourceMode14C2, ushort SourceFlags1527)
{
    internal EffectProjectileReturnEntry Input() => new(SourceMode14C2, SourceFlags1527);
}

public sealed partial class PcSession
{
    private PcNativeSelectedSkillRequest? CaptureNativeProjectileReturn(BattleRecord[] players,
        BattleRecord[] enemies, int actorIndex, bool enemy, int targetIndex, BattleResultState result,
        byte modifier, byte latch, byte staged, byte repeated, OriginalRandomState? random,
        int? parentEvent, PcAttackContinuation? continuation)
    {
        if (Content.NativeBattleGraphics is null || random is null || staged != 0 ||
            parentEvent is not { } parentIndex || continuation is not { } decision ||
            decision.Kind is not (PcContinuationKind.Projectile or PcContinuationKind.RetainedProjectile) ||
            State.Battle?.NativeSkills?.GetValueOrDefault(parentIndex) is not { } parent ||
            Data.BattleArtwork is not { } artwork || (uint)State.Map >= artwork.MapFlags.Length)
            return null;
        var actor = (enemy ? enemies : players)[actorIndex];
        if (EffectProjectileReturnEntry.EffectForAction(actor.ActionId) is not { } effect) return null;
        var descriptor = new PcNativeProjectileReturn(parentIndex, decision.SourceMode14C2,
            decision.SourceFlags1527);
        var terrain = BattleTerrain;
        var environment = new EffectOrdinarySkillEnvironment(checked((byte)State.Map),
            BattleVisualFlags, checked((byte)State.Battle.Encounter),
            CombatBackgroundIndex(terrain), checked((byte)terrain),
            State.Flying, unchecked((ushort)State.Ticks), FrameCounter,
            State.Party.Any(fighter => fighter.Kaioken is { PreviousActive: true })) { BountyCourse = InBountyCourse };
        var captured = PcNativeSelectedSkillRequest.Capture(players, enemies,
            State.Battle.Enemies.Select(fighter => fighter.FormationSlot).ToArray(), actorIndex, enemy,
            targetIndex, result, modifier, latch, staged, (byte)(parent.Result.Flow & decision.SourceFlowAnd),
            repeated, environment, random.Attack, random.Defense, effect) with
        {
            ProjectileReturn = descriptor, CaptionSpeed = checked((byte)TextSpeed), OwnsGraphicsEntry = true
        };
        return descriptor.Input().Supports(captured.Input(environment.Clock4F, environment.Clock51))
            ? captured : null;
    }

    private bool TryBeginNativeProjectileReturn(PcBattleState battle)
    {
        if (battle.NativeSkills?.GetValueOrDefault(battle.EventCursor) is not { ProjectileReturn: { } returned } request ||
            Content.NativeBattleGraphics is not { } module || Data.NativeBattleGraphics is not { } asset)
            return false;
        if (battle.NativeGraphicsResidency is not { } current)
        {
            NativeGraphicsUnavailableReason = battle.NativeGraphicsResidencyUnavailable ??
                "The returning projectile has no completed preceding graphics entry.";
            return false;
        }
        var previous = current.Graphics();
        var memory = previous.CreateMemory();
        memory.WriteByte(0x1D0, request.CaptionSpeed);
        previous = new(memory.Bytes.Span, previous.CreateVideo(), previous.CopyScreens(), previous.CopyTiles());
        var input = request.Input((ushort)memory.ReadWord(0x4F), (ushort)memory.ReadWord(0x51));
        try
        {
            var entry = EffectBattleProjectileReturnInitializer.Initialize(module.Data, input, previous, returned.Input());
            var captured = PcBattleGraphicsResidency.Capture(asset.Sha256, entry);
            battle.NativeGraphicsResidency = captured;
            battle.NativeGraphicsResidencyUnavailable = null;
            BeginBattlePresentationEffect(captured);
            return true;
        }
        catch (NotSupportedException error)
        {
            LoseNativeGraphicsResidency(error.Message);
            return false;
        }
    }

    private static void ValidateNativeProjectileReturn(PcBattleState battle, int index,
        PcNativeSelectedSkillRequest request)
    {
        if (request.ProjectileReturn is not { } entry) return;
        if (entry.ParentEvent < 0 || entry.ParentEvent >= index || request.Header is not null ||
            request.PhysicalEntry is not null || request.Group is not null || !request.OwnsGraphicsEntry ||
            battle.NativeSkills?.GetValueOrDefault(entry.ParentEvent) is not { } parent ||
            parent.ProjectileReturn is not null || parent.PhysicalEntry is not null || parent.Group is not null ||
            parent.Action != request.Action || parent.Effect != request.Action + 31 ||
            parent.Player != request.Player || parent.Enemy != request.Enemy || parent.EnemyAttacks != request.EnemyAttacks ||
            request.Result.Flow != (parent.Result.Flow & (entry.SourceMode14C2 >= 8 ? 0xBF : 0xFF)) ||
            !entry.Input().Supports(request.Input(request.Environment.Clock4F, request.Environment.Clock51)))
            throw new InvalidDataException("The returning projectile lost its actual originating contact.");
        var value = battle.Events[index];
        if (value.Kind != PcBattleEventKind.FollowUp || value.Action != request.Action ||
            request.Action == 50 && (request.Result.Rank != parent.Result.Rank ||
                request.Result.Damage != parent.Result.Damage ||
                request.Result.RepeatCount != parent.Result.RepeatCount))
            throw new InvalidDataException("The returning projectile changed its retained result or source event.");
        if (battle.SkillVisuals?.GetValueOrDefault(index) is { Scene: 8 } visual &&
            (visual.Action != request.Action ||
             visual.PlayerIdentity != request.Party.Single(row => row.Index == request.Player).Record.CardId ||
             visual.EnemyIdentity != request.Enemies.Single(row => row.Index == request.Enemy).Record.CardId))
            throw new InvalidDataException("The returning projectile differs from its historical static owner.");
    }
}
