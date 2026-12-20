using System.Text.Json.Serialization;
namespace DbzLotss.RemakeRuntime;

// Native first-credit drawing data. Existing in-flight endings retain their
// original owner; a new one remembers the drawing uploaded before each tick.
public sealed record PcEndingSprite(int Width,int Height,int OriginX,int OriginY,byte[] Pixels);

public sealed class PcFirstEndingData
{
    public int Version { get; set; } = 1;
    public byte[] Frame { get; set; } = [];
    public PcEndingCredit[] Credits { get; set; } = [];
    public byte[] FontLevels { get; set; } = [];
    public PcEndingSprite[]? VegetaSprites { get; set; }
    public int StaffFirstVisible { get; set; } = 0xF00;
    public int StaffClearVisible { get; set; } = 0x1E00;
    public void Validate(PcGameData data)
    {
        if(Version==2&&(VegetaSprites is not{Length:3}||VegetaSprites.Any(s=>s is null||s.Width is<1 or>128||s.Height is<1 or>128||s.Pixels is null||s.Pixels.Length!=s.Width*s.Height*4)))throw new InvalidDataException("Invalid first-credit Vegeta artwork.");
        if(Version is not(1 or 2)||Frame is not{Length:256*239*4}||
            StaffFirstVisible is<0xF00 or>0xF20||StaffClearVisible is<0x1E00 or>0x1E20||Credits is null||Credits.Length==0||Credits.Any(c=>c is null||c.Start<0||c.Start>=c.End||c.End>0x2BA0||c.X<0||c.X>248||c.Y<0||c.Y>224||c.Glyph is<0 or>159)||
            FontLevels is null||FontLevels.Length!=0x2BA0||FontLevels.Any(l=>l>31))throw new InvalidDataException("Invalid native first-credit artwork.");
    }
}
public sealed class PcFirstEndingFrame
{
    public int Version { get; set; } = 1;
    public int HeroX { get; set; }
    public int PortraitX { get; set; }
    public int NearX { get; set; }
    public int FarX { get; set; }
    public int FrameX { get; set; }
    public bool PortraitVisible { get; set; }
    internal void Remember(PcEndingState e)
    {PortraitVisible=e.Counter is>=512 and<3072&&(e.Counter&511)!=0&&PortraitX<256;HeroX=e.HeroX;PortraitX=e.PortraitX;NearX=e.NearX;FarX=e.FarX;FrameX=e.FrameX;}
}
public static class PcFirstEndingRenderer
{
    public static byte[] Render(PcSession session)
    {
        var e=session.ActiveEnding!;var previous=e.FirstCredits!;var data=session.Data.Ending;
        var native=data.FirstCredits??throw new InvalidDataException("Missing native first-credit data.");
        var result=new byte[256*239*4];for(var i=3;i<result.Length;i+=4)result[i]=255;
        if(e.Phase is PcEndingPhase.EndCard or PcEndingPhase.EndReveal)
        {
            session.Content.Pixels(data.EndCard).CopyTo(result,0);
            if(e.Phase==PcEndingPhase.EndReveal)Fade(Math.Clamp((e.Counter-80)/5,0,15));return result;
        }
        if(e.Phase!=PcEndingPhase.FirstCredits)throw new InvalidOperationException("No first-credit drawing.");
        if(previous.Version>=2&&(e.Mask&128)!=0&&e.Counter>0x2BA0)
        {
            // 00:BB72 opens the background window and increases the mosaic
            // block every four ticks before returning to the extra battle.
            var size=1+Math.Min(15,(e.Counter-0x2BA0-1)/4);
            var layers=new[]{(session.Content.Image(data.Far),session.Content.Pixels(data.Far),previous.FarX,328),(session.Content.Image(data.Near),session.Content.Pixels(data.Near),previous.NearX,224)};
            for(var y=0;y<239;y++)for(var x=0;x<256;x++)
            {
                var dest=(y*256+x)*4;data.Backdrop.AsSpan().CopyTo(result.AsSpan(dest,4));
                var sx=x/size*size;var sy=y/size*size+1;
                foreach(var layer in layers)
                {var a=(((sy+layer.Item4)%layer.Item1.Height)*layer.Item1.Width+(sx+layer.Item3)%layer.Item1.Width)*4;if(layer.Item2[a+3]!=0)layer.Item2.AsSpan(a,4).CopyTo(result.AsSpan(dest,4));}
            }
            return result;
        }

        void Blit(string id,int x,int y,bool clip)
        {
            var image=session.Content.Image(id);var pixels=session.Content.Pixels(id);
            for(var yy=0;yy<image.Height;yy++)for(var xx=0;xx<image.Width;xx++)
            {
                var dx=x+xx;var dy=y+yy;
                if((uint)dx>=256||(uint)dy>=239||clip&&(dx<28||dx>=228||dy<27||dy>=155))continue;
                var a=(yy*image.Width+xx)*4;if(pixels[a+3]!=0)pixels.AsSpan(a,4).CopyTo(result.AsSpan((dy*256+dx)*4,4));
            }
        }
        void Sprite(string id,int x,int y)
        {var image=session.Content.Image(id);Blit(id,x-image.OriginX,y-image.OriginY,true);}
        void Layer(string id,int scrollX,int scrollY)
        {
            var image=session.Content.Image(id);var pixels=session.Content.Pixels(id);
            for(var y=27;y<155;y++)for(var x=28;x<228;x++)
            {var a=(((y+1+scrollY)%image.Height)*image.Width+(x+scrollX)%image.Width)*4;if(pixels[a+3]!=0)pixels.AsSpan(a,4).CopyTo(result.AsSpan((y*256+x)*4,4));}
        }
        for(var y=27;y<155;y++)for(var x=28;x<228;x++)data.Backdrop.AsSpan().CopyTo(result.AsSpan((y*256+x)*4,4));
        Layer(data.Far,previous.FarX,328);Layer(data.Near,previous.NearX,224);
        var t=e.Counter;var drawingCounter=previous.Version>=2?t-1:t;var bob=(t-1)&255;var up=(e.Mask&128)!=0&&drawingCounter>=0x1F40;
        if(t>128&&(e.Mask&1)!=0)Sprite(data.Sprites[up?1:0],previous.HeroX-previous.FrameX,63+(data.Bob[(t+15)&255]>>1));
        if(t>128&&(e.Mask&2)!=0)Sprite(data.Sprites[up?3:2],previous.HeroX-8-previous.FrameX,78+data.Bob[bob]);
        if((e.Mask&128)!=0&&drawingCounter>=0x1F80)
        {
            var pose=drawingCounter<0x2840?0:drawingCounter<0x28A0?(previous.Version>=2?(drawingCounter&2):1+(t&2)/2):1;
            if(previous.Version>=2&&native.VegetaSprites is{} sprites)
            {
                var sprite=sprites[pose];var left=256-previous.FrameX-sprite.OriginX;var top=71+(data.Bob[(t-1+0x46+pose*2)&255]>>1)-sprite.OriginY;
                for(var y=0;y<sprite.Height;y++)for(var x=0;x<sprite.Width;x++)
                {var dx=left+x;var dy=top+y;if(dx<28||dx>=228||dy<27||dy>=155)continue;var at=(y*sprite.Width+x)*4;if(sprite.Pixels[at+3]!=0)sprite.Pixels.AsSpan(at,4).CopyTo(result.AsSpan((dy*256+dx)*4,4));}
            }
            else Sprite(data.Sprites[4+pose],256-previous.FrameX,71+(data.Bob[bob]>>1));
        }
        if(t is>=512 and<3072&&previous.PortraitVisible)
        {var index=t/512-1;if((e.Mask&new[]{4,8,16,32,64}[index])!=0)Sprite($"actors/{new[]{1,10,12,11,13}[index]}/2",previous.PortraitX-previous.FrameX,110+data.Bob[bob]);}
        for(var a=0;a<native.Frame.Length;a+=4)if(native.Frame[a+3]!=0)native.Frame.AsSpan(a,4).CopyTo(result.AsSpan(a,4));
        if(t>=(previous.Version>=2?native.StaffFirstVisible:0xF00)&&t<(previous.Version>=2?native.StaffClearVisible:0x1E00))
        {
            // B2BA copies eight tile rows every256 ticks into a fixed lower
            // window. These are pages, not a continuous vertical scroll.
            var image=session.Content.Image(data.Staff);var pixels=session.Content.Pixels(data.Staff);var first=Math.Min(14,(t-0xF00)/256)*64;
            for(var y=167;y<231;y++)for(var x=0;x<192;x++)
            {var sy=first+y-167;if(sy>=image.Height)continue;var a=(sy*192+x)*4;if(pixels[a+3]!=0)pixels.AsSpan(a,4).CopyTo(result.AsSpan((y*256+x+32)*4,4));}
        }
        else if(t<native.FontLevels.Length)
        {
            var pixels=session.Content.Pixels(data.Font);var level=native.FontLevels[t];
            foreach(var c in native.Credits.Where(c=>t>=c.Start&&t<c.End&&(c.Start<0x1FE0||(e.Mask&128)!=0)))for(var y=0;y<8;y++)for(var x=0;x<8;x++)
            {
                var dx=c.X+x;var dy=c.Y-1+y;if((uint)dx>=256||(uint)dy>=239)continue;
                var a=((c.Glyph/16*8+y)*128+c.Glyph%16*8+x)*4;if(pixels[a+3]==0)continue;var dest=(dy*256+dx)*4;
                for(var channel=0;channel<3;channel++){var value=(pixels[a+channel]>>3)*level/31;result[dest+channel]=(byte)((value<<3)|(value>>2));}
            }
        }
        Fade(t<16?(previous.Version>=2?Math.Max(0,t-1):t):(e.Mask&128)==0&&t>=8192?Math.Max(0,15-(t-8192)):15);return result;
        void Fade(int level)
        {for(var i=0;i<result.Length;i++)if((i&3)!=3){var channel=result[i]>>3;var value=previous.Version>=2?(((channel*level*17+15)/31)>>3):channel*level/15;result[i]=(byte)((value<<3)|(value>>2));}}
    }
}
