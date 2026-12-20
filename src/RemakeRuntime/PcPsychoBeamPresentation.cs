using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Damage;
using DbzLotss.RemakeCore.Battle.Power;

namespace DbzLotss.RemakeRuntime;

public static class PcPsychoBeamContext
{
    public const int Scene = 21, Action = 49, Actor = 56, CanonicalRecipient = 59, Context = 0;

    // Source effect50 branches on zero/positive hits. Its positive rank arms
    // share one film, before status application replaces the raw result rank.
    public static int Result(int hits) => hits == 0 ? 0 : 3;
    public static int Frames(int result) => result == 0 ? 354 : 389;
    public static bool Valid(int actor, int? target, bool enemy, bool air, int flags,
        int action, int result, int context) =>
        actor == Actor && target is null && enemy && !air && flags == 1 &&
        action == Action && result is 0 or 3 && context == Context;

    private static readonly int[] requiredBodyPoses = [0, 5, 10, 11];

    // Effect50 tests the opposing normal-body attribute. Its scripts have
    // no recipient-family or favourite-card branch. Atlas poses, offsets,
    // colours and shadows bind the actual historical fighter.
    public static bool NormalRecipient(PcGameData data, int recipient) =>
        (uint)recipient < 106 && recipient != 83 &&
        (CardBattlePower.GetOriginalCardAttribute((byte)recipient) & 128) == 0 &&
        data.BattleArtwork is { } art && (art.LargeActors[recipient] & 128) == 0 &&
        requiredBodyPoses.All(pose => data.Images.Any(image => image.Id == $"actors/{recipient}/{pose}"));

    public static bool Owner(PcGameData data, PcSave state) =>
        state is { Map: 24, RoomDoor: null, Flying: false, Battle.Encounter: 86 } &&
        data.BattleArtwork is { } art && art.MapFlags[24] == 1 &&
        art.BackgroundIndex(24, data.Map(24).TerrainAt(state.X, state.Y)) == 0;

    public static void Validate(PcGameData data)
    {
        if (data.BattleArtwork?.Skills is not { } bank) return;
        var tracks = bank.Tracks.Where(track => track.Scene == Scene && track.Action == Action).ToArray();
        if (tracks.Length == 0) return;
        if (tracks.Length != 2 || !tracks.Select(track => track.Result).Order().SequenceEqual(new[] { 0, 3 }) ||
            tracks.Any(track => !Valid(track.Actor, track.Target, track.Enemy, track.Air,
                track.Flags, track.Action, track.Result, track.Context)) || data.BattleArtwork.MapFlags[24] != 1)
            throw new InvalidDataException("Invalid native Psycho Beam owner.");
        foreach (var track in tracks)
        {
            var clip = bank.Clips[track.Clip];
            if (clip.Motion.Frames.Length != Frames(track.Result) ||
                !clip.Motion.Cues.SequenceEqual(PcPsychoBeamAudio.Cues(track.Result)) ||
                bank.PaletteAnimations?.HasClip(track.Clip) != true ||
                !PcOrdinaryBarrageContext.BodyImages(data, clip, CanonicalRecipient, Actor))
                throw new InvalidDataException("Psycho Beam requires its source motion, indexed colours and native bodies.");
        }
    }
}

public static class PcPsychoBeamAudio
{
    public const string MissCue = "battle-motion-841F5B63A1A5AB03922EBE7D24B0AD7FCA2242D17BE09AF5A084C1F6F7BCFE00";
    public const string HitCue = "battle-motion-D81EBF6ACE13FF3153ED826FFCA0FF1ABECD10388C1B37AA49E86DE08AFB7960";

    public static PcMotionCue[] Cues(int result) => result == 0
        ? [new(68, 24), new(118, 21), new(293, 4)]
        : [new(68, 24), new(118, 21)];

    public static void ValidateBank(PcGameData data, PcAudioBank audio)
    {
        if (data.BattleArtwork?.Skills is not { } bank) return;
        foreach (var track in bank.Tracks.Where(track =>
            track.Scene == PcPsychoBeamContext.Scene && track.Action == PcPsychoBeamContext.Action))
        {
            var miss = track.Result == 0;
            var cue = miss ? MissCue : HitCue;
            var frames = miss ? 195200 : 213866;
            var nonzeroEnd = miss ? 169158 : 112095;
            if (PcBattleAudioPlayback.Key(bank.Clips[track.Clip].Motion) != cue || !audio.Contains(cue))
                throw new InvalidDataException("Psycho Beam requires its matching finite source sound.");
            var clip = audio.Clip(cue);
            var sceneSamples = PcPsychoBeamContext.Frames(track.Result) * PcAudioBank.SampleRate / 60;
            if (clip.LoopStart is not null || clip.LoopEnd is not null || clip.Frames != frames || nonzeroEnd > sceneSamples ||
                clip.Samples.Skip(nonzeroEnd * 2).Any(sample => sample != 0) ||
                clip.Samples[(nonzeroEnd - 1) * 2] == 0 && clip.Samples[(nonzeroEnd - 1) * 2 + 1] == 0)
                throw new InvalidDataException("Psycho Beam sound differs from its measured finite release.");
        }
    }
}

