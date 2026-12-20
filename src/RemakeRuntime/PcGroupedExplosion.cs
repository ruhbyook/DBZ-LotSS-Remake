using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;

namespace DbzLotss.RemakeRuntime;

// Contact coordinates belong to the existing group transaction. Clips contain
// shared source components and obtain both fighter bodies from the saved HUD.
public static class PcGroupedExplosionContext
{
    public const int Scene = 23;
    public static int Hits(int context) => context & 7;
    public static int RawRank(int context) => (context >> 3) & 7;
    public static int Modifier(int context) => (context >> 6) & 7;
    public static int Ordinal(int context) => (context >> 9) & 15;
    public static int Count(int context) => (context >> 13) & 15;
    public static int PhysicalTarget(int context) => (context >> 17) & 15;
    public static bool First(int context) => Ordinal(context) == 0;
    public static int Result(int hits, int rank) => hits == 0 ? 0 : 1 + Math.Min(3, rank);

    public static int Create(int hits, int rank, int modifier, int ordinal, int count, int target)
    {
        if (hits is < 0 or > 4 || rank is < 0 or > 4 || modifier != (hits == 0 ? 1 : 0) ||
            count is < 2 or > 9 || ordinal < 0 || ordinal >= count || target is < 0 or > 8)
            throw new ArgumentException("Invalid source grouped explosion contact.");
        return hits | (rank << 3) | (modifier << 6) | (ordinal << 9) | (count << 13) | (target << 17);
    }

    public static bool NormalRecipient(int recipient) => recipient is 0 or 1 or 9 or 10 or 11 or 12 or 13;

    // This revision reuses only the source-closed actual H3/R2 contact. Raw
    // transaction coordinates stay in the save and historical HUD unchanged.
    public static bool ReusableContact(int context)
        => context is >= 0 and < 2097152 && Hits(context) == 3 && RawRank(context) == 2 &&
           Modifier(context) == 0 && Count(context) is >= 2 and <= 5 &&
           Ordinal(context) < Count(context) && PhysicalTarget(context) <= 8;

    public static (int Context, int Recipient)? SharedLookup(int actor, int? recipient,
        bool enemy, bool air, int flags, int action, int result, int context)
    {
        if (actor != 14 || recipient is not { } target || !NormalRecipient(target) ||
            !enemy || air || flags != 0 || action != 28 || result != 3 || !ReusableContact(context))
            return null;
        var first = First(context);
        return (Create(3, 2, 0, first ? 0 : 1, 2, first ? 0 : 1), first ? 9 : 1);
    }

    public static bool Valid(int actor, int? target, bool enemy, bool air, int flags, int action, int result, int context)
        => actor == 14 && (target is 1 or 9 || target is { } recipient && NormalRecipient(recipient) && ReusableContact(context)) &&
           enemy && !air && flags == 0 && action == 28 &&
           context is >= 0 and < 2097152 && Hits(context) <= 4 && RawRank(context) <= 4 &&
           Modifier(context) == (Hits(context) == 0 ? 1 : 0) && Count(context) is >= 2 and <= 9 &&
           Ordinal(context) < Count(context) && PhysicalTarget(context) <= 8 &&
           result == Result(Hits(context), RawRank(context));

    // The seven normal Nappa recipients share the source marker7 pair9/7.
    // Atlas pixels, family offsets, depth and shadow styles remain identity-bound.
    public static bool Bodies(PcGameData data, int caster, int recipient)
    {
        if (caster != 14 || !NormalRecipient(recipient) || data.BattleArtwork is not { Poses: { } poses } art ||
            (art.LargeActors[caster] & 128) != 0 || (art.LargeActors[recipient] & 128) != 0)
            return false;
        var family = recipient switch { 0 => 0, 1 => 1, _ => recipient - 5 };
        return poses.Families[recipient] == family;
    }

    public static (int Frames, string Cue) Profile(int context) => First(context)
        ? (461, "battle-motion-98B0FE65B85492587D2B2852D7C401AB7C42D1A33F098C6FE94018A7ED6017FB")
        : (125, "battle-motion-FA4A121C0DB52AE9E248B96EB3F49AF7F774325FD76961B2204E317101453A3F");

