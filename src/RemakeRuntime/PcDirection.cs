namespace DbzLotss.RemakeRuntime;

public sealed partial class PcSession
{
    public static PcWaypoint TrackAt(PcModTrack actor,PcModCut cut,int frame)
    {
        int length=Math.Max(1,(actor.Duration??cut.Frames-actor.Start)-1);
        int count=actor.Path?.Length??0;
        int scaled=Math.Clamp(frame-actor.Start,0,length)*(count+1);
        int i=Math.Min(count,scaled/length),t=scaled-i*length;
        var a=i==0?new PcWaypoint(actor.X,actor.Y):actor.Path![i-1];
        var b=i==count?new PcWaypoint(actor.ToX??actor.X,actor.ToY??actor.Y):actor.Path![i];
        return new(a.X+(b.X-a.X)*t/length,a.Y+(b.Y-a.Y)*t/length);
    }

    private static void Direct(byte[] pixels,PcDirection d,int frame)
    {
        if(d.Zoom>100)
        {
            var source=pixels.ToArray();
            for(int y=0;y<239;y++)for(int x=0;x<256;x++)
            {
                int sx=128+(x-128)*100/d.Zoom,sy=119+(y-119)*100/d.Zoom;
                source.AsSpan((sy*256+sx)*4,4).CopyTo(pixels.AsSpan((y*256+x)*4));
            }
        }
        int t=frame-d.Start;
        if(t<0 || t>=d.Length || d.Effect=="None")return;
        int progress=t*100/Math.Max(1,d.Length-1);
        if (d.Effect == "Impact")
        {
            DrawImpact(pixels, d.X, d.Y, progress);
            return;
        }
        int radius=d.Effect=="Beam clash"?6+progress/4+t%4:3+progress;
        for(int y=0;y<239;y++)for(int x=0;x<256;x++)
        {
            int dx=x-d.X,dy=y-d.Y,r=dx*dx+dy*dy;
            bool beam=d.Effect=="Beam clash" && Math.Abs(dy)<5+t%3;
            if(!beam && (r>radius*radius || d.Effect=="Pulse" && r<(radius-3)*(radius-3)))continue;
            bool core=beam && Math.Abs(dy)<3 || r*2<radius*radius;
            int k=(y*256+x)*4;
            bool blue=d.Effect=="Pulse" || beam && dx<0;
            pixels[k]=(byte)(core?255:blue?64:255);
            pixels[k+1]=(byte)(core?255:blue?185:135+t%4*24);
            pixels[k+2]=(byte)(core || blue?255:36);
            pixels[k+3]=255;
        }
    }

    private static void DrawImpact(byte[] pixels, int x, int y, int percent)
    {
        void Disk(int cx, int cy, int r, int color)
        {
            for (int j = Math.Max(0, cy - r); j <= Math.Min(238, cy + r); j++)
            for (int i = Math.Max(0, cx - r); i <= Math.Min(255, cx + r); i++)
            {
                if ((i - cx) * (i - cx) + (j - cy) * (j - cy) > r * r) continue;
                int at = (256 * j + i) * 4;
                pixels[at] = (byte)(color >> 16);
                pixels[at + 1] = (byte)(color >> 8);
                pixels[at + 2] = (byte)color;
                pixels[at + 3] = 255;
            }
        }

        // All motion depends on the shot time so scrubbing or reloading a
        // frame produces exactly the same sparks and expanding clouds.
        ReadOnlySpan<(int X, int Y)> around =
        [(16,0), (15,6), (11,11), (6,15), (0,16), (-6,15), (-11,11), (-15,6),
         (-16,0), (-15,-6), (-11,-11), (-6,-15), (0,-16), (6,-15), (11,-11), (15,-6)];
        for (int n = 0; n < around.Length; n++)
        {
            var a = around[n];
            int reach = 6 + percent * (75 + n * 13 % 47) / 100;
            for (int k = 0; k < Math.Max(0, 27 - percent / 3); k++)
                Disk(x + a.X * (reach - k) / 16, y + a.Y * (reach - k) / 16,
                    k == 0 ? 2 : 1, k < 4 ? 0xfffc8b : 0xff853c);
        }
        for (int n = 0; n < 9; n++)
        {
            int age = percent - n % 3 * 6;
            if (age < 0) continue;
            var a = around[(n * 7) % around.Length];
            int reach = 4 + age * (31 + n * 17 % 20) / 100;
            int cx = x + a.X * reach / 16, cy = y + a.Y * reach / 16 - age * age / 520;
            int r = Math.Min(6 + age, (94 - age) / 3) + n % 3 - 1;
            if (r <= 0) continue;
            bool smoke = age > 46;
            Disk(cx, cy, r, smoke ? 0x443352 : 0xa22536);
            Disk(cx, cy - 1, r - 2, smoke ? 0x795372 : 0xff6429);
            Disk(cx - 1, cy - 3, r * 2 / 3, smoke ? 0xb48b88 : 0xffcd46);
            Disk(cx - 2, cy - 4, r / 3, smoke ? 0xf3c9a4 : 0xffffce);
        }
        int core = Math.Min(10 + percent * 2, 46 - percent);
        if (core > 0)
        {
            Disk(x, y, core, 0xffeb73);
            Disk(x, y, core - 3, 0xfffff8);
        }
    }
}