public sealed partial class PcSession
{
    private (byte Player, byte Enemy)? CapturePsychoBeamPaletteKinds(
        BattleRecord actor, BattleRecord target, bool enemy, bool grouped)
    {
        if (!enemy || grouped) return null;
        var previousKaioken = State.Party.Any(fighter => fighter.Kaioken is { PreviousActive: true });
        return (PcActorPalettePulse.Kind(target.SlotFlags, CardBattlePowerAttribute(target.CardId), previousKaioken),
            PcActorPalettePulse.Kind(actor.SlotFlags, CardBattlePowerAttribute(actor.CardId), previousKaioken));
    }

    private void RecordPsychoBeamVisual(BattleRecord actor, BattleRecord target, BattleResultState rawResult,
        bool enemy, bool grouped, int modifier, byte staged,
        (byte Player, byte Enemy)? paletteKinds)
    {
        if (!enemy || grouped || actor.ActionId != PcPsychoBeamContext.Action ||
            actor.CardId != PcPsychoBeamContext.Actor || !PcPsychoBeamContext.NormalRecipient(Data, target.CardId) ||
            paletteKinds is not { Player: 0, Enemy: 0 } || modifier != 0 || staged != 0 ||
            rawResult.HitCount is < 0 or > 4 || rawResult.Rank is < 1 or > 4 ||
            !PcPsychoBeamContext.Owner(Data, State) || ScriptedBattleBackground is not (null or 0) ||
            Data.BattleArtwork?.Skills is not { } bank || State.Battle is not { } battle ||
            battle.Events.Count == 0 || battle.Events[^1] is not { Kind: PcBattleEventKind.PsychoBeam, Action: 49, EnemyActor: true } value ||
            battle.Hud is not { } hud || !HistoricalPsychoBeamSlots(hud, battle.Events.Count - 1, value, target.CardId))
            return;
        var result = PcPsychoBeamContext.Result(rawResult.HitCount);
        if (bank.Find(56, 49, true, false, 1, result, 0, PcPsychoBeamContext.Scene) is not { } clip ||
            bank.PaletteAnimations?.HasClip(clip) != true ||
            !PcOrdinaryBarrageContext.BodyImages(Data, bank.Clips[clip], target.CardId, actor.CardId))
            return;
        (battle.SkillVisuals ??= []).Add(battle.Events.Count - 1,
            new(49, result, 1, false, target.CardId, actor.CardId) { Scene = PcPsychoBeamContext.Scene });
    }

    private static void ValidatePsychoBeamVisual(PcGameData data, PcSave state, PcBattleState battle,
        int index, PcBattleEvent value, PcSkillVisual visual)
    {
        if (!PcPsychoBeamContext.Owner(data, state) ||
            value is not { Kind: PcBattleEventKind.PsychoBeam, Action: 49, EnemyActor: true, Ko: false, Damage: 0 } ||
            value.Actor < 0 || value.Actor >= battle.Enemies.Count || value.Target < 0 || value.Target >= state.Party.Count ||
            !PcPsychoBeamContext.NormalRecipient(data, visual.PlayerIdentity) || visual.EnemyIdentity != PcPsychoBeamContext.Actor ||
            visual.PlayerPalettePulse != 0 || visual.EnemyPalettePulse != 0 ||
            !PcPsychoBeamContext.Valid(visual.EnemyIdentity, null, value.EnemyActor, visual.Air,
                visual.Flags, visual.Action, visual.Result, visual.Context))
            throw new InvalidDataException("Invalid saved Psycho Beam owner.");
        if (battle.Hud is { } hud)
        {
            if (!HistoricalPsychoBeamSlots(hud, index, value, visual.PlayerIdentity))
                throw new InvalidDataException("Psycho Beam differs from its historical fighter slots.");
        }
        else if (index >= battle.EventCursor || battle.Presentation?.Event == index)
            throw new InvalidDataException("An active or future Psycho Beam requires its historical fighter slots.");
        if (battle.Presentation is { } presentation && presentation.Event == index &&
            (!presentation.PalettePhase.HasValue || !presentation.EffectPalettePhase.HasValue))
            throw new InvalidDataException("Saved Psycho Beam requires both entry-clock phases.");
        var bank = data.BattleArtwork!.Skills!;
        if (bank.Find(56, 49, true, false, 1, visual.Result, visual.Context, PcPsychoBeamContext.Scene) is not { } clip ||
            bank.PaletteAnimations?.HasClip(clip) != true ||
            !PcOrdinaryBarrageContext.BodyImages(data, bank.Clips[clip], visual.PlayerIdentity, visual.EnemyIdentity))
            throw new InvalidDataException("Saved Psycho Beam has no exact native body binding.");
    }

    private static bool HistoricalPsychoBeamSlots(PcBattleHud hud, int index, PcBattleEvent value, int playerIdentity) =>
        hud.Frames is { } frames && (uint)index < frames.Count &&
        frames[index] is { Party: { } party, Enemies: { } enemies } &&
        (uint)value.Actor < enemies.Length && (uint)value.Target < party.Length &&
        enemies[value.Actor] is { Id: PcPsychoBeamContext.Actor, Hp: > 0, Kaioken: false } &&
        party[value.Target] is { Hp: > 0, Kaioken: false } recipient && recipient.Id == playerIdentity;
}
