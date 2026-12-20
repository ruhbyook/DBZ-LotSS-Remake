namespace DbzLotss.RemakeRuntime;

internal static class PcBoboReturnRenderer
{
    internal static byte[] Compose(PcSession session,byte[] field,int width,int height)
    {
        if(session.State.Story?.Bobo is not{Phase:PcNamekBoboPhase.Returning,ReturnFrame:{} frame} n)return field;
        var pixels=frame<34&&n.ExitCaption is not null&&width==256?session.RenderResultCaption(n.ExitCaption,showPortrait:frame<2):field;
        if(pixels.Length>field.Length)pixels=pixels[..field.Length];
        else if(pixels.Length<field.Length){var expanded=(byte[])field.Clone();pixels.CopyTo(expanded,0);pixels=expanded;}
        var brightness=frame<=33?Math.Clamp(16-frame,0,15):frame<=181?0:Math.Clamp(frame-181,0,15);
        return Fade(pixels,brightness);
    }
    internal static byte[] Fade(byte[] picture,int brightness)
    {
        if(brightness is <0 or >15)throw new ArgumentOutOfRangeException(nameof(brightness));
        if(brightness==15)return picture;
        var pixels=(byte[])picture.Clone();
        // Original brightness scales the five-bit channel before rounding to eight bits.
        for(var i=0;i<pixels.Length;i+=4)for(var channel=0;channel<3;channel++)
            pixels[i+channel]=(byte)(((pixels[i+channel]>>3)*brightness*17+15)/31);
        return pixels;
    }
    internal static void Mosaic(PcSession session,byte[] pixels,int width,int height)
    {
        if(session.State.Story?.Bobo is not{Phase:PcNamekBoboPhase.Returning,ReturnFrame:>=181 and <196} n)return;
        Mosaic(pixels,width,height,16-(n.ReturnFrame!.Value-181));
    }
    internal static void Mosaic(byte[] pixels,int width,int height,int size)
    {
        if(size is <1 or >16)throw new ArgumentOutOfRangeException(nameof(size));
        if(size==1)return;
        // Native12 incoming command61 mosaics only the map BG. The later
        // OBJ actors keep their own prepared layout/transfer clocks.
        for(var y=0;y<height;y++)for(var x=0;x<width;x++)
            pixels.AsSpan(((y-y%size)*width+x-x%size)*4,4).CopyTo(pixels.AsSpan((y*width+x)*4,4));
    }
}
