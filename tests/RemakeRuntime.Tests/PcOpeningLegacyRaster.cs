// SPDX-License-Identifier: GPL-3.0-only
// Sampling arithmetic follows the existing bsnes-derived affine reference.
// Runtime inputs are ordinary RGBA textures and PC scene state,not PPU memory.
using DbzLotss.RemakeRuntime;
internal static class PcOpeningLegacyRaster
{
    public static byte[] Render(PcSession session)
    {
        var n=session.State.Story!.Opening!;var view=n.Display;var data=session.Data.Opening!;
        if(n.Phase==PcOpeningPhase.FieldEntry){var field=PcFieldRenderer.Render(session,256,session.OpeningFrameHeight);Fade(field,view.Brightness);return field;}
        var height=session.OpeningFrameHeight;var pixels=new byte[256*height*4];var source=session.Content.Pixels(data.Backdrop);var m=view.Matrix;
        int Signed13(int value)=>(value&4096)!=0?(value&8191)-8192:value&8191;
        int Clip(int value)=>(value&8192)!=0?value|~1023:value&1023;
        var cx=Signed13(view.CenterX);var cy=Signed13(view.CenterY);var dx=Clip(Signed13(view.ScrollX)-cx);var dy=Clip(Signed13(view.ScrollY)-cy);
        for(var y=0;y<height;y++)
        {
            var sx=((m.HorizontalScale*dx)&~63)+((m.HorizontalShear*dy)&~63)+((m.HorizontalShear*(y+1))&~63)+(cx<<8);
            var sy=((m.VerticalShear*dx)&~63)+((m.VerticalScale*dy)&~63)+((m.VerticalScale*(y+1))&~63)+(cy<<8);
            for(var x=0;x<256;x++)
            {
                var at=(y*256+x)*4;for(var c=0;c<3;c++){var v=(view.Backdrop>>(c*5))&31;pixels[at+c]=(byte)((v<<3)|(v>>2));}pixels[at+3]=255;
                if(n.Caption is not null&&view.Objects&&y>=data.Caption!.FirstRow)continue;
                var px=((sx+m.HorizontalScale*x)>>8)&1023;var py=((sy+m.VerticalShear*x)>>8)&1023;var from=(py*1024+px)*4;
                if(source[from+3]!=0)source.AsSpan(from,4).CopyTo(pixels.AsSpan(at,4));
            }
        }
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
    private static void Fade(byte[] pixels,int brightness)
    {if(brightness==15)return;for(var i=0;i<pixels.Length;i++)if((i&3)!=3)pixels[i]=(byte)(pixels[i]*brightness/15);}
}
