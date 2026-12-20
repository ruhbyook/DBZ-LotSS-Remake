using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Content.Effects;
using DbzLotss.RemakeCore.Random;

namespace DbzLotss.RemakeRuntime;

public sealed record PcNativePhysicalEntry(EffectPhysicalContinuationKind Kind,
    byte SourceMode14C2, int ParentEvent)
{
    internal EffectPhysicalContinuationEntry Input() => new(Kind, SourceMode14C2);
}

public sealed partial class PcSession
{
    private static bool SupportsCapturedNativeEntry(PcNativeSelectedSkillRequest request,
        EffectOrdinarySkillInput input)
    {
        if(request.GohanReaction is {Rage:false} fear)return fear.Input().Supports(input);
        if (request.StatusSkipped) return EffectOrdinarySkillInitializer.SupportsSkippedTurn(input);
        if (request.EscapeAttempt is not null) return EffectOrdinarySkillInitializer.SupportsEscape(input);
        if (request.ProjectileReturn is { } returned) return returned.Input().Supports(input);
        if (request.PhysicalEntry is { } physical) return physical.Input().Supports(input);
        if (request.HelperSupport is { } helper) return helper.Input().Supports(input);
        if (request.MoonSupport is not null) return EffectOrdinarySkillInitializer.SupportsMoon(input);
        if (request.SpiritBombCharge is not null) return EffectOrdinarySkillInitializer.SupportsSpiritBomb(input);
        if (request.Action == 0) return EffectOrdinarySkillInitializer.SupportsPhysical(input);
        if (request.Group is not null) return EffectOrdinarySkillInitializer.SupportsGrouped(input);
        return EffectOrdinarySkillInitializer.Supports(input) ||
            (request.Header?.Kaioken is not null || request.Copy is not null || request.DefenseBoost is not null || request.PowerBoost is not null) &&
                EffectOrdinarySkillInitializer.SupportsImmediate(input);
    }

    private PcNativeSelectedSkillRequest? CaptureNativePhysicalContinuation(BattleRecord[] players,
        BattleRecord[] enemies, int actorIndex, bool enemy, int targetIndex, BattleResultState result,
        byte modifier, byte latch, byte staged, byte repeated, OriginalRandomState? random,
        int? parentEvent, EffectPhysicalContinuationKind kind, bool afterFollowUp = false)
    {
        if (Content.NativeBattleGraphics is null || random is null || parentEvent is not { } parentIndex ||
            State.Battle?.NativeSkills?.GetValueOrDefault(parentIndex) is not { } parent ||
            staged != 0 || InKingKaiTraining || InGravityTraining || InPiccoloTraining ||
            Data.BattleArtwork is not { } artwork || (uint)State.Map >= artwork.MapFlags.Length)
            return null;
        var actor = (enemy ? enemies : players)[actorIndex];
        var target = (enemy ? players : enemies)[targetIndex];
        if (actor.CurrentHp == 0 || target.CurrentHp == 0 ||
            (CardBattlePowerAttribute(actor.CardId) & 128) != 0 ||
            (kind == EffectPhysicalContinuationKind.Counter && (CardBattlePowerAttribute(target.CardId) & 128) != 0) ||
            players[enemy ? targetIndex : actorIndex].CardId == 83)
            return null;
        var selectedEffect = kind == EffectPhysicalContinuationKind.FollowUp
            ? (byte?)0x12 : SelectNativePhysicalEffect(actor, target, latch);
        if (selectedEffect is not { } effect) return null;
        var mode = (byte)((enemy ? 1 : 0) |
            (kind == EffectPhysicalContinuationKind.FollowUp ? 8 : 2 | (afterFollowUp ? 8 : 0)));
        var entry = new PcNativePhysicalEntry(kind, mode, parentIndex);
        // BBxx clears the prior skill40bit. It does not derive a new80bit
        // from the continuation's incremented repeated-target count.
        var flow = (byte)(parent.Result.Flow & 0xBF);
        var terrain = BattleTerrain;
        var environment = new EffectOrdinarySkillEnvironment(checked((byte)State.Map),
            BattleVisualFlags, checked((byte)State.Battle.Encounter),
            CombatBackgroundIndex(terrain), checked((byte)terrain),
            State.Flying, unchecked((ushort)State.Ticks), FrameCounter,
            State.Party.Any(fighter => fighter.Kaioken is { PreviousActive: true })) { BountyCourse = InBountyCourse };
        return PcNativeSelectedSkillRequest.Capture(players, enemies,
            State.Battle.Enemies.Select(fighter => fighter.FormationSlot).ToArray(), actorIndex, enemy,
            targetIndex, result, modifier, latch, staged, flow, repeated, environment,
            random.Attack, random.Defense, effect) with
        {
            // A counter is a physical event while the actual defender's queued
            // ActionId/card fields remain unchanged in its captured row.
            Action = 0, Effect = effect, PhysicalEntry = entry, CaptionSpeed = checked((byte)TextSpeed), OwnsGraphicsEntry = true
        };
    }

