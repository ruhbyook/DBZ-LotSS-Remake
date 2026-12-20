namespace DbzLotss.RemakeRuntime;

public sealed record PcSkillPaletteImage(string Image, byte[] Indices);
public sealed record PcSkillPaletteBody(byte LeftColumns, byte RightColumns, PcShadowState? Shadows);
public sealed record PcSkillPaletteFrame(PcContinuationColor Background, PcEffectSprite[] Front, PcEffectSprite[] Back, int[] Palettes)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcSkillPaletteBody? Body { get; init; }
}
public sealed record PcSkillPalettePhase(int Phase, PcMotionFrame[] Motion, PcSkillPaletteFrame[] Frames);
public sealed record PcSkillPaletteClip(int Clip, PcSkillPaletteFrame[] Frames)
{
    public PcSkillPalettePhase[] Phases { get; init; } = [];
}

// Converted CGRAM-indexed backgrounds and nonbody effects. The complete
// entry-clock table retains source0051's byte wrap and palette timing.
public sealed class PcSkillPaletteData
{
    public PcSkillPaletteImage[] Images { get; set; } = [];
    public PcSkillPaletteClip[] Clips { get; set; } = [];
    public byte[][] Palettes { get; set; } = [];
    private Dictionary<int, PcSkillPaletteClip>? clips;
    private Dictionary<string, byte[]>? indices;

    public bool HasClip(int clip) => Clips.Any(item => item.Clip == clip);

    public static bool SupportsOwner(int scene, int action) =>
        scene == PcOrdinaryBarrageContext.Scene && action is 3 or 7 ||
        scene == PcSyougekihaContext.Scene && action == 1 ||
        scene == PcGroupedExplosionContext.Scene && action == 28 ||
        scene == PcPsychoBeamContext.Scene && action == PcPsychoBeamContext.Action;

    public static int[] RequiredPhases(PcSkillAnimationData bank, int clip)
    {
        var owners = bank.Tracks.Where(track => track.Clip == clip && SupportsOwner(track.Scene, track.Action)).ToArray();
        return Enumerable.Range(0, 8).Where(phase => owners.Any(track =>
            track.Scene is PcOrdinaryBarrageContext.Scene or PcGroupedExplosionContext.Scene ||
            track.Scene == PcPsychoBeamContext.Scene && track.Action == PcPsychoBeamContext.Action || PcSyougekihaContext.EntryParity(track.Context) == (phase & 1))).ToArray();
    }

    public PcSkillPaletteView Frame(int clip, int phase, int frame) => Frame(clip, phase, frame, 0);

    public PcSkillPaletteView Frame(int clip, int phase, int frame, int phase4F = 0)
    {
        if ((uint)phase > 255) throw new ArgumentOutOfRangeException(nameof(phase));
        if ((uint)phase4F > 7) throw new ArgumentOutOfRangeException(nameof(phase4F));
        clips ??= Clips.ToDictionary(item => item.Clip);
        indices ??= Images.ToDictionary(item => item.Image, item => item.Indices, StringComparer.Ordinal);
        if (!clips.TryGetValue(clip, out var selectedClip)) throw new InvalidDataException("Missing qualified skill palette clip.");
        var selectedPhase = selectedClip.Phases.SingleOrDefault(item => item.Phase == phase4F)
            ?? throw new InvalidDataException("The selected skill cue has no qualified motion phase.");
        if ((uint)frame >= selectedPhase.Frames.Length) throw new ArgumentOutOfRangeException(nameof(frame));
        var selected = selectedPhase.Frames[frame];
        return new(selectedPhase.Motion[frame], selected, Palettes[selected.Palettes[phase]], indices);
    }

