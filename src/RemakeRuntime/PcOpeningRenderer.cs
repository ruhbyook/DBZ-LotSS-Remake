// SPDX-License-Identifier: GPL-3.0-only
// PC flight presentation over retained original RGBA artwork.
// Scene clocks and saved camera state remain source-derived; no PPU executes.
namespace DbzLotss.RemakeRuntime;
public static class PcOpeningRenderer
{
    public static byte[] Render(PcSession session)
    {
        var n=session.State.Story!.Opening!;var view=n.Display;var data=session.Data.Opening!;
        if(n.Phase==PcOpeningPhase.FieldEntry){var field=PcFieldRenderer.Render(session,256,session.OpeningFrameHeight);Fade(field,view.Brightness);return field;}
        var height=session.OpeningFrameHeight;var pixels=new byte[256*height*4];var source=session.Content.Pixels(data.Backdrop);
        var r=Expand(view.Backdrop);var g=Expand(view.Backdrop>>5);var b=Expand(view.Backdrop>>10);
        for(var at=0;at<pixels.Length;at+=4){pixels[at]=r;pixels[at+1]=g;pixels[at+2]=b;pixels[at+3]=255;}
        var limit=n.Caption is not null&&view.Objects?Math.Min(height,data.Caption!.FirstRow):height;
        DrawFlight(source,pixels,view,n,limit,r,g,b);
        void Blit(string id,int x,int y)
        {
            var image=session.Data.Images.Single(i=>i.Id==id);var rgba=session.Content.Pixels(id);var left=x-image.OriginX;var top=y-image.OriginY;
            for(var yy=0;yy<image.Height;yy++)for(var xx=0;xx<image.Width;xx++)
            {var toX=left+xx;var toY=top+yy;if((uint)toX>=256||(uint)toY>=height)continue;var at=(yy*image.Width+xx)*4;if(rgba[at+3]!=0)rgba.AsSpan(at,4).CopyTo(pixels.AsSpan((toY*256+toX)*4,4));}
        }
        if(view.Objects)
        {
            if(view.Lines>=0)Blit(data.Lines[view.Lines],0,0);
            for(var i=view.Heads-1;i>=0;i--){var head=data.Heads[i];Blit(head.Image,head.X,head.Y);}
        }
        if(view.Objects&&n.Caption is not null)PcOpeningCaptionRenderer.Draw(session,pixels);
        Fade(pixels,view.Brightness);return pixels;
    }
    private sealed record SpriteBounds(int Left,int Top,int Right,int Bottom);
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<byte[],SpriteBounds> Bounds=new();
    private static byte Expand(int value){var v=value&31;return (byte)(v<<3|v>>2);}
    private static int Signed13(int value)=>(value&4096)!=0?(value&8191)-8192:value&8191;
    private static int Clip(int value)=>(value&8192)!=0?value|~1023:value&1023;

    // Display-only PC treatment. Keep the original zoom clock and palette,
    // but do not rotate/rescale the small pixel sprite during narration.
    // Subpixel area coverage is used only while zooming; its settled pose is
    // an exact 1:1 copy of the original artwork, with gentler integer drift.
    private static void DrawFlight(byte[] source,byte[] pixels,PcOpeningView view,PcOpeningState state,int limit,byte br,byte bg,byte bb)
    {
        var bounds=Bounds.GetValue(source,rgba=>
        {
            var left=1024;var top=1024;var right=0;var bottom=0;
            for(var y=0;y<1024;y++)for(var x=0;x<1024;x++)if(rgba[(y*1024+x)*4+3]!=0)
            {left=Math.Min(left,x);top=Math.Min(top,y);right=Math.Max(right,x+1);bottom=Math.Max(bottom,y+1);}
            return new(left,top,right,bottom);
        });
        var m=view.Matrix;var scale=Math.Sqrt((double)m.HorizontalScale*m.HorizontalScale+(double)m.VerticalShear*m.VerticalShear)/256;
        var settled=view.Objects&&(state.Caption is not null||state.Phase==PcOpeningPhase.Lead);
        var cx=Signed13(view.CenterX);var cy=Signed13(view.CenterY);
        var scrollX=Signed13(view.ScrollX);var scrollY=Signed13(view.ScrollY);
        if(settled){scale=1;scrollX=(int)Math.Round(scrollX/2.0,MidpointRounding.AwayFromZero);scrollY=(int)Math.Round(scrollY/2.0,MidpointRounding.AwayFromZero);}
        else if(!view.Objects)scale=scale>=240/256.0?1:scale*256/240;
        if(scale<=0||bounds.Right<=bounds.Left)return;
        var dx=Clip(scrollX-cx);var dy=Clip(scrollY-cy);
        var left=Math.Clamp((int)Math.Floor((bounds.Left-cx)/scale-dx),0,256);
        var right=Math.Clamp((int)Math.Ceiling((bounds.Right-cx)/scale-dx),0,256);
        var top=Math.Clamp((int)Math.Floor((bounds.Top-cy)/scale-dy-1),0,limit);
        var bottom=Math.Clamp((int)Math.Ceiling((bounds.Bottom-cy)/scale-dy-1),0,limit);
        for(var y=top;y<bottom;y++)for(var x=left;x<right;x++)
        {
            var u=cx+scale*(dx+x);var v=cy+scale*(dy+y+1);var dest=(y*256+x)*4;
            if(scale==1)
            {
                var from=((((int)v&1023)*1024)+((int)u&1023))*4;
                if(source[from+3]!=0)source.AsSpan(from,4).CopyTo(pixels.AsSpan(dest,4));
                continue;
            }
            var ar=0;var ag=0;var ab=0;var alpha=0;
            for(var sy=0;sy<4;sy++)for(var sx=0;sx<4;sx++)
            {
                var px=(int)Math.Floor(u+scale*(sx+0.5)/4)&1023;var py=(int)Math.Floor(v+scale*(sy+0.5)/4)&1023;
                var from=(py*1024+px)*4;var a=source[from+3];ar+=source[from]*a;ag+=source[from+1]*a;ab+=source[from+2]*a;alpha+=a;
            }
            const int total=16*255;
            pixels[dest]=(byte)((ar+br*(total-alpha)+total/2)/total);pixels[dest+1]=(byte)((ag+bg*(total-alpha)+total/2)/total);pixels[dest+2]=(byte)((ab+bb*(total-alpha)+total/2)/total);
        }
    }
    private static void Fade(byte[] pixels,int brightness)
    {if(brightness==15)return;for(var i=0;i<pixels.Length;i++)if((i&3)!=3)pixels[i]=(byte)(pixels[i]*brightness/15);}
}
