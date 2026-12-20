using DbzLotss.RemakeCore.Battle.Power;

namespace DbzLotss.RemakeRuntime;

// Source05:C0ED/C116/C1C8. This uniform RGB555 operation preserves the
// existing body atlas, column masks and sprite priorities.
public static class PcActorPalettePulse
{
    public static byte Kind(byte slotFlags, byte sourceAttribute, bool previousKaioken)
    {
        if ((sourceAttribute & 127) == 0 && previousKaioken) return 1;
        return (slotFlags & 0x24) switch
        {
            0x20 => 2,
            0x24 => 3,
            _ => 0
        };
    }

    public static bool IsBright(int initialPhase, int frame)
    {
        if ((uint)initialPhase > 7) throw new ArgumentOutOfRangeException(nameof(initialPhase));
        if (frame < 0) throw new ArgumentOutOfRangeException(nameof(frame));
        // InitializeActors supplies a fresh base palette. A first frame in
        // phase5..7 holds that base until the first actual phase4 update.
        var firstBright = (4 - initialPhase + 8) & 7;
        return frame >= firstBright && ((initialPhase + (frame & 7)) & 4) != 0;
    }

    public static ushort Color(ushort baseColor, byte kind, int initialPhase, int frame)
    {
        if (baseColor > 0x7FFF) throw new ArgumentOutOfRangeException(nameof(baseColor));
        if (kind > 3) throw new ArgumentOutOfRangeException(nameof(kind));
        var bright = IsBright(initialPhase, frame);
        return kind == 0 || !bright ? baseColor : BrightColor(baseColor, kind);
    }

    public static void CopyPixel(ReadOnlySpan<byte> source, Span<byte> destination, byte kind, bool bright)
    {
        if (source.Length < 4) throw new ArgumentException("A body pixel requires RGBA.", nameof(source));
        if (destination.Length < 4) throw new ArgumentException("A body pixel requires RGBA.", nameof(destination));
        if (kind > 3) throw new ArgumentOutOfRangeException(nameof(kind));
        source[..4].CopyTo(destination);
        if (source[3] == 0 || kind == 0 || !bright) return;
        var baseColor = (ushort)((source[0] >> 3) | ((source[1] >> 3) << 5) | ((source[2] >> 3) << 10));
        var color = BrightColor(baseColor, kind);
        destination[0] = Expand(color & 31);
        destination[1] = Expand((color >> 5) & 31);
        destination[2] = Expand((color >> 10) & 31);
    }

    private static ushort BrightColor(ushort color, byte kind)
    {
        var delta = kind switch
        {
            1 => 0x001F,
            2 => color == 0 ? 0x03FF : 0x01EF,
            3 => color == 0 ? 0x7FFF : 0x3DEF,
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        var red = Math.Min(31, (color & 31) + (delta & 31));
        var green = Math.Min(31, ((color >> 5) & 31) + ((delta >> 5) & 31));
        var blue = Math.Min(31, ((color >> 10) & 31) + ((delta >> 10) & 31));
        return (ushort)(red | (green << 5) | (blue << 10));
    }

    private static byte Expand(int color) => (byte)((color << 3) | (color >> 2));
}

public sealed partial class PcSession
{
    private static void ValidateSkillPalettePulse(PcSkillVisual visual)
    {
        if (visual.PlayerPalettePulse > 3 || visual.EnemyPalettePulse > 3)
            throw new InvalidDataException("Invalid saved body palette pulse.");
        if ((visual.PlayerPalettePulse | visual.EnemyPalettePulse) == 0) return;
        if (visual.Scene != PcOrdinaryBarrageContext.Scene || visual.Action is not (3 or 7) ||
            visual.PlayerPalettePulse == 1 && (CardBattlePower.GetOriginalCardAttribute((byte)visual.PlayerIdentity) & 127) != 0 ||
            visual.EnemyPalettePulse == 1 && (CardBattlePower.GetOriginalCardAttribute((byte)visual.EnemyIdentity) & 127) != 0)
            throw new InvalidDataException("Invalid saved body palette pulse owner.");
    }

    private static void ValidateSkillPalettePhase(PcGameData data, PcBattleState battle, PcBattlePresentation presentation)
    {
        var visual = battle.SkillVisuals?.GetValueOrDefault(presentation.Event);
        var pulsing = visual is not null && (visual.PlayerPalettePulse | visual.EnemyPalettePulse) != 0;
        var marked = presentation.SkillClip is { } clip &&
            data.BattleArtwork?.Skills?.PaletteAnimations?.HasClip(clip) == true &&
            visual is not null && PcSkillPaletteData.SupportsOwner(visual.Scene, visual.Action);
        var pulseOwner = visual is { Scene: PcOrdinaryBarrageContext.Scene, Action: 3 or 7 };
        if (presentation.PalettePhase is < 0 or > 7 || pulsing && !presentation.PalettePhase.HasValue ||
            presentation.PalettePhase.HasValue && (presentation.SkillClip is null || !(pulsing && pulseOwner || marked)))
            throw new InvalidDataException("Invalid saved body palette phase.");
    }
}
