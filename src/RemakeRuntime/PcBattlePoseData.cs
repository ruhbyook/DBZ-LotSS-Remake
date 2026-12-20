namespace DbzLotss.RemakeRuntime;

// Resolved animation frames, not cartridge instructions or an action VM.
public sealed class PcBattlePoseData
{
    public PcPoseSequence[] Actions { get; set; }=[];
    public byte[] Families { get; set; }=[];
    public byte[] OffsetMasks { get; set; }=[];
    public int[] OffsetDistances { get; set; }=[];
    public PcPoseSequence Action(bool attacking,int action)=>Actions[(attacking?0:5)+action];
    public (int X,int Y) Offset(int identity,int pose,bool mirror)
    {
        if(pose is <6 or >=18)return (0,0);
        var mask=OffsetMasks[pose-6];var distance=OffsetDistances[Families[identity]&31];
        if((mask&4)!=0)return (0,-distance);
        if((mask&8)!=0)return (0,distance);
        var x=(mask&1)!=0?-distance:(mask&2)!=0?distance:0;
        return (mirror?-x:x,0);
    }
    internal static void Validate(PcBattlePoseData? d)
    {
        if(d is null)return;
        if(d.Actions is null||d.Families is null||d.OffsetMasks is null||d.OffsetDistances is null||d.Actions.Length!=10||d.Families.Length!=106||d.Families.Any(x=>x>32)||d.OffsetMasks.Length!=12||d.OffsetDistances.Length!=32||d.OffsetDistances.Any(x=>x is <0 or >32)||
            d.Actions.Any(a=>a is null||a.Poses is null||a.Poses.Length is <1 or >4096||a.Poses.Any(p=>p>127)||a.LoopAt< -1||a.LoopAt>=a.Poses.Length))
            throw new InvalidDataException("Invalid native battle pose sequences.");
    }
}
public sealed class PcPoseSequence
{
    public byte[] Poses { get; set; }=[];
    public int LoopAt { get; set; }=-1;
    public int PoseAt(int frame)
    {
        if(frame<0)throw new ArgumentOutOfRangeException(nameof(frame));
        if(frame<Poses.Length)return Poses[frame];
        return LoopAt<0?Poses[^1]:Poses[LoopAt+(frame-LoopAt)%(Poses.Length-LoopAt)];
    }
}
