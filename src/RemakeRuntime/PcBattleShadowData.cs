namespace DbzLotss.RemakeRuntime;
public sealed class PcBattleShadowData
{
    public PcShadowStyle[] Styles {get;set;}=[];
    public PcShadowTexture[] Textures {get;set;}=[];
}
public sealed record PcShadowStyle(int OffsetX,int OffsetY,bool Wide);
public sealed record PcShadowTexture(string Image,int Width,int Height,int OriginX,int OriginY);
public sealed record PcShadowState(bool Enabled,bool Left,bool Right);
