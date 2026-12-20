namespace DbzLotss.RemakeRuntime;

// Resolved geometry, poses and sound requests. The player has no source code
// stream, address space, graphics interpreter or original hardware engine.
public sealed class PcBattleMotionData
{
    public byte[] LevelGroups { get; set; }=[];
    public byte[] EffectChoices { get; set; }=[];
    public string[][] Planes { get; set; }=[];
    public PcBattleBackdrop[] Backdrops { get; set; }=[];
    public PcMotionTrack[] Tracks { get; set; }=[];
    public PcMotionClip[] Clips { get; set; }=[];
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcMotionEffects[]? Effects {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcBattleShadowData? Shadows {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcBattleVisualData? Visuals {get;set;}
    private Dictionary<(int,bool,bool,int,bool,int),PcMotionTrack>? lookup;
    public int? Find(int effect,bool air,bool enemy,int flags,bool strong,int result)
    {
        return FindTrack(effect,air,enemy,flags,strong,result)?.Clip;
    }
    public PcMotionTrack? FindTrack(int effect,bool air,bool enemy,int flags,bool strong,int result)
    {
        lookup??=Tracks.ToDictionary(t=>(t.Effect,t.Air,t.Enemy,t.Flags,t.Strong,t.Result));
        return lookup.TryGetValue((effect,air,enemy,flags,strong,result),out var clip)?clip:null;
    }
    public int SelectEffect(int level,int attack,int random,bool air,int flags,int power,int opposingPower)
    {
        var index=32+(random&3);
        if((flags&2)==0)
        {
            var row=Math.Min((level-1)&255,47)/6*8;
            index=LevelGroups[row|attack]*4;
            if((flags&4)==0){if(!air)index+=2;if(random>=128)index++;}
        }
        var effect=(int)EffectChoices[index];
        if(flags>=128)while(effect is 5 or 8)effect=EffectChoices[++index];
        if(effect==13&&(flags&4)!=0)effect=11;
        var threshold=opposingPower*2;var bucket=0;
        if(threshold<=0xFFFFFF&&power>=threshold)
        {
            threshold=(threshold*2)&0xFFFFFF;threshold+=power;
            if(threshold<=0xFFFFFF)
            {
                bucket=1;
                if(power>=threshold){threshold*=2;if(threshold<=0xFFFFFF){bucket=2;if(power>=threshold)bucket=3;}}
            }
        }
        return (random&3)<bucket?air?19:20:effect;
    }
    internal static void Validate(PcGameData d)
    {
        var b=d.BattleArtwork?.Motion;if(b is null)return;
        if(d.BattleArtwork!.Poses is null||b.LevelGroups is null||b.LevelGroups.Length!=64||b.LevelGroups.Any(x=>x>7)||b.EffectChoices is null||b.EffectChoices.Length<36||
            b.Planes is null||b.Planes.Length!=20||b.Backdrops is null||b.Backdrops.Length!=20||b.Backdrops.Any(c=>c is null)||b.Tracks is null||b.Clips is null||b.Clips.Length==0||
            b.Tracks.Any(t=>t is null||t.Effect is <0 or >20||t.Result is <0 or >4||t.Flags is <0 or >255||t.Clip<0||t.Clip>=b.Clips.Length)||
            b.Tracks.Select(t=>(t.Effect,t.Air,t.Enemy,t.Flags,t.Strong,t.Result)).Distinct().Count()!=b.Tracks.Length||
            b.Clips.Any(c=>c is null||c.Frames is null||c.Frames.Length is <1 or >1800||c.Frames.Any(f=>f is null||f.LeftPose is <0 or >127||f.RightPose is <0 or >127||f.LeftFlags is <0 or >255||f.RightFlags is <0 or >255)||c.Cues is null||c.Cues.Any(s=>s.Frame<0||s.Frame>=c.Frames.Length||s.Command is <0 or >255)))
            throw new InvalidDataException("Invalid native battle motion data.");
        var images=d.Images.ToDictionary(i=>i.Id);
        if(b.Effects is{} effects)
        {
            if(effects.Length==0||b.Tracks.Any(t=>t.Effects is null||t.Effects<0||t.Effects>=effects.Length))throw new InvalidDataException("Battle effect timelines do not match motion contexts.");
            for(var i=0;i<effects.Length;i++)
            {
                var c=effects[i];
                if(c is null||c.Frames is null||c.Frames.Length is <1 or >1800||c.Frames.Any(f=>f is null||f.Front is null||f.Back is null||f.Front.Length+f.Back.Length>128))throw new InvalidDataException("Invalid battle effect frames.");
                foreach(var f in c.Frames)foreach(var p in f.Front.Concat(f.Back))
                    if(p is null||p.X is <-256 or >255||p.Y is <0 or >255||string.IsNullOrEmpty(p.Image)||!images.TryGetValue(p.Image,out var im)||im.Width is not(8 or 16)||im.Height!=im.Width)throw new InvalidDataException("Invalid battle effect placement.");
            }
        }
        if(b.Effects is null?b.Tracks.Any(t=>t.Effects.HasValue):b.Tracks.Any(t=>b.Effects[t.Effects!.Value].Frames.Length!=b.Clips[t.Clip].Frames.Length))throw new InvalidDataException("Battle effect duration differs from its motion owner.");
        if(b.Shadows is{} shadows)
        {
            if(shadows.Styles is null||shadows.Styles.Length!=106||shadows.Styles.Any(s=>s is null||s.OffsetX is <-2 or >0||s.OffsetY is <0 or >255)||shadows.Textures is null||shadows.Textures.Length!=5||shadows.Textures.Any(t=>t is null||string.IsNullOrEmpty(t.Image)||!images.TryGetValue(t.Image,out var im)||im.Width!=t.Width||im.Height!=t.Height||im.OriginX!=t.OriginX||im.OriginY!=t.OriginY||t.OriginX is <-64 or >64||t.OriginY is <-32 or >32||t.Width is <1 or >64||t.Height is <1 or >32)||b.Effects is null||b.Effects.Any(c=>c.Frames.Any(f=>f.Shadows is null)))throw new InvalidDataException("Invalid physical actor shadows.");
        }
        PcBattleVisualData.Validate(d);
        if(b.Planes.Any(p=>p is null||p.Length!=4||p.Any(id=>!images.TryGetValue(id,out var im)||im.Width!=512||im.Height!=512)))throw new InvalidDataException("Missing native battle scene planes.");
    }
}
public sealed record PcMotionTrack(int Effect,bool Air,bool Enemy,int Flags,bool Strong,int Result,int Clip)
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? Effects {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? Visuals {get;set;}
}
public sealed record PcMotionFrame(int LeftX,int LeftY,int LeftPose,int LeftFlags,int RightX,int RightY,int RightPose,int RightFlags,int CameraX,int CameraY,int NearX,int NearY,int FarX,int FarY,int Layers);
public sealed record PcMotionCue(int Frame,int Command);
public sealed class PcMotionClip
{
    public PcMotionFrame[] Frames { get; set; }=[];
    public PcMotionCue[] Cues { get; set; }=[];
}
public sealed record PcPhysicalVisual(int Effect,int Result,int Flags,bool Air,bool Strong,int PlayerIdentity,int EnemyIdentity);

public sealed record PcBattleBackdrop(byte R,byte G,byte B);
