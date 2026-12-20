namespace DbzLotss.RemakeRuntime;

public sealed record PcPlanningBackgroundFrame(byte[] Indices, ushort[] Palette);

// Indexed Mode1 BG2 snapshots preserve palette identity. Profile3 obtains
// its64source colours from unmodified per-map source palettes.
public sealed class PcPlanningBackgroundData
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcPlanningFieldUnderlayData? RetainedField {get;set;}
    public byte[] MapIndices { get; set; } = [];
    public Dictionary<int, PcPlanningBackgroundFrame> Frames { get; set; } = [];
    public Dictionary<int, ushort[]> MapPalettes { get; set; } = [];

    internal static void Validate(PcPlanningBackgroundData? data)
    {
        if (data is null) return;
        if (data.MapIndices is not { Length: 48 } || data.MapIndices.Any(index => index > 6) ||
            data.MapPalettes is null || data.MapPalettes.Any(pair => pair.Key is < 0 or >= 48 || pair.Value is not { Length: 64 }) ||
            data.Frames is null || Enumerable.Range(0, 7).Any(index => !data.Frames.ContainsKey(index)) ||
            data.Frames.Any(pair => pair.Key is < 0 or > 6 || pair.Value is null ||
                pair.Value.Indices is not { Length: 256 * 239 } || pair.Value.Indices.Any(index => index >= 128) ||
                pair.Value.Palette is not { Length: 128 }))
            throw new InvalidDataException("Invalid original planning background metadata.");
    }

    internal bool TryDraw(PcSession game, Span<byte> output)
    {
        var map = game.BattleVisualMap;
        if ((uint)map >= MapIndices.Length) return false;
        var flags = game.Data.BattleArtwork!.MapFlags[map];
        // 06:EAD4/EB52 test flight and the special graphic flag before the
        // scripted164B override, then use the ordinary48-entry map table.
        var special = game.PlanningScriptedBackground;
        var index = game.State.Flying ? (flags & 1) != 0 ? 5 : 2 :
            (flags & 0x10) != 0 ? 6 : special ?? MapIndices[map];
        var frame = Frames[index];
        if (output.Length != frame.Indices.Length * 4) throw new ArgumentException("Wrong planning viewport.", nameof(output));
        var palette = frame.Palette.ToArray();
        if (index == 3)
        {
            if (!MapPalettes.TryGetValue(map, out var field)) return false;
            // Ground metadata clears one colour at source0242. Background
            // copy06:EAD4 must retain the original field palette word instead.
            field.AsSpan().CopyTo(palette.AsSpan(64));
        }
        Span<byte> rgba = stackalloc byte[128 * 4];
        for (var colour = 0; colour < 128; colour++)
        {
            var rgb = palette[colour];
            for (var channel = 0; channel < 3; channel++)
            { var component = rgb >> (channel * 5) & 31; rgba[colour * 4 + channel] = (byte)(component << 3 | component >> 2); }
            rgba[colour * 4 + 3] = 255;
        }
        for (var pixel = 0; pixel < frame.Indices.Length; pixel++)
            rgba.Slice(frame.Indices[pixel] * 4, 4).CopyTo(output.Slice(pixel * 4, 4));
        RetainedField?.Draw(game,index,palette,output);
        return true;
    }
}

public sealed partial class PcSession
{
    internal int? PlanningScriptedBackground => InGravityTraining ? 6 : InKingKaiTraining || PiccoloTrainingVisualsActive || State.Story?.Piccolo?.Phase == PcNamekPiccoloPhase.StoryBattle ? 1 :
        InFriezaCombat || FirstFriezaContactArena || ThirdFriezaInitialArena ? 4 :
        CaveGuardBattleActive || NailDoubleBattleActive ? 3 : NamekWarriorBattleActive ? 4 :
        State.Story?.Stage == PcStoryStage.PopoBattle && State.Battle is not null ? 0 : null;
}
