using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using DbzLotss.RemakeCore.Battle;
using DbzLotss.RemakeCore.Battle.Actions;
using DbzLotss.RemakeCore.Battle.Power;

namespace DbzLotss.RemakeRuntime;

// A PC data contract: resolved records and RGBA images. No address space,
// cartridge image, CPU snapshot, CPU instruction stream or runtime ROM reader.
public sealed class PcGameData
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcTitleArtwork? Title { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcFinalApproachData? FinalApproach
    {
        get => deferredFinalApproach?.Value ?? storedFinalApproach;
        set { deferredFinalApproach = null; storedFinalApproach = value; }
    }
    private PcFinalApproachData? storedFinalApproach;
    internal Lazy<PcFinalApproachData>? deferredFinalApproach;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcGameOverArtwork? GameOver { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcFieldMarkersData? FieldMarkers { get; set; }
    public PcFieldWaterData? FieldWater { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? NormalNamekFieldGroup { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcFieldMenuArtwork? FieldMenuArtwork { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcDialogueArtwork? DialogueArtwork { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcBattleUiData? BattleUi { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcFieldFlightArtwork? FieldFlightArtwork { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcWorldFlightData? WorldFlight { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNativeBattleGraphicsAsset? NativeBattleGraphics {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNativeFiniteAudioData? NativeFiniteAudio {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNativeEffectAudioData? NativeEffectAudio {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNativeEffectAudioData? BattleEffectAudio {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, PcNativeEffectAudioData>? BattleEffectAudioByMusic {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, PcNativeEffectAudioData>? FieldFlightAudioByMusic {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNativeBattleGraphicsAsset[]? RetainedNativeBattleGraphics {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcHumanTrainingData? HumanTraining {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcNamekGuardCinematicData? NamekGuardCinematic
    {
        get => deferredNamekGuardCinematic?.Value ?? storedNamekGuardCinematic;
        set { deferredNamekGuardCinematic = null; storedNamekGuardCinematic = value; }
    }
    private PcNamekGuardCinematicData? storedNamekGuardCinematic;
    internal Lazy<PcNamekGuardCinematicData>? deferredNamekGuardCinematic;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcFriezaReinforcementCinematicData? FriezaReinforcementCinematic
    {
        get => deferredFriezaReinforcementCinematic?.Value ?? storedFriezaReinforcementCinematic;
        set { deferredFriezaReinforcementCinematic = null; storedFriezaReinforcementCinematic = value; }
    }
    private PcFriezaReinforcementCinematicData? storedFriezaReinforcementCinematic;
    internal Lazy<PcFriezaReinforcementCinematicData>? deferredFriezaReinforcementCinematic;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcTimedFriezaCinematicData? TimedFriezaCinematic
    {
        get => deferredTimedFriezaCinematic?.Value ?? storedTimedFriezaCinematic;
        set { deferredTimedFriezaCinematic = null; storedTimedFriezaCinematic = value; }
    }
    private PcTimedFriezaCinematicData? storedTimedFriezaCinematic;
    internal Lazy<PcTimedFriezaCinematicData>? deferredTimedFriezaCinematic;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool EndingAudio {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public bool NamekCutawayAudio {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcPopoFadeArt? PopoFadeArt {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcCaveGuardArt? CaveGuardArt {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcHealingTankArt? HealingTankArt {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcTransformationData? Transformations {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcLateGokuData? LateGoku {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcSuperSaiyanData? SuperSaiyan {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcImageMaskBankAsset? ImageMasks {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcBattleArtwork? BattleArtwork { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcOpeningData? Opening { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcRadarData? Radar { get; set; }
    public int[][][] BattleDropChoices { get; set; }=[];
    public PcSpiritBombData SpiritBomb { get; set; }=new();
    public PcEndingData Ending { get; set; }=new();
    public PcFirstFriezaData FirstFrieza { get; set; }=new();
    public PcDendeData Dende { get; set; }=new();
    public PcNailData Nail { get; set; }=new();
    public PcSummoningData Summoning { get; set; }=new();
    public PcGinyuVictoryData GinyuVictory { get; set; }=new();
    public PcGokuCapsuleData GokuCapsule { get; set; }=new();
    public PcGinyuFieldData GinyuField { get; set; }=new();
    public PcGinyuArrivalData GinyuArrival { get; set; }=new();
    public PcZarbonData Zarbon { get; set; }=new();
    public PcGuruData Guru { get; set; }=new();
    public string Format { get; set; } = "lotss-pc-content-51";
    public PcEarthPartyData EarthParty { get; set; } = new();
    public PcEarthReturnData EarthReturn { get; set; } = new();
    public byte[] KingKaiCardLimits { get; set; } = [];
    public byte[] KingKaiDuelDrops { get; set; } = [];
    public PcTrainingJourneyData TrainingJourney { get; set; } = new();
    public PcNamekPursuitData NamekPursuit { get; set; }=new();
    public PcNamekVillageData NamekVillage { get; set; }=new();
    public PcNamekJourneyData NamekJourney { get; set; }=new();
    public PcVegetaDepartureData VegetaDeparture { get; set; }=new();
    public PcEarlyStoryData EarlyStory { get; set; } = new();
    public PcCombatData Combat { get; set; } = new();
    public Dictionary<int,string> ActorTextNames { get; set; }=[];
    public PcNamekCutawayData NamekCutaway { get; set; }=new();
    public int[] GravityRewardExperience { get; set; } = [];
    public PcGokuShipData GokuShip { get; set; } = new();
    public PcNamekDodoriaData NamekDodoria { get; set; } = new();
    public string[] PreviousContentIdentities { get; set; } = [];
    public string[] StockPowerLegacyContentIdentities {get;set;}=[];
    public string[] StockExperienceLegacyContentIdentities {get;set;}=[];
    public string[] GuruNameLegacyContentIdentities { get; set; } = [];
    public string[] GuruDepartureLegacyContentIdentities { get; set; } = [];
    public List<PcActor> Actors { get; set; } = [];
    public List<PcAction> Actions { get; set; } = [];
    public List<PcCurve> Curves { get; set; } = [];
    public List<PcEncounter> Encounters { get; set; } = [];
    public List<PcMap> Maps { get; set; } = [];
    public PcEarthReadinessArtwork? EarthReadinessArtwork { get; set; }
    public List<PcImage> Images { get; set; } = [];
    public PcSpawn InitialSpawn { get; set; } = new(0, 128, 128, 0);
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcSearchData? Search { get; set; }
    public List<PcNpcDefinition> Npcs { get; set; } = [];
    public List<PcMessageScript> Messages { get; set; } = [];
    internal Dictionary<(string, int, int, int), string>? LocalLines { get; set; }
    public List<PcRoom> Rooms { get; set; } = [];
    internal Dictionary<int,PcModCard> ProjectCards = [];
    public List<PcItemDefinition> Items { get; set; } = [];
    public byte[][] CardProfiles { get; set; } = [];
    public byte[] CardStyles { get; set; } = [];
    public byte[] HandProfile { get; set; } = [];
    public ushort[] EnemyBpOffsets { get; set; } = [];
    public byte[] StandingPoses { get; set; } = [];
    public byte[] WalkingPoses { get; set; } = [];
    public byte[] FlyingPoses { get; set; } = [];
    // A mod encounter shares the immutable campaign tables, except for its own opponent.
    internal PcGameData SnapshotForMods()
    {
        var view = (PcGameData)MemberwiseClone();
        view.Actors = [.. Actors];
        view.Curves = [.. Curves];
        view.Maps = [.. Maps];
        view.Rooms = [.. Rooms];
        view.Messages = [.. Messages];
        return view;
    }

    internal PcGameData WithOpponent(PcActor actor)
    {
        var view = (PcGameData)MemberwiseClone();
        view.Actors = Actors.Select(a => a.Id == actor.Id ? actor : a).ToList();
        view.ActorTextNames = new(ActorTextNames) { [actor.Id] = actor.Name };
        return view;
    }

    internal Dictionary<string,Dictionary<int,PcModOpponent>>? ZoneCast { get; set; }
    internal PcModOpponent? ZoneOpponent(PcFighter fighter) => fighter.ZoneEnemy is {} id
        ? ZoneCast?.GetValueOrDefault(id)?.GetValueOrDefault(fighter.Level) : null;

    internal IReadOnlyDictionary<string, PcModMap>? ModAreas { get; set; }
    public PcActor Actor(int id) => Actors.Single(a => a.Id == id);
    public PcMap Map(int id) => Maps.Single(m => m.Id == id);

    public ActionListEntry ResolveAction(int actorId, int slot, byte attack, byte spiritBombState = 0)
    {
        var list = Actor(actorId).Skills;
        var selected = list.Single(s => s.Slot == slot);
        var variant = ActionVariantExpander.Expand(selected.Selector, attack, spiritBombState);
        var side = list.Single(s => s.Slot == slot + variant.SideDataIndexDelta);
        var action = Actions.Single(a => a.Id == variant.ActionId);
        return new(selected.Selector, variant.ActionId, action.KiCost, side.Metadata, side.Scale);
    }

    public ActionListEntry ResolveEnemyAction(int actorId, int slot, byte attack, byte mode)
    {
        var action = ResolveAction(actorId, slot, attack);
        if (actorId == 52 && mode == 5 && slot == 1)
        {
            // The forced Kamehameha proposal rescans selector38 after expansion.
            // Its stronger variant retains the base selector's side data.
            var side = Actor(actorId).Skills.Single(s => s.Slot == 1);
            return new(action.SelectorKey, action.ActionId, action.KiCost, side.Metadata, side.Scale);
        }
        return action;
    }

    public BattleRecord CreateActor(int id, int? curve = null, int level = 1)
    {
        var actor = Actor(id);
        var row = curve is {} index ? Curves.Single(c => c.Id == index).Levels.Single(l => l.Level == level) : null;
        var hp = row?.Hp ?? actor.Hp;
        var ki = row?.Ki ?? actor.Ki;
        var bp = row?.Bp ?? actor.Bp;
        // Later curve BP values are increments; zero is a valid growth row.
        if (hp < 1 || bp < 0 || bp == 0 && row is null) throw new InvalidDataException($"Actor {id} needs a valid scripted form or level curve.");
        return new BattleRecord { CardId = checked((byte)id), SlotFlags = curve.HasValue ? (byte)0xC0 : (byte)0x40,
            Level = checked((byte)(row?.Level ?? actor.Level)), CurrentHp = hp, MaxHp = hp, CurrentKi = ki, MaxKi = ki,
            BaseBattlePower = bp, EffectiveBattlePower = bp, Defense = actor.Defense, DefenseScale = actor.Defense,
            PriorityValue = checked((byte)(row?.Rage ?? actor.Rage)), FavoriteCardStyle = checked((byte)actor.Favorite) };
    }
}

public sealed record PcActor(int Id, string Name, int Favorite, int Level, int Hp, int Ki, long Bp, int Defense,
    int Rage, int Experience, CardSetupActorPolicy CardPolicy, PcSkill[] Skills);
public sealed record PcSkill(int Slot, byte Selector, byte Metadata, byte Scale, byte Companion);
public sealed record PcAction(int Id, string Name, int KiCost, byte Flags);
public sealed record PcLevel(int Level, int Hp, int Ki, long Bp, int Experience, int Rage);
public sealed record PcCurve(int Id, string Name, PcLevel[] Levels);
public sealed record PcEncounter(int Id, int?[] Slots);
public sealed record PcImage(string Id, string Entry, int Width, int Height, int OriginX, int OriginY, string Sha256, byte[]? Priority = null,byte[]? Columns = null);
public sealed record PcRegion(int MinX, int MaxX, int MinY, int MaxY, int Region, byte Rate, int[] Groups);
public sealed class PcMap
{
    internal PcMap CopyForEdit() => (PcMap)MemberwiseClone();
    internal Dictionary<int, bool>? WalkOverrides { get; set; }
    public int Id { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public string Atlas { get; set; } = "";
    public int[] Tiles { get; set; } = [];
    public byte[] Terrain { get; set; } = [];
    public PcRegion[] Regions { get; set; } = [];
    public bool Interior { get; set; }
    public int SpawnX { get; set; }
    public int SpawnY { get; set; }
    public int PlayerGroup { get; set; }
    public int ObjectGroup { get; set; }
    public PcWorldObject[] Objects { get; set; } = [];
    public PcNpcPlacement[] Npcs { get; set; } = [];
    public PcWarp[] Warps { get; set; } = [];
    public byte TerrainAt(int x, int y) => Terrain[(y / 8) * (Width / 8) + x / 8];
}

public enum PcContentStage { Archive, Campaign, Artwork, Validation }

public sealed partial class PcContent : IDisposable
{
    private readonly ZipArchive archive;
    public PcGameData Data { get; }
    public PcNativeBattleGraphics? NativeBattleGraphics { get; }
    public string Identity { get; private set; }
    private readonly Dictionary<string, byte[]> pixels = [];
    public PcContent(string path,int intermediateFormat=0,bool validateImagePixels=true,bool deferAnimations=false)
        : this(path,intermediateFormat,validateImagePixels,deferAnimations,null) { }

    public PcContent(string path,int intermediateFormat,bool validateImagePixels,bool deferAnimations,Action<PcContentStage>? report)
    {
        report?.Invoke(PcContentStage.Archive);
        path = Path.GetFullPath(path);
        archive = ZipFile.OpenRead(path);
        try
        {
            var entries = archive.Entries;
            if (entries.Select(e => e.FullName).Distinct(StringComparer.OrdinalIgnoreCase).Count() != entries.Count)
                throw new InvalidDataException("Duplicate PC content entries.");
            using var startupReads = BeginStartupBankReads(path, deferAnimations);
            report?.Invoke(PcContentStage.Campaign);
            var document = ReadGameDocument();
            Data = document.Data;
            report?.Invoke(PcContentStage.Artwork);
            Identity = OpenCompact(path, document.Identity, deferAnimations);
            if (intermediateFormat is not (0 or 15 or 16 or 17 or 18 or 19 or 20 or 21 or 22 or 23 or 24 or 25 or 26 or 27 or 28 or 29 or 30 or 31 or 32 or 33 or 34 or 35 or 36 or 37 or 38 or 39 or 40 or 41 or 42 or 43 or 44 or 45 or 46 or 47 or 48 or 49 or 50 or 51) || (intermediateFormat==0?Data.Format is not ("lotss-pc-content-51" or "lotss-pc-content-52" or "lotss-pc-content-53" or "lotss-pc-content-54" or "lotss-pc-content-55" or "lotss-pc-content-56" or "lotss-pc-content-57" or "lotss-pc-content-58"):Data.Format!=$"lotss-pc-content-{intermediateFormat}")) throw new InvalidDataException("This PC build needs its matching converted world assets.");
            if(Data.Format is "lotss-pc-content-52" or "lotss-pc-content-53" or "lotss-pc-content-54" or "lotss-pc-content-55" or "lotss-pc-content-56" or "lotss-pc-content-57" or "lotss-pc-content-58"&&Data.BattleArtwork is null)throw new InvalidDataException("Missing native battle artwork.");
            PcSaiyanArrivalMovie.Validate(Data);PcEarthDragonMovie.Validate(Data);PcTitleArtwork.Validate(Data.Title);PcDialogueArtwork.Validate(Data.DialogueArtwork);PcGameOverArtwork.Validate(Data.GameOver);
            PcFieldMenuArtwork.Validate(Data.FieldMenuArtwork);
            PcFieldFlightArtwork.Validate(Data.FieldFlightArtwork);
            PcFieldMarkersData.Validate(Data.FieldMarkers, Data);PcEarthReadinessArtwork.Validate(Data.EarthReadinessArtwork);
            PcBattleUiData.Validate(Data.BattleUi);Data.BattleUi?.PlanningBackgrounds?.RetainedField?.Validate(Data);
            PcWorldFlightData.Validate(Data);
            PcFieldWaterData.Validate(Data);
            PcNormalNamekFieldArtwork.Validate(Data);
            NativeBattleGraphics = LoadAndValidateArtwork(deferAnimations, startupReads);
            if(Data.BattleUi?.SaiyanContact is not null&&(NativeBattleGraphics is null||Data.BattleUi.Results is null))throw new InvalidDataException("Native contact artwork requires its battle graphics/messages.");
            Data.NativeFiniteAudio?.Validate();
            Data.NativeEffectAudio?.Validate();
            Data.BattleEffectAudio?.Validate();
            PcNativeEffectAudioData.ValidateProfiles(Data);
            report?.Invoke(PcContentStage.Validation);
            var imageIds = Data.Images.Select(i => i.Id).ToHashSet(StringComparer.Ordinal);
            var imageDimensions = Data.Images.Select(i => (i.Id, i.Width, i.Height)).ToHashSet();
            PcSession.ValidateHumanTrainingData(Data);
            if(Data.GuruNameLegacyContentIdentities is null||Data.GuruDepartureLegacyContentIdentities is null||Data.GuruNameLegacyContentIdentities.Concat(Data.GuruDepartureLegacyContentIdentities).Any(id=>id is null||id.Length!=64||!id.All(Uri.IsHexDigit)||!Data.PreviousContentIdentities.Contains(id)))throw new InvalidDataException("Invalid Guru dialogue ancestry.");
            PcHealingTankArt.Validate(Data);
            if(intermediateFormat==0){PcOpeningCaptionData.Validate(Data);PcRadarData.Validate(Data);PcSearchData.Validate(Data);}
            if(intermediateFormat==0&&(Data.Opening is not{} intro||intro.Lines.Length!=12||intro.Heads.Length!=3||intro.Sine.Length!=128||intro.ZoomThresholds.Length!=8||intro.ZoomSteps.Length!=8||intro.ZoomSteps.Any(x=>x==0)||intro.FadeIn.Length is <1 or >128||intro.FadeOut.Length is <1 or >128||intro.FieldFade.Length is <1 or >128||intro.FadeIn.Concat(intro.FadeOut).Concat(intro.FieldFade).Any(x=>x>15)||intro.PaletteZero is <0 or >65535||intro.InitialAngle is <0 or >255||intro.Music!=2||(intro.PreservedParentIdentity is not{} preserved||!Data.PreviousContentIdentities.Contains(preserved))||Data.Messages.SingleOrDefault(m=>m.Id==47) is not{} openingText||openingText.Operations.Length!=3||!openingText.Operations.Select(o=>o.Pages?.Length??0).SequenceEqual(new[]{3,2,2})||!imageDimensions.Contains((intro.Backdrop,1024,1024))||intro.Lines.Any(id=>!imageDimensions.Contains((id,256,239)))||intro.Heads.Any(h=>!imageIds.Contains(h.Image))))throw new InvalidDataException("PC opening assets are incomplete.");
            if(intermediateFormat==0&&(Data.BattleDropChoices.Length!=112||Data.BattleDropChoices.Any(row=>row is null||row.Length!=16||row.Any(items=>items is null||items.Length>3||items.Any(id=>!Data.Items.Any(item=>item.Id==id))))))throw new InvalidDataException("PC battle drop choices are incomplete.");
            if(intermediateFormat==0&&(Data.Combat.TargetWeights.Length!=72||Data.Combat.TargetWeights.Any(x=>x>32)||Data.SpiritBomb.SelectorIndices.Length!=256||Data.SpiritBomb.SelectorIndices.Any(i=>i is <-1 or >255)||Data.SpiritBomb.Metadata.Length!=256||Data.SpiritBomb.Scales.Length!=256))throw new InvalidDataException("PC Spirit Bomb action data is incomplete.");
            if(intermediateFormat==0&&(Data.Ending.Second.Stars.Length!=6||Data.Ending.Second.Scenes.Length!=3||Data.Ending.Second.Credits.Length==0||Data.Ending.Second.Scenes.Any(s=>s.Backdrop.Length!=4||s.Backdrop[3]!=255||s.Sprites.Length!=6)||Data.Ending.Second.Scenes.SelectMany(s=>s.Sprites.Concat(new[]{s.Ground,s.Sky})).Concat(Data.Ending.Second.Stars).Concat(new[]{Data.Ending.Second.Frame,Data.Ending.Second.Font,Data.Ending.Second.SmallShip}).Any(id=>!imageIds.Contains(id))))throw new InvalidDataException("PC second-ending artwork is incomplete.");
            if(intermediateFormat==0&&(Data.Ending.Backdrop.Length!=4||Data.Ending.Backdrop[3]!=255||Data.Ending.Bob.Length!=256||Data.Ending.Bob.Any(x=>x>3)||Data.Ending.Sprites.Length!=7||Data.Ending.Credits.Length==0||new[]{Data.Ending.Near,Data.Ending.Far,Data.Ending.Frame,Data.Ending.Font,Data.Ending.Staff,Data.Ending.EndCard}.Concat(Data.Ending.Sprites).Any(id=>!imageIds.Contains(id))))throw new InvalidDataException("PC ending artwork is incomplete.");
            if(intermediateFormat==0)Data.Ending.FirstCredits?.Validate(Data);
            if(intermediateFormat==0)Data.Ending.Second.Native?.Validate();
            if(intermediateFormat==0&&new[]{65536+248,65536+61,65536+100}.Any(id=>!Data.Messages.Any(m=>m.Id==id&&m.Operations.Length==1&&m.Operations[0].Pages is{Length:>0})))throw new InvalidDataException("PC Frieza battle text is incomplete.");
            if(intermediateFormat==0&&(Data.FirstFrieza.ArrivalPower.Length!=256||Data.FirstFrieza.ArrivalPower.Any(p=>p is <0 or >0xFFFFFF)||Data.FirstFrieza.FusionFrames.Length!=165||Data.FirstFrieza.FusionFrames.Any(id=>!imageDimensions.Contains((id,256,224)))||Enumerable.Range(0,25).Any(p=>!imageIds.Contains($"field/player/2/19/{p}"))))throw new InvalidDataException("PC first-Frieza/Piccolo assets are incomplete.");
            if(intermediateFormat==0&&(Data.Dende.Variants.Length!=4||Data.Dende.Variants.Where((clip,i)=>clip.Frames.Length!=new[]{1298,1309,1492,1503}[i]||clip.Pauses.Length!=new[]{9,11,14,16}[i]||clip.GiftFrame!=((i&1)!=0?699:-1)||clip.Pauses.Any(p=>p.ResumeFrame!=p.Frame+1||p.Frame<0||p.ResumeFrame>=clip.Frames.Length)||!clip.Pauses.Select(p=>p.Frame).SequenceEqual(clip.Pauses.Select(p=>p.Frame).Distinct().Order())||clip.Frames.Any(id=>!imageDimensions.Contains((id,256,224)))).Any()||Data.Dende.Routes.Length!=2||Data.Dende.ShadowHeights.Length!=2||new[]{16,22}.Select((map,i)=>Data.Dende.ShadowHeights[i].Length!=(Data.Map(map).Width/32)*(Data.Map(map).Height/32)).Any(b=>b)||!Data.Dende.Routes[0].SequenceEqual(new[]{new PcFlightSegment(1,4,160),new PcFlightSegment(2,4,160)})||!Data.Dende.Routes[1].SequenceEqual(new[]{new PcFlightSegment(1,4,49)})||Data.Dende.RequiredArt.Any(id=>!imageIds.Contains(id))))throw new InvalidDataException("PC Dende/Porunga variants are incomplete.");
            if(intermediateFormat==0)Data.Dende.Rewards?.Validate(Data);
            if(intermediateFormat==0)Data.Dende.ValidateMovieFooters();
            if(intermediateFormat==0&&(Data.Nail.FlightFrames.Length!=220||Data.Nail.FlightFrames.Any(id=>!imageIds.Contains(id))||PcNailData.RequiredArt.Any(id=>!imageIds.Contains(id))))throw new InvalidDataException("PC Nail flight assets are incomplete.");
            if(Data.Dende.SummoningBalls is{} balls&&(balls.Width!=16||balls.Height!=32||balls.OriginX!=-8||balls.OriginY!=-16||balls.Pixels is not{Length:2048}))throw new InvalidDataException("Invalid resolved summoning-ball artwork.");
            if(Data.Nail.Messenger is{} messenger&&(messenger.Length!=2||messenger.Any(a=>a is null||a.Pixels is null||a.Width is <1 or >32||a.Height is <1 or >32||a.Pixels.Length!=a.Width*a.Height*4)))throw new InvalidDataException("Invalid Nail messenger artwork.");
            if(Data.Nail.Messenger is not null&&Data.Messages.Single(m=>m.Id==361).Operations is not[{Kind:"text",Value:268,Pages:[{Portrait:53,Text:"",Family:2}]}])throw new InvalidDataException("Nail messenger requires its original blank acknowledgement.");
            if(intermediateFormat==0&&(Data.Summoning.Coordinates.Length!=6||Data.Summoning.TypesByCurve.Length!=8||Data.Summoning.Poses.Length!=5||PcSummoningData.RequiredArt.Any(id=>!imageIds.Contains(id))))throw new InvalidDataException("PC summoning formation assets are incomplete.");
            if(intermediateFormat==0&&PcCopyFriezaArtIds.All.Any(id=>!imageIds.Contains(id)))throw new InvalidDataException("PC copy-Frieza reveal artwork is incomplete.");
            if (!Data.Messages.Any(m=>m.Id==0x2F) || Data.StandingPoses.Length!=4 || Data.WalkingPoses.Length!=4 || Data.FlyingPoses.Length!=4)
                throw new InvalidDataException("PC world content is incomplete.");
            if (Data.Combat.KaiokenFactors.Length != 304 || Data.Combat.LevelCaps.Length != 13 || Data.Combat.ProgressProfiles.Length != 128 || Data.Combat.ProgressDeltas.Length != 24 ||
                Data.Combat.TargetPolicies.Length != 128 || Data.Combat.TargetWeights.Length != (intermediateFormat is 0 or 45 or 46 or 47 or 48 or 49 or 50?72:40) ||
                Data.Combat.SelectorProfiles.Length != Data.Actors.Count || Data.Combat.RawSelectorCosts.Length != 256 ||
                Data.Combat.SelectorSchedules.Length != 17 || Data.Combat.SelectorSchedules.Any(s => s.Length != 6) || Data.Combat.SelectorProfiles.Any(p => p >= 17) ||
                Data.Combat.ProgressProfiles.Any(p => p >= 6))
                throw new InvalidDataException("PC combat content is incomplete.");
            if(Data.Combat.BodyRescans is null||Data.Combat.BodyRescans.Any(r=>r is null||!Data.Actors.Any(a=>a.Id==r.Actor)||r.Values is not{Length:256}||r.Values[0] is null||r.Indexed is not null&&(r.Indexed.Length!=256||r.Indexed.Any(c=>c is null)))||Data.Combat.BodyRescans.Select(r=>r.Actor).Distinct().Count()!=Data.Combat.BodyRescans.Length)
                throw new InvalidDataException("Invalid native party-body action coefficients.");
            if(intermediateFormat != 15)
            {
                var p=Data.NamekPursuit;var ids=new[]{p.Near,p.Far,p.Ui,p.Player,p.Enemy,p.EnemyAttack}.Concat(p.Shots).Concat(p.Digits).Concat(p.Bar);
                if(p.Patterns.Length!=28||p.Bob.Length!=64||p.Bob.Any(b=>b>3)||p.RescueMasks.Length!=15||p.Backdrop.Length!=3||p.Shots.Length!=3||p.Digits.Length!=10||p.Bar.Length!=2||p.RewardAttributes is <0 or >255||ids.Any(id=>!imageIds.Contains(id)))
                    throw new InvalidDataException("PC pursuit assets are incomplete.");
            }
            if(intermediateFormat is 0 or 17 or 18 or 19 or 20 && Enumerable.Range(0,15).Any(n=>!imageIds.Contains($"field/hidden-child/{n}")))
                throw new InvalidDataException("PC hidden-child artwork is incomplete.");
            if(intermediateFormat is 0 or 18 or 19 or 20 && Enumerable.Range(0,4).Select(n=>$"field/cave-boulder/{n}").Append("field/cave-impact").Any(id=>!imageIds.Contains(id)))
                throw new InvalidDataException("PC cave artwork is incomplete.");
            if(intermediateFormat is 0 or 19 or 20 && new[]{"in","out"}.SelectMany(d=>Enumerable.Range(0,15).Select(n=>$"field/cui/{d}/{n}")).Any(id=>!imageIds.Contains(id)))
                throw new InvalidDataException("PC Cui appearance assets are incomplete.");
            if(intermediateFormat is 0 or 20&&(Data.NamekDodoria.BeamFrames.Length!=195||Data.NamekDodoria.BeamFrames.Any(id=>!imageDimensions.Contains((id,256,224)))||!imageIds.Contains(Data.NamekDodoria.FieldActor)))throw new InvalidDataException("PC Dodoria media is incomplete.");
            if(intermediateFormat is 0 or 22 or 23 or 24&&(Data.GravityRewardExperience.Length!=48||Data.GravityRewardExperience.Any(x=>x is <0 or >0xFFFFFF)))throw new InvalidDataException("PC gravity rewards are incomplete.");
            if(intermediateFormat is 0 or 21 or 22 or 23 or 24&&(!imageDimensions.Contains((Data.GokuShip.DepartureGround,512,256))||!new[]{158,159}.All(d=>Data.Rooms.Any(r=>r.Door==d&&r.Map==(d==158?61:62)))||!Data.Map(62).Objects.Any(o=>o.Type==25)||!Data.Map(61).Objects.Any(o=>o.Type==26)))throw new InvalidDataException("PC Goku ship content is incomplete.");
            if(Data.GokuShip.ViewportImage is{} viewport && !imageDimensions.Contains((viewport,256,224)))throw new InvalidDataException("PC Goku ship viewport is incomplete.");
            if(Data.GokuShip.AscentGroundImages.Length!=0&&(Data.GokuShip.AscentGroundImages.Length!=8||Data.GokuShip.AscentGroundImages.Any(id=>!imageDimensions.Contains((id,512,256)))))throw new InvalidDataException("PC Goku ascent palettes are incomplete.");
            if((Data.GokuShip.SpaceNearImages.Length!=0||Data.GokuShip.SpaceFarImages.Length!=0)&&(Data.GokuShip.SpaceNearImages.Length!=17||Data.GokuShip.SpaceFarImages.Length!=17||Data.GokuShip.SpaceNearImages.Concat(Data.GokuShip.SpaceFarImages).Any(id=>!imageDimensions.Contains((id,256,256)))))throw new InvalidDataException("PC Goku space palettes are incomplete.");
            if((Data.GokuShip.Frames.Length>0||Data.GokuShip.FrameByWindow.Length>0||Data.GokuShip.ShadowImage is not null)&&(Data.GokuShip.Frames.Length!=6||Data.GokuShip.FrameByWindow.Length!=37||Data.GokuShip.FrameByWindow.Any(n=>n>=6)||
                Data.GokuShip.ShadowImage is null||!imageIds.Contains(Data.GokuShip.ShadowImage)||Data.GokuShip.Frames.Any(f=>!imageIds.Contains(f.Image)||f.X!=134||f.Y is <96 or >98)))throw new InvalidDataException("Invalid Goku departure objects.");
            if(intermediateFormat is 0 or 23 or 24&&(Data.NamekCutaway.Actors.Length!=2||Data.NamekCutaway.TrainedIdentities.Length!=7||Data.NamekCutaway.NextCinematic!=19||!Data.Messages.Any(m=>m.Id==Data.NamekCutaway.Caption)||Data.NamekCutaway.Actors.Select(a=>a.Type).Append(19).Distinct().Any(t=>Enumerable.Range(0,4).Any(p=>!imageIds.Contains(Data.NamekCutaway.Image(t,p))))))throw new InvalidDataException("PC Namek cutaway assets are incomplete.");
            if(intermediateFormat is 0 or 24&&(Data.NamekCutaway.AttackFrames.Length!=746||Data.NamekCutaway.AttackFrames.Any(id=>!imageDimensions.Contains((id,256,224)))))throw new InvalidDataException("PC scripted Namek attack media is incomplete.");
            if(intermediateFormat is 0 or 25 or 26&&(Data.NamekCutaway.ImpactFrames.Length!=97||Data.NamekCutaway.ReturnFrames.Length!=562||Data.NamekCutaway.ImpactFrames.Concat(Data.NamekCutaway.ReturnFrames).Any(id=>!imageDimensions.Contains((id,256,224)))||Data.NamekCutaway.ReturnPauses.Length!=2||Data.NamekCutaway.ReturnPauses.Any(p=>p.Frame<0||p.ResumeFrame!=p.Frame+1||p.ResumeFrame>=562)||!Data.NamekCutaway.ReturnPauses.Select(p=>p.Frame).SequenceEqual(Data.NamekCutaway.ReturnPauses.Select(p=>p.Frame).Distinct().Order())))throw new InvalidDataException("PC Namek impact/returned-action media is incomplete.");
            if(intermediateFormat is 0 or 26&&Data.Map(11).ObjectGroup!=11)throw new InvalidDataException("PC Namek return needs its source object-group override.");
            if(intermediateFormat is 0 or 26&&new[]{35,36,82}.Any(id=>!Data.ActorTextNames.ContainsKey(id)))throw new InvalidDataException("PC Namek return name fragments are incomplete.");
            if(intermediateFormat is 0 or 26&&new[]{"bulma","ally"}.SelectMany(kind=>Enumerable.Range(0,15).SelectMany(f=>Enumerable.Range(0,2).Select(p=>$"story/namek/field-return/{kind}/{f}/{p}"))).Any(id=>!imageIds.Contains(id)))throw new InvalidDataException("PC Namek return actor fades are incomplete.");
            if(intermediateFormat is 0 or 27&&new[]{8,11,12,13,15,19,26,27,35,36,37,38,39,40,41}.Any(map=>Data.Map(map).Warps.Length==0))throw new InvalidDataException("PC Namek cave routes are incomplete.");
            if(intermediateFormat==0&&(Data.GinyuVictory.Frames.Length!=822||Data.GinyuVictory.ReturnX!=1976||Data.GinyuVictory.ReturnY!=856||!Data.GinyuVictory.Pauses.Select(p=>p.Frame).SequenceEqual(new[]{86,133,519,537,659,682,713})||Data.GinyuVictory.Pauses.Any(p=>p.ResumeFrame!=p.Frame+1)||Data.GinyuVictory.Frames.Any(id=>!imageDimensions.Contains((id,256,224)))))throw new InvalidDataException("PC Ginyu victory media is incomplete.");
            if(intermediateFormat is 0 or 35&&(Data.GokuCapsule.Frames.Length!=1102||Data.GokuCapsule.Pauses.Length!=3||!Data.GokuCapsule.Pauses.Select(p=>p.Frame).SequenceEqual(new[]{649,769,799})||Data.GokuCapsule.Pauses.Any(p=>p.ResumeFrame!=p.Frame+1)||Data.GokuCapsule.Frames.Any(id=>!imageIds.Contains(id))))throw new InvalidDataException("PC Goku capsule content is incomplete.");
            if(intermediateFormat==0&&(new[]{Data.GinyuField.FrozenAtlas,Data.GinyuField.RestoredAtlas,Data.GinyuField.FixedActor}.Any(id=>!imageIds.Contains(id))))throw new InvalidDataException("PC Ginyu field content is incomplete.");
            if(intermediateFormat==0)
            {
                var victoryWaits=Data.GinyuVictory.WaitingFrames??throw new InvalidDataException("Missing healing-pod waiting image collection.");
                var victoryLoops=Data.GinyuVictory.WaitingLoopStarts??throw new InvalidDataException("Missing healing-pod waiting loop collection.");
                if(!victoryLoops.Keys.Order().SequenceEqual(victoryWaits.Keys.Order())||
                    victoryLoops.Any(pair=>pair.Value<0||victoryWaits[pair.Key] is null||pair.Value>=victoryWaits[pair.Key].Length)||
                    victoryWaits.Count!=0&&!victoryWaits.Keys.Order().SequenceEqual(new[]{86,133,519,537,659,682,713})||
                    victoryWaits.Values.Any(frames=>frames is null||frames.Length is <1 or >512||
                        frames.Any(id=>!imageDimensions.Contains((id,256,224)))))
                    throw new InvalidDataException("PC healing-pod waiting animation is incomplete.");
                var waits=Data.GinyuArrival.WaitingFrames??throw new InvalidDataException("Missing Ginyu waiting image collection.");
                if(waits.Count!=0&&(!waits.Keys.Order().SequenceEqual(new[]{82,181,199,1142})||
                    !Data.GinyuArrival.Pauses.Select(p=>p.Frame).SequenceEqual(new[]{82,181,199,1142}))||
                    waits.Values.Any(frames=>frames is null||frames.Length is <1 or >512||
                        frames.Any(id=>!imageDimensions.Contains((id,256,224)))))
                    throw new InvalidDataException("PC Ginyu waiting animation is incomplete.");
            }
            if(intermediateFormat==0&&(Data.GinyuArrival.Frames.Length!=1214||Data.GinyuArrival.SwitchFrame!=48||Data.GinyuArrival.ReturnX!=904||Data.GinyuArrival.ReturnY!=2008||Data.GinyuArrival.Pauses.Length!=(Data.GinyuArrival.WaitingFrames.Count>0?4:9)||Data.GinyuArrival.Frames.Any(id=>!imageIds.Contains(id))||Data.GinyuArrival.Pauses.Any(p=>p.Frame<48||p.Frame>=1213||p.ResumeFrame!=p.Frame+1)||!Data.GinyuArrival.Pauses.Select(p=>p.Frame).SequenceEqual(Data.GinyuArrival.Pauses.Select(p=>p.Frame).Distinct().Order())))throw new InvalidDataException("PC Ginyu introduction content is incomplete.");
            if(intermediateFormat==0&&(Data.Zarbon.Return.Routes.Length!=2||Data.Zarbon.Return.Routes[0].Length!=5||Data.Zarbon.Return.Routes[1].Length!=1||Data.Zarbon.Return.Routes.SelectMany(r=>r).Any(s=>s.Direction is <0 or >3||s.Speed<=0||s.Duration<=0)||Data.Zarbon.Return.TransitionPoses.Length!=4||Data.Zarbon.Return.StreakPoses.Length!=4||Data.Zarbon.Return.ShadowColumns!=Data.Map(11).Width/32||Data.Zarbon.Return.ShadowHeights.Length!=(Data.Map(11).Width/32)*(Data.Map(11).Height/32)||!imageIds.Contains(Data.Zarbon.Return.Pod)||Enumerable.Range(0,25).Any(p=>new[]{false,true}.Any(mirror=>!imageIds.Contains(Data.Zarbon.Return.Player(p,mirror))))))throw new InvalidDataException("PC Zarbon return content is incomplete.");
            if(intermediateFormat==0&&(Data.Zarbon.Vegeta is not{Curve:7,Level:25}||!imageIds.Contains(Data.Zarbon.Image(19,4,1))))throw new InvalidDataException("PC Zarbon arrival data is incomplete.");
            if(intermediateFormat==0&&(Data.Guru.PoweredIdentities.Length!=7||!imageIds.Contains(Data.Guru.FlashAtlas)||Data.Guru.Nail is not{Curve:8,Id:34}||!Data.Rooms.Any(r=>r.Door==50&&r.Map==52)||Data.Rooms.Single(r=>r.Door==50).Npcs.Length!=2))throw new InvalidDataException("PC Guru content is incomplete.");
            if(intermediateFormat==0&&Enumerable.Range(0,15).SelectMany(f=>Enumerable.Range(0,2).Select(p=>$"story/namek/bobo/out/{f}/{p}")).Any(id=>!imageIds.Contains(id)))throw new InvalidDataException("PC western guard poses are incomplete.");
            if(intermediateFormat==0&&new[]{"in","out"}.SelectMany(d=>Enumerable.Range(0,15).SelectMany(f=>Enumerable.Range(0,2).Select(p=>$"story/namek/fairy/{d}/{f}/{p}"))).Any(id=>!imageIds.Contains(id)))throw new InvalidDataException("PC fairy images are incomplete.");
            if(Data.StockExperienceLegacyContentIdentities is null||Data.StockExperienceLegacyContentIdentities.Distinct().Count()!=Data.StockExperienceLegacyContentIdentities.Length||Data.StockExperienceLegacyContentIdentities.Any(id=>id is null||id.Length!=64||!id.All(Uri.IsHexDigit)||!Data.PreviousContentIdentities.Contains(id)))throw new InvalidDataException("Invalid stock EXP ancestry.");
            if(Data.StockPowerLegacyContentIdentities is null||Data.StockPowerLegacyContentIdentities.Distinct().Count()!=Data.StockPowerLegacyContentIdentities.Length||Data.StockPowerLegacyContentIdentities.Any(id=>id is null||id.Length!=64||!id.All(Uri.IsHexDigit)||!Data.PreviousContentIdentities.Contains(id)))throw new InvalidDataException("Invalid stock BP ancestry.");
            if(Data.PreviousContentIdentities.Any(id=>id.Length!=64||id.Any(c=>!Uri.IsHexDigit(c)))||Data.PreviousContentIdentities.Distinct().Count()!=Data.PreviousContentIdentities.Length)throw new InvalidDataException("Invalid previous PC content identities.");
            if(Data.NamekVillage.Ally!=97||Data.NamekVillage.FirstScenario!=17||Data.NamekVillage.FirstEffect!=96||Data.NamekVillage.FirstActor!=35||Data.NamekVillage.FirstTarget!=27||new[]{Data.NamekVillage.FirstImage,Data.NamekVillage.SecondImage}.Any(id=>!imageIds.Contains(id)))
                throw new InvalidDataException("PC village assets are incomplete.");
            if(Data.NamekVillage.FirstBattleFrames.Length!=487||Data.NamekVillage.SecondBattleFrames.Length!=243||
                Data.NamekVillage.FirstBattleFrames.Concat(Data.NamekVillage.SecondBattleFrames).Any(id=>!imageDimensions.Contains((id,256,224))&&!imageDimensions.Contains((id,256,239))))
                throw new InvalidDataException("PC village cinematic media is incomplete.");
            if(Data.NamekJourney.FollowingCaption!=125||new[]{Data.NamekJourney.DepartureImage,Data.NamekJourney.ArrivalImage,Data.NamekJourney.ShipImage,Data.NamekJourney.CapsuleImage}.Any(id=>!imageIds.Contains(id)))
                throw new InvalidDataException("PC Namek journey assets are incomplete.");
            var shipLayers=new[]{Data.NamekJourney.SpaceNearImage,Data.NamekJourney.SpaceFarImage,Data.NamekJourney.ShadowImage};
            if(shipLayers.Any(id=>id is not null)&&(shipLayers.Any(id=>id is null)||shipLayers.Any(id=>!imageIds.Contains(id!))))throw new InvalidDataException("Incomplete Namek ship layer artwork.");
            if(Data.VegetaDeparture.Caption!=124||Data.VegetaDeparture.NextCinematic!=9||Data.VegetaDeparture.FadeOut.Length!=48||Data.VegetaDeparture.FadeOut.Any(b=>b>15)||
                Data.VegetaDeparture.Images.Length!=8||!Data.VegetaDeparture.Images.Order().SequenceEqual(PcVegetaDepartureData.RequiredImages.Order())||Data.VegetaDeparture.Images.Any(id=>!imageIds.Contains(id)))
                throw new InvalidDataException("PC Vegeta departure assets are incomplete.");
            if (Data.EarlyStory.Captions.Length != 7 || Data.EarlyStory.Settings.Length != 2 || Data.EarlyStory.Actors.Length != 4 ||
                !imageIds.Contains(Data.EarlyStory.SpaceImage)) throw new InvalidDataException("PC early story assets are incomplete.");
            if (Data.TrainingJourney.Backgrounds.Length != 2 || Data.TrainingJourney.Actors.Length != 1 || Data.TrainingJourney.ArrivalOverlays.Length != 12 || Data.TrainingJourney.ExitBrightness.Length != 49 || Data.TrainingJourney.FieldEntryBrightness.Length != 33 ||
                Data.TrainingJourney.ExitBrightness.Concat(Data.TrainingJourney.FieldEntryBrightness).Any(b => b > 15) || Data.TrainingJourney.ArrivalTransforms.Length is < 1 or > 1024 ||
                Data.TrainingJourney.Backgrounds.Append(Data.TrainingJourney.ArrivalImage).Concat(Data.TrainingJourney.ArrivalOverlays).Any(id => !imageIds.Contains(id)))
                throw new InvalidDataException("PC training journey assets are incomplete.");
            if (Data.KingKaiCardLimits.Length != 3 || Data.KingKaiCardLimits.Any(n => n == 0) || Data.KingKaiDuelDrops.Length != 4) throw new InvalidDataException("Incomplete King Kai data.");
            if (Data.EarthReturn.HeadImages.Length!=2 || Data.EarthReturn.HeadImages.Any(id=>!imageIds.Contains(id)) || Data.EarthReturn.HumanActors.Length!=4 || Data.EarthReturn.ArrivalActors.Length!=2 || !Data.Messages.Any(m=>m.Id==Data.EarthReturn.EntryMessage) ||
                new[]{Data.EarthReturn.HouseImage,Data.EarthReturn.DragonImage,Data.EarthReturn.EmergingImage}.Any(id=>!imageIds.Contains(id)))
                throw new InvalidDataException("Incomplete Earth-return content.");
            if(Data.EarthParty.Recruits.Length!=4||Data.EarthParty.ApproachFrames.Length is <1 or >2048||Data.EarthParty.ApproachOverlays.Length!=12||
                Data.EarthParty.ApproachOverlays.Append(Data.EarthParty.ApproachImage).Any(id=>!imageIds.Contains(id)))
                throw new InvalidDataException("Incomplete Goku arrival/recruitment content.");
            if(Data.StandingPoses.Concat(Data.WalkingPoses).Concat(Data.FlyingPoses).Any(p=>!imageIds.Contains($"field/player/1/9/{p}"))||!imageIds.Contains("field/vegeta-goku/0"))
                throw new InvalidDataException("Incomplete returned Earth-party field art.");
            var npcIds=Data.Npcs.Select(n=>n.Id).ToHashSet();
            if (Data.Maps.SelectMany(m=>m.Npcs).Concat(Data.Rooms.SelectMany(r=>r.Npcs)).Any(n=>!npcIds.Contains(n.Id)))
                throw new InvalidDataException("PC world references an undefined NPC.");
            var allowed = Data.Images.Select(i => i.Entry).Append("game.json").ToHashSet(StringComparer.Ordinal);
            if(Data.Format is "lotss-pc-content-54" or "lotss-pc-content-55" or "lotss-pc-content-56" or "lotss-pc-content-57" or "lotss-pc-content-58")allowed.Add(PcSkillBankCodec.Entry);
            if(Data.Format is "lotss-pc-content-55" or "lotss-pc-content-56" or "lotss-pc-content-57" or "lotss-pc-content-58")allowed.Add(PcImageMaskCodec.Entry);
            if (Data.BattleArtwork?.Skills?.PaletteBank is not null) allowed.Add(PcSkillPaletteBankCodec.Entry);
            foreach (var module in NativeGraphicsDescriptors()) allowed.Add(module.Entry);
            if(Data.GameOver is {} gameOver)foreach(var frame in gameOver.LetterFrames.SelectMany(row=>row))
            {
                if(archive.GetEntry(frame.Entry)?.Length!=256*224*4)throw new InvalidDataException("Missing or invalid original GameOver frame.");
                allowed.Add(frame.Entry);
            }
            if(Data.GameOver?.Prelude is{} gameOverPrelude)
            {
                if(archive.GetEntry(gameOverPrelude.Entry)?.Length!=gameOverPrelude.Length)throw new InvalidDataException("Missing or invalid native GameOver entrance artwork.");
                allowed.Add(gameOverPrelude.Entry);
            }
            if(Data.Title?.Sequence is{} titleSequence)
            {
                if(archive.GetEntry(titleSequence.Entry)?.Length!=titleSequence.Bytes)throw new InvalidDataException("Missing native title sequence bank.");
                allowed.Add(titleSequence.Entry);
            }
            if (compact != null)
            {
                allowed.ExceptWith(Data.Images.Select(i => i.Entry));
                allowed.Remove(PcSkillBankCodec.Entry);
                allowed.UnionWith(Enumerable.Range(0, compact.Skills.Length).Select(PcSkillBankCodec.PageName));
                if (compact.Poses != null) allowed.Add(PoseEntry);
                allowed.Add("compact.json");
                allowed.Add("title/boot.json");
                allowed.Add("motion.bin");
                allowed.UnionWith(compact.Scenes.Keys.Select(SceneName));
                allowed.UnionWith(Enumerable.Range(0, compact.Pages.Count).Select(PageName));
            }
            if (entries.Any(e => !allowed.Contains(e.FullName))) throw new InvalidDataException("Unrecognized PC content entry.");
            if (Data.Actors.Select(a => a.Id).Distinct().Count() != Data.Actors.Count ||
                Data.Maps.Select(m => m.Id).Distinct().Count() != Data.Maps.Count ||
                Data.Images.Select(i => i.Id).Distinct().Count() != Data.Images.Count)
                throw new InvalidDataException("Duplicate PC game identity.");
            foreach (var map in Data.Maps)
            {
                if (map.Width is < 8 or > 4096 || map.Height is < 8 or > 4096 || map.Width % 8 != 0 || map.Height % 8 != 0 ||
                    map.Tiles.Length != map.Width / 8 * (map.Height / 8) || map.Terrain.Length != map.Tiles.Length)
                    throw new InvalidDataException("Invalid PC map grid.");
                var image = Image(map.Atlas);
                if (image.Width % 8 != 0 || image.Height % 8 != 0 || map.Tiles.Any(t => t < 0 || t >= image.Width / 8 * (image.Height / 8)))
                    throw new InvalidDataException("Invalid PC map atlas reference.");
            }
            ValidateImageCatalogue(validateImagePixels);
        }
        catch { archive.Dispose(); throw; }
    }
    private Dictionary<string,int>? imageIndices;
    private int indexedImages=-1;
    public PcImage Image(string id)
    {
        if (moduleImages.TryGetValue(id, out var moduleImage)) return moduleImage;
        if(imageIndices is null||indexedImages!=Data.Images.Count||!imageIndices.TryGetValue(id,out var at)||Data.Images[at].Id!=id)
        {imageIndices=Data.Images.Select((image,i)=>(image.Id,i)).ToDictionary(p=>p.Id,p=>p.i,StringComparer.Ordinal);indexedImages=Data.Images.Count;}
        return imageIndices.TryGetValue(id,out var index)?Data.Images[index]:throw new InvalidDataException("Missing PC image: "+id);
    }
    internal PcImage? BattlePose(int actor, int pose)
    {
        if (validatedImageEntries.TryGetValue($"actors/{actor}/{pose}", out var exact)) return exact;
        var prefix = $"actors/{actor}/";
        return Data.Images.FirstOrDefault(image => image.Id.StartsWith(prefix, StringComparison.Ordinal));
    }
    public byte[] Pixels(string id)
    {
        lock (pixels)
        {
            if (modPixels.TryGetValue(id, out var replacement)) return replacement;
            if (pixels.TryGetValue(id, out var value)) return value;
            if (validatedImageEntries.TryGetValue(id, out var entry))
            {
                var originalPixels = Read(entry.Entry);
                if (!imagePixelsValidated) ValidateImagePixels(entry, originalPixels);
                return pixels[id] = originalPixels;
            }
            var image = Image(id);
            ValidateImageMetadata(image);
            var bytes = Read(image.Entry);
            ValidateImagePixels(image, bytes);
            return pixels[id] = bytes;
        }
    }
    private byte[] Read(string entry)
    {
        if (poseLocations.TryGetValue(entry, out var pose)) return Compose(poseBank!.Value, pose.Image, pose.Index);
        // Title playback can overlap the first field render. Both tile pages
        // and individual entries use the same seekable ZipArchive stream.
        lock (archive)
        {
            if (tileLocations.TryGetValue(entry, out var tile)) return ReadTiles(tile);
            var asset = archive.GetEntry(entry) ?? throw new InvalidDataException("Missing PC content: " + entry);
            var bytes = new byte[checked((int)asset.Length)];
            using var input = asset.Open();
            input.ReadExactly(bytes);
            if (input.ReadByte() != -1) throw new InvalidDataException("PC content length differs: " + entry);
            return bytes;
        }
    }
    public void Dispose() => archive.Dispose();
}
