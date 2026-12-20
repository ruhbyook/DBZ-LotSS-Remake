namespace DbzLotss.RemakeRuntime;
public static class PcSecondEndingRenderer
{
    public static byte[] Render(PcSession session)
    {
        var s=session.ActiveEnding!.Second!;var d=session.Data.Ending.Second;var t=s.Counter;
        var index=t<0x3F0?0:t<0x6F0?1:2;var scene=d.Scenes[index];var result=new byte[256*224*4];for(var a=3;a<result.Length;a+=4)result[a]=255;
        if(index!=1)for(var y=24;y<152;y++)for(var x=48;x<208;x++)scene.Backdrop.AsSpan().CopyTo(result.AsSpan((y*256+x)*4,4));
        void Layer(string id,int sx,int sy)
        {var im=session.Content.Image(id);var pixels=session.Content.Pixels(id);for(var y=24;y<152;y++)for(var x=48;x<208;x++){var at=((((y+sy)%im.Height+im.Height)%im.Height)*im.Width+((x+sx)%im.Width+im.Width)%im.Width)*4;if(pixels[at+3]!=0)pixels.AsSpan(at,4).CopyTo(result.AsSpan((y*256+x)*4,4));}}
        void Sprite(string id,int x,int y,bool clip=true)
        {var im=session.Content.Image(id);var pixels=session.Content.Pixels(id);for(var yy=0;yy<im.Height;yy++)for(var xx=0;xx<im.Width;xx++){var dx=x-im.OriginX+xx;var dy=y-im.OriginY+yy;if((uint)dx>=256||(uint)dy>=224||clip&&(dx<48||dx>=208||dy<24||dy>=152))continue;var at=(yy*im.Width+xx)*4;if(pixels[at+3]!=0)pixels.AsSpan(at,4).CopyTo(result.AsSpan((dy*256+dx)*4,4));}}
        if(index!=1){Layer(scene.Sky,0,0);Layer(scene.Ground,s.ScrollX,s.ScrollY);}
        else for(var i=15;i>=0;i--)Sprite(d.Stars[i%6],s.StarX[i],s.StarY[i]);
        if(t is >=0x6F0 and <0x770)Sprite(d.SmallShip,72,s.ShipY);
        else {Sprite(scene.Sprites[s.ShipPose/2],128,s.ShipY);var y=231-s.ScrollY;if(y<160)Sprite(scene.Sprites[5],127,y);}
        Sprite(d.Frame,0,0,false);
        var font=session.Content.Pixels(d.Font);foreach(var c in d.Credits.Where(c=>t>=c.Start&&t<c.End))for(var y=0;y<8;y++)for(var x=0;x<8;x++)
        {var dx=c.X+x;var dy=c.Y+y;if((uint)dx>=256||(uint)dy>=224)continue;var a=((c.Glyph/16*8+y)*128+c.Glyph%16*8+x)*4;if(font[a+3]!=0)font.AsSpan(a,4).CopyTo(result.AsSpan((dy*256+dx)*4,4));}
        var brightness=PcSecondEndingRules.Brightness(t);for(var i=0;i<result.Length;i++)if((i&3)!=3)result[i]=(byte)(result[i]*brightness/15);return result;
    }
}
