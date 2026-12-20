namespace DbzLotss.RemakeRuntime;

public sealed class PcBattleArtwork
{
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcBattlePoseData? Poses { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcBattleMotionData? Motion { get; set; }
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public PcSkillAnimationData? Skills {get;set;}
    public byte[] MapFlags { get; set; }=[];
    public byte[] MapBackgrounds { get; set; }=[];
    public byte[] LargeActors { get; set; }=[];
    public string[] Backgrounds { get; set; }=[];
    public string[] Cards { get; set; }=[];
    public int CardWidth { get; set; }
    public int CardHeight { get; set; }
    public static int CardIndex(int attack,int defense,int style)=>(attack*9+defense)*8+style;
    public int BackgroundIndex(int map,int terrain,bool training=false)
    {
        var flags=MapFlags[map];
        return (flags&2)!=0?10:training?11:flags>=128?map>=35?13:MapBackgrounds[map]:
            (flags&1)!=0?(flags&4)!=0?6:terrain is 2 or 0x17 or >=0x1A and <0x1E or >=0x1F and <0x29 or 0x57?4:terrain is 0x15 or 0x16 or 0x19 or 0x1E?2:0:(flags&4)!=0?9:7;
    }
    internal static void Validate(PcGameData d)
    {
        var a=d.BattleArtwork;if(a is null)return;
        PcBattlePoseData.Validate(a.Poses);PcBattleMotionData.Validate(d);PcSkillAnimationData.Validate(d);
        if(a.MapFlags.Length!=64||a.MapBackgrounds.Length!=35||a.LargeActors.Length!=106||a.Backgrounds.Length!=20||a.Cards.Length!=648||a.MapBackgrounds.Any(i=>i>=20)||a.CardWidth is <8 or >64||a.CardHeight is <8 or >80)
            throw new InvalidDataException("Incomplete native battle artwork.");
        var images=d.Images.ToDictionary(i=>i.Id);
        if(a.Backgrounds.Any(id=>!images.TryGetValue(id,out var im)||im.Width!=256||im.Height!=224)||a.Cards.Any(id=>!images.TryGetValue(id,out var im)||im.Width!=a.CardWidth||im.Height!=a.CardHeight))
            throw new InvalidDataException("Invalid native battle artwork images.");
    }
}
