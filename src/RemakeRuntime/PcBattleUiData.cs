using System.Text.Json.Serialization;

namespace DbzLotss.RemakeRuntime;

// Resolved original menu art. These assets have no effect on the battle domain.
public sealed class PcBattleUiData
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public PcEncounterIntroductionArtwork? Introduction { get; set; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public PcEncounterCaptionPage? SaiyanContact {get;set;}
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcBattleResultArtwork? Results { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcPlanningBackgroundData? PlanningBackgrounds { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcRaditzSpArtwork? RaditzSupport { get; set; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public PcRaditzDialogueArtwork? RaditzDialogue {get;set;}
    public byte[] Font { get; set; } = [];
    public ushort[] Palette { get; set; } = [];
    public ushort[] CombatTiles { get; set; } = [];
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public PcScouterUiData? Scouter { get; set; }
    public ushort[] FavoriteTiles { get; set; } = [];
    public Dictionary<int, ushort[]> Templates { get; set; } = [];
    public Dictionary<int, PcBattleUiTiles> Resources { get; set; } = [];
    public Dictionary<int, PcBattleUiWindow> Windows { get; set; } = [];
    public Dictionary<int, PcBattleUiSprite> Portraits { get; set; } = [];
    public Dictionary<int, PcBattleUiSprite> ItemPortraits { get; set; } = [];
    public Dictionary<int, PcBattleUiSprite> LeftPortraits { get; set; } = [];
    public Dictionary<int, PcBattleUiSprite> RightPortraits { get; set; } = [];
    public Dictionary<int, PcBattleUiSprite> PlanningActors { get; set; } = [];
    public Dictionary<int, PcBattleUiSprite> SmallPlanningActors { get; set; } = [];
    public Dictionary<int, PcBattleUiGround> PlanningGround { get; set; } = [];
    public Dictionary<int, ushort[]> PlanningPalettes { get; set; } = [];
    public Dictionary<int, int[]> PlanningPositions { get; set; } = [];
    public Dictionary<int, ushort[]> MessageTiles { get; set; } = [];
    internal PcBattleUiData WithHeroLabels()
    {
        var copy = (PcBattleUiData)MemberwiseClone();
        copy.Labels = new(Labels);
        return copy;
    }
    public Dictionary<int, byte[]> Labels { get; set; } = [];
    public Dictionary<int, byte[]> ActorLabels { get; set; } = [];
    public Dictionary<int, byte[]> ActionLabels { get; set; } = [];
    public Dictionary<int, byte[]> ItemLabels { get; set; } = [];
    public int[] EnemyRows { get; set; } = [];
    public Dictionary<string, int> Glyphs { get; set; } = [];

    internal static void Validate(PcBattleUiData? art)
    {
        if (art is null) return;
        if(art.RaditzSupport is {} sp)
        {
            if(sp.Windows is null || sp.Resources is not {Length:>0} || new[]{0x38,0x39}.Any(id=>!sp.Windows.TryGetValue(id,out var window)||window.Width is <2 or >32||window.Height is <2 or >32))
                throw new InvalidDataException("Incomplete Raditz SP artwork.");
            new PcRaditzSpCaption(0,2,[]).Validate(sp);
        }
        PcRaditzDialogueArtwork.Validate(art.RaditzDialogue);
        PcScouterUiData.Validate(art.Scouter);
        PcPlanningBackgroundData.Validate(art.PlanningBackgrounds);
        if (art.Results is { } results)
        {
            if (results.Resources is not { Length: > 0 }) throw new InvalidDataException("Missing battle result resources.");
            _ = new DbzLotss.RemakeCore.Content.Effects.EffectGraphicsData(results.Resources);
        }
        if (art.Font is not { Length: 0x1800 } || art.Palette is not { Length: 32 } || art.CombatTiles is not { Length: 1024 } || art.FavoriteTiles is not { Length: 8 } ||
            art.Glyphs is null || !art.Glyphs.ContainsKey("?") ||
            art.Windows is null || art.Templates is null || art.Resources is null || art.Labels is null ||
            art.MessageTiles is null || art.MessageTiles.Values.Any(words => words is not { Length: 1024 }) ||
            art.ActorLabels is null || art.ActionLabels is null || art.ItemLabels is null || art.Portraits is null ||
            art.ItemPortraits is null || art.LeftPortraits is null || art.RightPortraits is null ||
            art.PlanningActors is null || art.SmallPlanningActors is null || art.PlanningGround is null || art.PlanningPalettes is null || art.PlanningPositions is null || art.EnemyRows is not { Length: 5 } ||
            new[] { 0x35, 0x36, 0x37, 0x4B, 0x4C }.Any(id => !art.Templates.ContainsKey(id)) ||
            new[] { 0x0B, 0x0E, 0x13, 0x21, 0x22, 0x23, 0x24, 0x26, 0x27, 0x28, 0x49, 0x4B }.Any(id => !art.Windows.ContainsKey(id)) ||
            new[] { 0x17, 0x18, 0x19, 0x1C, 0x1D }.Any(id => !art.Labels.ContainsKey(id)) ||
            art.Templates.Values.Any(tiles => tiles is not { Length: 1024 }) ||
            art.Resources.Values.Any(resource => resource is null || resource.Columns is < 1 or > 32 ||
                resource.Rows is < 1 or > 32 || resource.Words is null ||
                resource.Words.Length != resource.Columns * resource.Rows) ||
            !art.Resources.ContainsKey(0x2A) || !art.Resources.ContainsKey(0xFF2C) ||
            !art.Resources.ContainsKey(0x0827) ||
            art.Windows.Values.Any(window => window is null || window.Destination is < 0 or >= 2048 ||
                window.Width is < 0 or > 32 || window.Height is < 0 or > 32) ||
            art.PlanningPositions.Values.Any(positions => positions is not { Length: 10 }) ||
            art.PlanningPalettes.Values.Any(palette => palette is not { Length: 96 }) ||
            art.PlanningGround.Values.Any(ground => ground is null || ground.Width is < 1 or > 256 ||
                ground.Indices is null || ground.Indices.Length != ground.Width * 8 || ground.Indices.Any(index => index >= 96)) ||
            art.Labels.Values.Concat(art.ActorLabels.Values).Concat(art.ActionLabels.Values).Concat(art.ItemLabels.Values)
                .Any(label => label is null || label.Length > 64))
            throw new InvalidDataException("Invalid original battle interface artwork.");
        PcEncounterIntroductionArtwork.Validate(art.Introduction);
        if(art.SaiyanContact is{} contact)PcEncounterIntroductionArtwork.Validate(new(){Pages=[contact,contact,contact]});
        foreach (var sprite in art.Portraits.Values.Concat(art.ItemPortraits.Values).Concat(art.LeftPortraits.Values)
                     .Concat(art.RightPortraits.Values).Concat(art.PlanningActors.Values).Concat(art.SmallPlanningActors.Values))
            if (sprite is null || sprite.Width is < 1 or > 256 || sprite.Height is < 1 or > 256 ||
                sprite.Pixels is null || sprite.Pixels.Length != sprite.Width * sprite.Height * 4 ||
                sprite.Priority is { } priority && (priority.Length != sprite.Width * sprite.Height ||
                    priority.Any(value => value is not (0 or 3 or 6 or 9 or 12))))
                throw new InvalidDataException("Invalid original battle interface sprite.");
    }
}

public sealed record PcBattleUiTiles(int Columns, int Rows, ushort[] Words);
public sealed record PcBattleUiWindow(int Destination, int Width, int Height, int Cursor);
public sealed record PcBattleUiSprite(int Width, int Height, int OriginX, int OriginY, byte[] Pixels)
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public byte[]? Priority { get; init; }
}
public sealed record PcBattleUiGround(int Width, int X, int Y, byte[] Indices);
public enum PcBattleUiMode { Commands, Attack, Fighters, Cards, Skills, Targets, Status, Items, Run, Playback,
    TrainingCommands, TrainingStop, TrainingMenu, GeneralMenu, AllTargets, RaditzSpRoster, RaditzSpConfirm, RaditzCardSkills, NeedKi, FightConfirmation }

// Host chooser state is separate from committed gameplay. Managed/export saves
// optionally transport it through PcBattlePlanningDraft; active presentation
// history remains owned by PcSession.
public sealed record PcBattleUiSelection(PcBattleUiMode Mode, int Cursor, int Player, int Card,
    int Skill, int Target, IReadOnlyList<PcOrder> Orders)
{
    public PcFieldMenuView? PartyMenu { get; init; }
    public IReadOnlyList<PcRaditzSpReservation> SpReservations { get; init; } = [];
    public PcRaditzSpCaption? SupportCaption { get; init; }
    public bool EnemyInfo { get; init; }
    public int? EnemyCardPreview { get; init; }
    public int Item { get; init; }
    public int ItemTarget { get; init; }
    public int? Wish { get; init; }
    public bool Drop { get; init; }
    public bool DropYes { get; init; }
}
