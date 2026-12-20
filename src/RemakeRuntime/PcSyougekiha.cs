using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;

namespace DbzLotss.RemakeRuntime;

// The source geometry class retains actual native fighter identities, body
// poses and venue. Its finite clips contain dynamic planes and nonbody OAM.
public static class PcSyougekihaContext
{
    public const int Scene = 22;
    public const int DefaultClass = 0;

    public static int Hits(int context) => context & 7;
    public static int RawRank(int context) => (context >> 3) & 7;
    public static int Modifier(int context) => (context >> 6) & 7;
    public static int Palette(int context) => (context >> 9) & 15;
    public static int EntryParity(int context) => (context >> 13) & 1;
    public static int Create(int hits, int rank, int modifier, int palette)
        => Create(hits, rank, modifier, palette, 0);
    public static int Create(int hits, int rank, int modifier, int palette, int entryParity)
        => hits | (rank << 3) | (modifier << 6) | (palette << 9) | (entryParity << 13);
    public static int WithEntryParity(int context, int entryParity)
    {
        if ((uint)entryParity > 1) throw new ArgumentOutOfRangeException(nameof(entryParity));
        return (context & ~8192) | (entryParity << 13);
    }
    public static int Result(int hits, int rank) => hits == 0 ? 0 : 1 + Math.Min(3, rank);

    public static bool Valid(int actor, int? target, bool enemy, bool air, int flags, int action, int result, int context)
        => actor == DefaultClass && target is null && !enemy && !air && flags == 1 && action == 1 &&
           context is >= 0 and < 16384 && Hits(context) <= 4 && RawRank(context) <= 4 && Palette(context) is 0 or 1 &&
           Modifier(context) == (Hits(context) == 0 ? 1 : 0) && result == Result(Hits(context), RawRank(context));

    public static bool Bodies(PcGameData data, int actor, int recipient)
    {
        if ((uint)actor >= 106 || (uint)recipient >= 106 || data.BattleArtwork is not { Poses: { } poses, Motion.Visuals: { } visuals } art)
            return false;
        // Source3B0A1B distinguishes family10's geometry. Palette0/family0
        // and palette1/family10 retain separate selectors and component clips.
        return (art.LargeActors[actor] & 128) == 0 && (art.LargeActors[recipient] & 128) == 0 &&
               poses.Families[recipient] == 27 &&
               (poses.Families[actor] == 0 && visuals.PaletteStyles[actor] == 0 ||
                poses.Families[actor] == 10 && visuals.PaletteStyles[actor] == 1) &&
               data.Actor(actor).Skills.Any(skill => skill.Selector == 1);
    }

    public static void Validate(PcGameData data)
    {
        if (data.BattleArtwork?.Skills is not { } bank) return;
        var tracks = bank.Tracks.Where(track => track.Scene == Scene).ToArray();
        if (tracks.Length == 0) return;
        if (tracks.Length != 100) throw new InvalidDataException("Syougekiha requires both entry parities for both source classes.");
        foreach (var track in tracks)
        {
            if (!Valid(track.Actor, track.Target, track.Enemy, track.Air, track.Flags, track.Action, track.Result, track.Context))
                throw new InvalidDataException("Invalid Syougekiha component selector.");
            var clip = bank.Clips[track.Clip];
            PcMotionAudioReleaseData.ValidateReleaseBound(clip.Motion);
            if (clip.Motion.Frames.Length < 159 ||
                clip.Visuals.Frames.Any(frame => frame.Overlays.Length != 1 || frame.Fills.Length != 1 || frame.TerrainMask is not (0 or 4 or 8 or 12)) ||
                !clip.Visuals.Frames.Any(frame => frame.LeftColumns != 0) || !clip.Visuals.Frames.Any(frame => frame.RightColumns != 0))
                throw new InvalidDataException("Syougekiha requires source components and native body bindings.");
            if (clip.Visuals.Frames[0].Fills[0] is not null)
                throw new InvalidDataException("Syougekiha baked its initial field backdrop.");
        }
    }
}

public static class PcSyougekihaAudio
{
    public static void ValidateBank(PcGameData data, PcAudioBank audio)
    {
        if (data.BattleArtwork?.Skills is not { } bank) return;
        foreach (var index in bank.Tracks.Where(track => track.Scene == PcSyougekihaContext.Scene).Select(track => track.Clip).Distinct())
        {
            var motion = bank.Clips[index].Motion;
            var cue = PcBattleAudioPlayback.Key(motion);
            if (!audio.Contains(cue)) throw new InvalidDataException("Syougekiha requires its qualified finite sound phrase.");
            var clip = audio.Clip(cue);
            var profile = PcMotionAudioReleaseData.Release(motion);
            PcMotionAudioReleaseData.ValidateReleaseBound(motion);
            if (clip.LoopStart is not null || clip.Frames != profile.PcmFrames || !clip.Samples.Any(sample => sample != 0) ||
                clip.Samples.Skip(profile.NonzeroEnd * 2).Any(sample => sample != 0) ||
                clip.Samples[(profile.NonzeroEnd - 1) * 2] == 0 && clip.Samples[(profile.NonzeroEnd - 1) * 2 + 1] == 0)
                throw new InvalidDataException("Invalid Syougekiha finite release clock.");
        }
    }
}

