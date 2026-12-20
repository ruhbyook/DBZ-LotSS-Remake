namespace DbzLotss.RemakeRuntime;
public sealed class PcSkillAnimationData
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcSyougekihaUpperData? SyougekihaUpper {get;set;}

    [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcFixedSceneUpperData? FixedSceneUpper { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcContinuationPaletteData? ContinuationPalettes {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcSkillPaletteData? PaletteAnimations
    {
        get => deferredPalettes?.Value ?? palettes;
        set { deferredPalettes = null; palettes = value; }
    }
    private PcSkillPaletteData? palettes;
    internal Lazy<PcSkillPaletteData>? deferredPalettes;
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcSkillPaletteBankAsset? PaletteBank {get;set;}
    public PcSkillTrack[] Tracks {get;set;}=[];
    public PcSkillClip[] Clips {get;set;}=[];
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcSkillBankAsset? BinaryBank {get;set;}
    internal bool DeferredClipValidation { get; set; }
    private Dictionary<(int,int,bool,bool,int,int,int,int,int?),int>? lookup;
    public int? Find(int actor,int action,bool enemy,bool air,int flags,int result,int context=0,int scene=0,int? recipient=null)
    {
        if(scene==PcOrdinaryBarrageContext.Scene)actor=PcOrdinaryBarrageContext.DefaultClass; // Canonical geometry class; saved identities still bind bodies.
        if(scene==PcSyougekihaContext.Scene)actor=PcSyougekihaContext.DefaultClass;
        if(scene==7)actor=0; // Shared physical continuation geometry; identities remain in the saved display owner.
        lookup??=Tracks.ToDictionary(t=>(t.Actor,t.Action,t.Enemy,t.Air,t.Flags,t.Result,t.Context,t.Scene,t.Target),t=>t.Clip);
        if (lookup.TryGetValue((actor,action,enemy,air,flags,result,context,scene,scene is 4 or 5 or 6 or 12 or 13 or 14 or 15 or 16 or 17 or 18 or 19 or 23?recipient:null),out var index))
            return index;
        if (scene == PcGroupedExplosionContext.Scene &&
            PcGroupedExplosionContext.SharedLookup(actor, recipient, enemy, air, flags, action, result, context) is { } shared &&
            lookup.TryGetValue((actor,action,enemy,air,flags,result,shared.Context,scene,shared.Recipient),out var sharedIndex))
            return sharedIndex;
        return null;
    }
    // Zero retains the exact pre-revision owner of old mid-animation saves.
    public static int ContextFor(PcBattleArtwork art,int recipient,int favorite)
    {
        var id=recipient&127;
        var target=(art.LargeActors[id]&128)==0&&art.Poses!.Families[id] is 0 or 1 or 4 or 10 or 26 or 27;
        return 1|(target?2:0)|(favorite==6?4:0);
    }
    public int SelectContext(PcBattleArtwork art,int actor,int action,int recipient,int favorite)
        =>Tracks.Any(t=>t.Scene==0&&t.Actor==actor&&t.Action==action&&t.Context!=0)?ContextFor(art,recipient,favorite):0;
    internal static void Validate(PcGameData d)
    {
        var s=d.BattleArtwork?.Skills;if(s is null)return;
        if(d.Format is "lotss-pc-content-54" or "lotss-pc-content-55" or "lotss-pc-content-56" or "lotss-pc-content-57" or "lotss-pc-content-58"?(s.BinaryBank is not{} asset||asset.Entry!=PcSkillBankCodec.Entry||asset.ClipCount!=s.Clips.Length):s.BinaryBank is not null)throw new InvalidDataException("Invalid native skill bank descriptor.");
        if(d.BattleArtwork!.Motion?.Visuals is null||s.Tracks is null||s.Clips is null||s.Clips.Length==0||s.Tracks.Length==0||s.Tracks.Any(t=>t is null||t.Actor is <0 or >=106||t.Action is <0 or >64||t.Action==0&&t.Scene is not(4 or 7 or 12 or 14 or 15 or 16)||t.Result is <0 or >4||t.Flags is <0 or >255||t.Clip<0||t.Clip>=s.Clips.Length||(t.Scene==23?!PcGroupedExplosionContext.Valid(t.Actor,t.Target,t.Enemy,t.Air,t.Flags,t.Action,t.Result,t.Context):t.Scene==22?!PcSyougekihaContext.Valid(t.Actor,t.Target,t.Enemy,t.Air,t.Flags,t.Action,t.Result,t.Context):t.Scene==21?!(t.Action==49?PcPsychoBeamContext.Valid(t.Actor,t.Target,t.Enemy,t.Air,t.Flags,t.Action,t.Result,t.Context):PcTimeFreezeContext.Valid(t.Actor,t.Target,t.Enemy,t.Air,t.Flags,t.Action,t.Result,t.Context)):t.Scene==20?!PcOrdinaryBarrageContext.Valid(t.Actor,t.Target,t.Enemy,t.Air,t.Flags,t.Action,t.Result,t.Context):t.Scene==19?!PcCopyPresentationContext.Valid(t.Actor,t.Target,t.Enemy,t.Air,t.Flags,t.Action,t.Result,t.Context):t.Scene==18?!PcGroupedKiContext.Valid(t.Actor,t.Target,t.Enemy,t.Air,t.Flags,t.Action,t.Result,t.Context):t.Scene==17?!PcNormalMenuSkillContext.Valid(t.Actor,t.Target,t.Enemy,t.Air,t.Flags,t.Action,t.Result,t.Context):t.Scene==16?!PcMoonPhysicalContext.Valid(t.Actor,t.Target,t.Enemy,t.Air,t.Flags,t.Action,t.Result,t.Context):t.Scene==15?!PcMoonPresentationContext.Valid(t.Actor,t.Target,t.Enemy,t.Air,t.Flags,t.Action,t.Result,t.Context):t.Scene==13?!PcSolarFlareContext.Valid(t.Actor,t.Target,t.Enemy,t.Action,t.Result,t.Context):t.Scene==14?!PcJumpTrainingContext.Valid(t.Actor,t.Target,t.Enemy,t.Action,t.Flags,t.Result,t.Context):t.Scene==12?!PcGiantPhysicalContext.Valid(t.Actor,t.Target,t.Enemy,t.Action,t.Result,t.Context):t.Scene is 10 or 11?!PcGiantDiscContext.Valid(t.Scene,t.Action,t.Result,t.Context):t.Scene==9?!PcProjectileEntryContext.Valid(t.Action,t.Result,t.Context):t.Scene==8?!PcProjectileVisualContext.Valid(t.Action,t.Result,t.Context):t.Scene==7?!PcContinuationVisualContext.Valid(t.Context):t.Scene==6?!PcSpiritBombVisualContext.Valid(t.Context,t.Action):t.Scene==5?!PcBodySwitchVisualContext.Valid(t.Context,t.Result):t.Scene==4?t.Context is not(0 or 2):t.Context is not(0 or 1 or 3 or 5 or 7))||t.Scene is <0 or >23||t.Scene==14&&t.Flags==16&&t.Air||t.Scene is not(4 or 5 or 6 or 12 or 13 or 14 or 15 or 16 or 17 or 18 or 19 or 23)&&t.Target is not null||t.Scene is 10 or 11&&t.Actor!=56||t.Scene==7&&(t.Actor!=0||t.Action!=0||t.Result<2||PcContinuationVisualContext.Kind(t.Context)==240&&t.Enemy)||t.Scene==1&&(t.Actor!=0||t.Action!=60||t.Enemy||t.Result!=4||t.Context!=0)||t.Scene==2&&(t.Actor!=1||t.Action!=9||t.Enemy||t.Result!=4||t.Context!=ContextFor(d.BattleArtwork!,2,(t.Context&4)!=0?6:0))||t.Scene==3&&(t.Actor!=9||t.Action!=61||t.Enemy||t.Result!=4||t.Context!=0)||t.Scene==4&&(t.Actor!=83||t.Action!=0||t.Enemy||t.Target is null or <0 or >104||t.Context==2&&t.Target!=2)||t.Scene==5&&(t.Actor is not(49 or 98)||t.Action!=46||t.Target is null or <0 or >104)||t.Scene==6&&(t.Actor!=58||t.Enemy||t.Target is null or <0 or >104))||s.Tracks.Select(t=>(t.Actor,t.Action,t.Enemy,t.Air,t.Flags,t.Result,t.Context,t.Scene,t.Target)).Distinct().Count()!=s.Tracks.Length)throw new InvalidDataException("Invalid native skill animations.");
        if(s.Tracks.Where(t=>t.Scene==0&&t.Context!=0).GroupBy(t=>(t.Actor,t.Action,t.Enemy,t.Air,t.Flags,t.Result)).Any(g=>!g.Select(t=>t.Context).Order().SequenceEqual(new[]{1,3,5,7})))throw new InvalidDataException("Incomplete native target-context group.");
        // The installed startup path keeps authenticated packed clips indexed.
        // Full publication validation still walks every clip. Individual clips
        // use the same decoder before their first gameplay access.
        if (s.DeferredClipValidation) return;
        PcContinuationPaletteData.Validate(d);
        var images=d.Images.ToDictionary(i=>i.Id);var checkedOverlays=new HashSet<string>(StringComparer.Ordinal);var styles=d.Format is "lotss-pc-content-53" or "lotss-pc-content-54" or "lotss-pc-content-55" or "lotss-pc-content-56" or "lotss-pc-content-57" or "lotss-pc-content-58"?1:d.BattleArtwork.Motion.Visuals.StyleCount;
        foreach(var c in s.Clips)
        {
            if(c is null||c.Motion?.Frames is null||c.Motion.Frames.Length is <1 or >1800||c.Effects is null||c.Visuals?.Frames is null||c.Effects.Length!=c.Motion.Frames.Length||c.Visuals.Frames.Length!=c.Motion.Frames.Length||c.Motion.Cues is null||c.Motion.Cues.Any(q=>q.Frame<0||q.Frame>=c.Motion.Frames.Length||q.Command is <0 or >255))throw new InvalidDataException("Invalid native skill animation clock.");
            foreach(var f in c.Motion.Frames)if(f is null||f.LeftPose is <0 or >127||f.RightPose is <0 or >127||f.LeftFlags is <0 or >255||f.RightFlags is <0 or >255)throw new InvalidDataException("Invalid native skill pose.");
            foreach(var f in c.Effects)
            {
                if(f is null||f.Front is null||f.Back is null||f.Shadows is null||f.Front.Length+f.Back.Length>128)throw new InvalidDataException("Invalid skill effect placements.");
                foreach(var p in f.Front.Concat(f.Back))if(p is null||!images.TryGetValue(p.Image,out var im)||im.Width is not(8 or 16)||im.Height!=im.Width||p.Depth is not(3 or 6 or 9 or 12)||p.X is <-256 or >255||p.Y is <0 or >255)throw new InvalidDataException("Invalid skill effect texture.");
            }
            foreach(var f in c.Visuals.Frames)
            {
                if(f is null||f.Overlays is null||f.Fills is null||f.Overlays.Length!=styles||f.Fills.Length!=styles||f.TerrainMask is not(0 or 4 or 8 or 12))throw new InvalidDataException("Invalid skill scene layers.");
                foreach(var id in f.Overlays)if(id is not null&&checkedOverlays.Add(id)&&(!images.TryGetValue(id,out var im)||im.Width!=256||im.Height!=128||im.Priority is null||im.Priority.Any(p=>p is not(0 or 1 or 2 or 4 or 5 or 7 or 10))))throw new InvalidDataException("Missing skill impact layer.");
            }
        }
        PcFixedSceneUpperData.Validate(d);
        PcSyougekihaUpperData.Validate(d);
        PcMoonPresentationContext.Validate(d);
        PcMoonPhysicalContext.Validate(d);
        PcNormalMenuSkillContext.Validate(d);
        PcGroupedKiContext.Validate(d);
        PcCopyPresentationContext.Validate(d);
        PcOrdinaryBarrageContext.Validate(d);
        PcTimeFreezeContext.Validate(d);
        PcPsychoBeamContext.Validate(d);
        PcSyougekihaContext.Validate(d);
        PcGroupedExplosionContext.Validate(d);
        PcSkillPaletteData.Validate(d);
    }
}
public sealed record PcSkillTrack(int Actor,int Action,bool Enemy,bool Air,int Flags,int Result,int Clip)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int Context {get;init;}
    // Scenes: 17 free-Raditz normal menu; 16 postfusion Moon physical; 15 Guru Gohan Moon; 0 ordinary/legacy; 1 grab; 2 held cannon; 3 Gohan; 4 Yajirobe; 5 Body Switch; 6 Spirit Bomb; 7 physical continuation; 8 returning projectile; 9 initial projectile; 10 giant disc; 11 giant-origin return; 12 keyed Oozaru physical; 13 Solar Flare against giant; 14 Jump training.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int Scene {get;init;}
    // Support scenes include the recipient's resolved pixels; ordinary/legacy
    // tracks retain their exact existing key and omit this field.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? Target {get;init;}
}
public sealed class PcSkillClip
{
    private readonly Lazy<PcSkillClip>? deferred;
    private Action<PcSkillClip>? materializedValidation;
    private readonly int deferredFrameCount;
    private PcMotionClip motion = new();
    private PcEffectFrame[] effects = [];
    private PcVisualClip visuals = new();

    public PcSkillClip() { }

    internal PcSkillClip(int frameCount, Func<PcSkillClip> load)
    {
        deferredFrameCount = frameCount;
        deferred = new(() =>
        {
            var clip = load();
            materializedValidation?.Invoke(clip);
            return clip;
        });
    }

    // Content construction installs owner-specific checks before these clips
    // are published to callers. Lazy publishes only the fully checked clip.
    internal void ValidateOnMaterialization(Action<PcSkillClip> validate)
    {
        ArgumentNullException.ThrowIfNull(validate);
        if (deferred is null) validate(this);
        else if (deferred.IsValueCreated) validate(deferred.Value);
        else materializedValidation += validate;
    }

    internal int FrameCount => deferred is null || deferred.IsValueCreated ? Motion.Frames.Length : deferredFrameCount;
    internal bool IsMaterialized => deferred is null || deferred.IsValueCreated;

    public PcMotionClip Motion
    {
        get => deferred?.Value.Motion ?? motion;
        set { if (deferred is null) motion = value; else deferred.Value.Motion = value; }
    }
    public PcEffectFrame[] Effects
    {
        get => deferred?.Value.Effects ?? effects;
        set { if (deferred is null) effects = value; else deferred.Value.Effects = value; }
    }
    public PcVisualClip Visuals
    {
        get => deferred?.Value.Visuals ?? visuals;
        set { if (deferred is null) visuals = value; else deferred.Value.Visuals = value; }
    }
}
public sealed record PcSkillVisual(int Action,int Result,int Flags,bool Air,int PlayerIdentity,int EnemyIdentity)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public byte? TrainingRank {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public byte PlayerPalettePulse {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public byte EnemyPalettePulse {get;init;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int Context {get;init;}
    // Scenes: 17 free-Raditz normal menu; 16 postfusion Moon physical; 15 Guru Gohan Moon; 0 ordinary/legacy; 1 grab; 2 held cannon; 3 Gohan; 4 Yajirobe; 5 Body Switch; 6 Spirit Bomb; 7 physical continuation; 8 returning projectile; 9 initial projectile; 10 giant disc; 11 giant-origin return; 12 keyed Oozaru physical; 13 Solar Flare against giant; 14 Jump training.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
    public int Scene {get;init;}
}