    public static void Validate(PcGameData data)
    {
        if (data.BattleArtwork?.Skills is not { } bank) return;
        foreach (var track in bank.Tracks.Where(track => track.Scene == Scene))
        {
            if (!Valid(track.Actor, track.Target, track.Enemy, track.Air, track.Flags, track.Action, track.Result, track.Context))
                throw new InvalidDataException("Invalid source grouped explosion selector.");
            var clip = bank.Clips[track.Clip];
            var profile = Profile(track.Context);
            if (clip.Motion.Frames.Length != profile.Frames || clip.Effects.Length != profile.Frames ||
                clip.Visuals.Frames.Length != profile.Frames || PcBattleAudioPlayback.Key(clip.Motion) != profile.Cue ||
                bank.PaletteAnimations is not { } palettes || !palettes.HasClip(track.Clip) ||
                !PcSkillPaletteData.RequiredPhases(bank, track.Clip).SequenceEqual(Enumerable.Range(0, 8)))
                throw new InvalidDataException("Incomplete grouped explosion source components or indexed clock phases.");
            PcMotionAudioReleaseData.ValidateReleaseBound(clip.Motion);
        }
    }
}

public sealed partial class PcSession
{
    // Called before PostDamage, which may remove the target's charged flag.
    private (byte Player, byte Enemy)? CaptureGroupedExplosionPaletteKinds(
        BattleRecord actor, BattleRecord target, bool enemy, bool grouped, int action)
    {
        if (!enemy || !grouped || action != 28) return null;
        var previousKaioken = State.Party.Any(fighter => fighter.Kaioken is { PreviousActive: true });
        return (PcActorPalettePulse.Kind(target.SlotFlags, CardBattlePowerAttribute(target.CardId), previousKaioken),
            PcActorPalettePulse.Kind(actor.SlotFlags, CardBattlePowerAttribute(actor.CardId), previousKaioken));
    }

    private bool RecordGroupedExplosionVisual(BattleRecord actor, BattleRecord target, BattleResultState result,
        bool enemy, int modifier, int ordinal, int count, int targetIndex,
        (byte Player, byte Enemy)? paletteKinds)
    {
        if (!enemy || actor.ActionId != 28 || paletteKinds is not { Player: 0, Enemy: 0 } ||
            State.Map != 5 || State.Flying || State.RoomDoor is not null ||
            State.Battle is not { Encounter: 20 } battle ||
            Data.BattleArtwork is not { Skills: { } bank } art ||
            !PcGroupedExplosionContext.Bodies(Data, actor.CardId, target.CardId) ||
            result.HitCount is < 0 or > 4 || result.Rank is < 0 or > 4 ||
            modifier != (result.HitCount == 0 ? 1 : 0) || count is < 2 or > 9 ||
            ordinal < 0 || ordinal >= count || targetIndex is < 0 or > 8 ||
            battle.Events.Count == 0 ||
            battle.Events[^1] is not { Kind: PcBattleEventKind.Damage, EnemyActor: true, Action: 28 } value ||
            value.Target != targetIndex || battle.Hud is not { } hud)
            return false;
        var index = battle.Events.Count - 1;
        if (!HistoricalGroupedExplosionSlots(hud, index, value, actor.CardId, target.CardId)) return false;
        var flags = BattleVisualFlags;
        var context = PcGroupedExplosionContext.Create(result.HitCount, result.Rank, modifier, ordinal, count, targetIndex);
        var kind = PcGroupedExplosionContext.Result(result.HitCount, result.Rank);
        if (!PcGroupedExplosionContext.Valid(actor.CardId, target.CardId, true, false, flags, 28, kind, context) ||
            bank.Find(actor.CardId, 28, true, false, flags, kind, context, PcGroupedExplosionContext.Scene, target.CardId) is not { } clip ||
            bank.PaletteAnimations?.HasClip(clip) != true ||
            !PcOrdinaryBarrageContext.BodyImages(Data, bank.Clips[clip], target.CardId, actor.CardId))
            return false;
        ValidateGroupedExplosionHistory(battle, index, value, context);
        (battle.SkillVisuals ??= []).Add(index,
            new(28, kind, flags, false, target.CardId, actor.CardId)
            {
                Scene = PcGroupedExplosionContext.Scene,
                Context = context
            });
        return true;
    }