    private static void ValidateNativePhysicalContinuation(PcBattleState battle, int index,
        PcNativeSelectedSkillRequest request)
    {
        if (request.PhysicalEntry is not { } entry) return;
        if (entry.Kind==EffectPhysicalContinuationKind.Pursuit)
        {
            ValidateNativePursuit(battle,index,request);
            return;
        }
        if (entry.ParentEvent < 0 || entry.ParentEvent >= index || request.Group is not null ||
            battle.NativeSkills?.GetValueOrDefault(entry.ParentEvent) is not { } parent ||
            parent.PhysicalEntry?.Kind == EffectPhysicalContinuationKind.Counter ||
            request.Result.Flow != (parent.Result.Flow & 0xBF) ||
            request.Player != parent.Player || request.Enemy != parent.Enemy ||
            !entry.Input().Supports(request.Input(request.Environment.Clock4F, request.Environment.Clock51)))
            throw new InvalidDataException("Captured physical continuation lost its original contact.");
        var value = battle.Events[index];
        if (entry.Kind == EffectPhysicalContinuationKind.FollowUp)
        {
            var actor = (request.EnemyAttacks ? request.Enemies : request.Party)
                .Single(row => row.Index == (request.EnemyAttacks ? request.Enemy : request.Player)).Record;
            if ((CardBattlePowerAttribute(actor.CardId) & 128) != 0 ||
                value.Kind != PcBattleEventKind.FollowUp || request.EnemyAttacks != parent.EnemyAttacks ||
                entry.SourceMode14C2 != ((request.EnemyAttacks ? 1 : 0) | 8))
                throw new InvalidDataException("Captured physical followup changed its original source side.");
            // An absent static profile can still use the native program.
            // When present, its existing owner must identify the same bodies.
            if (battle.SkillVisuals?.GetValueOrDefault(index) is { } visual &&
                (visual.Scene != 7 || PcContinuationVisualContext.Kind(visual.Context) != 1 ||
                 visual.PlayerIdentity != request.Party.Single(row => row.Index == request.Player).Record.CardId ||
                 visual.EnemyIdentity != request.Enemies.Single(row => row.Index == request.Enemy).Record.CardId))
                throw new InvalidDataException("Captured followup differs from its historical static owner.");
        }
        else
        {
            var afterFollowUp = parent.PhysicalEntry?.Kind == EffectPhysicalContinuationKind.FollowUp;
            var expectedMode = (request.EnemyAttacks ? 1 : 0) | 2 | (afterFollowUp ? 8 : 0);
            if (value.Kind != PcBattleEventKind.Counterattack || parent.Action != 0 ||
                request.EnemyAttacks == parent.EnemyAttacks || entry.SourceMode14C2 != expectedMode)
                throw new InvalidDataException("Captured counter changed its original reversed side or mode.");
        }
    }
}
