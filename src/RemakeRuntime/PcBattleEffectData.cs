namespace DbzLotss.RemakeRuntime;

// Ordinary texture placements resolved offline, without source sprite buffers
// or hardware state in the independent player.
public sealed class PcMotionEffects
{
    public PcEffectFrame[] Frames { get; set; }=[];
}
public sealed record PcEffectFrame(PcEffectSprite[] Front,PcEffectSprite[] Back)
{
    public PcShadowState? Shadows {get;set;}
}
public sealed record PcEffectSprite(string Image,int X,int Y,bool Mirror,bool Flip)
{
    public byte? Depth {get;set;}
}