    private static void ValidateGroupedExplosionVisual(PcGameData data, PcSave state, PcBattleState battle,
        int index, PcBattleEvent value, PcSkillVisual visual)
    {
        var art = data.BattleArtwork!;
        if (state.Map != 5 || state.Flying || state.RoomDoor is not null || battle.Encounter != 20 ||
            value is not { Kind: PcBattleEventKind.Damage, EnemyActor: true, Action: 28 } ||
            value.Actor < 0 || value.Actor >= battle.Enemies.Count || value.Target < 0 || value.Target >= state.Party.Count ||
            visual.PlayerPalettePulse != 0 || visual.EnemyPalettePulse != 0 ||
            !MatchesBattleVisualFlags(data,state,visual.Flags) ||
            !PcGroupedExplosionContext.Bodies(data, visual.EnemyIdentity, visual.PlayerIdentity) ||
            !PcGroupedExplosionContext.Valid(visual.EnemyIdentity, visual.PlayerIdentity, true, visual.Air, visual.Flags, visual.Action, visual.Result, visual.Context) ||
            PcGroupedExplosionContext.PhysicalTarget(visual.Context) != value.Target)
            throw new InvalidDataException("Invalid saved grouped explosion component owner.");
        ValidateGroupedExplosionHistory(battle, index, value, visual.Context);
        if (battle.Presentation is { } presentation && presentation.Event == index &&
            (!presentation.PalettePhase.HasValue || !presentation.EffectPalettePhase.HasValue))
            throw new InvalidDataException("Grouped explosion playback requires both captured source clock phases.");
        if (battle.Hud is { } hud)
        {
            if (!HistoricalGroupedExplosionSlots(hud, index, value, visual.EnemyIdentity, visual.PlayerIdentity))
                throw new InvalidDataException("Grouped explosion differs from its historical fighter slots.");
        }
        else if (index >= battle.EventCursor || battle.Presentation?.Event == index)
            throw new InvalidDataException("An active or future grouped explosion requires its historical fighter slots.");
        if (art.Skills!.Find(visual.EnemyIdentity, visual.Action, true, false, visual.Flags, visual.Result,
                visual.Context, PcGroupedExplosionContext.Scene, visual.PlayerIdentity) is not { } clip ||
            art.Skills.PaletteAnimations?.HasClip(clip) != true ||
            !PcOrdinaryBarrageContext.BodyImages(data, art.Skills.Clips[clip], visual.PlayerIdentity, visual.EnemyIdentity))
            throw new InvalidDataException("Grouped explosion has no qualified native body binding.");
    }

    private static bool HistoricalGroupedExplosionSlots(PcBattleHud hud, int index, PcBattleEvent value,
        int casterIdentity, int targetIdentity)
        => (uint)index < hud.Frames.Count && hud.Frames[index] is { Party: { } party, Enemies: { } enemies } &&
           (uint)value.Actor < enemies.Length && (uint)value.Target < party.Length &&
           enemies[value.Actor] is { Hp: > 0, Kaioken: false } caster &&
           party[value.Target] is { Hp: > 0, Kaioken: false } target &&
           caster.Id == casterIdentity && target.Id == targetIdentity;

    private static void ValidateGroupedExplosionHistory(PcBattleState battle, int index, PcBattleEvent value, int context)
    {
        var header = index - 1;
        while (header >= 0 && battle.Events[header].Kind != PcBattleEventKind.GroupAttack) header--;
        if (header < 0 || battle.Events[header] is not { EnemyActor: true, Action: 28 } start || start.Actor != value.Actor)
            throw new InvalidDataException("Grouped explosion has no preceding actual group header.");
        var ordinal = 0;
        var previousTarget = -1;
        for (var contact = header + 1; contact <= index; contact++, ordinal++)
        {
            var current = battle.Events[contact];
            if (current is not { Kind: PcBattleEventKind.Damage, EnemyActor: true, Action: 28 } ||
                current.Actor != start.Actor || current.Target <= previousTarget ||
                contact == header + 1 && current.Target != start.Target)
                throw new InvalidDataException("Grouped explosion contact order differs from its actual group.");
            previousTarget = current.Target;
        }
        if (ordinal - 1 != PcGroupedExplosionContext.Ordinal(context) ||
            ordinal > PcGroupedExplosionContext.Count(context) ||
            PcGroupedExplosionContext.PhysicalTarget(context) != value.Target)
            throw new InvalidDataException("Grouped explosion first/rest coordinates differ from its actual contact.");
    }
}
