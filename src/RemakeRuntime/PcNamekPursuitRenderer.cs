namespace DbzLotss.RemakeRuntime;
public static class PcNamekPursuitRenderer
{
    public static byte[] Render(PcSession game)
    {
        var s=game.State.Story!.Village!.Pursuit!;var d=game.Data.NamekPursuit;var result=new byte[256*224*4];
        for(var i=0;i<result.Length;i+=4){d.Backdrop.CopyTo(result,i);result[i+3]=255;}
        void Layer(string id,int scrollX,int scrollY)
        {
            var image=game.Content.Image(id);var pixels=game.Content.Pixels(id);
            for(var y=0;y<224;y++)for(var x=0;x<256;x++)
            {var from=(((y+scrollY)&(image.Height-1))*image.Width+((x+scrollX)&(image.Width-1)))*4;if(pixels[from+3]!=0)pixels.AsSpan(from,4).CopyTo(result.AsSpan((y*256+x)*4,4));}
        }
        var frame=Math.Max(0,s.Frames-1);Layer(d.Far,-frame*2,280);Layer(d.Near,-frame*3,-88);
        void Sprite(string id,int x,int y)
        {
            var image=game.Content.Image(id);var pixels=game.Content.Pixels(id);
            for(var v=0;v<image.Height;v++)for(var u=0;u<image.Width;u++)
            {var xx=x-image.OriginX+u;var yy=y-image.OriginY+v;var at=(v*image.Width+u)*4;if((uint)xx<256&&(uint)yy<224&&pixels[at+3]!=0)pixels.AsSpan(at,4).CopyTo(result.AsSpan((yy*256+xx)*4,4));}
        }
        var bob=d.Bob[((s.Counter*2)&255)>=128?0:s.Counter&63];
        if(s.Counter>=256)Sprite(s.Age is >0 and <32?d.EnemyAttack:d.Enemy,s.EnemyX,s.EnemyY+(bob>>1)-1);
        if(s.Shot!=0)Sprite(d.Shots[Math.Min(2,(s.Age>>3&254)/2)],s.ShotX,s.ShotY);
        if(s.Counter>=64)Sprite(d.Player,s.PlayerX,s.PlayerY+bob-2);
        Sprite(d.Ui,0,0);
        if(s.Counter>384)
        {
            var cursor=s.Counter>=3400?0:20-(((s.Counter-384)/150)&254);
            for(var x=0;x<=20;x+=2)if(x>=cursor)Sprite(d.Bar[x==cursor?(s.Counter>>3&1):1],80+x*4,184);
            Sprite(d.Digits[s.Hits/10],144,200);Sprite(d.Digits[s.Hits%10],152,200);
        }
        var brightness=s.Counter>=8192?Math.Clamp(15-(s.Counter-8192),0,15):Math.Min(frame,15);
        if(brightness<15)for(var i=0;i<result.Length;i++)if((i&3)!=3)result[i]=(byte)(result[i]*brightness/15);
        return result;
    }
}