public sealed partial class PcSession
{
    private bool RecordSyougekihaVisual(BattleRecord actor, BattleRecord target, BattleResultState result, bool enemy,
        byte? playerPalettePulse, byte? enemyPalettePulse)
    {
        if (enemy || actor.ActionId != 1 || State.Flying || State.RoomDoor is not null ||
            playerPalettePulse != 0 || enemyPalettePulse != 0 ||
            InKingKaiTraining || InGravityTraining || InPiccoloTraining ||
            State.Battle is not { } battle || battle.RaditzStage == PcRaditzStage.Held ||
            result.HitCount is < 0 or > 4 || result.Rank is < 0 or > 4 ||
            Data.BattleArtwork is not { Skills: { } bank } art || !PcSyougekihaContext.Bodies(Data, actor.CardId, target.CardId) ||
            battle.Events.Count == 0 || battle.Events[^1] is not { Kind: PcBattleEventKind.Damage, EnemyActor: false, Action: 1 } e ||
            battle.Hud is not { } hud || !HistoricalSyougekihaSlots(hud, battle.Events.Count - 1, e, actor.CardId, target.CardId))
            return false;

        var flags = BattleVisualFlags;
        var palette = art.Motion!.Visuals!.PaletteStyles[actor.CardId];
        var modifier = result.HitCount == 0 ? 1 : battle.RetainedAttackModifier;
        var context = PcSyougekihaContext.Create(result.HitCount, result.Rank, modifier, palette);
        var kind = PcSyougekihaContext.Result(result.HitCount, result.Rank);
        if (!PcSyougekihaContext.Valid(PcSyougekihaContext.DefaultClass, null, false, false, flags, actor.ActionId, kind, context) ||
            bank.Find(actor.CardId, actor.ActionId, false, false, flags, kind, context, PcSyougekihaContext.Scene) is not { } index ||
            !PcOrdinaryBarrageContext.BodyImages(Data, bank.Clips[index], actor.CardId, target.CardId))
            return false;

        (battle.SkillVisuals ??= []).Add(battle.Events.Count - 1,
            new(1, kind, flags, false, actor.CardId, target.CardId) { Scene = PcSyougekihaContext.Scene, Context = context });
        return true;
    }

    private static void ValidateSyougekihaVisual(PcGameData data, PcSave state, PcBattleState battle, int index,
        PcBattleEvent e, PcSkillVisual visual)
    {
        var art = data.BattleArtwork!;
        if (e.EnemyActor || e.Kind != PcBattleEventKind.Damage || e.Action != 1 || visual.Action != 1 ||
            e.Actor < 0 || e.Actor >= state.Party.Count || e.Target < 0 || e.Target >= battle.Enemies.Count ||
            state.Flying || state.RoomDoor is not null || battle.RaditzStage == PcRaditzStage.Held ||
            !MatchesBattleVisualFlags(data,state,visual.Flags) || !PcSyougekihaContext.Bodies(data, visual.PlayerIdentity, visual.EnemyIdentity) ||
            !PcSyougekihaContext.Valid(PcSyougekihaContext.DefaultClass, null, e.EnemyActor, visual.Air, visual.Flags, visual.Action, visual.Result, visual.Context) ||
            PcSyougekihaContext.Palette(visual.Context) != art.Motion!.Visuals!.PaletteStyles[visual.PlayerIdentity])
            throw new InvalidDataException("Invalid saved Syougekiha component owner.");

        if (index >= battle.EventCursor && battle.Presentation?.Event != index && PcSyougekihaContext.EntryParity(visual.Context) != 0)
            throw new InvalidDataException("A pending Syougekiha cannot select its presentation clock early.");

        if (battle.Hud is { } hud)
        {
            if (!HistoricalSyougekihaSlots(hud, index, e, visual.PlayerIdentity, visual.EnemyIdentity))
                throw new InvalidDataException("Syougekiha differs from its historical fighter slots.");
        }
        else if (index >= battle.EventCursor || battle.Presentation?.Event == index)
            throw new InvalidDataException("An active or future Syougekiha requires its historical fighter slots.");

        // Later damage can KO the caster. The recorded pre-contact body and
        // HP belong to this event even after the completed round retires HUD.
        var bank = art.Skills!;
        if (bank.Find(visual.PlayerIdentity, visual.Action, false, false, visual.Flags, visual.Result, visual.Context, PcSyougekihaContext.Scene) is not { } clip ||
            !PcOrdinaryBarrageContext.BodyImages(data, bank.Clips[clip], visual.PlayerIdentity, visual.EnemyIdentity))
            throw new InvalidDataException("Saved Syougekiha has no exact native body binding.");
    }

    private static bool HistoricalSyougekihaSlots(PcBattleHud hud, int index, PcBattleEvent e, int actor, int target)
        => hud.Frames is { } frames && (uint)index < frames.Count && frames[index] is { Party: { } party, Enemies: { } enemies } &&
           (uint)e.Actor < party.Length && (uint)e.Target < enemies.Length &&
           party[e.Actor] is { Hp: > 0 } caster && enemies[e.Target] is { Hp: > 0 } recipient && caster.Id == actor && recipient.Id == target;
}
