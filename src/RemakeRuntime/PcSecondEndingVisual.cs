namespace DbzLotss.RemakeRuntime;

// Ordinary decoded artwork and a finite caption program. Historical in-flight
// second endings without Native retain their original renderer and movement.
public sealed class PcSecondEndingVisualData
{
    public int Version { get; set; }=1;
    public byte[] LandscapeFrame { get; set; }=[];
    public byte[] ApproachFrame { get; set; }=[];
    public PcSecondEndingVisualScene[] Scenes { get; set; }=[];
    public PcEndingSprite Approach { get; set; }=null!;
    public byte[] ApproachBackdrop { get; set; }=[];
    public PcEndingSprite SmallShip { get; set; }=null!;
    public PcEndingSprite[] Stars { get; set; }=[];
    public PcEndingSprite Font { get; set; }=null!;
    public PcEndingCredit[] Credits { get; set; }=[];
    public byte[] FontLevels { get; set; }=[];
    public void Validate()
    {
        static bool Art(PcEndingSprite? a)=>a is not null&&a.Width is>=1 and<=512&&a.Height is>=1 and<=512&&a.OriginX is>=-512 and<=512&&a.OriginY is>=-512 and<=512&&a.Pixels is not null&&a.Pixels.Length==a.Width*a.Height*4;
        if(Version!=1||LandscapeFrame is not{Length:256*239*4}||ApproachFrame is not{Length:256*239*4}||Scenes is not{Length:3}||Scenes.Any(s=>s is null||!Art(s.Ground)||s.Backdrop is not{Length:4}||s.Backdrop[3]!=255||s.Sprites is not{Length:6}||s.Sprites.Any(a=>!Art(a)))||!Art(Approach)||ApproachBackdrop is not{Length:4}||ApproachBackdrop[3]!=255||!Art(SmallShip)||Stars is not{Length:6}||Stars.Any(a=>!Art(a))||!Art(Font)||Font.Width!=128||Font.Height!=128||FontLevels is not{Length:2928}||FontLevels.Any(l=>l>31)||Credits is null||Credits.Length==0||Credits.Any(c=>c is null||c.Start<128||c.Start>=c.End||c.End>2927||c.X is<0 or>248||c.Y is<0 or>232||c.Glyph is<0 or>255))throw new InvalidDataException("Invalid native second-ending artwork.");
    }
}
public sealed record PcSecondEndingVisualScene(PcEndingSprite Ground,byte[] Backdrop,PcEndingSprite[] Sprites);

public sealed class PcSecondEndingFrame
{
    public int Version { get; set; }=1;
    public int Counter { get; set; }=128;
    public int ShipPose { get; set; }
    public int ShipY { get; set; }=96;
    public int ScrollX { get; set; }
    public int ScrollY { get; set; }=109;
    public int BodyY { get; set; }=96;
    public int ShadowScrollY { get; set; }=109;
    public byte[] StarX { get; set; }=[];
    public byte[] StarY { get; set; }=[];
    internal void Remember(PcSecondEndingState s)
    {
        BodyY=s.Counter is 1008 or 1904?s.ShipY:ShipY;ShadowScrollY=s.Counter is 1008 or 1904?s.ScrollY:ScrollY;Counter=s.Counter;ShipPose=s.ShipPose;
        ShipY=s.ShipY;ScrollX=s.ScrollX;ScrollY=s.ScrollY;
        StarX=s.StarX.ToArray();StarY=s.StarY.ToArray();
    }
    internal void Validate(PcSecondEndingState s,PcSecondEndingVisualData? data)
    {
        if(data is null||Version!=data.Version||Counter!=Math.Max(128,s.Counter-1)||ShipPose is<0 or>8||(ShipPose&1)!=0||ShipY is<-4 or>98||BodyY is<-4 or>98||ScrollX is<-1536 or>4||ScrollY is<-28 or>110||ShadowScrollY is<-28 or>110||StarX is null||StarY is null||StarX.Length!=(Counter<1008?0:16)||StarY.Length!=StarX.Length)throw new InvalidDataException("Invalid native second-ending drawing checkpoint.");
    }
}