    public static void Validate(PcGameData data)
    {
        if (data.BattleArtwork?.Skills is not { } bank || bank.PaletteAnimations is not { } palettes) return;
        if (palettes.Images is null || palettes.Clips is null || palettes.Palettes is null || palettes.Clips.Length == 0 ||
            palettes.Palettes.Length == 0 || palettes.Palettes.Any(row => row is null || row.Length != 512) ||
            palettes.Images.Any(image => image is null || image.Image is null || image.Indices is null) ||
            palettes.Images.Select(image => image.Image).Distinct(StringComparer.Ordinal).Count() != palettes.Images.Length ||
            palettes.Clips.Any(clip => clip is null || (uint)clip.Clip >= bank.Clips.Length || clip.Frames is null) ||
            palettes.Clips.Select(clip => clip.Clip).Distinct().Count() != palettes.Clips.Length)
            throw new InvalidDataException("Invalid indexed skill palette metadata.");

        var images = data.Images.ToDictionary(image => image.Id);
        var indexed = palettes.Images.ToDictionary(image => image.Image, StringComparer.Ordinal);
        var validatedBackgrounds = new HashSet<string>(StringComparer.Ordinal);
        foreach (var item in palettes.Images)
        {
            if (!images.TryGetValue(item.Image, out var image) || item.Indices.LongLength != (long)image.Width * image.Height ||
                !((image.Width is 8 or 16) && image.Height == image.Width || image.Width == 256 && image.Height == 128))
                throw new InvalidDataException("Indexed skill image geometry is invalid.");
        }
        foreach (var clip in palettes.Clips)
        {
            var required = RequiredPhases(bank, clip.Clip);
            var frames = bank.Clips[clip.Clip]?.FrameCount ?? -1;
            if (clip.Frames.Length != frames || required.Length == 0)
                throw new InvalidDataException("Indexed skill colours differ from their registered motion owner.");
            ValidateFrames(clip.Frames);
            if (clip.Phases is null || clip.Phases.Length != required.Length ||
                clip.Phases.Any(phase => phase is null || (uint)phase.Phase > 7 || phase.Motion is null || phase.Frames is null) ||
                !clip.Phases.Select(phase => phase.Phase).Order().SequenceEqual(required))
                throw new InvalidDataException("Indexed skill motion phases differ from their registered cue parities.");
            foreach (var phase in clip.Phases)
            {
                if (phase.Motion.Length != frames || phase.Frames.Length != frames ||
                    phase.Motion.Any(frame => frame is null || frame.LeftPose is < 0 or > 127 || frame.RightPose is < 0 or > 127 ||
                        frame.LeftFlags is < 0 or > 255 || frame.RightFlags is < 0 or > 255 || frame.Layers is < 0 or > 255))
                    throw new InvalidDataException("Invalid phase-specific skill motion clock or body pose.");
                ValidateFrames(phase.Frames);
            }
        }

        void ValidateFrames(PcSkillPaletteFrame[] frames)
        {
            foreach (var frame in frames)
            {
                if (frame is null || frame.Background is null || frame.Front is null || frame.Back is null ||
                    frame.Front.Length + frame.Back.Length > 128 || frame.Palettes is null || frame.Palettes.Length != 256 ||
                    frame.Palettes.AsSpan().ContainsAnyExceptInRange(0, palettes.Palettes.Length - 1))
                    throw new InvalidDataException("Invalid indexed skill palette frame.");
                if (frame.Background.Image is { } background && validatedBackgrounds.Add(background) && (!indexed.ContainsKey(background) ||
                    !images.TryGetValue(background, out var backgroundImage) || backgroundImage.Width != 256 || backgroundImage.Height != 128 ||
                    backgroundImage.Priority is null || backgroundImage.Priority.Length != 256 * 128 ||
                    backgroundImage.Priority.Any(depth => depth is not (0 or 1 or 2 or 4 or 5 or 7 or 10))))
                    throw new InvalidDataException("Invalid indexed background image or priority mask.");
                foreach (var sprite in frame.Front.Concat(frame.Back))
                {
                    if (sprite is null || sprite.Image is null || !indexed.ContainsKey(sprite.Image) || !images.TryGetValue(sprite.Image, out var spriteImage) ||
                        spriteImage.Width is not (8 or 16) || spriteImage.Height != spriteImage.Width || sprite.Depth is not (3 or 6 or 9 or 12) ||
                        sprite.X is < -256 or > 255 || sprite.Y is < 0 or > 255)
                        throw new InvalidDataException("Invalid indexed nonbody effect placement.");
                }
            }
        }
    }
}

// Each render owns its recoloured pixel cache. Source image bytes and package
// metadata remain unchanged, and no live game clock is read during rendering.
public sealed class PcSkillPaletteView
{
    private readonly byte[] palette;
    private readonly IReadOnlyDictionary<string, byte[]> indices;
    private readonly Dictionary<(PcContent Content, string Image), byte[]> pixels = [];
    public PcSkillPaletteFrame Frame { get; }
    public PcMotionFrame Motion { get; }

    internal PcSkillPaletteView(PcMotionFrame motion, PcSkillPaletteFrame frame, byte[] palette, IReadOnlyDictionary<string, byte[]> indices)
    {
        Motion = motion;
        this.palette = palette;
        this.indices = indices;
        Frame = frame;
        if (frame.Background.Fill is not null)
        {
            var color = palette[0] | palette[1] << 8;
            Frame = frame with
            {
                Background = frame.Background with { Fill = new(Expand(color), Expand(color >> 5), Expand(color >> 10)) }
            };
        }
    }

    internal void CopyColor(byte index,Span<byte> destination)
    {
        var color=palette[index*2]|palette[index*2+1]<<8;
        destination[0]=Expand(color);destination[1]=Expand(color>>5);destination[2]=Expand(color>>10);destination[3]=255;
    }

    public byte[] Pixels(PcContent content, string image)
    {
        if (pixels.TryGetValue((content, image), out var cached)) return cached;
        if (!indices.TryGetValue(image, out var colors)) throw new InvalidDataException("Skill image has no exact palette indices.");
        var source = content.Pixels(image);
        if (source.Length != colors.Length * 4) throw new InvalidDataException("Skill palette image dimensions changed.");
        var result = source.ToArray();
        for (var pixel = 0; pixel < colors.Length; pixel++)
        {
            var target = pixel * 4;
            if (source[target + 3] == 0) continue;
            var offset = colors[pixel] * 2;
            var color = palette[offset] | palette[offset + 1] << 8;
            result[target] = Expand(color);
            result[target + 1] = Expand(color >> 5);
            result[target + 2] = Expand(color >> 10);
        }
        pixels.Add((content, image), result);
        return result;
    }

    private static byte Expand(int color) => (byte)(((color & 31) << 3) | ((color & 31) >> 2));
}

public sealed partial class PcSession
{
    private static void ValidateSkillEffectPalettePhase(PcGameData data, PcBattleState battle, PcBattlePresentation presentation)
    {
        if (presentation.EffectPalettePhase is not { } phase) return;
        var visual = battle.SkillVisuals?.GetValueOrDefault(presentation.Event);
        if ((uint)phase > 255 || presentation.PalettePhase is not { } motionPhase || presentation.SkillClip is not { } clip ||
            data.BattleArtwork?.Skills?.PaletteAnimations is not { } palettes || !palettes.HasClip(clip) ||
            visual is null || !PcSkillPaletteData.SupportsOwner(visual.Scene, visual.Action))
            throw new InvalidDataException("Invalid saved skill effect palette phase.");
        if (visual.Scene == PcSyougekihaContext.Scene && PcSyougekihaContext.EntryParity(visual.Context) != (motionPhase & 1))
            throw new InvalidDataException("Saved Syougekiha motion phase differs from its selected sound parity.");
    }
}
