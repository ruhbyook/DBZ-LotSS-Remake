namespace DbzLotss.RemakeRuntime;
public static class PcEndingRenderer
{
    public static byte[] Render(PcSession session)
    {
        var e=session.ActiveEnding!;
        if(e.Second?.Native is not null&&e.Phase is PcEndingPhase.SecondCredits or PcEndingPhase.EndReveal or PcEndingPhase.EndCard)return PcSecondEndingVisualRenderer.Render(session);
        if(e.FirstCredits is not null&&e.Phase is PcEndingPhase.FirstCredits or PcEndingPhase.EndReveal or PcEndingPhase.EndCard)return PcFirstEndingRenderer.Render(session);
        var d=session.Data.Ending;var result=new byte[256*224*4];for(var i=3;i<result.Length;i+=4)result[i]=255;
        if(e.Phase is PcEndingPhase.EndReveal or PcEndingPhase.EndCard)
        {result=session.Content.Pixels(d.EndCard).ToArray();if(e.Phase==PcEndingPhase.EndReveal)Fade(Math.Clamp((e.Counter-80)/5,0,15));return result;}
        if(e.Phase==PcEndingPhase.SecondCredits)return PcSecondEndingRenderer.Render(session);
        if(e.Phase==PcEndingPhase.SecondEndingRequest)return result;
        void Sprite(string id,int x,int y,bool clip=true)
        {
            var im=session.Content.Image(id);var pixels=session.Content.Pixels(id);var left=x-im.OriginX;var top=y-im.OriginY;
            for(var yy=0;yy<im.Height;yy++)for(var xx=0;xx<im.Width;xx++){var dx=left+xx;var dy=top+yy;if((uint)dx>=256||(uint)dy>=224||clip&&(dx<24||dx>=232||dy<24||dy>=160))continue;var at=(yy*im.Width+xx)*4;if(pixels[at+3]!=0)pixels.AsSpan(at,4).CopyTo(result.AsSpan((dy*256+dx)*4,4));}
        }
        void Layer(string id,int scrollX,int scrollY)
        {var im=session.Content.Image(id);var pixels=session.Content.Pixels(id);for(var y=24;y<160;y++)for(var x=24;x<232;x++){var a=(((y+scrollY)%im.Height)*im.Width+((x+scrollX)%im.Width))*4;if(pixels[a+3]!=0)pixels.AsSpan(a,4).CopyTo(result.AsSpan((y*256+x)*4,4));}}
        for(var y=24;y<160;y++)for(var x=24;x<232;x++)d.Backdrop.AsSpan().CopyTo(result.AsSpan((y*256+x)*4,4));
        Layer(d.Far,Math.Max(0,e.FarX-1),328);Layer(d.Near,Math.Max(0,e.NearX-2),224);
        var t=e.Counter;var bob=d.Bob[t&255];var up=(e.Mask&128)!=0&&t>=0x1F40;
        if((e.Mask&1)!=0)Sprite(d.Sprites[up?1:0],e.HeroX-e.FrameX,63+(d.Bob[(t+16)&255]>>1));
        if((e.Mask&2)!=0)Sprite(d.Sprites[up?3:2],e.HeroX-8-e.FrameX,78+bob);
        if((e.Mask&128)!=0&&t>=0x1F80)Sprite(d.Sprites[t<0x2840?4:t<0x28A0?5+(t&2)/2:5],256-e.FrameX,71+(bob>>1));
        if(t is >=512 and <3072){var index=t/512-1;var bit=new[]{4,8,16,32,64}[index];if((e.Mask&bit)!=0)Sprite($"actors/{new[]{1,10,12,11,13}[index]}/2",e.PortraitX-e.FrameX,110+bob);}
        Sprite(d.Frame,0,0,false);
        if(t is >=0xF00 and <0x1E00)
        {
            var im=session.Content.Image(d.Staff);var pixels=session.Content.Pixels(d.Staff);var scroll=(t-0xF00)/4;
            for(var y=168;y<224;y++)for(var x=0;x<192;x++){var sy=y-224+scroll;if((uint)sy>=im.Height)continue;var a=(sy*192+x)*4;if(pixels[a+3]!=0)pixels.AsSpan(a,4).CopyTo(result.AsSpan((y*256+x+32)*4,4));}
        }
        else
        {
            var font=session.Content.Pixels(d.Font);foreach(var c in d.Credits.Where(c=>t>=c.Start&&t<c.End&&(c.Start<0x1FE0||(e.Mask&128)!=0)))for(var y=0;y<8;y++)for(var x=0;x<8;x++)
            {var dx=c.X+x;var dy=c.Y+y;if((uint)dx>=256||(uint)dy>=224)continue;var a=((c.Glyph/16*8+y)*128+c.Glyph%16*8+x)*4;if(font[a+3]!=0)font.AsSpan(a,4).CopyTo(result.AsSpan((dy*256+dx)*4,4));}
        }
        var brightness=t<16?t:(e.Mask&128)==0&&t>=8192?Math.Max(0,15-(t-8192)):15;Fade(brightness);return result;
        void Fade(int level){for(var i=0;i<result.Length;i++)if((i&3)!=3)result[i]=(byte)(result[i]*level/15);}
    }
}