public static class PcSecondEndingVisualRenderer
{
    public static byte[] Render(PcSession session)
    {
        var e=session.ActiveEnding!;var s=e.Second!;var f=s.Native!;
        var d=session.Data.Ending.Second.Native??throw new InvalidDataException("Missing second-ending artwork.");
        var result=new byte[256*239*4];for(var a=3;a<result.Length;a+=4)result[a]=255;
        if(e.Phase is PcEndingPhase.EndReveal or PcEndingPhase.EndCard)
        {
            session.Content.Pixels(session.Data.Ending.EndCard).CopyTo(result,0);
            if(e.Phase==PcEndingPhase.EndReveal)Fade(Math.Clamp((e.Counter-80)/5,0,15));return result;
        }
        if(e.Phase!=PcEndingPhase.SecondCredits)throw new InvalidOperationException("No second-ending drawing.");
        var t=s.Counter;var phase=f.Counter<1008?0:f.Counter<1776?1:f.Counter<1904?2:3;
        var x0=phase==2?28:52;var y0=phase==2?19:27;var x1=phase==2?124:204;var y1=phase==2?219:147;
        void Layer(PcEndingSprite a,int sx,int sy)
        {
            for(var y=y0;y<y1;y++)for(var x=x0;x<x1;x++)
            {var at=((((y+1+sy)%a.Height+a.Height)%a.Height)*a.Width+((x+sx)%a.Width+a.Width)%a.Width)*4;if(a.Pixels[at+3]!=0)a.Pixels.AsSpan(at,4).CopyTo(result.AsSpan((y*256+x)*4,4));}
        }
        void Sprite(PcEndingSprite a,int x,int y)
        {
            var left=x-a.OriginX;var top=y-a.OriginY;
            for(var yy=Math.Max(y0,top);yy<Math.Min(y1,top+a.Height);yy++)for(var xx=Math.Max(x0,left);xx<Math.Min(x1,left+a.Width);xx++)
            {var at=((yy-top)*a.Width+xx-left)*4;if(a.Pixels[at+3]!=0)a.Pixels.AsSpan(at,4).CopyTo(result.AsSpan((yy*256+xx)*4,4));}
        }
        if(phase==1){for(var i=15;i>=0;i--)Sprite(d.Stars[i%6],f.StarX[i],f.StarY[i]);}
        else
        {
            var scene=d.Scenes[phase==0?0:2];var backdrop=phase==2?d.ApproachBackdrop:scene.Backdrop;
            for(var y=y0;y<y1;y++)for(var x=x0;x<x1;x++)backdrop.AsSpan().CopyTo(result.AsSpan((y*256+x)*4,4));
            if(phase==2)Layer(d.Approach,4,0);else Layer(scene.Ground,f.ScrollX,f.ScrollY);
        }
        if(phase==2)Sprite(d.SmallShip,72,f.ShipY);
        else
        {
            var scene=d.Scenes[phase==0?0:phase==1?1:2];var shadowY=231-f.ShadowScrollY;
            if(shadowY<160)Sprite(scene.Sprites[5],127,shadowY);
            Sprite(scene.Sprites[f.ShipPose/2],128,f.BodyY);
        }
        var border=phase==2?d.ApproachFrame:d.LandscapeFrame;
        for(var a=0;a<border.Length;a+=4)if(border[a+3]!=0)border.AsSpan(a,4).CopyTo(result.AsSpan(a,4));
        foreach(var c in d.Credits.Where(c=>t>=c.Start&&t<c.End))for(var y=0;y<8;y++)for(var x=0;x<8;x++)
        {
            var dx=c.X+x;var dy=c.Y-1+y;if((uint)dx>=256||(uint)dy>=239)continue;
            var a=((c.Glyph/16*8+y)*128+c.Glyph%16*8+x)*4;if(d.Font.Pixels[a+3]==0)continue;var at=(dy*256+dx)*4;
            for(var channel=0;channel<3;channel++){var v=(d.Font.Pixels[a+channel]>>3)*d.FontLevels[t]/31;result[at+channel]=(byte)((v<<3)|(v>>2));}
        }
        var brightness=t<144?Math.Max(0,t-129):t>=2912?Math.Max(0,2927-t):15;
        foreach(var boundary in new[]{1008,1776,1904})
        {if(t>=boundary-16&&t<boundary)brightness=boundary-1-t;else if(t>=boundary&&t<boundary+16)brightness=t-boundary;}
        Fade(brightness);return result;
        void Fade(int brightness)
        {for(var a=0;a<result.Length;a++)if((a&3)!=3){var v=(((result[a]>>3)*brightness*17+15)/31)>>3;result[a]=(byte)((v<<3)|(v>>2));}}
    }
}
